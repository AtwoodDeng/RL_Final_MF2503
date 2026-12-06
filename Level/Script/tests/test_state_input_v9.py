"""v9 state input: repaired dimensions, new blocks, and exact initial-policy identity.

Companion to ``test_state_input.py`` (which covers v8/t0t1). The v8 assertions
there must keep passing untouched: v9 is additive, never a rewrite.
"""
import copy

import numpy as np
import pytest
import torch
from gymnasium import spaces

from level_challenge import normalization as n
from level_challenge.contracts import encoder_for
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.observation_state import (PER_HERO, POS_ROWS, RESOURCE_FIELDS,
                                               SELECTED_SKILL_MAX, STAR_MAX, STATE_WIDTH,
                                               StateEncoder, StateEncoderV9, V9_TIERS,
                                               attach_state_input, hero_block_v9,
                                               input_config, resources_block,
                                               team_scalars_v9, v9_stage_slots, v9_widths)
from level_challenge.schema_minimal_events import create_schema

REPRESENTATION = 'minimal_events_embedding'


@pytest.fixture(scope='module')
def schema():
    return create_schema(REPRESENTATION)


def base_result(schema):
    return encoder_for(dict(obsVersion=schema['version'], representation=REPRESENTATION), schema)


def base_encoder(schema):
    return base_result(schema)[0]


def unit(slot=0, hp=800, hp_max=1000, alive=True, level=70, status='Valid', props=True,
         star=3, pos='Front'):
    properties = {name: 1 for name in n.PROPERTIES} if props else {}
    return dict(slot=slot, unitId='H1', entityId=100 + slot, present=True, status=status,
                alive=alive, level=level, star=star, posRow=pos, posIndex=slot,
                hp=hp, hpMax=hp_max, properties=properties, installedSkills=[])


def data_for(units, stage=664111, wave=10, total=32, resources=None, skills=()):
    return dict(team=units,
                progress=dict(stageId=stage, waveIndex=wave, totalWaves=total),
                resources=resources if resources is not None else
                dict(status='Valid', level=0, lucky=4, exp=0, refreshCount=2, tickets=0,
                     expGainPct=0, luckyOptionCountBonus=0, luckyMaxLevelBonus=0),
                selectedSkills=list(skills),
                semantic=dict(persistent=[]))


class StubBase:
    """V4-shaped encoder so the decorator can be tested without a real snapshot."""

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

    def validate_bridge(self, bridge):
        pass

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


# ---------------------------------------------------------------- vocabulary

def test_stage_slots_come_from_frozen_registry(schema):
    slots = v9_stage_slots(schema)
    assert slots == tuple(schema['registry']['stageIds'])
    assert len(slots) == 6


def test_creating_base_schema_is_unchanged(schema):
    """Adding v9 must not touch the base schema, or every stored checkpoint breaks."""
    assert 'stageSlots' not in schema
    assert create_schema(REPRESENTATION) == schema


def test_input_config_accepts_v9_tiers():
    for tier in V9_TIERS:
        assert input_config(dict(enabled=True, tier=tier))['tier'] == tier
    assert input_config(dict(enabled=True))['tier'] == 't0t1'
    with pytest.raises(ValueError):
        input_config(dict(enabled=True, tier='v10'))


# ------------------------------------------------------------------- widths

def test_width_ladder(schema):
    expect = {'v9-fix': (11, 66, 17, 0, 83),
              'v9-R': (11, 66, 17, 10, 93),
              'v9-RH': (15, 90, 17, 10, 117),
              'v9-RHC': (19, 114, 17, 10, 141)}
    for tier, (per, hero, team, res, total) in expect.items():
        w = v9_widths(schema, tier)
        assert (w['perHero'], w['hero'], w['team'], w['resources'], w['total']) == \
               (per, hero, team, res, total), tier
        assert w['hero'] + w['team'] + w['resources'] == w['total']


def test_team_width_scales_with_stage_count(schema):
    """The one-hot must follow the registry, not a hardcoded 6."""
    wider = copy.deepcopy(schema)
    wider['registry']['stageIds'] = list(wider['registry']['stageIds']) + [665111]
    assert v9_widths(wider, 'v9-fix')['team'] == 9 + 1 + 7 + 1


