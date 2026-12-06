"""Offline S19 trajectory ingestion. No bridge/runtime or cached tensor inputs."""
from dataclasses import dataclass
from pathlib import Path
import copy
import hashlib
import json
import math
import re


@dataclass
class Episode:
    episode_id: str
    team_id: str
    stage_id: int
    seed: object
    y: int
    decisions: list
    decision_ids: list
    source: str
    actions: list


_PUBLIC = {'schemaVersion', 'semantic', 'minimalEvents', 'team', 'resources',
           'selectedSkills', 'candidates', 'mask', 'progress', 'status', 'mechanisms'}
_PRIVATE = {'seed', 'waveSeed', 'randomSeed', 'rngState', 'summary', 'terminal',
            'winTeam', 'winFlag', 'outcome', 'label', 'y', 'finalPlayState',
            'finalDamage', 'finalDamageTaken', 'instanceStats', 'unitStats',
            'enemyStats', 'futureWaves', 'future', 'teamId', 'episodeId', 'obs'}
_PROGRESS = {'stageId', 'mapLevelId', 'waveIndex', 'totalWaves', 'totalWavesMeaning',
             'frame', 'processor', 'phase', 'roundIndex', 'roundStatus'}


def public_snapshot(data):
    """Copy visible decision blocks, stripping labels/identifiers at every depth."""
    if not isinstance(data, dict):
        raise ValueError('Decision data must be an object')
    def clean(value):
        if isinstance(value, dict):
            return {k: clean(v) for k, v in value.items() if k not in _PRIVATE}
        if isinstance(value, list):
            return [clean(v) for v in value]
        return copy.deepcopy(value)
    result = clean({k: v for k, v in data.items() if k in _PUBLIC})
    if 'progress' in result:
        result['progress'] = {k: v for k, v in result['progress'].items() if k in _PROGRESS}
    return result


def _positive_int(value, name):
    if type(value) is not int or value <= 0:
        raise ValueError(f'Invalid {name}')
    return value


def _team(summary, messages, first):
    names = [x['teamId'] for x in [summary, *messages,
             *(m.get('data', {}) for m in messages)] if isinstance(x, dict) and 'teamId' in x]
    if names:
        if any(not isinstance(x, (str, int)) or isinstance(x, bool) or not str(x).strip() for x in names):
            raise ValueError('Invalid teamId')
        if len(set(map(str, names))) != 1:
            raise ValueError('Conflicting teamId')
        return str(names[0])
    # Historical names: learn_664111_T13. Keep T13 together across stages/seeds.
    name = summary.get('config')
    match = re.search(r'(?:^|_)(T\d+)$', name) if isinstance(name, str) else None
    if match:
        return match.group(1)
    roster = first.get('team')
    if not isinstance(roster, list) or not roster:
        raise ValueError('Missing team identity')
    slots = [u.get('slot') for u in roster if isinstance(u, dict)]
    if len(slots) != len(roster) or any(type(s) is not int or s < 0 for s in slots) or len(set(slots)) != len(slots):
        raise ValueError('Invalid roster identity')
    rows = []
    for u in sorted(roster, key=lambda x: x['slot']):
        if not isinstance(u.get('unitId'), (str, int)) or isinstance(u.get('unitId'), bool) or not str(u['unitId']).strip():
            raise ValueError('Missing roster unit identity')
        rows.append({k: u.get(k) for k in ('slot', 'unitId', 'star', 'posRow', 'posIndex')})
    return 'roster:' + hashlib.sha256(json.dumps(rows, sort_keys=True).encode()).hexdigest()


