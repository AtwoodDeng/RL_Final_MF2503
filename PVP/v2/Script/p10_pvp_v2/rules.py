import numpy as np
from .schemas import InvalidDraftAction

class DraftRules:
    def __init__(self,catalog): self.catalog=catalog
    def validate_case(self,c):
        if len(c.candidates)!=12 or len({h.hero_id for h in c.candidates})!=12: raise ValueError('12 unique candidates required')
        if len(c.opponent_slots)!=6 or len({h.hero_id for h in c.opponent_slots})!=6: raise ValueError('6 unique opponents required')
        for h in c.candidates+c.opponent_slots: self.catalog.validate_hero(h)
        for kind in (1,2):
            if sum(self.catalog.chase_type(h.hero_id)==kind for h in c.candidates)<3: raise ValueError('Insufficient row candidates')
        for slot,h in enumerate(c.opponent_slots):
            if self.catalog.chase_type(h.hero_id)!=(1 if slot<3 else 2): raise ValueError('Opponent row mismatch')
    def action_mask(self,s):
        if s.draft_step>=6: return np.zeros(12,dtype=bool)
        kind=1 if s.draft_step<3 else 2
        return np.array([i not in s.selected_slots and self.catalog.chase_type(h.hero_id)==kind for i,h in enumerate(s.case.candidates)],dtype=bool)
    def apply(self,s,action):
        if not isinstance(action,(int,np.integer)) or not 0<=action<12 or not self.action_mask(s)[action]:
            raise InvalidDraftAction(f'Illegal draft action {action} at step {s.draft_step}')
        s.selected_slots[s.draft_step]=int(action); s.draft_step+=1