# ------------------------------------------------- v8 defect repairs (v9 only)

def test_v9_fixes_stage_encoding_collision(schema):
    """v8 collapsed six stages to two values; v9 must separate all six."""
    slots = v9_stage_slots(schema)
    v8_seen, v9_seen = set(), set()
    for stage in slots:
        units = [unit(i) for i in range(6)]
        v8 = set(np.round(team_scalars_old(data_for(units, stage=stage)), 6))
        row = team_scalars_v9(data_for(units, stage=stage), schema)
        # stage one-hot occupies the last n+1 slots
        v9_seen.add(tuple(row[len(row) - len(slots) - 1:-1]))
        v8_seen.add(round(float(stage % 1000), 6))
    assert len(v8_seen) == 2                       # the bug
    assert len(v9_seen) == len(slots)              # the fix


def team_scalars_old(data):
    from level_challenge.observation_state import team_scalars
    return team_scalars(data)


def test_unknown_stage_sets_the_unknown_bit(schema):
    row = team_scalars_v9(data_for([unit(0)], stage=999999), schema)
    assert row[-1] == 1.0                          # unknown bit
    known = team_scalars_v9(data_for([unit(0)], stage=664111), schema)
    assert known[-1] == 0.0


def test_wave_saturation_bit_covers_dynamic_waves(schema):
    """totalWaves may grow ('currently scheduled'), so wave>total must survive."""
    row = team_scalars_v9(data_for([unit(0)], wave=40, total=32), schema)
    assert row[4] == pytest.approx(1.0)            # clamped progress
    assert row[9] == 1.0                           # saturation bit
    assert team_scalars_v9(data_for([unit(0)], wave=10, total=32), schema)[9] == 0.0


# ------------------------------------------------------------------ resources

def test_resources_block_encodes_every_field():
    res = dict(status='Valid', level=7, lucky=132, exp=10, refreshCount=3, tickets=2,
               expGainPct=500, luckyOptionCountBonus=1, luckyMaxLevelBonus=2)
    row = resources_block(data_for([unit(0)], resources=res, skills=['a', 'b', 'c']))
    assert len(row) == 10
    for index, name in enumerate(RESOURCE_FIELDS):
        raw = res[name]
        expect = 0.5 if name == 'expGainPct' else float(np.log1p(raw) * 0.1)
        assert row[index] == pytest.approx(expect), name
    assert row[8] == pytest.approx(3 / SELECTED_SKILL_MAX)
    assert row[9] == 1.0                           # presence


def test_resources_negative_lucky_keeps_its_sign():
    """Real data has lucky down to -51; flattening it to 0 would hide the signal."""
    negative = resources_block(data_for([unit(0)], resources=dict(status='Valid', lucky=-51)))
    positive = resources_block(data_for([unit(0)], resources=dict(status='Valid', lucky=51)))
    zero = resources_block(data_for([unit(0)], resources=dict(status='Valid', lucky=0)))
    assert negative[1] < 0.0 < positive[1]
    assert negative[1] == pytest.approx(-positive[1])
    assert zero[1] == 0.0


def test_selected_skill_count_saturates_above_the_ceiling():
    row = resources_block(data_for([unit(0)], skills=[str(i) for i in range(200)]))
    assert row[8] == 1.0                           # clamped, no exception


def test_resources_missing_is_zero_with_presence_off():
    row = resources_block(data_for([unit(0)], resources=dict(status='Missing')))
    assert row == [0.0] * 10


def test_resources_absent_key_is_zero_not_crash():
    row = resources_block(data_for([unit(0)], resources=dict(status='Valid')))
    assert len(row) == 10 and row[9] == 1.0 and row[0] == 0.0


# -------------------------------------------------------------- hero extras

