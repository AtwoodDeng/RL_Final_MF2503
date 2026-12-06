"""Standalone CLI; does not modify the PPO entry point or its configuration."""
import argparse
import sys
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from double_dqn_v2.config import Config
from double_dqn_v2.checkpoint import resolve_checkpoint


def main():
    parser = argparse.ArgumentParser(description='P10 masked Double DQN')
    parser.add_argument('command', choices=['train', 'resume', 'evaluate', 'validate', 'plot'])
    parser.add_argument('--config', default=str(Path(__file__).parent / 'configs/food_account.json'))
    parser.add_argument('--checkpoint')
    parser.add_argument('--budget-seconds', type=float)
    parser.add_argument('--max-episodes', type=int, help='Cumulative complete-episode limit, including before resume')
    parser.add_argument('--run-dir', help='Existing DQN run to plot')
    parser.add_argument('--split', choices=['validation', 'test'], default='test')
    parser.add_argument('--policy', choices=['best', 'latest'], default='best')
    args = parser.parse_args()
    if args.command == 'plot':
        if not args.run_dir:
            parser.error('--run-dir is required')
        from double_dqn_v2.plotting import plot
        print(plot(Path(args.run_dir)))
        return
    if args.command in ('resume', 'evaluate') and not args.checkpoint:
        parser.error('--checkpoint is required')
    checkpoint = resolve_checkpoint(args.checkpoint) if args.checkpoint else None
    config = Config.load(checkpoint / 'config.json' if checkpoint else args.config)
    if args.max_episodes is not None:
        config.dqn.max_episodes = args.max_episodes
    if args.budget_seconds is not None:
        config.environment.budget_seconds = args.budget_seconds
        config.environment.finalization_seconds = min(config.environment.finalization_seconds, args.budget_seconds / 3)
    config.validate()
    if args.command == 'validate':
        import json
        print(json.dumps(config.to_dict(), ensure_ascii=False, indent=2))
        return
    from double_dqn_v2.trainer import train, evaluate_checkpoint
    if args.command == 'evaluate':
        run = evaluate_checkpoint(config, checkpoint, args.split, args.policy)
    else:
        run = train(config, checkpoint)
    print(f'RUN_DIR={run}')


if __name__ == '__main__':
    main()
