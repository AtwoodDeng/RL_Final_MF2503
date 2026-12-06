"""T0/T1 state input: shapes, encoding, and exact initial-policy identity."""
import copy

import numpy as np
import pytest
import torch
from gymnasium import spaces

from level_challenge import normalization as n
from level_challenge.config import read_json
from level_challenge.contracts import encoder_for
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.observation_state import (PER_HERO, STATE_WIDTH, StateEncoder,
                                               attach_state_input, hero_block,
                                               input_config, team_scalars)
from level_challenge.schema_minimal_events import create_schema

REPRESENTATION = 'minimal_events_embedding'


@pytest.fixture(scope='module')
def schema():
    return create_schema(REPRESENTATION)


def spaces_for(encoder):
    return encoder.space.spaces


def base_result(schema):
    return encoder_for(dict(obsVersion=schema['version'], representation=REPRESENTATION), schema)


def base_encoder(schema):
    return base_result(schema)[0]


def unit(slot=0, hp=800, hp_max=1000, alive=True, level=70, status='Valid', props=True):
    properties = {name: 1 for name in n.PROPERTIES} if props else {}
    return dict(slot=slot, unitId='H1', entityId=100 + slot, present=True, status=status,
                alive=alive, level=level, star=3, posRow='Front', posIndex=slot,
                hp=hp, hpMax=hp_max, properties=properties, installedSkills=[])


class StubBase:
    """Minimal V4-shaped encoder; isolates the decorator under test."""

    def __init__(self, schema):
        self.schema = schema
        self.representation = REPRESENTATION
        self.kmax = 3
        self.space = spaces.Dict(dict(
            context=spaces.Box(-np.inf, np.inf, (36,), np.float32),
            candidates=spaces.Box(-np.inf, np.inf, (3, 45), np.float32),
            effects=spaces.Box(-np.inf, np.inf, (3, 23, 152), np.float32),
            banked=spaces.Box(-np.inf, np.inf, (12, 152), np.float32),
            mask=spaces.Box(0, 1, (3,), np.float32),
            hero_tokens=spaces.Box(0, 12, (6,), np.int64),
            attribute_levels=spaces.Box(0, np.inf, (6, 1), np.float32)))
        self.validated = []

    def validate_bridge(self, bridge):
        self.validated.append(bridge)

    def empty(self):
        return {k: np.zeros(s.shape, dtype=s.dtype) for k, s in self.space.spaces.items()}

    def describe(self):
        return dict(representation=self.representation,
                    shapes={k: list(s.shape) for k, s in self.space.spaces.items()},
                    rawScalars=sum(int(np.prod(s.shape)) for s in self.space.spaces.values()),
                    fingerprint='stub')

    def encode(self, data):
        obs = self.empty()
        obs['mask'][:] = 1.
        return obs


def test_input_config_rejects_unknown_fields():
    assert input_config({'enabled': True}) == dict(enabled=True, tier='t0t1')
    with pytest.raises(ValueError):
        input_config({'enabled': True, 'tier': 't9'})
    with pytest.raises(ValueError):
        input_config({'enabled': 'yes'})


def test_state_space_and_schema(schema):
    base, snapshot, contract0 = base_result(schema)
    wrapped, snapshot, contract = attach_state_input(
        (base, snapshot, contract0), dict(stateInput=dict(enabled=True)))
    assert snapshot == 4
    assert wrapped.space.spaces['state_extra'].shape == (STATE_WIDTH,)
    assert STATE_WIDTH == 6 * PER_HERO + 12
    assert wrapped.space.spaces['persistent_effects'].shape == (12, 152)
    assert wrapped.schema['networkVersion'] == 'minimal_events_state_candidate_v8'
    assert contract['networkVersion'] == 'minimal_events_state_candidate_v8'
    assert contract['representationFingerprint']
    # The base fingerprint must not be reused once the observation changed.
    assert wrapped.schema['fingerprint'] != schema['fingerprint']


def test_disabled_state_input_is_passthrough(schema):
    base = base_encoder(schema)
    result = (base, 4, {'obsVersion': schema['version']})
    assert attach_state_input(result, {}) is result
    assert attach_state_input(result, dict(stateInput=dict(enabled=False))) is result


def test_hero_block_missing_and_present():
    present = hero_block(unit())
    assert len(present) == PER_HERO
    assert present[0] == pytest.approx(0.8)
    assert present[1] == 1.0            # alive flag
    assert present[-1] == 1.0           # presence bit
    missing = hero_block(unit(props=False, status='Missing', hp=None, hp_max=None))
    assert missing[-1] == 0.0
    assert missing[0] == 0.0
    assert all(np.isfinite(missing))


