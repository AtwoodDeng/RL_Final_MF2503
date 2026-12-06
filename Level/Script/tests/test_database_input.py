import copy
import numpy as np
import pytest
import torch
from gymnasium import spaces
from level_challenge.observation_database import DatabaseEncoder, NETWORK
from level_challenge.observation_minimal_events import MinimalEventsEncoder
from level_challenge.schema_minimal_events import create_schema
from level_challenge.config import digest, write_json
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from test_minimal_events import snapshot
from test_v3 import tensor


def fixture():
    base=MinimalEventsEncoder(create_schema('minimal_events_embedding'))
    data=snapshot();data['selectedSkills']=['root','otherRoot']
    data['candidates'][0].update(rawCardKey='camp')
    data['semantic']['candidates'][0]['category']='CampSkill'
    data['candidates'][1].update(rawCardKey='hero',target=data['team'][0]['unitId'])
    record=dict(card='camp',ownerKind='camp',profile='camp_profile',prerequisites=['root','otherRoot'],
        pairedN=30,plannedN=30,lineupIds=list(range(10)),seeds=[1,2,3],referenceEligible=True,status='verified',
        metrics=dict(team=dict(totalDps=dict(before=100,delta=20,gainPct=20))))
    personal=dict(copy.deepcopy(record),card='hero',ownerKind='hero',profile='hero_profile',
        subject=dict(unitId=data['team'][0]['unitId']),metrics=dict(self=dict(totalDps=dict(before=10,delta=1,gainPct=10))))
    library=dict(version='skill_database_reference_v2',published=True,defaultProfiles=dict(camp='camp_profile',hero='hero_profile'),records=[record,personal])
    library['fingerprint']=digest(library)
    return base,data,library


def test_team_and_personal_channels_and_and_prerequisites():
    base,data,library=fixture();e=DatabaseEncoder(base,library,'benchmark');obs=e.encode(data)
    assert obs['skill_reference'].shape==(3,154)
    assert obs['skill_reference'][0,3]==0 and obs['skill_reference'][0,75]==1
    assert obs['skill_reference'][1,3]==1 and obs['skill_reference'][1,75]==0
    assert not obs['effects'][:2].any()
    data['selectedSkills']=['root']
    missing=e.encode(data)
    assert not missing['skill_reference'].any()
    np.testing.assert_array_equal(missing['effects'],base.encode(data)['effects'])


def test_strict_never_uses_unverified_context_and_ambiguous_profiles_fail_closed():
    base,data,library=fixture()
    assert not DatabaseEncoder(base,library,'strict').encode(data)['skill_reference'].any()
    library['records'].append(copy.deepcopy(library['records'][0]))
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'})
    assert not DatabaseEncoder(base,library,'benchmark').encode(data)['skill_reference'][0].any()


def test_per_card_profile_selects_rerun_without_disabling_other_benchmarks():
    base,data,library=fixture()
    old=copy.deepcopy(library['records'][1])
    library['records'][1]['profile']='hero_rerun_480s'
    library['records'].append(old)
    library['defaultProfilesByCard']={'hero':'hero_rerun_480s'}
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'})
    result=DatabaseEncoder(base,library,'benchmark').encode(data)['skill_reference']
    assert result[0].any() and result[1].any()
    assert not DatabaseEncoder(base,library,'strict').encode(data)['skill_reference'].any()
    library['defaultProfilesByCard']['hero']='missing_profile'
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'})
    result=DatabaseEncoder(base,library,'benchmark').encode(data)['skill_reference']
    assert result[0].any() and not result[1].any()


@pytest.mark.parametrize('patch',[dict(published=False),dict(records=[])])
def test_publish_integrity(patch):
    base,data,library=fixture();library.update(patch)
    with pytest.raises(ValueError):DatabaseEncoder(base,library,'benchmark')


def test_input_contract_policy_roundtrip_and_old_network_rejected(tmp_path):
    base,data,library=fixture();path=tmp_path/'db.json';write_json(path,library)
    with pytest.raises(ValueError,match='Retired'):
        encoder_for(dict(obsVersion=base.schema['version'],representation=base.representation,
            skillDamageInput=dict(enabled=True,mode='benchmark',reference=str(path))),base.schema)
    # Direct legacy class remains a base implementation and historical test fixture.
    e=DatabaseEncoder(base,library,'benchmark')
    p=CandidatePolicy(e.space,spaces.Discrete(3),lambda _:3e-4,network_version=NETWORK,representation=e.representation)
    logits,values=p.network(tensor(e.encode(data)))
    assert torch.isfinite(logits).all() and torch.isfinite(values).all()
    saved=tmp_path/'policy.pt';p.save(saved);loaded=CandidatePolicy.load(saved)
    for k,v in p.state_dict().items():torch.testing.assert_close(v,loaded.state_dict()[k],rtol=0,atol=0)
    with pytest.raises(ValueError,match='width'):
        CandidatePolicy(e.space,spaces.Discrete(3),lambda _:3e-4,network_version='minimal_events_reference_candidate_v6',representation=e.representation)
