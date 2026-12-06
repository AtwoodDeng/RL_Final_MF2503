from typing import Protocol
import numpy as np

class DraftPolicy(Protocol):
    def select_action(self,obs,mask,case,state): ...

class RandomLegalPolicy:
    def __init__(self,seed=0): self.rng=np.random.default_rng(seed)
    def select_action(self,obs,mask,case,state): return int(self.rng.choice(np.flatnonzero(mask)))

class FixedTemplatePolicy:
    def select_action(self,obs,mask,case,state):
        # Stable hero-ID order within each legal row, independent of candidate order.
        return min(np.flatnonzero(mask),key=lambda i:case.candidates[i].hero_id)

class PowerGreedyPolicy:
    def __init__(self,scores):
        if not scores: raise ValueError('Power baseline requires trusted external scores')
        self.scores=scores
    def select_action(self,obs,mask,case,state):
        return max(np.flatnonzero(mask),key=lambda i:self.scores[case.candidates[i].hero_id])

class LearnedPolicyAdapter:
    def __init__(self,model): self.model=model
    def select_action(self,obs,mask,case,state):
        action,_=self.model.predict(obs,deterministic=True,action_masks=mask)
        return int(action)
