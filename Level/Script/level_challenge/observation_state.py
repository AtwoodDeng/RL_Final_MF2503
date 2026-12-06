"""Explicit T0/T1 state-input branch for the V4 four-event representation.

Adds two public blocks on top of any V4-family encoder:

- ``state_extra``: per-hero survival/build block (HP ratio, alive, HP max, seven
  core attributes) plus team/progress scalars.
- ``persistent_effects``: already-applied persistent effect rows, pooled by the
  shared effect encoder so no extra encoding parameters are introduced.

Every field comes from the existing decision snapshot; nothing about future
waves, hidden rewards or random state is read. Missing values encode as zero
with an explicit presence bit instead of a fabricated value.

The matching network consumes both blocks through a zero-initialised residual
path, so enabling this branch does not change the initial policy at all.
"""
import copy

import numpy as np
from gymnasium import spaces

from .config import digest
from .projection_minimal_events import effect_row

VERSION = 'level_minimal_events_state_v8'
NETWORK = 'minimal_events_state_candidate_v8'
VERSION_V9 = 'level_minimal_events_state_v9'
NETWORK_V9 = 'minimal_events_state_candidate_v9'

# Percent units arrive as per-mille integers; absolute units are native ints.
HERO_PROPERTIES = ('Attack', 'MagicAttack', 'Defend', 'MagicDefend',
                   'AttackSpdPct', 'CriticalPct', 'CauseHealPct')
PER_HERO = 11          # 10 features + presence
TEAM_SCALARS = 12
STATE_WIDTH = 6 * PER_HERO + TEAM_SCALARS   # 78

# ---------------------------------------------------------------------------
# v9 tier: fix the broken v8 team/progress scalars and add the blocks that the
# decision actually needs. The v8 branch above is never touched.
#
# v8 defects this tier repairs (see Specs/18):
#   1. ``(stageId % 1000) / 1000`` collapsed six stage ids into two values, so
#      three stages were indistinguishable in the observation.
#   2. Two hardcoded region bits (667xxx / 668xxx) are constant zero for every
#      stage in the current registry, and lose meaning on another stage pack.
#   3. ``resources`` (level/lucky/exp/refreshCount/tickets/...) was exported by
#      the harness but never encoded, despite driving refresh budget and the
#      rarity ceiling.
# ---------------------------------------------------------------------------

# Frozen vocabulary of the front/mid/back row. Measured over every stage config
# in this repository: only "Front" and "Mid" occur. "Back" is kept because the
# formation model allows it; an unregistered row is a hard error, never a guess.
POS_ROWS = ('Front', 'Mid', 'Back')
STAR_MAX = 6                      # measured range is 0..5; /6 leaves headroom
# Measured over 2,422 real decisions: lengths span 0..28, so 32 is the next
# power-of-two ceiling with headroom. Anything above it is clamped, not masked.
SELECTED_SKILL_MAX = 32
V9_R = 10                         # eight resources + skill-count + presence

# Six (star + row + four attributes) per hero.
V9_C_PROPERTIES = ('AllDmgPct', 'AllDefPct', 'GetHealPct', 'CriticalBonusPct')

V9_TIERS = ('v9-fix', 'v9-R', 'v9-RH', 'v9-RHC')


def v9_stage_slots(schema):
    """Frozen stage vocabulary, in registry order.

    Read from the schema when declared, else from the frozen registry. The base
    ``create_schema`` is deliberately NOT modified: adding a key there would
    change every existing schema fingerprint and invalidate stored checkpoints.
    """
    slots = schema.get('stageSlots') or (schema.get('registry') or {}).get('stageIds')
    if not slots:
        raise ValueError('v9 requires a stage vocabulary')
    return tuple(slots)


