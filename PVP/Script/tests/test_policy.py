import copy
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from p10_pvp_rl.policy import CandidateMaskablePolicy

def build(env):
    return MaskablePPO(CandidateMaskablePolicy,env,n_steps=12,batch_size=12,n_epochs=1,device='cpu',seed=1)

def test_distribution_gradients_and_reload(env,tmp_path):
    torch.set_num_threads(1); model=build(env); obs,_=env.reset(); tensor,_=model.policy.obs_to_tensor(obs); mask=env.action_masks()[None]
    actions,values,logp=model.policy(tensor,action_masks=mask)
    value2,logp2,entropy=model.policy.evaluate_actions(tensor,actions,action_masks=mask)
    assert torch.allclose(values,value2); assert torch.allclose(logp,logp2)
    probs=model.policy.get_distribution(tensor,action_masks=mask).distribution.probs
    assert torch.all(probs[0,~torch.tensor(mask[0])]==0)
    model.policy.optimizer.zero_grad(); (values.square().mean()-logp.mean()).backward()
    for name,p in model.policy.network.named_parameters(): assert p.grad is not None,name
    model.learn(12); path=tmp_path/'model.zip'; model.save(path)
    loaded=MaskablePPO.load(path,env=env)
    assert np.array_equal(model.predict(obs,action_masks=mask[0],deterministic=True)[0],loaded.predict(obs,action_masks=mask[0],deterministic=True)[0])
    assert loaded.policy.optimizer.state_dict()['state']

def test_candidate_permutation_equivariance(env):
    model=build(env); env.reset(); env.step(0)
    original=env.encoder.encode(env.state); tensor,_=model.policy.obs_to_tensor(original)
    permutation=np.array([11,2,5,0,7,1,10,3,9,6,4,8]); inverse=np.argsort(permutation)
    reordered=copy.deepcopy(original)
    for k in original:
        if k.startswith('candidate_'): reordered[k]=original[k][permutation]
    reordered['selected_slots']=np.array([inverse[i] if i>=0 else -1 for i in original['selected_slots']])
    other,_=model.policy.obs_to_tensor(reordered)
    logits,value=model.policy.network(tensor); logits2,value2=model.policy.network(other)
    assert torch.allclose(value,value2,atol=1e-6)
    assert torch.allclose(logits[:,permutation],logits2,atol=1e-6)
