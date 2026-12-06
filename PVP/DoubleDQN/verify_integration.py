"""Small, recorded real-BattleLab acceptance test. Not an algorithm benchmark."""
import copy
import json
import sys
from pathlib import Path
sys.dont_write_bytecode = True
import numpy as np
import torch
from p10_pvp_dqn.config import Config
from p10_pvp_dqn.records import RunRecord
from p10_pvp_dqn.checkpoint import resolve_checkpoint
from p10_pvp_dqn.trainer import train, evaluate_checkpoint
from p10_pvp_dqn.plotting import plot
from p10_pvp_dqn.adapter import write_json


def assert_same(left, right, path='state'):
    if isinstance(left, torch.Tensor):
        if not torch.equal(left, right): raise AssertionError(path)
    elif isinstance(left, np.ndarray):
        if not np.array_equal(left, right): raise AssertionError(path)
    elif isinstance(left, dict):
        if left.keys() != right.keys(): raise AssertionError(path)
        for key in left: assert_same(left[key], right[key], path + '/' + str(key))
    elif isinstance(left, (list, tuple)):
        if len(left) != len(right): raise AssertionError(path)
        for i, (a, b) in enumerate(zip(left, right)): assert_same(a, b, path + '/' + str(i))
    elif left != right:
        raise AssertionError(path)


def main():
    config = Config.load(Path(__file__).parent / 'configs/smoke.json')
    suite = RunRecord('integration_suite', config)
    suite.log('运行中', {'purpose': '8 + resume 8 versus uninterrupted 16; independent test and plot'})
    paths = {}
    try:
        first = train(copy.deepcopy(config)); paths['first'] = str(first)
        checkpoint = resolve_checkpoint(first / 'checkpoints')
        resumed_config = Config.load(checkpoint / 'config.json')
        resumed_config.dqn.max_episodes = 16
        resumed = train(resumed_config, checkpoint); paths['resumed'] = str(resumed)
        full_config = copy.deepcopy(config); full_config.dqn.max_episodes = 16
        full = train(full_config); paths['uninterrupted'] = str(full)
        def load(run):
            return torch.load(resolve_checkpoint(run / 'checkpoints') / 'training.pt', weights_only=False, map_location='cpu')
        a, b = load(resumed), load(full)
        for key in ('online', 'target', 'optimizer', 'replay', 'exploration_rng', 'rng', 'workers', 'best'):
            assert_same(a[key], b[key], key)
        for key in ('episodes', 'transitions', 'updates', 'update_credit'):
            assert_same(a['counters'][key], b['counters'][key], key)
        if a['counters']['episodes'] != 16 or a['counters']['updates'] < 2:
            raise AssertionError('Training or target synchronization was not exercised')
        final_checkpoint = resolve_checkpoint(resumed / 'checkpoints')
        evaluation = evaluate_checkpoint(resumed_config, final_checkpoint, 'test', 'best')
        paths['evaluation'] = str(evaluation)
        result = json.loads((evaluation / 'analysis/result.json').read_text(encoding='utf-8'))
        if result['status'] != 'complete': raise AssertionError('Incomplete independent evaluation')
        paths['plot'] = str(plot(resumed))
        write_json(suite.path / 'raw/child_runs.json', paths)
        suite.finish(dict(status='complete', resume_bitwise_equal=True, cumulative_episodes=16,
                          transitions=a['counters']['transitions'], updates=a['counters']['updates'],
                          paths=paths, claim='Functional acceptance only; no speed or strength claim'))
    except BaseException as exc:
        write_json(suite.path / 'raw/child_runs.json', paths)
        suite.finish(dict(status='failed', error=str(exc), paths=paths))
        raise
    print(f'INTEGRATION_SUITE={suite.path}')


if __name__ == '__main__':
    main()
