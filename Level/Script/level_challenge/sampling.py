"""S21 offline training schedules; this module never starts a battle.

The Cartesian contract takes precedence over S21's contradictory 'each team
once' sentence: each team appears len(seeds) times per complete round.
Episodes and rounds are one-based. Seed is also waveSeed; actionSeed belongs
only to baseline evaluation and must never seed training. Schedules depend on
no initialization seed and use only local RNGs. Persist the returned rows;
runtime consumers must not regenerate or extend them on exhaustion.
"""
from collections import Counter, defaultdict
import hashlib
import json
import math
import random
import statistics


def _integer(value, name, minimum=None):
    if type(value) is not int or (minimum is not None and value < minimum):
        raise ValueError(f'{name} must be an integer' + (f' >= {minimum}' if minimum is not None else ''))
    return value


def _pool(teams, seeds):
    if not isinstance(teams, dict) or not teams:
        raise ValueError('teams must be a nonempty teamId -> config dict')
    if any(not isinstance(k, str) or not k or not isinstance(v, dict) for k, v in teams.items()):
        raise ValueError('team IDs must be nonempty strings and configs must be dicts')
    if not isinstance(seeds, list) or not seeds:
        raise ValueError('seeds must be a nonempty list')
    for seed in seeds:
        _integer(seed, 'seed', 0)
    if len(set(seeds)) != len(seeds):
        raise ValueError('seeds must be unique')
    # Canonical pool order makes mapping insertion order irrelevant.
    return [(team, seed) for team in sorted(teams) for seed in sorted(seeds)]


def _digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(',', ':'),
                                    ensure_ascii=False, allow_nan=False).encode('utf-8')).hexdigest()


def schedule_fingerprint(rows):
    """SHA-256 of compact, sorted-key, UTF-8 JSON (no trailing newline).

    Row order is significant; object key order and JSON file whitespace are not.
    This is a semantic JSON fingerprint, not a hash of pretty-printed file bytes.
    """
    return _digest(rows)


def _action_seed(team, seed):
    # Stable per case, independent of dataSeed, round, and model initialization.
    return int(_digest(['s21-action-v1', team, seed])[:16], 16) % 2147483647


def _powers(teams, team_powers=None):
    supplied = team_powers if team_powers is not None else {}
    result = {}
    for team, config in teams.items():
        value = supplied.get(team, config.get('actualPower'))
        if value is None:
            continue
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value < 0:
            raise ValueError(f'Invalid actualPower for {team}')
        result[team] = value
    return result


