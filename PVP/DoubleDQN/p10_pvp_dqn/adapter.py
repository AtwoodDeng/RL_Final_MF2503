"""Read-only reuse of PPO game interfaces; all writes are routed to this run."""
import hashlib
import importlib.metadata
import json
import subprocess
from dataclasses import asdict
from pathlib import Path
from functools import partial
from . import ROOT, SOURCE
from p10_pvp_rl.config import resolve
from p10_pvp_rl.catalog import BattleCatalog, FeatureVocabulary
from p10_pvp_rl.cases import CaseDataset, AccountCaseSampler, FixedCaseSampler
from p10_pvp_rl.observation import SlimObservationEncoder
from p10_pvp_rl.rules import DraftRules
from p10_pvp_rl.env import PvpDraftEnv
from p10_pvp_rl.battle_config import ArenaBattleConfigBuilder
from p10_pvp_rl.battle_client import BattleLabProcess
from p10_pvp_rl.battle_service import BattleService
from p10_pvp_rl.cache import BattleCache
from p10_pvp_rl.schemas import digest
from p10_pvp_rl.vector_env import SafePvpSubprocVecEnv


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')


def source_hashes():
    paths = list((ROOT / 'Research/PVP/Script/p10_pvp_rl').glob('*.py')) + list(SOURCE.rglob('*.py'))
    return {str(p.relative_to(ROOT)).replace('\\', '/'): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(paths) if '__pycache__' not in p.parts}


def prepare(config, run):
    cfg = config.environment
    config.validate()
    if not cfg.battle.snapshot:
        base = ROOT / 'out/BattleLab/DataTables'
        current = json.loads((base / 'current.json').read_text(encoding='utf-8'))
        cfg.battle.snapshot = str((base / current['dir']).resolve())
    cfg.battle.snapshot = str(resolve(cfg.battle.snapshot).resolve())
    # Do not call BattleCatalog.export: it writes into the PPO catalog directories.
    if cfg.sampling_mode == 'food_account':
        from p10_pvp_rl.account_catalog import export_snapshot_catalog
        catalog = BattleCatalog(export_snapshot_catalog(cfg.battle.snapshot, ROOT))
    else:
        path = run / 'config/catalog.json'
        proc = subprocess.run(['dotnet', str(resolve(cfg.battle.harness)), '--export-rl-catalog', str(path),
                               '--datatable-dir', cfg.battle.snapshot], cwd=ROOT,
                              capture_output=True, text=True, timeout=30)
        (run / 'logs/catalog.log').write_text(proc.stdout + proc.stderr, encoding='utf-8')
        proc.check_returncode()
        catalog = BattleCatalog.load(path)
    vocab = FeatureVocabulary.fit(catalog)
    dataset = CaseDataset.generate(cfg, catalog)
    rules = DraftRules(catalog)
    for case in dataset.cases:
        rules.validate_case(case)
    def hashes(folder, pattern):
        return {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(folder.glob(pattern))}
    manifest = dict(algorithm='masked_double_dqn_v1', observation='pvp_slim_v1', action='fixed_slots_v1',
                    reward='binary_win_v1', catalog=digest(catalog.data), vocabulary=digest(vocab.to_dict()),
                    data=hashes(Path(cfg.battle.snapshot), '*.bytes'),
                    binaries=hashes(resolve(cfg.battle.harness).parent, '*.dll'),
                    layout=hashlib.sha256(resolve(cfg.battle.layout).read_bytes()).hexdigest(),
                    fps=cfg.battle.fps, arena_seconds=catalog.arena_seconds, wave_seed_mode=cfg.battle.wave_seed_mode,
                    dataset=digest([c.to_dict() for c in dataset.cases]), model=asdict(cfg.model),
                    sampling_mode=cfg.sampling_mode, account=asdict(cfg.account), workers=cfg.workers,
                    dqn={k: v for k, v in asdict(config.dqn).items() if k != 'max_episodes'}, source=source_hashes(),
                    dependencies={name: importlib.metadata.version(name) for name in
                                  ['torch', 'numpy', 'gymnasium', 'stable-baselines3', 'sb3-contrib']})
    manifest = json.loads(json.dumps(manifest))
    write_json(run / 'config/catalog.json', catalog.data)
    vocab.save(run / 'config/vocabulary.json')
    dataset.save(run / 'config/cases.jsonl')
    write_json(run / 'config/manifest.json', manifest)
    write_json(run / 'config/resolved_config.json', config.to_dict())
    return catalog, vocab, dataset, manifest


def make_env(cfg, catalog, vocab, cases, manifest, run, worker, deadline):
    client = BattleLabProcess(cfg.battle, run / 'logs' / f'worker_{worker}.log')
    service = BattleService(client, BattleCache(run / 'cache/battles.sqlite3'), manifest, deadline)
    sampler = (AccountCaseSampler(catalog, cfg.account, cfg.seed + worker, 'train')
               if cfg.sampling_mode == 'food_account' and cases and all(c.split == 'train' for c in cases)
               else FixedCaseSampler(cases, cfg.seed + worker))
    return PvpDraftEnv(sampler, SlimObservationEncoder(vocab), DraftRules(catalog),
                      ArenaBattleConfigBuilder(cfg.battle, catalog), service,
                      run / 'raw/trajectories' / f'worker_{worker}.jsonl')


def make_vec(cfg, catalog, vocab, dataset, manifest, run, deadline):
    functions = [partial(make_env, cfg, catalog, vocab, dataset.split('train'), manifest, run, i, deadline)
                 for i in range(cfg.workers)]
    return SafePvpSubprocVecEnv(functions, timeout=max(40, cfg.battle.timeout_s * (cfg.battle.retries + 1) + 10))