def test_hero_block_v9_appends_star_and_row():
    row = hero_block_v9(unit(star=5, pos='Mid'), PER_HERO + 1 + len(POS_ROWS))
    assert len(row) == PER_HERO + 1 + len(POS_ROWS)
    # v8's presence bit stays the last element of the *base* block; extras follow it.
    assert row[PER_HERO - 1] == 1.0
    assert row[PER_HERO] == pytest.approx(5 / STAR_MAX)
    assert row[PER_HERO + 1:PER_HERO + 1 + len(POS_ROWS)] == [0.0, 1.0, 0.0]   # Mid


def test_hero_block_v9_rejects_unregistered_row():
    with pytest.raises(ValueError):
        hero_block_v9(unit(pos='Sideways'), PER_HERO + 1 + len(POS_ROWS))


def test_hero_block_v9_zero_fills_when_missing():
    row = hero_block_v9(unit(status='Missing', props=False), PER_HERO + 4)
    assert len(row) == PER_HERO + 4
    assert all(value == 0.0 for value in row[PER_HERO:])


def test_hero_block_v9_is_pure_extension_of_v8():
    from level_challenge.observation_state import hero_block
    plain = hero_block(unit())
    extended = hero_block_v9(unit(), PER_HERO + 1 + len(POS_ROWS))
    assert extended[:PER_HERO] == plain


# ---------------------------------------------------------- encoder contract

@pytest.mark.parametrize('tier', V9_TIERS)
def test_encoder_space_and_schema(schema, tier):
    base = base_encoder(schema)
    wrapped, snapshot, contract = attach_state_input(base_result(schema), dict(stateInput=dict(enabled=True, tier=tier)))
    assert snapshot == 4
    width = v9_widths(schema, tier)['total']
    assert wrapped.space.spaces['state_extra'].shape == (width,)
    assert wrapped.space.spaces['persistent_effects'].shape == (12, 152)
    assert wrapped.schema['networkVersion'] == 'minimal_events_state_candidate_v9'
    assert contract['obsVersion'] == 'level_minimal_events_state_v9'
    assert wrapped.schema['stateInput']['width'] == width
    assert wrapped.schema['stateInput']['tier'] == tier
    assert wrapped.schema['fingerprint'] != schema['fingerprint']


def test_v8_still_uses_its_own_version(schema):
    """The t0t1 path must be byte-identical: same version, same network, same width."""
    base = base_encoder(schema)
    wrapped, _, contract = attach_state_input(base_result(schema), dict(stateInput=dict(enabled=True)))
    assert wrapped.space.spaces['state_extra'].shape == (STATE_WIDTH,)
    assert wrapped.schema['networkVersion'] == 'minimal_events_state_candidate_v8'
    assert contract['obsVersion'] == 'level_minimal_events_state_v8'
    assert 'stageSlots' not in wrapped.schema


@pytest.mark.parametrize('tier', V9_TIERS)
def test_encode_layout_and_coverage(schema, tier):
    base = base_encoder(schema)
    wrapper = StateEncoderV9(StubBase(schema), dict(enabled=True, tier=tier))
    widths = v9_widths(schema, tier)
    obs = wrapper.encode(data_for([unit(0), unit(1)], skills=['a']))
    assert obs['state_extra'].shape == (widths['total'],)
    assert np.all(np.isfinite(obs['state_extra']))
    hero_width = widths['hero']
    presence = obs['state_extra'][:hero_width].reshape(6, widths['perHero'])[:, PER_HERO - 1]
    assert np.count_nonzero(presence) == 2
    if widths['resources']:
        start = hero_width + widths['team']
        assert obs['state_extra'][start + 9] == 1.0      # resource presence
    assert wrapper.coverage['observations'] == 1
    assert wrapper.coverage['heroSlots'] == 2
    assert set(obs) == set(wrapper.space.spaces)


@pytest.mark.parametrize('tier', V9_TIERS)
def test_star_and_row_land_in_the_right_slots(schema, tier):
    base = base_encoder(schema)
    wrapper = StateEncoderV9(StubBase(schema), dict(enabled=True, tier=tier))
    widths = v9_widths(schema, tier)
    obs = wrapper.encode(data_for([unit(0, star=5, pos='Mid')]))
    if widths['perHero'] <= PER_HERO:
        return                                    # tier carries no hero extras
    # Extras are appended directly after the v8 base block, not at the end.
    assert obs['state_extra'][PER_HERO] == pytest.approx(5 / STAR_MAX)
    assert list(obs['state_extra'][PER_HERO + 1:PER_HERO + 1 + len(POS_ROWS)]) == [0.0, 1.0, 0.0]


