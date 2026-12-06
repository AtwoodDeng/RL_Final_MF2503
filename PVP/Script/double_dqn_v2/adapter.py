"""Read-only reuse of PPO game interfaces; all writes are routed to this run."""
import hashlib
import importlib.metadata
import json
import subprocess
from dataclasses import asdict
from pathlib import Path
from functools import partial
from . import ROOT, SOURCE
from p10_pvp_v2.config import resolve
from p10_pvp_v2.catalog import BattleCatalog, FeatureVocabulary
from p10_pvp_v2.cases import CaseDataset, AccountCaseSampler, FixedCaseSampler
from p10_pvp_v2.observation import SlimObservationEncoder
from p10_pvp_v2.rules import DraftRules
from p10_pvp_v2.env import PvpDraftEnv
from p10_pvp_v2.battle_config import ArenaBattleConfigBuilder
from p10_pvp_v2.battle_client import BattleLabProcess
from p10_pvp_v2.battle_service import BattleService
from p10_pvp_v2.cache import BattleCache
from p10_pvp_v2.schemas import digest
from p10_pvp_v2.vector_env import SafePvpSubprocVecEnv


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')


def source_hashes():
    from model_common.records import source_hashes as hashes
    return hashes(SOURCE)


def prepare(config, run):
    cfg = config.environment
    config.validate()
    if not cfg.battle.snapshot:
        base = ROOT / 'out/BattleLab/DataTables'
        current = json.loads((base / 'current.json').read_text(encoding='utf-8'))
        cfg.battle.snapshot = str((base / current['dir']).resolve())
    cfg.battle.snapshot = str(resolve(cfg.battle.snapshot).resolve())
    from model_common.catalog import BattleCatalog
    catalog = BattleCatalog.export(cfg)
    vocab = FeatureVocabulary.fit(catalog)
    from model_common.historical import dataset_for, historical_hash
    dataset = dataset_for(cfg, catalog)
    rules = DraftRules(catalog)
    for case in dataset.cases:
        rules.validate_case(case)
    def hashes(folder, pattern):
        return {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(folder.glob(pattern))}
    manifest = dict(algorithm='masked_double_dqn_v2', observation='harness_entry_stats_pca8_v2', projection=catalog.projection, action='fixed_slots_v1',
                    reward='binary_win_v1', catalog=digest(catalog.data), vocabulary=digest(vocab.to_dict()),
                    data=hashes(Path(cfg.battle.snapshot), '*.bytes'),
                    binaries=hashes(resolve(cfg.battle.harness).parent, '*.dll'),
                    layout=hashlib.sha256(resolve(cfg.battle.layout).read_bytes()).hexdigest(),
                    fps=cfg.battle.fps, arena_seconds=catalog.arena_seconds, wave_seed_mode=cfg.battle.wave_seed_mode,
                    dataset=digest([c.to_dict() for c in dataset.cases]), historical_contexts=historical_hash(cfg), model=asdict(cfg.model),
                    sampling_mode=cfg.sampling_mode, account=asdict(cfg.account), workers=cfg.workers,
                    dqn={k: v for k, v in asdict(config.dqn).items() if k != 'max_episodes'}, source=source_hashes(),
                    dependencies={name: importlib.metadata.version(name) for name in
                                  ['torch', 'numpy', 'gymnasium', 'stable-baselines3', 'sb3-contrib']})
    manifest = json.loads(json.dumps(manifest))
    write_json(run / 'config/catalog.json', catalog.data)
    write_json(run / 'config/projection.json', catalog.projection)
    vocab.save(run / 'config/vocabulary.json')
    dataset.save(run / 'config/cases.jsonl')
    write_json(run / 'config/manifest.json', manifest)
    write_json(run / 'config/resolved_config.json', config.to_dict())
    return catalog, vocab, dataset, manifest


def make_env(cfg, catalog, vocab, cases, manifest, run, worker, deadline):
    client = BattleLabProcess(cfg.battle, run / 'logs' / f'worker_{worker}.log')
    service = BattleService(client, BattleCache(run / 'cache/battles.sqlite3'), manifest, deadline)
    from model_common.historical import sampler_for
    sampler = sampler_for(cfg, catalog, cases, worker)
    return PvpDraftEnv(sampler, SlimObservationEncoder(vocab, catalog), DraftRules(catalog),
                      ArenaBattleConfigBuilder(cfg.battle, catalog), service,
                      run / 'raw/trajectories' / f'worker_{worker}.jsonl')


def make_vec(cfg, catalog, vocab, dataset, manifest, run, deadline):
    functions = [partial(make_env, cfg, catalog, vocab, dataset.split('train'), manifest, run, i, deadline)
                 for i in range(cfg.workers)]
    return SafePvpSubprocVecEnv(functions, timeout=max(40, cfg.battle.timeout_s * (cfg.battle.retries + 1) + 10))
