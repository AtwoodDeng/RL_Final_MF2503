import numpy as np
from gymnasium import spaces

class SlimObservationEncoder:
    def __init__(self,vocab,catalog):
        from .stat_projection import StatProjection
        self.vocab=vocab;self.projection=StatProjection(catalog.calculator,catalog.projection)
    def encode(self,state):
        out={}
        for prefix,heroes in [('candidate',state.case.candidates),('opponent',state.case.opponent_slots)]:
            out[prefix+'_hero_ids']=np.array([self.vocab.heroes[h.hero_id] for h in heroes],dtype=np.int64)
            out[prefix+'_numeric']=np.concatenate([self.projection.encode(heroes),np.array([[h.star/5.] for h in heroes],dtype=np.float32)],axis=1)
        out['selected_slots']=np.array(state.selected_slots,dtype=np.int64)
        out['draft_step']=np.array([state.draft_step],dtype=np.int64)
        return out
    def observation_space(self):
        d={}
        for prefix,n in [('candidate',12),('opponent',6)]:
            d[prefix+'_hero_ids']=spaces.Box(0,max(self.vocab.heroes.values()),(n,),dtype=np.int64)
            d[prefix+'_numeric']=spaces.Box(-np.inf,np.inf,(n,9),dtype=np.float32)
        d['selected_slots']=spaces.Box(-1,11,(6,),dtype=np.int64)
        d['draft_step']=spaces.Box(0,6,(1,),dtype=np.int64)
        return spaces.Dict(d)