def _episode(messages, source):
    decisions = [m for m in messages if m.get('type') == 'decision']
    terminals = [m for m in messages if m.get('type') == 'terminal']
    if len(terminals) != 1 or not decisions or messages[-1].get('type') != 'terminal':
        raise ValueError('Requires decisions and exactly one final terminal')
    summary = terminals[0].get('data', {}).get('summary')
    if not isinstance(summary, dict):
        raise ValueError('Missing terminal summary')
    if summary.get('completed') is not True or summary.get('timedOut', False) is not False or summary.get('errors'):
        raise ValueError('Incomplete, timed-out, or failed episode')
    winner = summary.get('winTeam')
    if type(winner) is not int or winner not in (1, 2):
        raise ValueError('Invalid terminal winTeam')
    ids = [m.get('decisionId') for m in decisions]
    if any(type(i) is not int for i in ids) or ids != list(range(1, len(ids) + 1)):
        raise ValueError('Non-contiguous decision IDs')
    stages = {_positive_int(m['data'].get('progress', {}).get('stageId'), 'decision stageId') for m in decisions}
    if 'stageId' in summary:
        stages.add(_positive_int(summary['stageId'], 'terminal stageId'))
    if len(stages) != 1:
        raise ValueError('Conflicting stageId')
    stage = stages.pop()
    config = summary.get('config', '')
    if isinstance(config, str):
        configured_stages = re.findall(r'(?:^|_)(\d{6})(?=_|$)', config)
        if configured_stages and any(int(s) != stage for s in configured_stages):
            raise ValueError('Config/decision stageId mismatch')
    actions = {}
    # Native traces have complete action/application boundaries. Decision-only
    # exports can still provide supervision, but partial boundaries are corrupt.
    if any(m.get('type') in ('action', 'applied') for m in messages):
        expected = [kind for _ in decisions for kind in ('decision', 'action', 'applied')] + ['terminal']
        if [m.get('type') for m in messages] != expected:
            raise ValueError('Missing or out-of-order action/application boundary')
        for offset, decision in enumerate(decisions):
            if any(messages[3*offset+j].get('decisionId') != decision['decisionId'] for j in (1, 2)):
                raise ValueError('Cross-decision action/application boundary')
    known = {m['decisionId']: m for m in decisions}
    for m in messages:
        kind = m.get('type')
        if kind not in ('decision', 'action', 'applied', 'terminal'):
            raise ValueError(f'Unsupported protocol record: {kind}')
        if kind in ('decision', 'action') and m.get('snapshotVersion', m.get('decisionId')) != m.get('decisionId'):
            raise ValueError('Snapshot/decision ID mismatch')
        if kind == 'applied' and (m.get('decisionId') not in known or m.get('data', {}).get('accepted') is not True):
            raise ValueError('Invalid application boundary')
        if kind == 'action':
            i, action = m.get('decisionId'), m.get('candidateIndex')
            if i not in known or i in actions:
                raise ValueError('Invalid or duplicate action')
            mask = known[i]['data'].get('mask', [])
            if type(action) is not int or not 0 <= action < len(mask) or not mask[action]:
                raise ValueError('Illegal action')
            actions[i] = action
    count = terminals[0]['data'].get('controlledDecisions', len(decisions))
    if type(count) is not int or count != len(decisions):
        raise ValueError('Terminal decision count mismatch')
    return Episode(messages[0]['episodeId'], _team(summary, messages, decisions[0]['data']),
                   stage, summary.get('seed'), int(winner == 1),
                   [public_snapshot(m['data']) for m in decisions], ids, str(source),
                   [actions.get(i) for i in ids])


