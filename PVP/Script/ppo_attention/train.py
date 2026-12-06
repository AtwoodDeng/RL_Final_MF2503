"""Run from the repository root, or python -m ppo_attention.train with Script on sys.path."""
import argparse
import json
import sys
import time
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from model_common.records import RunRecord, write_json
from ppo_attention.config import TrainingConfig, OUT
from ppo_attention.checkpoint import CheckpointManager


def main(argv=None):
    parser = argparse.ArgumentParser(description='P10 v2 Attention MaskablePPO')
    parser.add_argument('command', choices=['validate', 'train', 'resume', 'evaluate'])
    parser.add_argument('--config', default=str(OUT / 'configs/default.json'))
    parser.add_argument('--checkpoint')
    parser.add_argument('--max-updates', type=int, help='Additional rollout updates for this invocation')
    parser.add_argument('--architecture', choices=['attention', 'mlp'], help='New run only; mlp is the matched-input PPO baseline')
    parser.add_argument('--split', choices=['validation', 'test'], default='test')
    args = parser.parse_args(argv)
    if args.command in ('resume', 'evaluate') and not args.checkpoint:
        parser.error('--checkpoint is required')
    checkpoint = CheckpointManager.resolve(args.checkpoint) if args.checkpoint else None
    cfg = TrainingConfig.load(checkpoint / 'config.json' if checkpoint else args.config)
    if args.architecture:
        if checkpoint:
            parser.error('Cannot change architecture when resuming or evaluating')
        cfg.model.architecture = args.architecture
    if args.max_updates is not None:
        cfg.max_updates = args.max_updates
    if cfg.sampling_mode != 'food_account' or cfg.max_updates <= 0 or cfg.model.unit_hidden_dim % 4:
        raise ValueError('Require food_account, positive updates and unit dimension divisible by 4')
    if args.command == 'validate':
        print(json.dumps(cfg.to_dict(), indent=2))
        return
    record = RunRecord(OUT, args.command, cfg.to_dict())
    try:
        record.log('运行中', dict(config=cfg.to_dict(), checkpoint=str(checkpoint)))
        from ppo_attention.trainer import PpoTrainingRunner, prepare
        if args.command in ('train', 'resume'):
            run = PpoTrainingRunner().train(cfg, resume=checkpoint, run_dir=record.path / 'raw/training')
            result = json.loads((run / 'result.json').read_text('utf-8'))
        else:
            from sb3_contrib import MaskablePPO
            from ppo_attention.vector_env import make_env
            from p10_pvp_v2.baselines import LearnedPolicyAdapter, RandomLegalPolicy, FixedTemplatePolicy
            from p10_pvp_v2.evaluation import PairedEvaluator
            from model_common.baselines import MainRosterPolicy
            catalog, vocab, dataset, manifest = prepare(cfg)
            CheckpointManager.validate_manifest(checkpoint, manifest)
            write_json(record.path / 'config/manifest.json', manifest)
            write_json(record.path / 'config/catalog.json', catalog.data)
            vocab.save(record.path / 'config/vocabulary.json')
            dataset.save(record.path / 'config/cases.jsonl')
            model = MaskablePPO.load(checkpoint / 'model.zip', device=cfg.device)
            env = make_env(cfg, catalog, vocab, dataset.split(args.split), manifest, record.path, 999,
                           record.started + cfg.budget_seconds)
            try:
                evaluation = PairedEvaluator().evaluate(
                    {'current': LearnedPolicyAdapter(model), 'random': RandomLegalPolicy(cfg.dataset_seed),
                     'fixed_template': FixedTemplatePolicy(), 'account_main': MainRosterPolicy()}, dataset.split(args.split), env, env.service.deadline)
                write_json(record.path / 'raw/evaluation.json', dict(rows=evaluation.rows, summary=evaluation.summary))
                result = dict(status='complete' if evaluation.complete else 'incomplete', summary=evaluation.summary)
            finally:
                env.close()
        record.finish(result)
        print(f'RUN_DIR={record.path}')
    except BaseException as exc:
        (record.path / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='failed', error=str(exc)))
        raise


if __name__ == '__main__':
    main()
