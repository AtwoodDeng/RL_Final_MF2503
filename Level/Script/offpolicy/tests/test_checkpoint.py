"""Disk checkpoint and run isolation regressions using synthetic episodes."""

import json
from pathlib import Path
import subprocess
import sys

import numpy as np
import pytest
import torch

from offpolicy.agents import create_agent
from offpolicy.checkpoint import (FORMAT_VERSION, load_agent, load_checkpoint,
                                  read_manifest, save_checkpoint)
from offpolicy.config import OffpolicyConfig
from offpolicy.recording import DEFAULT_OUTPUT_ROOT, RunRecorder
from offpolicy.replay import ReplayBuffer
from test_agents import REP, obs_dict, tiny_space

IDENTITY = {'networkVersion': 1, 'runtime': {'sha256': 'abc'}, 'caseList': ['a', 'b']}


def _setup(seed):
    torch.manual_seed(seed)
    config = OffpolicyConfig(batch_size=2, warmup=2, target_sync=2)
    agent = create_agent(tiny_space(), REP, config)
    replay = ReplayBuffer(24, agent.obs_size(), max_trajectories_per_instance=1)
    rngs = {name: np.random.default_rng(seed + offset)
            for offset, name in enumerate(('schedule', 'exploration', 'replay'))}
    return agent, replay, rngs


def _continue(agent, replay, rngs, state, count):
    trace = []
    while len(trace) < count:
        if state['cursor'] == len(state['order']):
            rngs['schedule'].shuffle(state['order'])
            state['cursor'] = 0
        case = state['order'][state['cursor']]
        rows = []
        for step in range(4):
            obs = {k: v[0].copy() for k, v in obs_dict().items()}
            obs['context'][0] = torch.rand(()).item()
            action, _ = agent.select_action(obs, rngs['exploration'], state['steps'] + step,
                                            epsilon=0.65)
            rows.append((obs, action))
        observations = [agent._flatten(obs) for obs, _ in rows]
        actions = [action for _, action in rows]
        masks = [[True, True, True]] * len(rows)
        replay.commit(dict(instance=case, observations=observations, actions=actions,
                           rewards=[0, 0, 0, 1], dones=[False, False, False, True],
                           masks=masks, next_masks=masks[:-1] + [[False, False, False]]))
        state['cursor'] += 1
        state['steps'] += len(rows)
        batch = replay.sample(2, rngs['replay'])
        agent.update(batch)
        trace.extend((case, action) for action in actions)
        trace.append((batch['index'].tolist(), agent.updates, agent.last_loss))
    return trace


def _result(agent, replay, rngs, state):
    trace = _continue(agent, replay, rngs, state, 15)
    return {'trace': trace, 'model': agent.state_dict(), 'state': state}


def _assert_equal(left, right):
    assert type(left) is type(right)
    if isinstance(left, torch.Tensor):
        assert left.dtype == right.dtype and left.shape == right.shape
        assert torch.equal(left.flatten().view(torch.uint8), right.flatten().view(torch.uint8))
    elif isinstance(left, dict):
        assert left.keys() == right.keys()
        for key in left:
            _assert_equal(left[key], right[key])
    elif isinstance(left, (tuple, list)):
        assert len(left) == len(right)
        for a, b in zip(left, right):
            _assert_equal(a, b)
    else:
        assert left == right


def test_resume_fresh_process(tmp_path):
    threads = torch.get_num_threads()
    torch.set_num_threads(1)
    try:
        agent, replay, rngs = _setup(9302)
        state = {'cursor': 0, 'steps': 0, 'order': ['a', 'b']}
        _continue(agent, replay, rngs, state, 5)
        _continue(agent, replay, rngs, state, 5)
        _continue(agent, replay, rngs, state, 5)  # quotas have evicted the oldest a episode
        checkpoint = save_checkpoint(tmp_path / 'checkpoint', IDENTITY, agent, replay,
                                     state, rngs)
        expected = _result(agent, replay, rngs, state)
        result_path = tmp_path / 'result.pt'
        subprocess.run([sys.executable, '-B', __file__, str(checkpoint), str(result_path)],
                       check=True, timeout=60)
        actual = torch.load(result_path, weights_only=True)
        _assert_equal(expected, actual)
    finally:
        torch.set_num_threads(threads)


