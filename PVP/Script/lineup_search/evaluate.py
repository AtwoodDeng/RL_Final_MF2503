"""Evaluate predictor-driven search on real held-out battles; no online search queries."""
import argparse
import hashlib
import json
import sys
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
import torch
from model_common.records import RunRecord, write_json
from model_common.catalog import BattleCatalog, FeatureVocabulary
from p10_pvp_v2.config import TrainingConfig, resolve
from p10_pvp_v2.cases import CaseDataset
from p10_pvp_v2.schemas import digest
from p10_pvp_v2.evaluation import PairedEvaluator
from p10_pvp_v2.baselines import RandomLegalPolicy, FixedTemplatePolicy
from ppo_attention.vector_env import make_env
from lineup_search.network import MatchupPredictor
from lineup_search.search import SearchPolicy


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--checkpoint', required=True, help='Local trusted best.pt predictor checkpoint')
    p.add_argument('--config', required=True, help='v2 food-account environment config')
    p.add_argument('--split', choices=['validation', 'test'], default='test')
    p.add_argument('--max-evaluations', type=int, default=4096)
    args = p.parse_args(argv)
    cfg = TrainingConfig.load(args.config)
    record = RunRecord(Path(__file__).parent, 'evaluate', dict(arguments=vars(args), config=cfg.to_dict()))
    env = None
    try:
        torch.set_num_threads(1)
        saved = torch.load(args.checkpoint, map_location='cpu', weights_only=False)
        if saved['schema'] != 'full_lineup_v2_v1':
            raise ValueError('Incompatible predictor')
        catalog = BattleCatalog.export(cfg)
        vocab = FeatureVocabulary.fit(catalog)
        def hashes(folder, pattern):
            return {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(folder.glob(pattern))}
        reference = dict(data=hashes(Path(cfg.battle.snapshot), '*.bytes'),
                         binaries=hashes(resolve(cfg.battle.harness).parent, '*.dll'),
                         layout=hashlib.sha256(resolve(cfg.battle.layout).read_bytes()).hexdigest(),
                         fps=cfg.battle.fps, arena_time=catalog.arena_seconds, wave_seed_mode=cfg.battle.wave_seed_mode,
                         projection=catalog.projection, vocabulary=vocab.to_dict(), catalog=digest(catalog.data))
        reference = json.loads(json.dumps(reference))
        if digest(reference) != saved['metadata']['signature']:
            raise ValueError('Prediction training resources, vocabulary or PCA differ from evaluation')
        dataset = CaseDataset.generate(cfg, catalog)
        dataset.save(record.path / 'config/cases.jsonl')
        write_json(record.path / 'config/environment.json', reference)
        write_json(record.path / 'config/model.json', {'path':str(Path(args.checkpoint).resolve()),
                   'sha256':hashlib.sha256(Path(args.checkpoint).read_bytes()).hexdigest()})
        model = MatchupPredictor(saved['heroes'], saved['config'])
        model.load_state_dict(saved['weights']); model.eval()
        env = make_env(cfg, catalog, vocab, dataset.split(args.split), reference, record.path, 999,
                       record.started+cfg.budget_seconds)
        record.log('运行中', vars(args))
        result = PairedEvaluator().evaluate(
            {'current': SearchPolicy(model, catalog, seed=cfg.seed, max_evaluations=args.max_evaluations,
                                     log_path=record.path / 'raw/search.jsonl'),
             'random': RandomLegalPolicy(cfg.seed), 'fixed_template': FixedTemplatePolicy()},
            dataset.split(args.split), env, env.service.deadline)
        write_json(record.path / 'raw/evaluation.json', dict(rows=result.rows, summary=result.summary))
        record.finish(dict(status='complete' if result.complete else 'incomplete', summary=result.summary,
                           online_search_battle_queries=0))
        print(f'RUN_DIR={record.path}')
    except BaseException as exc:
        (record.path / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='failed', error=str(exc)))
        raise
    finally:
        if env is not None:
            env.close()


if __name__ == '__main__':
    main()