def v9_widths(schema, tier):
    """Every v9 block width for one tier. Single source of truth for the ladder.

    Tiers are cumulative on top of v8's *content*, so that a v8-vs-v9 arm
    isolates the repair rather than silently deleting the hp/alive block:

      v9-fix  v8 hero block + repaired team scalars + frozen stage one-hot
      v9-R    v9-fix + resources
      v9-RH   v9-R + per-hero star and front-row one-hot
      v9-RHC  v9-RH + four extra per-hero attributes (ablation, off by default)
    """
    if tier not in V9_TIERS:
        raise ValueError('Unknown v9 tier')
    stage = len(v9_stage_slots(schema)) + 1        # one-hot + unknown bit
    # The three broken v8 dims (stage%1000 and the two dead region bits) are
    # dropped; a saturation bit is added because totalWaves can grow.
    team = (TEAM_SCALARS - 3) + 1 + stage          # 9 + 1 + (n+1)
    per_hero = PER_HERO
    if tier in ('v9-RH', 'v9-RHC'):
        per_hero += 1 + len(POS_ROWS)              # star + row one-hot
    if tier == 'v9-RHC':
        per_hero += len(V9_C_PROPERTIES)
    resources = V9_R if tier != 'v9-fix' else 0
    hero = 6 * per_hero
    return dict(perHero=per_hero, hero=hero, team=team, resources=resources,
                total=hero + team + resources)


def input_config(value=None):
    value = dict(value or {})
    if set(value) - {'enabled', 'tier'}:
        raise ValueError('Unknown stateInput option')
    result = dict(enabled=False, tier='t0t1')
    result.update(value)
    if type(result['enabled']) is not bool or result['tier'] not in ('t0t1',) + V9_TIERS:
        raise ValueError('Invalid state input switch/tier')
    return result


def _num(value, default=0.0):
    if value is None or isinstance(value, bool):
        return default
    try:
        value = float(value)
    except (TypeError, ValueError):
        return default
    return value if np.isfinite(value) else default


def _log1p(value):
    return float(np.log1p(max(float(value), 0.0)))


def hero_block(unit):
    """Ten normalised features plus a presence bit; zero row when unknown."""
    props = unit.get('properties') or {}
    hp = _num(unit.get('hp'))
    hp_max = _num(unit.get('hpMax'))
    ratio = min(max(hp / hp_max, 0.0), 1.0) if hp_max > 0 else 0.0
    present = 1.0 if unit.get('status') == 'Valid' and props else 0.0
    row = [ratio, float(bool(unit.get('alive'))), _log1p(hp_max) * 0.1]
    for name in HERO_PROPERTIES:
        raw = props.get(name)
        if raw is None:
            row.append(0.0)
        elif name.endswith('Pct'):
            row.append(min(max(_num(raw) / 1000.0, -10.0), 10.0))
        else:
            row.append(_log1p(_num(raw)) * 0.1)
    row.append(present)
    return row


def team_scalars_v9(data, schema):
    """v8 team scalars with the three broken dims replaced, plus stage one-hot.

    Dropped: ``(stageId % 1000)/1000`` and the two hardcoded region bits.
    Added: a wave saturation bit, and a frozen stage one-hot with an unknown bit.
    """
    team = data.get('team') or []
    progress = data.get('progress') or {}
    ratios, hp_sum, max_sum = [], 0.0, 0.0
    for unit in team:
        hp = max(_num(unit.get('hp')), 0.0)
        hp_max = max(_num(unit.get('hpMax')), 0.0)
        hp_sum += hp
        max_sum += hp_max
        if unit.get('alive') and hp_max > 0:
            ratios.append(min(max(hp / hp_max, 0.0), 1.0))
    alive = sum(1 for unit in team if unit.get('alive'))
    wave = _num(progress.get('waveIndex'))
    total = _num(progress.get('totalWaves'))
    valid = 1.0 if total > 0 else 0.0
    levels = [_num(unit.get('level')) for unit in team]
    mean_level = float(np.mean(levels)) if levels else 0.0
    base = [alive / 6.0,
            (hp_sum / max_sum) if max_sum > 0 else 0.0,
            min(ratios) if ratios else 1.0,
            float(np.mean(ratios)) if ratios else 0.0,
            min(max(wave / total, 0.0), 1.0) if valid else 0.0,
            valid,
            _log1p(wave) / 5.0,
            _log1p(total) / 5.0,
            min(max(mean_level / 200.0, 0.0), 1.0),
            # Total waves are "currently scheduled" and may grow, so wave/total
            # can exceed 1. Keep that information instead of clamping it away.
            1.0 if (valid and wave > total) else 0.0]
    slots = v9_stage_slots(schema)
    stage = progress.get('stageId')
    known = stage is not None and float(stage).is_integer() and int(stage) in slots
    one_hot = [1.0 if known and int(stage) == slot else 0.0 for slot in slots]
    return base + one_hot + [0.0 if known else 1.0]