def test_manifest_validation_and_weights_only(tmp_path):
    agent, replay, rngs = _setup(8)
    state = {'cursor': 0, 'steps': 0}
    checkpoint = save_checkpoint(tmp_path / 'checkpoint', IDENTITY, agent, replay, state, rngs)
    manifest = read_manifest(checkpoint)
    assert manifest['formatVersion'] == FORMAT_VERSION
    assert manifest['trainingState'] == state
    assert manifest['hasReplay'] is True
    with pytest.raises(FileExistsError):
        save_checkpoint(checkpoint, IDENTITY, agent, replay, state, rngs)
    with pytest.raises(ValueError, match=r'identity\.runtime\.sha256'):
        load_checkpoint(checkpoint, {**IDENTITY, 'runtime': {'sha256': 'wrong'}},
                        agent, replay, rngs)
    (checkpoint / 'replay.npz').unlink()
    with pytest.raises(ValueError, match=r'missing required file replay\.npz'):
        load_checkpoint(checkpoint, IDENTITY, agent, replay, rngs)
    weights = save_checkpoint(tmp_path / 'inference', IDENTITY, agent, None, {}, {})
    other, _, _ = _setup(9)
    assert not load_agent(weights, other)['hasReplay']
    _assert_equal(agent.online.state_dict(), other.online.state_dict())
    with pytest.raises(ValueError, match='weights-only.*missing replay'):
        load_checkpoint(weights, IDENTITY, agent, replay, rngs)
    manifest_path = weights / 'manifest.json'
    manifest_path.write_text(json.dumps({**manifest, 'formatVersion': 0}), encoding='utf-8')
    with pytest.raises(ValueError, match='formatVersion'):
        read_manifest(weights)


def test_legacy_and_sb3_paths(tmp_path):
    legacy = tmp_path / 'legacy.pt'
    legacy.touch()
    with pytest.raises(ValueError, match='Legacy.*replay, RNGs, schedule'):
        read_manifest(legacy)
    zip_path = tmp_path / 'sb3.zip'
    zip_path.touch()
    with pytest.raises(ValueError, match='SB3 zip'):
        read_manifest(zip_path)


def test_failed_save_publishes_nothing(tmp_path):
    agent, replay, rngs = _setup(8)
    with pytest.raises(TypeError, match='cannot be stored'):
        save_checkpoint(tmp_path / 'bad', IDENTITY, agent, replay,
                        {'not_serializable': object()}, rngs)
    assert list(tmp_path.iterdir()) == []


def test_run_output_isolation(tmp_path):
    old = tmp_path / 'BattleLab' / 'level_challenge' / 'results' / '_local'
    old.mkdir(parents=True)
    output = old.parents[1] / 'offpolicy'
    assert DEFAULT_OUTPUT_ROOT.parts[-4:] == ('out', 'BattleLab', 'level_challenge', 'offpolicy')
    run = RunRecorder.create('synthetic', output_root=output)
    assert run.root == output / 'synthetic'
    run.write_json('config/settings.json', {'seed': 17})
    run.append_jsonl('raw/episodes.jsonl', {'case': 1})
    run.append_jsonl('raw/episodes.jsonl', {'case': 2})
    assert (run.raw / 'episodes.jsonl').read_text().splitlines() == ['{"case":1}', '{"case":2}']
    source = tmp_path / 'sources'
    source.mkdir()
    (source / 'sample.py').write_text('a = 1\n', encoding='utf-8')
    assert len(run.archive_source(source)['sample.py']) == 64
    assert (run.source / 'sample.py').is_file()
    reopened = RunRecorder.open(run.root)
    assert reopened.new_evaluation('fixed') != reopened.new_evaluation('fixed')
    assert all(p.is_dir() for p in reopened.evaluations.iterdir())
    assert not list(old.iterdir())
    with pytest.raises(FileExistsError):
        RunRecorder.create('synthetic', output_root=output)
    with pytest.raises(ValueError, match='relative'):
        run.write_json('../escaped.json', {})
    with pytest.raises(ValueError, match='single directory'):
        RunRecorder.create('../escaped', output_root=output)


if __name__ == '__main__':
    torch.set_num_threads(1)
    agent, replay, rngs = _setup(777)
    state = load_checkpoint(Path(sys.argv[1]), IDENTITY, agent, replay, rngs)
    torch.save(_result(agent, replay, rngs, state), sys.argv[2])
