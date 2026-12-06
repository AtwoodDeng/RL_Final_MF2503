"""S23 P2: progress input into the critic as a zero-initialised residual.

No combat is started; networks are built from a stub schema.
"""
import numpy as np

import torch
import pytest
from gymnasium import spaces

from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.observation_progress import ProgressEncoder, WIDTH
from level_challenge.schema_minimal_events import encoder_for
from level_challenge.config import REPO, read_json

SCHEMA = read_json(REPO / 'Research/Level/Script/configs/schema.json') if False else None


class StubBase:
    """Minimal stand-in for the V4 encoder, with the same public surface."""

    def __init__(self, width=96):
        self.representation = 'minimal_events_embedding'
        self.kmax = 3
        self.space = spaces.Dict(dict(
            team=spaces.Box(0, np.inf, (6, 13), np.float32),
            context=spaces.Box(-np.inf, np.inf, (width,), np.float32),
            candidates=spaces.Box(-np.inf, np.inf, (3, 45), np.float32),
            effects=spaces.Box(-np.inf, np.inf, (3, 23, 152), np.float32),
            banked=spaces.Box(-np.inf, np.inf, (12, 152), np.float32),
            mask=spaces.Box(0, 1, (3,), np.float32)))
        self.schema = dict(version='v4', fingerprint='stub')

    def validate_bridge(self, bridge):
        pass

    def empty(self):
        return {k: np.zeros(v.shape, dtype=v.dtype) for k, v in self.space.spaces.items()}

    def encode(self, data):
        out = self.empty()
        out['context'][:] = 0.5
        out['mask'][:] = 1.
        return out

    def describe(self):
        return dict(shapes={k: list(v.shape) for k, v in self.space.spaces.items()})


def observation(batch=4, width=WIDTH, p=None):
    obs = dict(
        hero_tokens=torch.zeros(batch, 6, dtype=torch.long),
        attribute_levels=torch.rand(batch, 6, 1),
        team=torch.zeros(batch, 6, 13),
        context=torch.rand(batch, 96) * 2 - 1,
        candidates=torch.rand(batch, 3, 45),
        effects=torch.rand(batch, 3, 23, 152),
        banked=torch.rand(batch, 12, 152),
        mask=torch.ones(batch, 3))
    extra = torch.zeros(batch, width)
    if p is not None:
        extra[:, 0] = p
        extra[:, 1] = 1.
    obs['progress_extra'] = extra
    return obs


# --- 1. zero-init: the branch contributes exactly 0 at start ----------------

def test_progress_branch_is_zero_initialised():
    encoder = ProgressEncoder(StubBase())
    torch.manual_seed(73403)
    net = MinimalEventsNetwork(encoder.space.spaces, encoder.representation, state=True)
    assert torch.count_nonzero(net.progress_branch[-1].weight) == 0
    assert torch.count_nonzero(net.progress_branch[-1].bias) == 0


def test_zero_init_keeps_initial_logits_and_value_bit_identical():
    """Enabling progress must not move the initial policy by even one float."""
    encoder = ProgressEncoder(StubBase())
    plain_space = StubBase().space.spaces
    torch.manual_seed(73403)
    plain = MinimalEventsNetwork(plain_space, 'minimal_events_embedding')
    torch.manual_seed(73403)
    extended = MinimalEventsNetwork(encoder.space.spaces, 'minimal_events_embedding', state=True)

    # shared layers must keep their original random draws
    for name, tensor in plain.state_dict().items():
        assert torch.equal(tensor, extended.state_dict()[name]), name

    batch = 4
    plain_obs = dict(hero_tokens=torch.zeros(batch, 6, dtype=torch.long),
                     attribute_levels=torch.rand(batch, 6, 1),
                     team=torch.zeros(batch, 6, 13),
                     context=torch.rand(batch, 96) * 2 - 1,
                     candidates=torch.rand(batch, 3, 45),
                     effects=torch.rand(batch, 3, 23, 152),
                     banked=torch.rand(batch, 12, 152),
                     mask=torch.ones(batch, 3))
    ext_obs = dict(plain_obs, progress_extra=torch.rand(batch, WIDTH) * 4 - 2)
    plain.eval(); extended.eval()
    with torch.no_grad():
        logits_a, value_a = plain(plain_obs)
        logits_b, value_b = extended(ext_obs)
        assert torch.equal(logits_a, logits_b)
        assert torch.equal(value_a, value_b)


def test_progress_branch_moves_logits_once_weighted():
    encoder = ProgressEncoder(StubBase())
    torch.manual_seed(1)
    net = MinimalEventsNetwork(encoder.space.spaces, 'minimal_events_embedding', state=True)
    net.eval()
    with torch.no_grad():
        before, _ = net(observation(batch=2))
        torch.nn.init.ones_(net.progress_branch[-1].bias)
        after, _ = net(observation(batch=2))
    assert not torch.equal(before, after)


# --- 2. encoder payload ----------------------------------------------------

def test_progress_encoder_emits_wave_process():
    enc = ProgressEncoder(StubBase())
    data = dict(progress=dict(waveIndex=10, totalWaves=50), team=[], semantic={}, candidates=[])
    obs = enc.encode(data)
    assert obs['progress_extra'][0] == pytest.approx(10 / 50, abs=1e-6)
    assert obs['progress_extra'][1] == 1.


def test_progress_encoder_missing_progress_is_not_wave_zero():
    enc = ProgressEncoder(StubBase())
    obs = enc.encode(dict(progress={}, team=[], semantic={}, candidates=[]))
    assert np.array_equal(obs['progress_extra'], np.zeros(WIDTH, np.float32))
    assert enc.coverage['hidden'] == 1 and enc.coverage['visible'] == 0


def test_progress_encoder_matches_reward_helper():
    from level_challenge.progress_potential import wave_process
    enc = ProgressEncoder(StubBase())
    data = dict(progress=dict(waveIndex=31, totalWaves=32), team=[], semantic={}, candidates=[])
    p, _ = wave_process(data['progress'])
    assert enc.encode(data)['progress_extra'][0] == pytest.approx(p, abs=1e-9)


# --- 3. parameter cost -----------------------------------------------------

def test_measured_parameter_cost():
    encoder = ProgressEncoder(StubBase())
    torch.manual_seed(1)
    base = MinimalEventsNetwork(StubBase().space.spaces, 'minimal_events_embedding')
    torch.manual_seed(1)
    ext = MinimalEventsNetwork(encoder.space.spaces, 'minimal_events_embedding', state=True)
    cost = sum(p.numel() for p in ext.parameters()) - sum(p.numel() for p in base.parameters())
    # Linear(2,16) + Linear(16,128)
    assert cost == 2 * 16 + 16 + 16 * 128 + 128