def hero_block_v9(unit, per_hero):
    """v8 hero block, optionally extended with star and a front-row one-hot."""
    row = hero_block(unit)
    if per_hero <= PER_HERO:
        return row
    props = unit.get('properties') or {}
    present = row[-1]
    if present == 0.0:
        # Never fabricate a real value for a slot we cannot see.
        return row + [0.0] * (per_hero - PER_HERO)
    star = _num(unit.get('star'))
    extra = [min(max(star / STAR_MAX, 0.0), 1.0)]
    # posRow is an enumerated token, never a parsed string comparison.
    pos = unit.get('posRow')
    if pos not in POS_ROWS:
        raise ValueError(f'Unregistered posRow: {pos!r}')
    extra += [1.0 if pos == name else 0.0 for name in POS_ROWS]
    if per_hero > PER_HERO + 1 + len(POS_ROWS):
        for name in V9_C_PROPERTIES:
            raw = props.get(name)
            extra.append(0.0 if raw is None
                         else min(max(_num(raw) / 1000.0, -10.0), 10.0))
    return row + extra


RESOURCE_FIELDS = ('level', 'lucky', 'exp', 'refreshCount', 'tickets',
                   'expGainPct', 'luckyOptionCountBonus', 'luckyMaxLevelBonus')
RESOURCE_PCT = {'expGainPct'}
# ``lucky`` is legitimately negative in real data (measured min -51, 624 of 2,422
# decisions). A positive-only log1p would silently flatten all of those to zero,
# so signed fields use signed log1p instead.
RESOURCE_SIGNED = {'lucky'}


def resources_block(data):
    """Eight resource scalars plus one presence bit; zero row when unavailable."""
    res = data.get('resources') or {}
    if res.get('status') != 'Valid':
        return [0.0] * V9_R
    row = []
    for name in RESOURCE_FIELDS:
        raw = res.get(name)
        if raw is None:
            row.append(0.0)
        elif name in RESOURCE_PCT:
            row.append(min(max(_num(raw) / 1000.0, -10.0), 10.0))
        elif name in RESOURCE_SIGNED:
            value = _num(raw)
            row.append(float(np.sign(value) * np.log1p(abs(value))) * 0.1)
        else:
            row.append(_log1p(_num(raw)) * 0.1)
    selected = len(data.get('selectedSkills') or [])
    row.append(min(selected / SELECTED_SKILL_MAX, 1.0))
    row.append(1.0)
    return row


def team_scalars(data):
    team = data.get('team') or []
    progress = data.get('progress') or {}
    ratios, hp_sum, max_sum = [], 0.0, 0.0
    for unit in team:
        hp = max(_num(unit.get('hp')), 0.0)
        hp_max = max(_num(unit.get('hpMax')), 0.0)
        hp_sum += hp
        max_sum += hp_max
        if unit.get('alive') and hp_max > 0:
            ratios.append(min(max(hp / hp_max, 0.0), 1.0))
    alive = sum(1 for unit in team if unit.get('alive'))
    wave = _num(progress.get('waveIndex'))
    total = _num(progress.get('totalWaves'))
    valid = 1.0 if total > 0 else 0.0
    stage = _num(progress.get('stageId'))
    levels = [_num(unit.get('level')) for unit in team]
    mean_level = float(np.mean(levels)) if levels else 0.0
    return [alive / 6.0,
            (hp_sum / max_sum) if max_sum > 0 else 0.0,
            min(ratios) if ratios else 1.0,
            float(np.mean(ratios)) if ratios else 0.0,
            min(max(wave / total, 0.0), 1.0) if valid else 0.0,
            valid,
            _log1p(wave) / 5.0,
            _log1p(total) / 5.0,
            (stage % 1000.0) / 1000.0,
            1.0 if 667001 <= stage < 668000 else 0.0,
            1.0 if 668001 <= stage < 669000 else 0.0,
            min(max(mean_level / 200.0, 0.0), 1.0)]


