import numpy as np
from gymnasium import spaces

class SlimObservationEncoder:
    scales=np.array([80,15,100,100,100,100],dtype=np.float32)
    def __init__(self,vocab): self.vocab=vocab
    def encode(self,state):
        out={}
        for prefix,heroes in [('candidate',state.case.candidates),('opponent',state.case.opponent_slots)]:
            out[prefix+'_hero_ids']=np.array([self.vocab.heroes[h.hero_id] for h in heroes],dtype=np.int64)
            out[prefix+'_equipment_ids']=np.array([[self.vocab.equipment[e.equipment_id] for e in h.equipment] for h in heroes],dtype=np.int64)
            out[prefix+'_numeric']=np.array([[h.level,h.star,*[e.enhance_level for e in h.equipment]] for h in heroes],dtype=np.float32)/self.scales
        out['selected_slots']=np.array(state.selected_slots,dtype=np.int64)
        out['draft_step']=np.array([state.draft_step],dtype=np.int64)
        return out
    def observation_space(self):
        d={}
        for prefix,n in [('candidate',12),('opponent',6)]:
            d[prefix+'_hero_ids']=spaces.Box(0,max(self.vocab.heroes.values()),(n,),dtype=np.int64)
            d[prefix+'_equipment_ids']=spaces.Box(0,max(self.vocab.equipment.values()),(n,4),dtype=np.int64)
            d[prefix+'_numeric']=spaces.Box(0,np.inf,(n,6),dtype=np.float32)
        d['selected_slots']=spaces.Box(-1,11,(6,),dtype=np.int64)
        d['draft_step']=spaces.Box(0,6,(1,),dtype=np.int64)
        return spaces.Dict(d)