def _quartiles(teams, powers):
    ordered = sorted(powers, key=lambda team: (powers[team], team))
    return {team: min(3, index * 4 // len(ordered)) for index, team in enumerate(ordered)}


def build_schedule(teams, seeds, rounds, dataSeed, strata=False, *, team_powers=None):
    """Return full Cartesian rounds, independently shuffled by dataSeed and round.

    strata=True shuffles within rank quartiles then interleaves them, preserving
    all pairs. It requires actualPower on every config or team_powers[teamId].
    Without strata, missing power metadata is allowed and reported by audit.
    """
    pool = _pool(teams, seeds)
    _integer(rounds, 'rounds', 1)
    _integer(dataSeed, 'dataSeed', 0)
    if type(strata) is not bool:
        raise ValueError('strata must be bool')
    powers = _powers(teams, team_powers)
    if strata and len(powers) != len(teams):
        raise ValueError('strata requires actualPower for every team')
    quartiles = _quartiles(teams, powers)
    rows = []
    for number in range(1, rounds + 1):
        rng = random.Random(int(_digest(['s21-round-v1', dataSeed, number]), 16))
        if strata:
            buckets = defaultdict(list)
            for pair in pool:
                buckets[quartiles[pair[0]]].append(pair)
            for bucket in buckets.values():
                rng.shuffle(bucket)
            order = []
            while any(buckets.values()):
                active = [key for key in sorted(buckets) if buckets[key]]
                rng.shuffle(active)
                order.extend(buckets[key].pop() for key in active)
        else:
            order = pool[:]
            rng.shuffle(order)
        for team, seed in order:
            rows.append(dict(episode=len(rows) + 1, teamId=team, seed=seed,
                             waveSeed=seed, actionSeed=_action_seed(team, seed),
                             round=number, stratum=quartiles[team] if strata else None))
    return rows


def validate_schedule(rows, teams, seeds, rounds=None, *, planned_episodes=None):
    """Reject malformed/incomplete rounds and enforce optional 20% headroom.

    Raises ValueError, returns None on success. No implicit truncation, pool
    expansion, or rounding down of the planned episode safety margin occurs.
    """
    pool = _pool(teams, seeds)
    if not isinstance(rows, list) or not rows:
        raise ValueError('schedule must be a nonempty list')
    if rounds is None:
        if len(rows) % len(pool):
            raise ValueError('schedule contains an incomplete round')
        rounds = len(rows) // len(pool)
    _integer(rounds, 'rounds', 1)
    if len(rows) != rounds * len(pool):
        raise ValueError('schedule length does not match complete Cartesian rounds')
    if planned_episodes is not None:
        _integer(planned_episodes, 'planned_episodes', 0)
        if len(rows) * 5 < planned_episodes * 6:
            raise ValueError('schedule needs at least 1.2 times planned episodes')
    required = {'episode', 'teamId', 'seed', 'waveSeed', 'actionSeed', 'round', 'stratum'}
    expected = set(pool)
    strata_by_team = {}
    for number in range(1, rounds + 1):
        seen = set()
        start = (number - 1) * len(pool)
        for index, row in enumerate(rows[start:start + len(pool)], start + 1):
            if not isinstance(row, dict) or not required <= row.keys():
                raise ValueError('schedule row missing required fields')
            for key in ('episode', 'seed', 'waveSeed', 'actionSeed', 'round'):
                _integer(row[key], key, 0)
            if row['episode'] != index or row['round'] != number:
                raise ValueError('episode/round numbering must be contiguous and one-based')
            if not isinstance(row['teamId'], str):
                raise ValueError('teamId must be a string')
            pair = (row['teamId'], row['seed'])
            if pair not in expected or pair in seen:
                raise ValueError('unknown or repeated (teamId, seed) pair')
            seen.add(pair)
            if row['waveSeed'] != row['seed'] or row['actionSeed'] != _action_seed(*pair):
                raise ValueError('invalid deterministic waveSeed/actionSeed')
            stratum = row['stratum']
            if stratum is not None and (type(stratum) is not int or not 0 <= stratum <= 3):
                raise ValueError('stratum must be null or an integer in 0..3')
            if pair[0] in strata_by_team and strata_by_team[pair[0]] != stratum:
                raise ValueError('team stratum changes within the schedule')
            strata_by_team[pair[0]] = stratum
        if seen != expected:
            raise ValueError('round does not cover Cartesian pool')
    if None in strata_by_team.values() and any(v is not None for v in strata_by_team.values()):
        raise ValueError('stratum metadata must be enabled for all teams or none')


def audit_rounds(rows, teams, *, team_powers=None):
    """Return JSON-ready diagnostics, including partial/malformed round coverage.

    This is descriptive, not validation. Unknown/missing power is visible rather
    than replaced by a guessed combat formula. Quartiles are ranks over the
    supplied team pool; missing quartiles warn but do not block execution.
    """
    powers = _powers(teams, team_powers)
    quartiles = _quartiles(teams, powers)
    grouped = defaultdict(list)
    for row in rows:
        grouped[row['round']].append(row)
    reports, overlaps = [], []
    previous = None
    for number in sorted(grouped):
        current = grouped[number]
        team_counts = Counter(row['teamId'] for row in current)
        seed_counts = Counter(row['seed'] for row in current)
        pairs = [(row['teamId'], row['seed']) for row in current]
        values = [powers[row['teamId']] for row in current if row['teamId'] in powers]
        missing = sorted(team for team in team_counts if team not in powers)
        counts = Counter(quartiles[row['teamId']] for row in current if row['teamId'] in quartiles)
        absent = [q for q in range(4) if not counts[q]]
        warnings = []
        if missing:
            warnings.append('missing actualPower: ' + ', '.join(missing))
        if absent:
            warnings.append('missing power quartiles: ' + ', '.join(map(str, absent)))
        reports.append(dict(round=number, episodes=len(current), uniquePairs=len(set(pairs)),
                            duplicatePairs=len(pairs)-len(set(pairs)), teamCounts=dict(sorted(team_counts.items())),
                            seedCounts={str(k): v for k, v in sorted(seed_counts.items())},
                            power=dict(min=min(values) if values else None,
                                       median=statistics.median(values) if values else None,
                                       max=max(values) if values else None),
                            powerQuartileCounts={str(q): counts[q] for q in range(4)}, warnings=warnings))
        first = set(pairs[:100])
        if previous is not None:
            overlaps.append(dict(previousRound=previous[0], round=number,
                                 first100Overlap=len(first & previous[1])))
        previous = (number, first)
    return dict(scheduleSha256=schedule_fingerprint(rows), episodes=len(rows),
                rounds=reports, adjacentRoundOverlaps=overlaps,
                coverageRule='Each team appears len(seeds) times per complete Cartesian round')
