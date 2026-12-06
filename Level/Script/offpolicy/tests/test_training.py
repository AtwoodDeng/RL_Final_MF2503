import numpy as np
import pytest
from gymnasium import spaces
from types import SimpleNamespace

from offpolicy.env_adapter import run_episode
from offpolicy.inputs import VERSION, DEFAULT_REPRESENTATION, build_encoder
from offpolicy.replay import ReplayBuffer
from offpolicy.train import initial_state, run_training, update_count


class FakeEncoder:
    schema = {}
    space = spaces.Dict({'obs': spaces.Box(0, 100, (1,), dtype=np.float32),
                         'mask': spaces.Box(0, 1, (3,), dtype=np.float32)})

    def encode(self, data):
        return {'obs': np.array([data['step']], dtype=np.float32),
                'mask': np.array([1, 0, 1], dtype=np.float32)}


class FakeBridge:
    def __init__(self, length, timeout=False):
        self.length = length
        self.timeout = timeout

    def message(self):
        if self.index == self.length:
            return {'type': 'terminal', 'data': {'summary': {
                'completed': not self.timeout, 'timedOut': self.timeout, 'winTeam': 1}}}
        return {'type': 'decision', 'data': {'step': self.index}}

    def reset(self, *args, **kwargs):
        self.index = 0
        return self.message()

    def step(self, action):
        assert action in (0, 2)
        self.index += 1
        return self.message()


class FakeAgent:
    config = SimpleNamespace(batch_size=2)

    def __init__(self):
        self.steps = []
        self.updates = 0

    def select_action(self, obs, rng, step):
        self.steps.append(step)
        return 0, 0.0

    def update(self, batch):
        self.updates += 1
        return float(self.updates)


def rngs():
    return {name: np.random.default_rng(i) for i, name in
            enumerate(('schedule', 'exploration', 'replay'))}


def test_training_crosses_warmup_and_returns_to_sampling(tmp_path):
    rows = [dict(stageId=1, teamId='A', seed=1)]
    encoder = FakeEncoder()
    plan = iter([(0, False), (2, True), (2, False), (3, False), (2, False)])
    history = []
    agent = FakeAgent()
    replay = ReplayBuffer(32, 1)
    state = initial_state()

    def play(row, start, policy):
        length, timeout = next(plan)
        return run_episode(FakeBridge(length, timeout), encoder, {}, tmp_path,
                           str(start), policy, {'enabled': True, 'mode': 'r0'},
                           instance=(row['stageId'], row['teamId'], row['seed']))

    run_training(rows, play, agent, replay, rngs(), state, steps=7, max_starts=5,
                 threshold=4, on_episode=lambda row, state, result: history.append(result))
    assert [row['status'] for row in history] == ['completed', 'timeout', 'completed', 'completed', 'completed']
    assert [row.get('updates') for row in history] == [0, None, 0, 2, 2]
    assert agent.updates == 4
    assert state['steps'] == 7 and len(replay) == 7
    assert state['wins'] == 4 and state['failedDecisions'] == 2
    assert agent.steps == [0, 1, 0, 1, 2, 3, 4, 5, 6]


def test_start_limit_when_no_progress():
    from offpolicy.env_adapter import EpisodeAborted

    def play(*args):
        raise EpisodeAborted('incomplete')

    state = run_training([{}], play, FakeAgent(), ReplayBuffer(4, 1), rngs(),
                         initial_state(), steps=1, max_starts=3, threshold=2,
                         on_episode=lambda *_: None)
    assert state['steps'] == state['episodes'] == 0
    assert state['starts'] == 3
    assert state['failures'] == {'technical_failure': 3}


@pytest.mark.parametrize('old,new,expected', [(2, 1, 0), (2, 2, 1), (2, 3, 2), (6, 3, 3), (0, 6, 3)])
def test_update_count(old, new, expected):
    assert update_count(old, new, 4) == expected


def test_unsupported_observation_config_fails_before_build():
    with pytest.raises(ValueError, match='stateInput'):
        build_encoder(dict(obsVersion=VERSION, representation=DEFAULT_REPRESENTATION,
                           stateInput={'enabled': True, 'tier': 'v9-RH'}), None)
