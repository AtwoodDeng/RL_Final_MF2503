"""Read-only checks for the compressed observation model."""
import numpy as np
import torch
from .schemas import DraftState
from .rules import DraftRules
from .observation import SlimObservationEncoder

class GrowthPriorityPolicy:
    def select_action(self,obs,mask,case,state):
        return max(np.flatnonzero(mask),key=lambda i:(case.candidates[i].star,case.candidates[i].level,-case.candidates[i].hero_id))

def probe_policy(model,cases,catalog,vocab,output):
    encoder=SlimObservationEncoder(vocab,catalog);rules=DraftRules(catalog)
    observations=[];masks=[]
    for case in cases:
        state=DraftState(case)
        for _ in range(6):
            observations.append(encoder.encode(state));masks.append(rules.action_mask(state))
            rules.apply(state,int(np.flatnonzero(masks[-1])[0]))
    obs={k:np.stack([o[k] for o in observations]) for k in observations[0]};mask=np.stack(masks)
    policy=model.policy;policy.set_training_mode(False)
    def evaluate(data,m=mask):
        tensor,_=policy.obs_to_tensor(data)
        with torch.no_grad():
            values=policy.predict_values(tensor).flatten().cpu().numpy()
            probs=policy.get_distribution(tensor,action_masks=m).distribution.probs.cpu().numpy()
        return values,probs
    values,probs=evaluate(obs)
    entropy=-(probs*np.log(np.maximum(probs,1e-30))).sum(1)
    denominator=np.log(mask.sum(1));entropy=np.divide(entropy,denominator,out=np.ones_like(entropy),where=denominator>0)
    permutation=np.random.default_rng(30).permutation(12);inverse=np.argsort(permutation)
    changed={k:(v[:,permutation].copy() if k.startswith('candidate_') else v.copy()) for k,v in obs.items()}
    slots=changed['selected_slots'];changed['selected_slots']=np.where(slots<0,-1,inverse[slots.clip(min=0)])
    pv,pp=evaluate(changed,mask[:,permutation])
    result=dict(states=len(mask),finite=bool(np.isfinite(values).all() and np.isfinite(probs).all()),
        illegal_probability_max=float(probs[~mask].max()),normalized_entropy_mean=float(entropy.mean()),
        value_mean=float(values.mean()),value_min=float(values.min()),value_max=float(values.max()),
        permutation_probability_error=float(abs(pp-probs[:,permutation]).max()),
        permutation_value_error=float(abs(pv-values).max()),
        state_dimension=sum(int(np.prod(v.shape[1:])) for v in obs.values()),
        network_parameters=sum(p.numel() for p in policy.network.parameters()))
    sensitivities={}
    for name in ('opponent_account','opponent_position','candidate_identity','candidate_stats'):
        changed={k:v.copy() for k,v in obs.items()}
        if name=='opponent_account':
            for k in changed:
                if k.startswith('opponent_'):changed[k]=np.roll(changed[k],6,axis=0)
        elif name=='opponent_position':
            for k in changed:
                if k.startswith('opponent_'):changed[k]=changed[k][:,[1,0,2,4,3,5]]
        elif name=='candidate_identity':changed['candidate_hero_ids']=np.roll(changed['candidate_hero_ids'],1,axis=1)
        else:changed['candidate_numeric'][:,:,:8]=np.roll(changed['candidate_numeric'][:,:,:8],1,axis=1)
        cv,cp=evaluate(changed)
        sensitivities[name]=dict(mean_total_variation=float((abs(cp-probs).sum(1)/2).mean()),
            argmax_change_fraction=float((cp.argmax(1)!=probs.argmax(1)).mean()))
    result['sensitivity']=sensitivities
    tensor,_=policy.obs_to_tensor({k:v[:8] for k,v in obs.items()})
    policy.zero_grad(set_to_none=True)
    d=policy.get_distribution(tensor,action_masks=mask[:8])
    loss=-d.log_prob(torch.as_tensor(mask[:8].argmax(1),device=model.device)).mean()+policy.predict_values(tensor).square().mean()
    loss.backward()
    grads=[p.grad for p in policy.network.parameters() if p.grad is not None]
    result['gradient_finite']=bool(all(torch.isfinite(g).all() for g in grads))
    result['identity_gradient_norm']=float(policy.network.encoder.hero.weight.grad.norm())
    policy.zero_grad(set_to_none=True)
    np.savez_compressed(output,**obs,mask=mask,values=values,probabilities=probs)
    assert result['finite'] and result['gradient_finite'] and result['illegal_probability_max']==0
    assert result['permutation_probability_error']<1e-5 and result['permutation_value_error']<1e-5
    return result
