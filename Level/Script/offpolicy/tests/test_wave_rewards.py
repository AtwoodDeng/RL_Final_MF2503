import numpy as np
import pytest
import torch

from offpolicy.agents import create_agent
from offpolicy.config import OffpolicyConfig
from offpolicy.env_adapter import run_episode, RewardInputError
from offpolicy.inputs import (build_encoder, DEFAULT_REPRESENTATION, VERSION,
                             offpolicy_reward_contract, resolve_schema)


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_progress_residual_preserves_initial_output(algo):
    schema = resolve_schema(DEFAULT_REPRESENTATION, None)
    config = dict(obsVersion=VERSION, representation=DEFAULT_REPRESENTATION)
    plain = build_encoder(config, schema)[0]
    progress = build_encoder(dict(config, progressInput={'enabled': True}), schema)[0]
    torch.manual_seed(42)
    before = create_agent(plain.space.spaces, plain.representation, OffpolicyConfig(algo=algo))
    torch.manual_seed(42)
    after = create_agent(progress.space.spaces, progress.representation, OffpolicyConfig(algo=algo))
    data = plain.empty()
    augmented = dict(data, progress_extra=np.array([.5, 1], dtype=np.float32))
    batch = lambda values: {k: v[None] for k, v in values.items()}
    for first, second in [(before.online, after.online), (before.target, after.target)]:
        assert torch.equal(first(before._to_tensor(batch(data))), second(after._to_tensor(batch(augmented))))


class Encoder:
    schema = {}
    space = type('Space', (), {'spaces': {'progress_extra': None, 'mask': None}})()

    def encode(self, data):
        progress = data.get('progress')
        p = [progress['waveIndex'] / progress['totalWaves'], 1.] if progress else [0., 0.]
        return {'progress_extra': np.array(p, np.float32), 'mask': np.array([1, 0, 0], np.float32)}


class Bridge:
    def __init__(self, waves, win):
        self.messages = iter([{'type': 'decision', 'data': {'progress': {
            'waveIndex': wave, 'totalWaves': 10} if wave is not None else None}} for wave in waves]
            + [{'type': 'terminal', 'data': {'summary': {'completed': True, 'winTeam': 1 if win else 2}}}])

    def reset(self, *args, **kwargs):
        return next(self.messages)

    def step(self, action):
        return next(self.messages)


def episode(waves, win, mode, alpha=1):
    reward = offpolicy_reward_contract(mode, progress_input=True, alpha=alpha)['rewardConfig']
    return run_episode(Bridge(waves, win), Encoder(), {'stageId': 668301}, '.', 'fixture',
                       lambda *_: 0, reward, instance=(668301, 'fixture', 1))


@pytest.mark.parametrize('win', [False, True])
def test_wave_reward_telescopes_and_preserves_terminal_objective(win):
    shaped = episode([2, 2, 6], win, 'r3')
    assert shaped['rewards'] == pytest.approx([0., .4, float(win) - .6])
    assert shaped['episodeReturn'] == pytest.approx(float(win) - .2)
    assert shaped['initialPotential'] == pytest.approx(.2)
    assert episode([2, 2, 6], win, 'r3', 0)['rewards'] == episode([2, 2, 6], win, 'r0')['rewards']


def test_missing_progress_and_backwards_wave_fail_closed():
    for waves in ([None], [4, 2]):
        with pytest.raises(RewardInputError, match='668301'):
            episode(waves, False, 'r3')


def test_zero_decision_terminal_keeps_win_without_reward_sample():
    result = episode([], True, 'r3')
    assert result['win'] == 1 and not result['rewards'] and result['episodeReturn'] is None
