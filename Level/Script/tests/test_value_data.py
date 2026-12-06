"""Offline ingestion contracts: historical protocol, labels, splits and visibility."""
import copy
import json
from dataclasses import replace

import numpy as np
import pytest

from level_challenge.value_data import load_episodes, split_teams, encode_episodes


def records(winner=1, team='T01', seed=7):
    result = []
    for i in (1, 2):
        result.append(dict(protocolVersion=1, type='decision', episodeId='episode',
                           decisionId=i, snapshotVersion=i,
                           data=dict(schemaVersion=4, progress=dict(stageId=664111, waveIndex=i),
                                     team=[dict(slot=0, unitId='1011001')], mask=[True, False],
                                     candidates=[{}, {}])))
        result.append(dict(protocolVersion=1, type='action', episodeId='episode',
                           decisionId=i, snapshotVersion=i, candidateIndex=0))
        result.append(dict(protocolVersion=1, type='applied', episodeId='episode',
                           decisionId=i, data=dict(accepted=True)))
    result.append(dict(protocolVersion=1, type='terminal', episodeId='episode',
                       data=dict(controlledDecisions=2, summary=dict(
                           config=f'learn_664111_{team}', seed=seed, completed=True,
                           timedOut=False, errors=[], winTeam=winner))))
    return result


def save(tmp_path, rows, name='protocol.ndjson'):
    path = tmp_path / name
    path.write_text('\n'.join(json.dumps(r) for r in rows)+'\n', encoding='utf-8-sig')
    return path


class Encoder:
    def encode(self, data):
        assert not ({'seed', 'summary', 'obs', 'winTeam'} & data.keys())
        return {'state': np.array([data['progress']['waveIndex']], dtype=np.float32)}


def test_historical_bom_protocol_and_label_reuse(tmp_path):
    path = save(tmp_path, records(winner=2))
    episodes, diagnostics = load_episodes(path)
    assert diagnostics['accepted'] == 1 and diagnostics['decisions'] == 2
    e = episodes[0]
    assert (e.team_id, e.stage_id, e.seed, e.y, e.actions) == ('T01', 664111, 7, 0, [0, 0])
    rows = encode_episodes(episodes, Encoder())
    assert [r['y'] for r in rows] == [0, 0]
    assert [r['decisionId'] for r in rows] == [1, 2]


@pytest.mark.parametrize('patch', [dict(completed=False), dict(timedOut=True),
    dict(errors=['failure']), dict(winTeam=0), dict(winTeam=True), dict(winTeam='1'),
    dict(stageId=664210), dict(config='learn_664210_T01')])
def test_invalid_terminal_rejected(patch):
    from level_challenge.value_data import _episode
    data = records()
    data[-1]['data']['summary'].update(patch)
    with pytest.raises(ValueError):
        _episode(data, 'memory')


@pytest.mark.parametrize('mutation', ['missing_terminal', 'duplicate_terminal', 'duplicate_decision',
    'cross_episode', 'bad_stage', 'bad_action', 'rejected_action', 'count', 'snapshot', 'team',
    'missing_applied', 'cross_applied'])
def test_corrupt_protocol_rejected(tmp_path, mutation):
    rows = records()
    if mutation == 'missing_terminal': rows.pop()
    elif mutation == 'duplicate_terminal': rows.append(copy.deepcopy(rows[-1]))
    elif mutation == 'duplicate_decision': rows[3]['decisionId'] = 1
    elif mutation == 'cross_episode': rows[-1]['episodeId'] = 'other'
    elif mutation == 'bad_stage': rows[3]['data']['progress']['stageId'] = True
    elif mutation == 'bad_action': rows[1]['candidateIndex'] = 1
    elif mutation == 'rejected_action': rows[2]['data']['accepted'] = False
    elif mutation == 'count': rows[-1]['data']['controlledDecisions'] = 3
    elif mutation == 'snapshot': rows[0]['snapshotVersion'] = 2
    elif mutation == 'team': rows[0]['teamId'] = 'A'; rows[3]['teamId'] = 'B'
    elif mutation == 'missing_applied': rows.pop(2)
    elif mutation == 'cross_applied': rows[2]['decisionId'] = 2
    episodes, diagnostics = load_episodes(save(tmp_path, rows))
    assert not episodes and diagnostics['rejected'] >= 1


