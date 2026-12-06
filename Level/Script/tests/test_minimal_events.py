import copy
import numpy as np
import pytest
import torch
from test_v3 import public, tensor
from level_challenge.schema_minimal_events import create_schema, VERSION, VISIBILITY, NETWORK
from level_challenge.observation_minimal_events import MinimalEventsEncoder
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.projection_minimal_events import effect_row
from level_challenge.policy import CandidatePolicy
from level_challenge.contracts import encoder_for
from test_events_v2 import effect


def snapshot(phase='StatChoice'):
    d=public();d['schemaVersion']=4
    s=d['semantic'];s.update(version=VERSION,visibilityVersion=VISIBILITY,eventPhase=phase)
    d['minimalEvents']=dict(version='minimal_typed_effects_v4',candidateRewardRarities=[[0]*6 for c in s['candidates']],
                            bankedRewardRarities=[0]*6,scoutFailureKeepsBanked=True)
    if phase=='AdventureChoice':
        for c in s['candidates']:c.update(actionKind='ChooseAdventure',category='Adventure',rarity=None)
    if phase=='ComboDirection':
        for c,direction in zip(s['candidates'],[11,12]):
            c.update(actionKind='ChooseDirection',directionType=direction,targetKind='Hero',targetType=1011001,effects=[])
    if phase=='ScoutDecision':
        s['riskProbability']=.2
        for c,action in zip(s['candidates'],['StopScout','ContinueScout']):
            c.update(actionKind=action,category='Scout',rarity=None,effects=[])
        e=effect();e.update(condition='Success',timing='Settlement',slot='Reward')
        s['candidates'][1]['effects']=[e]
    return d


@pytest.mark.parametrize('rep',['minimal_events_onehot','minimal_events_embedding'])
@pytest.mark.parametrize('phase',['StatChoice','ComboDirection','ComboCard','AdventureChoice','ScoutDecision'])
def test_encode_four_events(rep,phase):
    e=MinimalEventsEncoder(create_schema(rep));o=e.encode(snapshot(phase))
    assert e.space.contains(o)
    assert o['mask'].tolist()==[1,1,0]
    if phase=='ComboDirection':assert not np.array_equal(o['candidates'][0],o['candidates'][1])


def test_add_pct_targets_level_and_negative_remain_distinct():
    registry=create_schema('minimal_events_onehot')['registry'];base=effect();rows=[]
    for patch in ({},{'operation':0},{'value':-100},{'targets':[1]},{'level':2}):
        rows.append(tuple(effect_row(dict(base,**patch),registry)))
    assert len(set(rows))==5
    team=dict(base,property='TeamLucky',scope='TeamResource',operation=0)
    assert effect_row(team,registry)==effect_row(dict(team,targets=list(range(6))),registry)


def test_scout_public_only_and_banked_not_discarded():
    e=MinimalEventsEncoder(create_schema('minimal_events_onehot'));d=snapshot('ScoutDecision');a=e.encode(d)
    hidden=copy.deepcopy(d);hidden['successQueue']=[False];hidden['semantic']['futureReward']='hidden';hidden['seed']=9
    for k,v in e.encode(hidden).items():np.testing.assert_array_equal(a[k],v)
    d['semantic']['banked']=[effect()]
    assert e.encode(d)['banked'].sum()!=0
    d['minimalEvents']['scoutFailureKeepsBanked']=False
    with pytest.raises(ValueError,match='settlement'):e.encode(d)


@pytest.mark.parametrize('patch',[{'operation':2},{'operation':True},{'property':'BAD'},{'value':float('nan')},{'level':3}])
def test_invalid_property_fails(patch):
    d=snapshot();d['semantic']['candidates'][0]['effects'][0].update(patch)
    with pytest.raises(ValueError):MinimalEventsEncoder(create_schema('minimal_events_onehot')).encode(d)