class StateEncoder:
    """Decorator: keeps the wrapped encoder authoritative for every base key."""

    def __init__(self, base, options):
        if options.get('tier') != 't0t1':
            raise ValueError('Unknown state input tier')
        self.base, self.options = base, dict(options)
        self.representation, self.kmax = base.representation, base.kmax
        registry = base.schema['registry']
        self.persistent_capacity = int(registry['capacities']['banked'])
        effect_width = int(base.space.spaces['banked'].shape[-1])
        self.space = spaces.Dict(dict(base.space.spaces,
            state_extra=spaces.Box(-np.inf, np.inf, (STATE_WIDTH,), np.float32),
            persistent_effects=spaces.Box(-np.inf, np.inf,
                                          (self.persistent_capacity, effect_width), np.float32)))
        extra_network = base.schema.get('networkVersion')
        if extra_network != 'minimal_events_extra_candidate_v10':
            extra_network = NETWORK
        self.schema = dict(copy.deepcopy(base.schema), version=VERSION, networkVersion=extra_network,
                           stateInput=dict(enabled=True, tier='t0t1', width=STATE_WIDTH,
                                           perHero=PER_HERO, persistentCapacity=self.persistent_capacity))
        self.schema['fingerprint'] = digest({k: v for k, v in self.schema.items() if k != 'fingerprint'})
        self.coverage = dict(observations=0, heroSlots=0, heroBlocks=0, propsMissing=0, persistentRows=0)

    def validate_bridge(self, bridge):
        self.base.validate_bridge(bridge)

    def empty(self):
        return {k: np.zeros(v.shape, dtype=v.dtype) for k, v in self.space.spaces.items()}

    def encode(self, data):
        obs = self.base.encode(data)
        extra = np.zeros(STATE_WIDTH, np.float32)
        by_slot = {}
        for unit in data.get('team') or []:
            by_slot[int(unit['slot'])] = unit
        self.coverage['observations'] += 1
        for slot in range(6):
            unit = by_slot.get(slot)
            row = hero_block(unit) if unit else [0.0] * PER_HERO
            extra[slot * PER_HERO:(slot + 1) * PER_HERO] = row
            if unit:
                self.coverage['heroSlots'] += 1
                if row[-1] > 0:
                    self.coverage['heroBlocks'] += 1
                else:
                    self.coverage['propsMissing'] += 1
        extra[6 * PER_HERO:] = team_scalars(data)
        obs['state_extra'] = extra
        rows = [effect_row(raw, self.base.schema['registry'])
                for raw in (data.get('semantic') or {}).get('persistent') or []]
        if len(rows) > self.persistent_capacity:
            raise ValueError('Persistent effect capacity exceeded')
        width = int(self.space.spaces['persistent_effects'].shape[-1])
        block = np.zeros((self.persistent_capacity, width), np.float32)
        for index, row in enumerate(rows):
            block[index, :len(row)] = row
        obs['persistent_effects'] = block
        self.coverage['persistentRows'] += len(rows)
        return obs

    def describe(self):
        result = self.base.describe()
        result.update(shapes={k: list(v.shape) for k, v in self.space.spaces.items()},
                      rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                      fingerprint=self.schema['fingerprint'], stateInput=self.schema['stateInput'])
        return result


