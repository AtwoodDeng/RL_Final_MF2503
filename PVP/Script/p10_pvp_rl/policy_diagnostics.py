"""Read-only policy probes: outputs, masking, equivariance and input sensitivity."""
import numpy as np
import torch
from .schemas import DraftState
from .rules import DraftRules
from .observation import SlimObservationEncoder


class GrowthPriorityPolicy:
    def select_action(self,obs,mask,case,state):
        return max(np.flatnonzero(mask),key=lambda i:(case.candidates[i].star,case.candidates[i].level,-case.candidates[i].hero_id))


def probe_policy(model,cases,catalog,vocab,output):
    encoder=SlimObservationEncoder(vocab); rules=DraftRules(catalog)
    observations=[]; masks=[]; labels=[]
    for case in cases:
        state=DraftState(case)
        for step in range(6):
            observations.append(encoder.encode(state)); masks.append(rules.action_mask(state))
            labels.append(dict(case_id=case.case_id,step=step))
            rules.apply(state,int(np.flatnonzero(masks[-1])[0]))
    obs={k:np.stack([x[k] for x in observations]) for k in observations[0]}
    masks=np.stack(masks)
    policy=model.policy
    policy.set_training_mode(False)
    def evaluate(values,mask=masks):
        tensor,_=policy.obs_to_tensor(values)
        with torch.no_grad():
            logits,value=policy.network(tensor)
            dist=policy.get_distribution(tensor,action_masks=mask)
            return logits.cpu().numpy(),value.flatten().cpu().numpy(),dist.distribution.probs.cpu().numpy()
    logits,values,probs=evaluate(obs)
    entropy=-(probs*np.log(np.maximum(probs,1e-30))).sum(1)
    legal_count=masks.sum(1)
    normalized=entropy/np.log(legal_count)
    summary=dict(states=len(masks),finite=bool(np.isfinite(logits).all() and np.isfinite(values).all() and np.isfinite(probs).all()),
                 illegal_probability_max=float(probs[~masks].max()),probability_sum_error=float(np.abs(probs.sum(1)-1).max()),
                 normalized_entropy_mean=float(normalized.mean()),normalized_entropy_min=float(normalized.min()),
                 top_probability_mean=float(probs.max(1).mean()),
                 value_mean=float(values.mean()),value_min=float(values.min()),value_max=float(values.max()),
                 value_outside_0_1_fraction=float(((values<0)|(values>1)).mean()))
    permutation=np.random.default_rng(30).permutation(12); inverse=np.argsort(permutation)
    changed={k:v.copy() for k,v in obs.items()}
    for key in changed:
        if key.startswith('candidate_'): changed[key]=changed[key][:,permutation]
    slots=changed['selected_slots']; changed['selected_slots']=np.where(slots<0,-1,inverse[slots.clip(min=0)])
    _,pv,pp=evaluate(changed,masks[:,permutation])
    summary['candidate_permutation_probability_error']=float(np.abs(pp-probs[:,permutation]).max())
    summary['candidate_permutation_value_error']=float(np.abs(pv-values).max())
    sensitivity={}; sensitivity_raw={}
    for name in ('candidate_level','candidate_star','candidate_equipment','opponent_account','opponent_position'):
        changed={k:v.copy() for k,v in obs.items()}
        targets=np.argmax(masks,axis=1)
        if name=='candidate_level':
            old=changed['candidate_numeric'][np.arange(len(masks)),targets,0]
            changed['candidate_numeric'][np.arange(len(masks)),targets,0]=np.where(old<30/80,40/80,20/80)
        elif name=='candidate_star':
            old=changed['candidate_numeric'][np.arange(len(masks)),targets,1]
            changed['candidate_numeric'][np.arange(len(masks)),targets,1]=np.where(old<3/15,5/15,0)
        elif name=='candidate_equipment':
            pool=[vocab.equipment[e] for e,r in sorted(catalog.equipment.items()) if r['slot']==1 and r['maxLevel']>=11 and r.get('validSet',True)]
            for i,target in enumerate(targets):
                old=changed['candidate_equipment_ids'][i,target,0]
                changed['candidate_equipment_ids'][i,target,0]=next(x for x in pool if x!=old)
        elif name=='opponent_account':
            for k in changed:
                if k.startswith('opponent_'): changed[k]=np.roll(changed[k],6,axis=0)
        else:
            for k in changed:
                if k.startswith('opponent_'): changed[k]=changed[k][:,[1,0,2,4,3,5]]
        _,cv,cp=evaluate(changed)
        tv=np.abs(cp-probs).sum(1)/2
        sensitivity[name]=dict(mean_total_variation=float(tv.mean()),max_total_variation=float(tv.max()),
                               argmax_change_fraction=float((cp.argmax(1)!=probs.argmax(1)).mean()),
                               value_mean_absolute_change=float(np.abs(cv-values).mean()))
        sensitivity_raw[name+'_probabilities']=cp
    summary['sensitivity']=sensitivity
    # Check a real differentiable path for actor and critic, without optimizing weights.
    tensor,_=policy.obs_to_tensor({k:v[:8] for k,v in obs.items()})
    for key in ('candidate_numeric','opponent_numeric'): tensor[key]=tensor[key].float().detach().requires_grad_(True)
    policy.zero_grad(set_to_none=True)
    dist=policy.get_distribution(tensor,action_masks=masks[:8])
    actions=torch.as_tensor(np.argmax(masks[:8],axis=1),device=model.device)
    loss=-dist.log_prob(actions).mean()+((policy.predict_values(tensor)-.5)**2).mean()
    loss.backward()
    grads=[p.grad for p in policy.network.parameters() if p.grad is not None]
    summary['gradient_finite']=bool(all(torch.isfinite(g).all() for g in grads))
    summary['gradient_norm']=float(torch.sqrt(sum((g*g).sum() for g in grads)))
    summary['candidate_numeric_gradient_norm']=float(tensor['candidate_numeric'].grad.norm())
    summary['opponent_numeric_gradient_norm']=float(tensor['opponent_numeric'].grad.norm())
    policy.zero_grad(set_to_none=True)
    np.savez_compressed(output,**obs,mask=masks,logits=logits,values=values,probabilities=probs,**sensitivity_raw)
    assert summary['finite'] and summary['gradient_finite']
    assert summary['illegal_probability_max']<1e-7
    assert summary['candidate_permutation_probability_error']<1e-5
    assert summary['candidate_permutation_value_error']<1e-5
    return summary