def test_capacity_missing_metadata_and_quality():
    e=MinimalEventsEncoder(create_schema('minimal_events_onehot'));d=snapshot()
    d['semantic']['candidates'][0]['effects']=[effect()]*(e.schema['registry']['capacities']['effects']+1)
    with pytest.raises(ValueError,match='capacity'):e.encode(d)
    d=snapshot();d['semantic']['candidates'][0]['rarity']=0
    with pytest.raises(ValueError,match='rarity'):e.encode(d)
    d=snapshot();del d['minimalEvents']
    with pytest.raises(KeyError):e.encode(d)


@pytest.mark.parametrize('rep',['minimal_events_onehot','minimal_events_embedding'])
def test_network_symmetry_gradient_and_policy_roundtrip(rep,tmp_path):
    e=MinimalEventsEncoder(create_schema(rep));d=snapshot();d['semantic']['candidates'][1]['effects'][0]['value']=-200
    x=tensor(e.encode(d));m=MinimalEventsNetwork(e.space.spaces,rep)
    a,v=m(x);y={k:t.clone() for k,t in x.items()};p=[1,0,2]
    for k in ('candidates','effects','mask'):y[k]=y[k][:,p]
    b,w=m(y);torch.testing.assert_close(a[:,p],b);torch.testing.assert_close(v,w)
    z={k:t.clone() for k,t in x.items()};z['effects']=z['effects'].flip(2)
    c,u=m(z);torch.testing.assert_close(a,c);torch.testing.assert_close(v,u)
    z={k:t.clone() for k,t in x.items()};z['effects'][:,:,1]=z['effects'][:,:,0]
    assert not torch.allclose(m(z)[0],a)
    (a.sum()+v.sum()).backward();assert any(p.grad is not None and p.grad.abs().sum()>0 for p in m.parameters())
    from gymnasium import spaces
    policy=CandidatePolicy(e.space,spaces.Discrete(3),lambda _:3e-4,network_version=NETWORK,representation=rep)
    path=tmp_path/'policy.pt';policy.save(path);restored=CandidatePolicy.load(path)
    for key,value in policy.state_dict().items():torch.testing.assert_close(value,restored.state_dict()[key],rtol=0,atol=0)
    assert restored.predict(e.encode(d),deterministic=True)[0] in (0,1)
    with pytest.raises(ValueError,match='mismatch'):policy.forward(x,action_masks=[[True,False,False]])


def test_explicit_contract_and_tampering():
    s=create_schema('minimal_events_onehot')
    assert encoder_for(dict(obsVersion=VERSION,representation=s['representation']),s)[1]==4
    s['registry']['capacities']['effects']+=1
    with pytest.raises(ValueError,match='fingerprint'):MinimalEventsEncoder(s)


def test_no_implicit_v4_policy_and_wrong_runtime_rejected():
    from gymnasium import spaces
    e=MinimalEventsEncoder(create_schema('minimal_events_onehot'))
    with pytest.raises(ValueError,match='explicit'):
        CandidatePolicy(e.space,spaces.Discrete(3),lambda _:3e-4)
    class Bridge:
        snapshot_schema=4
        hello={'data':{'dataFingerprint':'wrong'}}
    with pytest.raises(ValueError,match='snapshot mismatch'):e.validate_bridge(Bridge())
    d=snapshot();d['progress']['stageId']=120101
    with pytest.raises(ValueError,match='scope'):e.encode(d)


def test_set_order_is_not_counted_as_distinguishable():
    from Verify.verify_minimal_events import coverage
    e=MinimalEventsEncoder(create_schema('minimal_events_onehot'));d=snapshot()
    a=effect();b=effect();b['value']=200
    d['semantic']['candidates'][0]['effects']=[a,b]
    d['semantic']['candidates'][1]['effects']=[b,a]
    result=coverage([d],[e])
    assert result['phases']['StatChoice']['allSameEncoding']==1


def test_training_template_cannot_bypass_gate():
    from level_challenge.trainer import verify_training
    from pathlib import Path
    with pytest.raises(ValueError,match='not training-ready'):
        verify_training(dict(obsVersion=VERSION,representation='minimal_events_onehot'),Path('unused'),Path('unused'))
