import numpy as np
from gymnasium import spaces
from . import normalization as n
from .schema_minimal_events import validate_schema, KINDS
from .schema_v3 import HEROES, TARGET_TYPES
from .projection_minimal import attribute_level
from .projection_minimal_events import project


class MinimalEventsEncoder:
    def __init__(self,schema):
        validate_schema(schema)
        self.schema=schema;self.representation=schema['representation'];self.kmax=3
        self.embedding=self.representation.endswith('embedding')
        self.candidate_width=len(n.ACTIONS)+len(n.CATEGORIES)+len(n.DIRECTIONS)+len(TARGET_TYPES)+6+2+6
        self.context_width=len(n.PHASES)+6+len(n.DIRECTIONS)+len(TARGET_TYPES)+2+6
        self.effect_width=(1+len(KINDS)+len(n.SLOTS)+len(n.TIMINGS)+len(n.CONDITIONS)+3+6+2+
                           len(n.PROPERTIES)+4+3+sum(1+len(v) for v in n.CATEGORY_PARAMETERS.values())+
                           2*len(n.NUMERIC_PARAMETERS)+1+n.TAG_BITS)
        cap=schema['registry']['capacities']
        shapes=dict(context=(self.context_width,),candidates=(3,self.candidate_width),
                    effects=(3,cap['effects'],self.effect_width),banked=(cap['banked'],self.effect_width),mask=(3,))
        mapping={k:spaces.Box(-np.inf,np.inf,shape,np.float32) for k,shape in shapes.items()}
        mapping['mask']=spaces.Box(0,1,(3,),np.float32)
        if self.embedding:
            mapping['hero_tokens']=spaces.Box(0,12,(6,),np.int64)
            mapping['attribute_levels']=spaces.Box(0,np.inf,(6,1),np.float32)
        else:mapping['team']=spaces.Box(0,np.inf,(6,13),np.float32)
        self.space=spaces.Dict(mapping)

    def empty(self):return {k:np.zeros(v.shape,dtype=v.dtype) for k,v in self.space.spaces.items()}

    def validate_bridge(self,bridge):
        if bridge.snapshot_schema!=4 or bridge.hello['data']['dataFingerprint']!=self.schema['registry']['dataFingerprint']:
            raise ValueError('V4 encoder/runtime snapshot mismatch')

    def encode(self,data):
        stage=data.get('progress',{}).get('stageId')
        if stage is not None and stage not in self.schema['registry']['stageIds']:
            raise ValueError('Stage outside frozen V4 scope')
        p=project(data,self.schema['registry']);out=self.empty()
        for u in p['team']:
            i=u['slot'];token=HEROES.index(u['unitId'])+1;level=attribute_level(u['level'])
            if self.embedding:out['hero_tokens'][i]=token;out['attribute_levels'][i,0]=level
            else:out['team'][i,token-1]=1.;out['team'][i,12]=level
        out['context'][:]=p['context'];out['mask'][:len(p['mask'])]=p['mask']
        for i,rows in enumerate(p['effects']):
            if len(rows)>out['effects'].shape[1]:raise ValueError('Candidate effects capacity exceeded')
            # Validate illegal candidates too, but their data cannot affect pooling.
            if p['mask'][i]:
                out['candidates'][i]=p['candidates'][i]
                if rows:out['effects'][i,:len(rows)]=rows
        if len(p['banked'])>out['banked'].shape[0]:raise ValueError('Banked capacity exceeded')
        if p['banked']:out['banked'][:len(p['banked'])]=p['banked']
        if any(not np.isfinite(v).all() for v in out.values()):raise ValueError('Nonfinite encoded V4 value')
        return out

    def describe(self):
        return dict(representation=self.representation,shapes={k:list(v.shape) for k,v in self.space.spaces.items()},
                    rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                    effectWidth=self.effect_width,candidateWidth=self.candidate_width,contextWidth=self.context_width,
                    fingerprint=self.schema['fingerprint'])
