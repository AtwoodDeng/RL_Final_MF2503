"""Published nine-metric path: actual record masks, prerequisites and network use."""
import copy
import json
import numpy as np
import pytest
import torch
from gymnasium import spaces
from level_challenge.config import read_json,write_json,digest
from level_challenge.observation_skill_value import SkillValueEncoder,resolve_library_path,WIDTH,NETWORK,METRICS,switch
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from test_database_input import fixture
from test_v3 import tensor

def prepared(owner='hero'):
    base,data,_=fixture()
    library=read_json(resolve_library_path())
    record=next(r for r in library['records'] if r['ownerKind']==owner)
    data['selectedSkills']=record['prerequisites']
    data['candidates'][0]['rawCardKey']=record['card']
    data['semantic']['candidates'][0]['category']='CampSkill' if owner=='camp' else 'HeroSkill'
    if owner=='hero':
        data['team'][0]['unitId']=record['subject']['unitId']
        data['candidates'][0]['target']=record['subject']['unitId']
    return base,data,library,record

def test_default_published_contract_and_all_record_masks():
    base,_,library,_=prepared()
    encoder,_,contract=encoder_for(dict(obsVersion=base.schema['version'],representation=base.representation,
                                      skillDamageInput=dict(enabled=True)),base.schema)
    assert WIDTH==82 and len(METRICS)==9 and contract['networkVersion']==NETWORK
    assert encoder.space.spaces['skill_reference'].shape==(3,82)
    for r in library['records']:
        assert r['pairedN']==r['plannedN']==30 and r['status']=='verified'
        values=np.array(encoder.metric_vector(r)).reshape(2,9,4)
        assert np.isfinite(values).all() and (values>=0).all()
        for si,scope in enumerate(('self','team')):
            for mi,metric in enumerate(METRICS):
                if not r['inputMasks'][scope][metric]['include'] or r['metricRelevance'][metric]['include'] is not True:
                    assert not values[si,mi].any()
        if r['ownerKind']=='camp':assert not values[0].any()

@pytest.mark.parametrize('owner',['hero','camp'])
def test_effective_values_mask_properties_without_mutating_snapshot(owner):
    base,data,_,_=prepared(owner);original=copy.deepcopy(data)
    enc=SkillValueEncoder(base,resolve_library_path())
    obs=enc.encode(data)
    assert obs['skill_reference'][0,:72].any() and not obs['effects'][0].any()
    assert data==original
    data['candidates'][0]['rawCardKey']='missing'
    fallback=enc.encode(data)
    assert not fallback['skill_reference'][0].any()
    np.testing.assert_array_equal(fallback['effects'],base.encode(data)['effects'])

def test_prerequisites_dead_target_and_ambiguity_remain_masked(tmp_path):
    base,data,library,record=prepared()
    library['records']=[copy.deepcopy(record)]
    library['records'][0]['prerequisites']=['required']
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'})
    path=tmp_path/'lib.json';write_json(path,library)
    enc=SkillValueEncoder(base,path)
    data['selectedSkills']=[]
    assert not enc.encode(data)['skill_reference'][0].any()
    data['selectedSkills']=['required'];data['team'][0]['alive']=False
    assert not enc.encode(data)['skill_reference'][0].any()
    data['team'][0]['alive']=True
    assert enc.encode(data)['skill_reference'][0].any()
    library['records']*=2;library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'});write_json(path,library)
    assert not SkillValueEncoder(base,path).encode(data)['skill_reference'][0].any()

def test_retired_format_additive_and_unverified_data_rejected(tmp_path):
    base,_,library,_=prepared();path=tmp_path/'bad.json'
    with pytest.raises(ValueError,match='masking'):switch(dict(enabled=True,propertyEffects='additive_v1'))
    library['version']='skill_database_reference_v2';write_json(path,library)
    with pytest.raises(ValueError,match='Retired'):SkillValueEncoder(base,path)
    library['version']='skill_gain_reference_v4';library['records'][0]['status']='measured'
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'});write_json(path,library)
    with pytest.raises(ValueError,match='Unverified'):SkillValueEncoder(base,path)

def test_network_consumes_nine_metric_values_and_checkpoint_roundtrip(tmp_path):
    base,data,_,_=prepared();enc=SkillValueEncoder(base,resolve_library_path());obs=enc.encode(data)
    policy=CandidatePolicy(enc.space,spaces.Discrete(3),lambda _:3e-4,network_version=NETWORK,representation=enc.representation)
    # Zero-initialized residual is deliberate; after weights learn, references affect actions.
    with torch.no_grad():
        policy.network.reference_branch[0].weight.fill_(.01)
        policy.network.reference_branch[0].bias.zero_()
        policy.network.reference_branch[-1].weight.fill_(.1)
        policy.network.reference_branch[-1].bias.zero_()
        logits,_=policy.network(tensor(obs))
        missing=copy.deepcopy(obs);missing['skill_reference'][:]=0
        without,_=policy.network(tensor(missing))
    assert not torch.equal(logits,without)
    path=tmp_path/'policy.pt';policy.save(path);loaded=CandidatePolicy.load(path)
    for k,v in policy.state_dict().items():torch.testing.assert_close(v,loaded.state_dict()[k],rtol=0,atol=0)

def test_common_initial_weights_are_preserved():
    base,_,_,_=prepared();enc=SkillValueEncoder(base,resolve_library_path())
    torch.manual_seed(7);a=MinimalEventsNetwork(base.space.spaces,base.representation)
    torch.manual_seed(7);c=MinimalEventsNetwork(enc.space.spaces,enc.representation,state=True)
    for k,v in a.state_dict().items():assert torch.equal(v,c.state_dict()[k])