def test_partial_json_discards_entire_file_and_duplicates_do_not_weight(tmp_path):
    path = save(tmp_path, records())
    duplicate = save(tmp_path, records(), 'copy.ndjson')
    episodes, diagnostics = load_episodes([path, path, duplicate])
    assert len(episodes) == 1 and diagnostics['duplicates'] == 1
    path.write_text(path.read_text(encoding='utf-8-sig')+'{"type":', encoding='utf-8')
    assert load_episodes(path)[1]['rejected'] == 1


def test_split_is_team_exclusive_seed_and_order_independent():
    from level_challenge.value_data import _episode
    base = _episode(records(), 'memory')
    episodes = [replace(base, team_id=f'T{i:02}', seed=j, stage_id=stage,
                        episode_id=f'{i}_{j}_{stage}')
                for i in range(20) for j in range(3) for stage in (664111, 664210)]
    a = split_teams(episodes, 42)
    assert a == split_teams(reversed(episodes), 42)
    sets = [{e.team_id for e in a[k]} for k in ('train', 'validation', 'test')]
    assert [len(s) for s in sets] == [14, 3, 3]
    assert not sets[0] & sets[1] and not sets[0] & sets[2] and not sets[1] & sets[2]
    assert sum(map(len, a.values())) == len(episodes)
    assert a != split_teams(episodes, 43)
    assert all(split_teams(episodes[:0], 42)[k] == [] for k in a)


def test_small_split_and_invalid_ratios():
    from level_challenge.value_data import _episode
    base = _episode(records(), 'memory')
    result = split_teams([replace(base, team_id=str(i)) for i in range(3)])
    assert all(len(v) == 1 for v in result.values())
    with pytest.raises(ValueError): split_teams([base], ratios=(.8, .2, .2))


def test_future_and_terminal_fields_never_reach_encoder(tmp_path):
    original = records()
    contaminated = copy.deepcopy(original)
    contaminated[0]['data'].update(seed=999, summary={'winTeam': 1}, obs={'cached': 123}, futureWaves=[999])
    contaminated[0]['data']['progress']['seed'] = 9
    contaminated[0]['data']['team'][0]['finalDamage'] = 100000
    contaminated[-1]['data']['summary']['seed'] = 999
    a = load_episodes(save(tmp_path, original))[0]
    b = load_episodes(save(tmp_path, contaminated, 'other.ndjson'))[0]
    assert a[0].decisions == b[0].decisions
    for x, y in zip(encode_episodes(a, Encoder()), encode_episodes(b, Encoder())):
        np.testing.assert_array_equal(x['obs']['state'], y['obs']['state'])
    class Broken:
        def encode(self, data): raise ValueError('schema mismatch')
    with pytest.raises(ValueError, match='decision 1.*schema mismatch'):
        encode_episodes(a, Broken())


def test_existing_encoder_reencodes_real_public_schema(tmp_path):
    from test_minimal_events import snapshot
    from level_challenge.contracts import encoder_for
    from level_challenge.schema_minimal_events import create_schema
    schema = create_schema('minimal_events_embedding')
    encoder = encoder_for(dict(obsVersion=schema['version'], representation=schema['representation']), schema)[0]
    rows = records()
    for i in (0, 3):
        rows[i]['data'] = snapshot()
        rows[i]['data']['progress'] = dict(stageId=664111, waveIndex=i)
    episodes, diag = load_episodes(save(tmp_path, rows))
    assert diag['accepted'] == 1
    encoded = encode_episodes(episodes, encoder)
    expected = encoder.encode(rows[0]['data'])
    for key, value in expected.items():
        np.testing.assert_array_equal(encoded[0]['obs'][key], value)
    episodes[0].decisions[0]['semantic']['candidates'][0]['effects'][0]['operation'] = 999
    with pytest.raises(ValueError): encode_episodes(episodes, encoder)


def test_missing_identity_fails_without_path_guessing(tmp_path):
    rows = records()
    rows[-1]['data']['summary'].pop('config')
    rows[0]['data'].pop('team')
    assert load_episodes(save(tmp_path, rows))[1]['rejected'] == 1
