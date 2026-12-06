"""Level Q-network structure parity and QR parameterisation."""
import numpy as np
import pytest
import torch
from gymnasium import spaces

from level_challenge.contracts import encoder_for
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.schema_minimal_events import create_schema
from offpolicy.networks import LevelQNetwork, build

REPRESENTATION = 'minimal_events_embedding'

# Explicit mapping from PPO layer names to the equivalent Q-network layer. If
# either side is restructured, this table must be updated deliberately.
SHARED_LAYERS = {
    'team.0.weight': 'team.0.weight',
    'team.0.bias': 'team.0.bias',
    'effect.0.weight': 'effect.0.weight',
    'effect.0.bias': 'effect.0.bias',
    'card.0.weight': 'card.0.weight',
    'card.0.bias': 'card.0.bias',
    'context.0.weight': 'context.0.weight',
    'context.0.bias': 'context.0.bias',
    'score.0.weight': 'score.0.weight',
    'score.0.bias': 'score.0.bias',
}


@pytest.fixture(scope='module')
def space():
    schema = create_schema(REPRESENTATION)
    base, _, _ = encoder_for(dict(obsVersion=schema['version'],
                                  representation=REPRESENTATION), schema)
    return base.space.spaces


def batch(space, size=2):
    out = {}
    for key, spec in space.items():
        if key == 'mask':
            out[key] = torch.ones(size, 3)
        elif np.issubdtype(spec.dtype, np.integer):
            out[key] = torch.zeros((size,) + spec.shape, dtype=torch.long)
        else:
            out[key] = torch.rand((size,) + spec.shape)
    return out


def test_shared_layer_shapes_match_ppo(space):
    q = LevelQNetwork(space, REPRESENTATION, quantiles=1)
    ppo = MinimalEventsNetwork(space, REPRESENTATION)
    q_shapes = {name: tuple(t.shape) for name, t in q.named_parameters()}
    p_shapes = {name: tuple(t.shape) for name, t in ppo.named_parameters()}
    for q_name, p_name in SHARED_LAYERS.items():
        assert q_name in q_shapes, q_name
        assert p_name in p_shapes, p_name
        assert q_shapes[q_name] == p_shapes[p_name], (q_name, q_shapes[q_name], p_shapes[p_name])


def test_shared_layer_parity_is_a_real_constraint(space):
    """Negative control: a deliberately wrong width must break the comparison."""
    q = LevelQNetwork(space, REPRESENTATION, quantiles=1)
    q.card = torch.nn.Sequential(torch.nn.Linear(45 + 65 + 1, 128), torch.nn.Tanh())
    ppo = MinimalEventsNetwork(space, REPRESENTATION)
    q_shapes = {n: tuple(t.shape) for n, t in q.named_parameters()}
    p_shapes = {n: tuple(t.shape) for n, t in ppo.named_parameters()}
    assert q_shapes['card.0.weight'] != p_shapes['card.0.weight']


def test_parameter_counts(space):
    dqn = LevelQNetwork(space, REPRESENTATION, quantiles=1)
    qr = LevelQNetwork(space, REPRESENTATION, quantiles=32)
    ppo = MinimalEventsNetwork(space, REPRESENTATION)
    assert sum(p.numel() for p in ppo.parameters()) == 126634
    # No critic head: 126,634 - 33,025.
    assert sum(p.numel() for p in dqn.parameters()) == 93609
    assert sum(p.numel() for p in qr.parameters()) == 97608
    assert sum(p.numel() for p in qr.parameters()) - \
           sum(p.numel() for p in dqn.parameters()) == 3999


def test_forward_shapes(space):
    dqn = LevelQNetwork(space, REPRESENTATION, quantiles=1)
    qr = LevelQNetwork(space, REPRESENTATION, quantiles=32)
    obs = batch(space, 4)
    with torch.no_grad():
        assert tuple(dqn(obs).shape) == (4, 3, 1)
        assert tuple(qr(obs).shape) == (4, 3, 32)
        assert tuple(dqn.scalar_values(obs).shape) == (4, 3)


def test_permutation_equivariance(space):
    """Shuffling candidates must permute the outputs, not reshape them."""
    qr = LevelQNetwork(space, REPRESENTATION, quantiles=32)
    qr.eval()
    obs = batch(space, 1)
    order = torch.tensor([2, 0, 1])
    permuted = dict(obs)
    permuted['candidates'] = obs['candidates'][:, order]
    permuted['effects'] = obs['effects'][:, order]
    with torch.no_grad():
        original = qr(obs)[0]
        shuffled = qr(permuted)[0]
    assert torch.allclose(original[order], shuffled, atol=1e-6)


def test_onehot_representation_also_builds(space):
    schema = create_schema('minimal_events_onehot')
    base, _, _ = encoder_for(dict(obsVersion=schema['version'],
                                  representation='minimal_events_onehot'), schema)
    net = LevelQNetwork(base.space.spaces, 'minimal_events_onehot', quantiles=1)
    assert tuple(net(batch(base.space.spaces, 2)).shape) == (2, 3, 1)


def test_build_dispatch(space):
    assert build(space, REPRESENTATION, 'double_dqn').quantiles == 1
    assert build(space, REPRESENTATION, 'qr_dqn', quantiles=32).quantiles == 32
    with pytest.raises(ValueError):
        build(space, REPRESENTATION, 'ppo')



def test_effect_pool_is_masked_sum_with_row_count(space):
    net = LevelQNetwork(space, REPRESENTATION)
    effects = torch.zeros(1, 3, space['effects'].shape[-1])
    effects[:, :2, 0] = 1
    effects[:, :2, 1:] = .5
    effects[:, 2, 1:] = 99
    encoded = net.effect(effects[:, :1]).squeeze(1)
    expected = torch.cat([2 * encoded, torch.tensor([[2.]])], dim=-1)
    torch.testing.assert_close(net._pool(effects), expected)
    torch.testing.assert_close(net._pool(effects[:, [2, 1, 0]]), expected)


@pytest.mark.parametrize('quantiles', [1, 32])
def test_legal_q_is_independent_of_illegal_candidates(space, quantiles):
    net = LevelQNetwork(space, REPRESENTATION, quantiles=quantiles)
    obs = batch(space)
    obs['mask'][:, 1] = 0
    altered = {key: value.clone() for key, value in obs.items()}
    altered['candidates'][:, 1] = 1000
    altered['effects'][:, 1] = -1000
    with torch.no_grad():
        torch.testing.assert_close(net(obs)[:, [0, 2]], net(altered)[:, [0, 2]],
                                   rtol=0, atol=0)