class StateEncoderV9:
    """v9 decorator. Same contract as :class:`StateEncoder`, different contents.

    Layout is ``[6 * perHero][team scalars][resources]``. The block order is
    fixed and declared in the schema so a checkpoint can be checked, not guessed.
    """

    def __init__(self, base, options):
        tier = options.get('tier')
        if tier not in V9_TIERS:
            raise ValueError('Unknown v9 tier')
        self.base, self.options = base, dict(options)
        self.representation, self.kmax = base.representation, base.kmax
        registry = base.schema['registry']
        self.persistent_capacity = int(registry['capacities']['banked'])
        effect_width = int(base.space.spaces['banked'].shape[-1])
        self.widths = v9_widths(base.schema, tier)
        self.width = self.widths['total']
        self.space = spaces.Dict(dict(base.space.spaces,
            state_extra=spaces.Box(-np.inf, np.inf, (self.width,), np.float32),
            persistent_effects=spaces.Box(-np.inf, np.inf,
                                          (self.persistent_capacity, effect_width), np.float32)))
        self.schema = dict(copy.deepcopy(base.schema), version=VERSION_V9,
                           networkVersion=NETWORK_V9,
                           stageSlots=list(v9_stage_slots(base.schema)),
                           stateInput=dict(enabled=True, tier=tier, width=self.width,
                                           perHero=self.widths['perHero'],
                                           teamScalars=self.widths['team'],
                                           resources=self.widths['resources'],
                                           layout=['heroes', 'team', 'resources'],
                                           posRows=list(POS_ROWS), starMax=STAR_MAX,
                                           selectedSkillMax=SELECTED_SKILL_MAX,
                                           resourceFields=list(RESOURCE_FIELDS),
                                           persistentCapacity=self.persistent_capacity))
        self.schema['fingerprint'] = digest({k: v for k, v in self.schema.items() if k != 'fingerprint'})
        self.coverage = dict(observations=0, heroSlots=0, heroBlocks=0,
                             propsMissing=0, persistentRows=0, unknownStage=0,
                             resourcesMissing=0, badRow=0)

    def validate_bridge(self, bridge):
        self.base.validate_bridge(bridge)

    def empty(self):
        return {k: np.zeros(v.shape, dtype=v.dtype) for k, v in self.space.spaces.items()}

    def encode(self, data):
        obs = self.base.encode(data)
        per_hero = self.widths['perHero']
        hero_width = self.widths['hero']
        extra = np.zeros(self.width, np.float32)
        by_slot = {}
        for unit in data.get('team') or []:
            by_slot[int(unit['slot'])] = unit
        self.coverage['observations'] += 1
        for slot in range(6):
            unit = by_slot.get(slot)
            row = hero_block_v9(unit, per_hero) if unit else [0.0] * per_hero
            extra[slot * per_hero:(slot + 1) * per_hero] = row
            if unit:
                self.coverage['heroSlots'] += 1
                if row[PER_HERO - 1] > 0:      # v8 presence bit
                    self.coverage['heroBlocks'] += 1
                else:
                    self.coverage['propsMissing'] += 1
        team_part = team_scalars_v9(data, self.schema)
        extra[hero_width:hero_width + self.widths['team']] = team_part
        if self.widths['resources']:
            start = hero_width + self.widths['team']
            res = resources_block(data)
            if res[-1] == 0.0:
                self.coverage['resourcesMissing'] += 1
            extra[start:start + self.widths['resources']] = res
        if team_part[-1] == 1.0:               # unknown-stage bit is last
            self.coverage['unknownStage'] += 1
        obs['state_extra'] = extra
        rows = [effect_row(raw, self.base.schema['registry'])
                for raw in (data.get('semantic') or {}).get('persistent') or []]
        if len(rows) > self.persistent_capacity:
            raise ValueError('Persistent effect capacity exceeded')
        width = int(self.space.spaces['persistent_effects'].shape[-1])
        block = np.zeros((self.persistent_capacity, width), np.float32)
        for index, row in enumerate(rows):
            block[index, :len(row)] = row
        obs['persistent_effects'] = block
        self.coverage['persistentRows'] += len(rows)
        return obs

    def describe(self):
        result = self.base.describe()
        result.update(shapes={k: list(v.shape) for k, v in self.space.spaces.items()},
                      rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                      fingerprint=self.schema['fingerprint'], stateInput=self.schema['stateInput'])
        return result


def attach_state_input(result, config):
    options = input_config(config.get('stateInput'))
    if not options['enabled']:
        return result
    base, snapshot, contract = result
    if snapshot != 4:
        raise ValueError('State input requires the V4 base encoder')
    if options['tier'] == 't0t1':
        encoder = StateEncoder(base, options)
        obs_version, network = VERSION, NETWORK
    else:
        encoder = StateEncoderV9(base, options)
        obs_version, network = VERSION_V9, NETWORK_V9
    contract = dict(contract, obsVersion=obs_version, networkVersion=network,
                    schemaFingerprint=encoder.schema['fingerprint'],
                    stateInput=encoder.schema['stateInput'])
    contract['representationFingerprint'] = digest(
        {k: v for k, v in contract.items() if k != 'representationFingerprint'})
    return encoder, snapshot, contract