def load_episodes(paths):
    """Return (episodes, diagnostics) from UTF-8/BOM native protocol NDJSON.

    Directories recursively discover protocol.ndjson. Invalid episodes/files
    are diagnosed, never converted to losses. Identical content is deduplicated.
    Compact cached observations have no established schema and are not trusted.
    """
    if isinstance(paths, (str, Path)):
        paths = [paths]
    files = set()
    for value in paths:
        path = Path(value)
        if path.is_dir():
            files.update(p.resolve() for p in path.rglob('protocol.ndjson'))
        else:
            files.add(path.resolve())
    diagnostics = dict(files=len(files), accepted=0, rejected=0, duplicates=0, decisions=0, errors=[])
    episodes, hashes = [], set()
    for path in sorted(files):
        try:
            payload = path.read_bytes()
            fingerprint = hashlib.sha256(payload).hexdigest()
            if fingerprint in hashes:
                diagnostics['duplicates'] += 1
                continue
            hashes.add(fingerprint)
            groups = {}
            for line, text in enumerate(payload.decode('utf-8-sig').splitlines(), 1):
                if not text.strip():
                    continue
                m = json.loads(text)
                if not isinstance(m, dict) or type(m.get('protocolVersion')) is not int or m['protocolVersion'] != 1:
                    raise ValueError(f'Invalid protocol envelope at line {line}')
                eid = m.get('episodeId')
                if not isinstance(eid, str) or not eid.strip():
                    raise ValueError(f'Missing episodeId at line {line}')
                groups.setdefault(eid, []).append(m)
            if not groups:
                raise ValueError('Empty protocol')
        except (OSError, ValueError, UnicodeError) as exc:
            diagnostics['rejected'] += 1
            diagnostics['errors'].append(dict(source=str(path), reason=str(exc)))
            continue
        for eid, messages in groups.items():
            try:
                episode = _episode(messages, path)
            except (ValueError, KeyError, TypeError, AttributeError) as exc:
                diagnostics['rejected'] += 1
                diagnostics['errors'].append(dict(source=str(path), episodeId=eid, reason=str(exc)))
                continue
            episodes.append(episode)
            diagnostics['accepted'] += 1
            diagnostics['decisions'] += len(episode.decisions)
    return episodes, diagnostics


def split_teams(episodes, seed=0, ratios=(.7, .15, .15)):
    """Deterministic whole-team partition independent of input order/RNG state.

    Each positive-ratio split gets a team if enough teams exist. Otherwise
    validation/test can be empty; training callers must report this limitation.
    """
    if len(ratios) != 3 or any(not math.isfinite(r) or r < 0 for r in ratios) or not math.isclose(sum(ratios), 1):
        raise ValueError('Three nonnegative split ratios must sum to one')
    episodes = list(episodes)
    teams = sorted({e.team_id for e in episodes}, key=lambda t: (hashlib.sha256(f'{seed}\0{t}'.encode()).digest(), t))
    n = len(teams)
    counts = [int(n*r) for r in ratios]
    for i in sorted(range(3), key=lambda i: (-(n*ratios[i]-counts[i]), i))[:n-sum(counts)]:
        counts[i] += 1
    if n >= sum(r > 0 for r in ratios):
        for i, ratio in enumerate(ratios):
            if ratio and not counts[i]:
                donor = max(range(3), key=lambda j: counts[j])
                counts[donor] -= 1
                counts[i] += 1
    names = ('train', 'validation', 'test')
    assignment, offset = {}, 0
    for name, count in zip(names, counts):
        assignment.update({t: name for t in teams[offset:offset+count]})
        offset += count
    result = {name: [] for name in names}
    for episode in sorted(episodes, key=lambda e: (e.team_id, e.stage_id, e.episode_id, e.source)):
        result[assignment[episode.team_id]].append(episode)
    return result


def encode_episodes(episodes, encoder):
    """Flat samples with obs/y/teamId/stageId/episodeId/decisionId/seed/action.

    Only obs is model input. Re-encode with contracts.encoder_for's encoder;
    propagate errors rather than silently changing the comparison cohort.
    """
    import numpy as np
    rows = []
    for episode in episodes:
        if not (len(episode.decisions) == len(episode.decision_ids) == len(episode.actions)):
            raise ValueError(f'{episode.source}: inconsistent episode decision lengths')
        for data, decision_id, action in zip(episode.decisions, episode.decision_ids, episode.actions):
            try:
                obs = encoder.encode(public_snapshot(data))
                if not isinstance(obs, dict) or not obs or any(not np.isfinite(v).all() for v in obs.values()):
                    raise ValueError('Nonfinite or invalid encoded observation')
                if hasattr(encoder, 'space') and not encoder.space.contains(obs):
                    raise ValueError('Encoded observation outside encoder space')
            except (ValueError, KeyError, TypeError) as exc:
                raise ValueError(f'{episode.source}: {episode.episode_id} decision {decision_id}: {exc}') from exc
            rows.append(dict(obs=obs, y=episode.y, teamId=episode.team_id, stageId=episode.stage_id,
                             episodeId=episode.episode_id, decisionId=decision_id,
                             seed=episode.seed, action=action))
    return rows
