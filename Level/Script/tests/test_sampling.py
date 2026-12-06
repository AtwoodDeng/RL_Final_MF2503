"""Focused offline S21 contract tests; no bridge or battle dependencies."""
from collections import Counter
import copy
import hashlib
import json
import random

import pytest

from level_challenge.sampling import (
    audit_rounds, build_schedule, schedule_fingerprint, validate_schedule,
)


@pytest.fixture
def teams():
    return {f'Train{i:02d}': {'actualPower': 26000 + i * 100} for i in range(50)}


def test_cartesian_contract_resolves_each_team_once_contradiction(teams):
    seeds = list(range(100, 120))
    rows = build_schedule(teams, seeds, 3, 42)
    validate_schedule(rows, teams, seeds, 3)
    assert len(rows) == 3000
    for number in (1, 2, 3):
        current = [row for row in rows if row['round'] == number]
        assert Counter(row['teamId'] for row in current) == {team: 20 for team in teams}
        assert Counter(row['seed'] for row in current) == {seed: 50 for seed in seeds}
        assert len({(row['teamId'], row['seed']) for row in current}) == 1000
    assert [(r['teamId'], r['seed']) for r in rows[:1000]] != [(r['teamId'], r['seed']) for r in rows[1000:2000]]


def test_reproducible_json_rng_isolation_and_input_immutability(teams):
    original = copy.deepcopy(teams)
    seeds = [9, 3, 7]
    state = random.getstate()
    a = build_schedule(teams, seeds, 2, 42)
    assert random.getstate() == state
    random.Random(1234).random()
    b = build_schedule(dict(reversed(list(teams.items()))), list(reversed(seeds)), 2, 42)
    assert json.dumps(a) == json.dumps(b)
    assert teams == original and seeds == [9, 3, 7]
    assert a[:50] != build_schedule(teams, seeds, 2, 43)[:50]
    assert a == build_schedule(teams, seeds, 3, 42)[:len(a)]
    assert schedule_fingerprint(a) == schedule_fingerprint(json.loads(json.dumps(a, indent=2)))
    raw = json.dumps(a, sort_keys=True, separators=(',', ':'), ensure_ascii=False).encode('utf-8')
    assert schedule_fingerprint(a) == hashlib.sha256(raw).hexdigest()
    assert schedule_fingerprint(a) != schedule_fingerprint(a[::-1])


def test_action_seeds_are_per_case_and_independent_of_data_seed(teams):
    rows = build_schedule(teams, [3, 7], 2, 10)
    other = build_schedule(teams, [3, 7], 1, 20)
    lookup = {(r['teamId'], r['seed']): r['actionSeed'] for r in other}
    for row in rows:
        assert row['seed'] == row['waveSeed']
        assert row['actionSeed'] == lookup[row['teamId'], row['seed']]
        assert 0 <= row['actionSeed'] < 2147483647
    assert 'initSeed' not in rows[0]


def test_optional_strata_full_coverage_and_interleaving(teams):
    seeds = [1, 2, 3]
    rows = build_schedule(teams, seeds, 2, 42, strata=True)
    validate_schedule(rows, teams, seeds, 2)
    assert {r['stratum'] for r in rows} == {0, 1, 2, 3}
    assert {r['stratum'] for r in rows[:4]} == {0, 1, 2, 3}
    assert rows == build_schedule(teams, seeds, 2, 42, strata=True)
    configs = {team: {'playerUnits': []} for team in teams}
    powers = {team: cfg['actualPower'] for team, cfg in teams.items()}
    assert rows == build_schedule(configs, seeds, 2, 42, True, team_powers=powers)
    assert all(r['stratum'] is None for r in build_schedule(configs, seeds, 1, 42))
    with pytest.raises(ValueError, match='actualPower'):
        build_schedule(configs, seeds, 1, 42, True)


def test_audits_power_counts_and_overlap_have_no_threshold(teams):
    rows = build_schedule(teams, list(range(20)), 2, 42)
    audit = audit_rounds(rows, teams)
    assert audit['scheduleSha256'] == schedule_fingerprint(rows)
    for report in audit['rounds']:
        assert report['power'] == {'min': 26000, 'median': 28450, 'max': 30900}
        assert report['uniquePairs'] == 1000
        assert report['duplicatePairs'] == 0
        assert report['warnings'] == []
    a = {(r['teamId'], r['seed']) for r in rows[:100]}
    b = {(r['teamId'], r['seed']) for r in rows[1000:1100]}
    assert audit['adjacentRoundOverlaps'] == [{'previousRound': 1, 'round': 2, 'first100Overlap': len(a & b)}]
    partial = audit_rounds(rows[:1], teams)
    assert any('missing power quartiles' in warning for warning in partial['rounds'][0]['warnings'])
    missing = audit_rounds(rows, {team: {} for team in teams})
    assert missing['rounds'][0]['power'] == dict(min=None, median=None, max=None)
    assert missing['rounds'][0]['warnings']
    json.dumps(audit, allow_nan=False)


@pytest.mark.parametrize('kwargs', [
    {'teams': {}}, {'teams': {'x': []}}, {'seeds': []}, {'seeds': [1, 1]},
    {'seeds': [True]}, {'seeds': [-1]}, {'seeds': [1.2]}, {'rounds': 0},
    {'rounds': True}, {'dataSeed': -1}, {'dataSeed': 1.2}, {'strata': 1},
    {'team_powers': {'x': float('nan')}},
])
def test_invalid_inputs(kwargs):
    args = dict(teams={'x': {}}, seeds=[1], rounds=1, dataSeed=1)
    args.update(kwargs)
    with pytest.raises(ValueError):
        build_schedule(**args)


@pytest.mark.parametrize('mutation', [
    lambda rows: rows.pop(),
    lambda rows: rows[0].pop('actionSeed'),
    lambda rows: rows[0].update(episode=0),
    lambda rows: rows[0].update(round=2),
    lambda rows: rows[0].update(teamId='unknown'),
    lambda rows: rows[0].update(seed=True),
    lambda rows: rows[0].update(waveSeed=999),
    lambda rows: rows[0].update(actionSeed=999),
    lambda rows: rows[0].update(stratum=True),
    lambda rows: rows[0].update(stratum=4),
    lambda rows: rows[0].update(stratum=0),
    lambda rows: rows[0].update({k: v for k, v in rows[1].items() if k != 'episode'}),
])
def test_validation_rejects_corruption(teams, mutation):
    rows = build_schedule(teams, [1, 2], 2, 42)
    mutation(rows)
    with pytest.raises(ValueError):
        validate_schedule(rows, teams, [1, 2], 2)


def test_budget_margin_and_inferred_rounds(teams):
    rows = build_schedule(teams, [1, 2], 1, 42)
    validate_schedule(rows, teams, [1, 2], planned_episodes=83)
    with pytest.raises(ValueError, match='1.2'):
        validate_schedule(rows, teams, [1, 2], planned_episodes=84)
    with pytest.raises(ValueError, match='incomplete'):
        validate_schedule(rows[:-1], teams, [1, 2])
    with pytest.raises(ValueError):
        validate_schedule([], teams, [1, 2])
