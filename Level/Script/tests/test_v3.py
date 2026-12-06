"""Constructed tests, not evidence of real-stage V3 coverage or learning."""
import copy
import numpy as np
import pytest
import torch
from test_events_v2 import decision, effect
from level_challenge.schema_v3 import create_schema,HEROES,FALLBACK_REASONS,encoder_for
from level_challenge.observation_minimal import MinimalEncoder
from level_challenge.projection_minimal import OutOfScope,attribute_level
from level_challenge.decision_router import DecisionRouter
from level_challenge.networks_minimal import MinimalCandidateNetwork

def public():
    d=decision();d['schemaVersion']=3
    d['semantic'].update(version='level_public_v3',visibilityVersion='public_events_v3')
    d['team']=[dict(copy.deepcopy(d['team'][0]),slot=i,unitId=hero,level=20) for i,hero in enumerate(HEROES[:6])]
    return d

def graph_schema():
    def field(source,scale='identity'):return dict(unit='test',scale=scale,source=source,kinds=['*'],required=True)
    return dict(capacities=dict(nodes=16,edges=16,groups=32),nodeKinds=['Property'],
                categories={'property':dict(values=['Attack','HpMax'],source='fixture',kinds=['Property'],required=True)},
                numericFields={'value':field('fixture')},edgeKinds=['reference'],edgeFields={'order':field('fixture')},
                groupFields={'count':field('fixture')},layers=3,capacityEvidence='constructed unit fixture only')

def graph():
    return dict(status='Complete',unsupported=[],nodes=[dict(kind='Property',categories={'property':'Attack'},values={'value':.1}),
                                                       dict(kind='Property',categories={'property':'HpMax'},values={'value':.2})],
                edges=[dict(source=0,target=1,kind='reference',values={'order':0})],
                groups=[dict(node=i%2,group=i,values={'count':1}) for i in range(12)])

def tensor(obs):return {k:torch.as_tensor(v[None]) for k,v in obs.items()}

@pytest.mark.parametrize('rep',['minimal_onehot','minimal_embedding'])
def test_minimal_shape_and_values(rep):
    e=MinimalEncoder(create_schema(rep));d=public();o=e.encode(d)
    assert e.space.contains(o)
    assert o['candidates'][0,3]==pytest.approx(.1)
    assert e.describe()['encodedScalars']==(189 if rep.endswith('onehot') else 165)
    changed=copy.deepcopy(d)
    changed['team'][0].update(hp=0,alive=False,entityId=99,equipment='ignored')
    changed['semantic']['successQueue']=[False]
    for k,v in e.encode(changed).items():np.testing.assert_array_equal(o[k],v)

@pytest.mark.parametrize('level,expected',[(19,19),(20,28),(21,29.4),(29,40.6),(30,54),(31,55.8),(39,70.2),(40,88)])
def test_level(level,expected):assert attribute_level(level)==pytest.approx(expected)

def test_percent_merge_and_failure():
    e=MinimalEncoder(create_schema('minimal_onehot'));d=public()
    d['semantic']['candidates'][0]['effects'] += [effect()]
    assert e.encode(d)['candidates'][0,3]==pytest.approx(.2)
    d['semantic']['candidates'][0]['effects'][1]['targets']=[1]
    with pytest.raises(OutOfScope,match='incompatible_modifiers'):e.encode(d)
    d=public();d['semantic']['candidates'][0]['effects'][0]['operation']=0
    with pytest.raises(OutOfScope,match='non_percent'):e.encode(d)
    d['semantic']['candidates'][1]['effects'][0]['property']='UNKNOWN'
    with pytest.raises(ValueError,match='Unsupported category'):e.encode(d)

def test_router_never_alters_core_mask_and_propagates_terminal():
    e=MinimalEncoder(create_schema('minimal_onehot','mixed',FALLBACK_REASONS));d=public()
    d['semantic']['candidates'][1]['rarity']=None
    class Bridge:
        def step(self,action):
            assert action==0
            return dict(type='terminal',data={'test':True})
    router=DecisionRouter(e)
    m,o=router.advance(dict(type='decision',decisionId=1,data=d),Bridge())
    assert m['type']=='terminal' and o is None and len(router.records)==1 and d['mask']==[True,True]

def test_invalid_later_skill_is_not_hidden_by_missing_rarity():
    d=public();d['semantic']['candidates'][0]['rarity']=None
    d['semantic']['candidates'][1]['effects'][0].update(kind='SkillTemplate',reference='',status='Valid')
    with pytest.raises(ValueError,match='Unresolved'):
        MinimalEncoder(create_schema('minimal_onehot','mixed',FALLBACK_REASONS)).encode(d)

def test_env_host_terminal_reward_and_no_controlled_reset(tmp_path):
    from level_challenge.env import LevelEnv
    enc=MinimalEncoder(create_schema('minimal_onehot','mixed',FALLBACK_REASONS))
    ordinary=public();outside=public();outside['semantic']['candidates'][0]['rarity']=None
    terminal=dict(type='terminal',data=dict(summary=dict(completed=True,timedOut=False,errors=[],winTeam=1)))
    class Bridge:
        def __init__(self,initial):self.initial=initial;self.steps=0
        def reset(self,*a,**kw):return dict(type='decision',data=self.initial)
        def step(self,action):
            self.steps+=1
            return dict(type='decision',data=outside) if self.steps==1 else terminal
        def close(self):pass
    env=LevelEnv(Bridge(ordinary),enc,[{'stageId':1}],[1],tmp_path)
    env.reset();obs,reward,done,truncated,_=env.step(0)
    assert reward==1 and done and not truncated and not obs['mask'].any()
    env=LevelEnv(Bridge(outside),enc,[{'stageId':1}],[1],tmp_path)
    with pytest.raises(ValueError,match='No controlled decision'):env.reset()

