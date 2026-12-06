import copy
import numpy as np
import pytest
import torch
from gymnasium import spaces
from level_challenge.config import digest, write_json
from level_challenge.schema_minimal_events import create_schema
from level_challenge.observation_minimal_events import MinimalEventsEncoder
from level_challenge.observation_references import ReferenceEncoder, NETWORK, public_context_fingerprint
from level_challenge.skill_references import CHANNELS, QUALITY, VERSION
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from test_minimal_events import snapshot
from test_v3 import tensor
from test_events_v2 import effect


def evidence(data):
    subject = data['team'][0]
    for raw in data['candidates']:
        raw.update(rawCardKey='card', target=subject['unitId'])
    data['selectedSkills'] = []
    library = dict(version=VERSION, width=80, channels=list(CHANNELS), qualityFields=list(QUALITY), records=[dict(
        card='card', parent='parent', pairedN=10, subject=dict(unitId=subject['unitId'], level=30, star=0),
        channels={'totalSelfDps': dict(before=100, delta=20, gainPct=20)}, runtimeClosureVerified=False)])
    library['fingerprint'] = digest(library)
    return library


def test_switch_off_is_identical_and_retired_input_is_rejected(tmp_path):
    schema = create_schema('minimal_events_embedding')
    data = snapshot(); library = evidence(data)
    path = tmp_path/'prior.json'; write_json(path, library)
    cfg = dict(obsVersion=schema['version'], representation=schema['representation'])
    base, _, contract = encoder_for(cfg, schema)
    off, _, off_contract = encoder_for(dict(cfg, skillDamageInput={'enabled':False, 'reference':'missing'}), schema)
    assert off_contract == contract
    for k,v in base.encode(data).items(): np.testing.assert_array_equal(v, off.encode(data)[k])
    # Legacy ReferenceEncoder remains covered below; the public entry point now
    # requires the nine-metric format covered by test_skill_value.py.
    with pytest.raises(ValueError, match='Retired skill-value format'):
        encoder_for(dict(cfg, skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(path))), schema)


def test_strict_masks_unverified_and_benchmark_never_claims_scene_match():
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data = snapshot(); library = evidence(data)
    assert not ReferenceEncoder(base,library,'strict').encode(data)['skill_reference'].any()
    enc = ReferenceEncoder(base,library,'benchmark')
    assert enc.encode(data)['skill_reference'][0,75] == 0
    data['selectedSkills'] = ['parent']
    assert enc.encode(data)['skill_reference'][0,76] == 1
    data['candidates'][0]['target'] = 'wrongHero'
    assert not enc.encode(data)['skill_reference'][0].any()
    data['candidates'][1]['rawCardKey'] = 'missing'
    assert not enc.encode(data)['skill_reference'].any()


def test_verified_strict_context_and_runtime_changes_are_masked():
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data = snapshot(); library = evidence(data); data['selectedSkills'] = ['parent']
    record = library['records'][0]
    record['subject'].update(level=data['team'][0]['level'], star=data['team'][0].get('star'))
    record.update(runtimeClosureVerified=True, runtimeFingerprint='runtime',
                  dataFingerprint=base.schema['registry']['dataFingerprint'], liveContextFingerprint=public_context_fingerprint(data))
    library['fingerprint'] = digest({k:v for k,v in library.items() if k != 'fingerprint'})
    enc = ReferenceEncoder(base,library,'strict'); enc.runtime_fingerprint = 'runtime'
    assert enc.encode(data)['skill_reference'][0,3] == 1
    enc.runtime_fingerprint = 'other'
    assert not enc.encode(data)['skill_reference'].any()
    enc.runtime_fingerprint = 'runtime'; data['team'][0]['hp'] = 1
    assert not enc.encode(data)['skill_reference'].any()


def test_network_size_gradient_symmetry_and_checkpoint(tmp_path):
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data = snapshot(); library = evidence(data)
    enc = ReferenceEncoder(base,library,'benchmark')
    x = tensor(enc.encode(data))
    old = MinimalEventsNetwork(base.space.spaces,base.representation)
    net = MinimalEventsNetwork(enc.space.spaces,enc.representation,reference=True)
    assert sum(p.numel() for p in net.parameters()) - sum(p.numel() for p in old.parameters()) == 6688
    a,v = net(x)
    (a.sum()+v.sum()).backward()
    assert net.reference[0].weight.grad.abs().sum() > 0
    perm = [1,0,2]; shuffled = dict(x)
    for key in ('candidates','effects','mask','skill_reference'): shuffled[key] = x[key][:,perm]
    b,w = net(shuffled)
    torch.testing.assert_close(a[:,perm],b); torch.testing.assert_close(v,w)
    policy = CandidatePolicy(enc.space, spaces.Discrete(3), lambda _:3e-4, network_version=NETWORK, representation=enc.representation)
    path = tmp_path/'policy.pt'; policy.save(path); loaded = CandidatePolicy.load(path)
    for k,val in policy.state_dict().items(): torch.testing.assert_close(val,loaded.state_dict()[k],rtol=0,atol=0)
    assert loaded.predict(enc.encode(data),deterministic=True)[0] in (0,1)
    with pytest.raises(ValueError,match='explicit'):
        MinimalEventsNetwork(enc.space.spaces,enc.representation)


def test_tampered_reference_fails():
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data = snapshot(); library = evidence(data)
    library['records'][0]['channels']['totalSelfDps']['delta'] = 500
    with pytest.raises(ValueError,match='fingerprint'): ReferenceEncoder(base,library,'benchmark')


@pytest.mark.parametrize('representation', ['minimal_events_onehot', 'minimal_events_embedding'])
def test_reference_replaces_only_matched_candidate_property_effects(representation):
    base = MinimalEventsEncoder(create_schema(representation))
    data = snapshot(); library = evidence(data)
    data['candidates'][1]['rawCardKey'] = 'unmeasured'
    data['semantic']['candidates'][0]['effects'].append(effect('TicketGain'))
    data['semantic']['banked'] = [effect()]
    original = copy.deepcopy(data)
    plain = base.encode(data)
    encoder = ReferenceEncoder(base, library, 'benchmark')
    actual = encoder.encode(data)
    assert actual['skill_reference'][0, 3] == 1
    assert not actual['effects'][0, 0].any()
    np.testing.assert_array_equal(actual['effects'][0, 1:], plain['effects'][0, 1:])
    np.testing.assert_array_equal(actual['effects'][1:], plain['effects'][1:])
    for key in plain:
        if key != 'effects': np.testing.assert_array_equal(actual[key], plain[key])
    assert data == original
    # The replaced attribute must not leak into either policy or value input.
    data['semantic']['candidates'][0]['effects'][0]['value'] = 900
    for key, value in actual.items():
        np.testing.assert_array_equal(encoder.encode(data)[key], value)
    # Strict mode without compatible evidence retains the property signal.
    strict = ReferenceEncoder(base, library, 'strict').encode(original)
    np.testing.assert_array_equal(strict['effects'], plain['effects'])


def test_all_missing_reference_channels_do_not_hide_properties():
    base = MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data = snapshot(); library = evidence(data)
    library['records'][0]['channels'] = {}
    library['fingerprint'] = digest({k:v for k,v in library.items() if k != 'fingerprint'})
    actual = ReferenceEncoder(base, library, 'benchmark').encode(data)
    np.testing.assert_array_equal(actual['effects'], base.encode(data)['effects'])