def test_team_scalars_progress_and_flags():
    data = dict(team=[unit(0), unit(1, hp=500), unit(2, hp=0, alive=False)],
                progress=dict(stageId=668601, waveIndex=40, totalWaves=60))
    row = team_scalars(data)
    assert len(row) == 12
    assert row[0] == pytest.approx(2 / 6)
    assert row[1] == pytest.approx((800 + 500) / 3000)
    assert row[2] == pytest.approx(0.5)
    assert row[5] == 1.0 and row[4] == pytest.approx(40 / 60)
    assert row[10] == 1.0 and row[9] == 0.0
    unknown = team_scalars(dict(team=[unit(0)], progress=dict(stageId=664111)))
    assert unknown[5] == 0.0 and unknown[4] == 0.0


def test_encoder_composes_blocks_and_counts_coverage(schema):
    encoder = StateEncoder(StubBase(schema), dict(enabled=True, tier='t0t1'))
    data = dict(team=[unit(0), unit(1)], progress=dict(stageId=664111, waveIndex=3, totalWaves=32),
                semantic=dict(persistent=[]))
    obs = encoder.encode(data)
    assert obs['state_extra'].shape == (STATE_WIDTH,)
    assert obs['persistent_effects'].shape == (12, 152)
    assert obs['state_extra'][0] == pytest.approx(0.8)
    hero_block_width = 6 * PER_HERO
    assert np.count_nonzero(obs['state_extra'][:hero_block_width].reshape(6, PER_HERO)[:, -1]) == 2
    assert encoder.coverage['observations'] == 1
    assert encoder.coverage['heroSlots'] == 2
    assert encoder.coverage['persistentRows'] == 0
    assert set(obs) == set(encoder.space.spaces)


def test_state_branch_is_exactly_zero_at_initialisation(schema):
    """The whole point: enabling T0/T1 must not move the initial policy."""
    base = base_encoder(schema)
    wrapped = StateEncoder(base, dict(enabled=True, tier='t0t1'))

    torch.manual_seed(73403)
    plain = MinimalEventsNetwork(base.space.spaces, REPRESENTATION)
    torch.manual_seed(73403)
    with_state = MinimalEventsNetwork(wrapped.space.spaces, REPRESENTATION, state=True)

    assert plain.state_branch in (None,) and with_state.state_branch is not None
    # Shared layers must receive identical draws.
    for name, tensor in plain.state_dict().items():
        assert torch.equal(tensor, with_state.state_dict()[name]), name

    batch = 4
    obs_plain = dict(
        hero_tokens=torch.zeros(batch, 6, dtype=torch.long),
        attribute_levels=torch.rand(batch, 6, 1),
        context=torch.rand(batch, 36) * 2 - 1,
        candidates=torch.rand(batch, 3, 45),
        effects=torch.rand(batch, 3, 23, 152),
        banked=torch.rand(batch, 12, 152),
        mask=torch.ones(batch, 3))
    obs_state = dict(obs_plain, state_extra=torch.rand(batch, STATE_WIDTH),
                     persistent_effects=torch.rand(batch, 12, 152))

    plain.eval()
    with_state.eval()
    with torch.no_grad():
        logits_plain, value_plain = plain(obs_plain)
        logits_state, value_state = with_state(obs_state)
    assert torch.equal(logits_plain, logits_state)
    assert torch.equal(value_plain, value_state)


def test_reference_residual_also_starts_at_zero(schema):
    """T0/T1+reference must share the same initial policy as T0/T1 alone."""
    torch.manual_seed(11)
    plain = MinimalEventsNetwork(StateEncoder(StubBase(schema),
                                              dict(enabled=True, tier='t0t1')).space.spaces,
                                 REPRESENTATION, state=True)
    reference_space = dict(plain_space := StateEncoder(StubBase(schema),
                                                       dict(enabled=True, tier='t0t1')).space.spaces,
                           skill_reference=spaces.Box(-np.inf, np.inf, (3, 82), np.float32))
    torch.manual_seed(11)
    with_reference = MinimalEventsNetwork(reference_space, REPRESENTATION, state=True)

    assert plain.reference_branch is None
    assert with_reference.reference_branch is not None
    assert torch.count_nonzero(with_reference.reference_branch[-1].weight) == 0
    assert torch.count_nonzero(with_reference.reference_branch[-1].bias) == 0
    extra = sum(p.numel() for p in with_reference.parameters()) - sum(p.numel() for p in plain.parameters())
    assert extra == 82 * 32 + 32 + 33
    for name, tensor in plain.state_dict().items():
        assert torch.equal(tensor, with_reference.state_dict()[name]), name


def test_state_network_rejects_missing_block(schema):
    base = base_encoder(schema)
    with pytest.raises(ValueError):
        MinimalEventsNetwork(base.space.spaces, REPRESENTATION, state=True)