# ------------------------------------------------- exact initial-policy parity

@pytest.mark.parametrize('tier', V9_TIERS)
def test_state_branch_is_exactly_zero_at_initialisation(schema, tier):
    """Enabling v9 must not move the initial policy by even one float.

    v8's own ablation measured a 5.75% vs 6.00% divergence, so this is asserted,
    not assumed.
    """
    base = base_encoder(schema)
    wrapper = StateEncoderV9(StubBase(schema), dict(enabled=True, tier=tier))
    torch.manual_seed(73403)
    plain = MinimalEventsNetwork(base.space.spaces, REPRESENTATION)
    torch.manual_seed(73403)
    extended = MinimalEventsNetwork(wrapper.space.spaces, REPRESENTATION, state=True)
    for name, tensor in plain.state_dict().items():
        assert torch.equal(tensor, extended.state_dict()[name]), name
    assert torch.count_nonzero(extended.state_branch[-1].weight) == 0
    assert torch.count_nonzero(extended.state_branch[-1].bias) == 0

    batch, width = 4, wrapper.space.spaces['state_extra'].shape[0]
    plain_obs = dict(hero_tokens=torch.zeros(batch, 6, dtype=torch.long),
                     attribute_levels=torch.rand(batch, 6, 1),
                     context=torch.rand(batch, 36) * 2 - 1,
                     candidates=torch.rand(batch, 3, 45),
                     effects=torch.rand(batch, 3, 23, 152),
                     banked=torch.rand(batch, 12, 152),
                     mask=torch.ones(batch, 3))
    state_obs = dict(plain_obs, state_extra=torch.rand(batch, width) * 4 - 2,
                     persistent_effects=torch.rand(batch, 12, 152))
    plain.eval(); extended.eval()
    with torch.no_grad():
        for _ in range(3):
            logits_a, value_a = plain(plain_obs)
            logits_b, value_b = extended(state_obs)
            assert torch.equal(logits_a, logits_b)
            assert torch.equal(value_a, value_b)


def test_v9_and_v8_share_the_same_initial_policy(schema):
    """The two tiers must start bit-identical, so an arm difference is not a seed lottery."""
    base = base_encoder(schema)
    v8 = StateEncoder(StubBase(schema), dict(enabled=True, tier='t0t1'))
    v9 = StateEncoderV9(StubBase(schema), dict(enabled=True, tier='v9-RH'))
    torch.manual_seed(5)
    net_v8 = MinimalEventsNetwork(v8.space.spaces, REPRESENTATION, state=True)
    torch.manual_seed(5)
    net_v9 = MinimalEventsNetwork(v9.space.spaces, REPRESENTATION, state=True)
    for name, tensor in net_v8.state_dict().items():
        if 'state_branch' in name:
            continue
        assert torch.equal(tensor, net_v9.state_dict()[name]), name
    for net in (net_v8, net_v9):
        assert torch.count_nonzero(net.state_branch[-1].weight) == 0


def test_measured_parameter_counts(schema):
    """Guard the cost table in Specs/18 against silent drift."""
    base = base_encoder(schema)

    def count(space):
        torch.manual_seed(1)
        return sum(p.numel() for p in
                   MinimalEventsNetwork(space, REPRESENTATION, state=True).parameters())

    torch.manual_seed(1)
    assert sum(p.numel() for p in MinimalEventsNetwork(StubBase(schema).space.spaces, REPRESENTATION).parameters()) == 126634
    assert count(StateEncoder(StubBase(schema), dict(enabled=True, tier='t0t1')).space.spaces) == 139818
    expected = {'v9-fix': 140058, 'v9-R': 140538, 'v9-RH': 141690, 'v9-RHC': 142842}
    for tier, params in expected.items():
        got = count(StateEncoderV9(StubBase(schema), dict(enabled=True, tier=tier)).space.spaces)
        assert got == params, (tier, got)