def test_schema_rejects_registry_reordering_as_feature_drift():
    from level_challenge.observation_v3 import MechanismEncoder
    g=graph_schema()
    g['numericFields']['other']=dict(g['numericFields']['value'],required=False)
    d=public();d['mechanisms']=graph()
    first=MechanismEncoder(create_schema('wide_mechanism',graph=g)).encode(d)
    g['numericFields']=dict(reversed(list(g['numericFields'].items())))
    second=MechanismEncoder(create_schema('wide_mechanism',graph=g)).encode(d)
    for key in first:np.testing.assert_array_equal(first[key],second[key])

@pytest.mark.parametrize('rep',['minimal_onehot','minimal_embedding'])
def test_minimal_network_permutation_and_gradient(rep):
    e=MinimalEncoder(create_schema(rep));x=tensor(e.encode(public()));model=MinimalCandidateNetwork(rep)
    a,v=model(x)
    y={k:t.clone() for k,t in x.items()};p=[1,0,2]
    for k in ('candidates','mask'):y[k]=y[k][:,p]
    b,w=model(y);torch.testing.assert_close(a[:,p],b);torch.testing.assert_close(v,w)
    (a.sum()+v.sum()).backward()
    if rep.endswith('embedding'):assert model.hero.weight.grad[1:7].abs().sum()>0

def test_wide_dimension_relation_and_permutations():
    from level_challenge.observation_v3 import MechanismEncoder
    from level_challenge.networks_v3 import MechanismCandidateNetwork
    s=create_schema('wide_mechanism',graph=graph_schema());e=MechanismEncoder(s);d=public();d['mechanisms']=graph()
    o=e.encode(d);assert e.space.contains(o)
    m=MechanismCandidateNetwork(s['graph']);x=tensor(o)
    encoded=m.encoded(x);assert sum(v.numel() for v in encoded.values())==1974
    a,v=m(x)
    changed=copy.deepcopy(d);g=changed['mechanisms'];g['nodes'].reverse()
    for edge in g['edges']:edge['source']=1-edge['source'];edge['target']=1-edge['target']
    for member in g['groups']:member['node']=1-member['node']
    b,w=m(tensor(e.encode(changed)));torch.testing.assert_close(a,b);torch.testing.assert_close(v,w)
    swapped=copy.deepcopy(d);swapped['semantic']['candidates'].reverse()
    for member in swapped['mechanisms']['groups']:
        if member['group'] in (7,8):member['group']=15-member['group']
    b,w=m(tensor(e.encode(swapped)));torch.testing.assert_close(a[:,[1,0,2]],b);torch.testing.assert_close(v,w)
    (a.sum()+v.sum()).backward()
    assert m.kind.weight.grad.abs().sum()>0 and m.edge.weight.grad.abs().sum()>0

def test_graph_missing_fields_overflow_and_no_false_complete():
    from level_challenge.observation_v3 import MechanismEncoder
    e=MechanismEncoder(create_schema('wide_mechanism',graph=graph_schema()));d=public();d['mechanisms']=graph()
    d['mechanisms']['nodes'][0]['values']={}
    with pytest.raises(ValueError,match='required'):e.encode(d)
    d['mechanisms']=graph();d['mechanisms']['status']='Incomplete'
    with pytest.raises(ValueError,match='Incomplete'):e.encode(d)

@pytest.mark.parametrize('rep',['minimal_onehot','minimal_embedding','wide_mechanism'])
def test_policy_save_load_and_mask(tmp_path,rep):
    from sb3_contrib import MaskablePPO
    from level_challenge.policy import CandidatePolicy
    import gymnasium as gym
    schema=create_schema(rep,graph=graph_schema() if rep=='wide_mechanism' else None)
    enc,_,contract=encoder_for(dict(obsVersion=schema['version'],representation=rep),schema)
    d=public();d['mechanisms']=graph();obs=enc.encode(d)
    class Env(gym.Env):
        observation_space=enc.space
        action_space=gym.spaces.Discrete(3)
        def reset(self,**kw):return obs,{}
        def step(self,a):return obs,1.,True,False,{}
        def action_masks(self):return obs['mask'].astype(bool)
    model=MaskablePPO(CandidatePolicy,Env(),n_steps=2,batch_size=2,n_epochs=1,
                      policy_kwargs=dict(network_version=schema['networkVersion'],representation=rep,graph_config=schema['graph']))
    model.learn(2)
    before=model.predict(obs,deterministic=True)[0]
    path=tmp_path/'model.zip';model.save(path);loaded=MaskablePPO.load(path)
    assert loaded.predict(obs,deterministic=True)[0]==before
    with pytest.raises(ValueError,match='mask mismatch'):loaded.predict(obs,action_masks=[False,True,False])
