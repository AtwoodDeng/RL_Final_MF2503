"""Constructed graph contracts, not proof that real mechanisms are complete."""
import copy
import pytest
import torch
from test_v3 import graph_schema, graph, public, tensor
from level_challenge.schema_v3 import create_schema, validate_schema
from level_challenge.observation_v3 import MechanismEncoder
from level_challenge.networks_v3 import MechanismCandidateNetwork


def fixture():
    g=graph_schema()
    g['groupFields']={'rootInstanceCount':dict(unit='count',scale='identity',source='fixture',kinds=['*'],required=True)}
    s=create_schema('wide_mechanism',graph=g)
    d=public();d['mechanisms']=graph()
    for member in d['mechanisms']['groups']:member['values']={'rootInstanceCount':1}
    return s,d


def test_instance_pool_version_shape_and_exact_statistics():
    s,d=fixture();validate_schema(s)
    assert s['networkVersion']=='mechanism_candidate_v3_instances'
    encoder=MechanismEncoder(s);net=MechanismCandidateNetwork(s['graph'])
    obs=tensor(encoder.encode(d));captured=[]
    hook=net.pool[0].register_forward_pre_hook(lambda module,args:captured.append(args[0].detach().clone()))
    groups=net.groups(obs);hook.remove()
    assert groups.shape==(1,12,128) and net.pool[0].in_features==130
    torch.testing.assert_close(captured[0][0,-2:],torch.log1p(torch.tensor([1.,1.])))
    d['mechanisms']['groups'][0]['values']['rootInstanceCount']=3
    captured=[]
    hook=net.pool[0].register_forward_pre_hook(lambda module,args:captured.append(args[0].detach().clone()))
    changed=net.groups(tensor(encoder.encode(d)));hook.remove()
    torch.testing.assert_close(captured[0][0,-2:],torch.log1p(torch.tensor([1.,3.])))
    assert not torch.allclose(groups[:,0],changed[:,0])
    assert sum(v.numel() for v in net.encoded(obs).values())==1974
    changed.sum().backward()
    assert net.pool[0].weight.grad.abs().sum()>0


@pytest.mark.parametrize('value',[-1,.5,True,float('nan'),None])
def test_invalid_instance_count_rejected(value):
    s,d=fixture();d['mechanisms']['groups'][0]['values']['rootInstanceCount']=value
    with pytest.raises(ValueError):MechanismEncoder(s).encode(d)


def test_duplicate_group_and_scaled_counts_rejected():
    s,d=fixture();d['mechanisms']['groups'].append(copy.deepcopy(d['mechanisms']['groups'][0]))
    with pytest.raises(ValueError,match='Duplicate'):MechanismEncoder(s).encode(d)
    g=copy.deepcopy(s['graph']);g['groupFields']['rootInstanceCount']['scale']='signed_log'
    with pytest.raises(ValueError,match='identity'):create_schema('wide_mechanism',graph=g)


def test_instance_network_save_reload_and_old_version_rejected(tmp_path):
    import gymnasium as gym
    from level_challenge.policy import CandidatePolicy
    s,d=fixture();encoder=MechanismEncoder(s);obs=tensor(encoder.encode(d))
    kwargs=dict(observation_space=encoder.space,action_space=gym.spaces.Discrete(3),lr_schedule=lambda _:3e-4,
                representation='wide_mechanism',graph_config=s['graph'])
    policy=CandidatePolicy(network_version=s['networkVersion'],**kwargs)
    before=policy.network(obs)
    path=tmp_path/'policy.pt';policy.save(path)
    restored=CandidatePolicy.load(path)
    after=restored.network(obs)
    for first,second in zip(before,after):torch.testing.assert_close(first,second)
    with pytest.raises(ValueError,match='version/group'):
        CandidatePolicy(network_version='mechanism_candidate_v3',**kwargs)


def test_empty_groups_zero_and_node_permutation():
    s,d=fixture();encoder=MechanismEncoder(s);net=MechanismCandidateNetwork(s['graph'])
    before=net(tensor(encoder.encode(d)))
    g=d['mechanisms'];g['nodes'].reverse()
    for edge in g['edges']:edge['source']=1-edge['source'];edge['target']=1-edge['target']
    for member in g['groups']:member['node']=1-member['node']
    after=net(tensor(encoder.encode(d)))
    for first,second in zip(before,after):torch.testing.assert_close(first,second)
    g['groups']=[]
    assert torch.count_nonzero(net.groups(tensor(encoder.encode(d))))==0
