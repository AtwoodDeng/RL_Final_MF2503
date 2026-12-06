import numpy as np
from gymnasium import spaces
from .schema_v3 import validate_schema, HEROES
from .projection_minimal import project_decision, attribute_level

class MinimalEncoder:
    def __init__(self, schema):
        validate_schema(schema)
        self.schema, self.kmax = schema, 3
        self.representation = schema['representation']
        if self.representation not in ('minimal_onehot','minimal_embedding'):
            raise ValueError('Not a minimal representation')
        mapping = dict(candidates=spaces.Box(-np.inf,np.inf,(3,36),np.float32),
                       mask=spaces.Box(0,1,(3,),np.float32))
        if self.representation == 'minimal_onehot':
            mapping['team'] = spaces.Box(0,np.inf,(6,13),np.float32)
        else:
            mapping.update(hero_tokens=spaces.Box(0,12,(6,),np.int64),
                           attribute_levels=spaces.Box(0,np.inf,(6,1),np.float32))
        self.space = spaces.Dict(mapping)

    def empty(self):
        return {k:np.zeros(v.shape,dtype=v.dtype) for k,v in self.space.spaces.items()}

    def encode(self, data):
        rows = project_decision(data)
        out = self.empty()
        for u in data['team']:
            i, token, level = u['slot'], HEROES.index(u['unitId'])+1, attribute_level(u['level'])
            if self.representation == 'minimal_onehot':
                out['team'][i,token-1]=1; out['team'][i,12]=level
            else:
                out['hero_tokens'][i]=token; out['attribute_levels'][i,0]=level
        out['candidates'][:len(rows)]=rows
        out['mask'][:len(rows)]=data['mask']
        if any(not np.isfinite(v).all() for v in out.values()):
            raise ValueError('Nonfinite float32 projection')
        return out

    def describe(self):
        return dict(representation=self.representation, shapes={k:list(v.shape) for k,v in self.space.spaces.items()},
                    dtypes={k:str(v.dtype) for k,v in self.space.spaces.items()},
                    rawScalars=189 if self.representation=='minimal_onehot' else 123,
                    encodedScalars=189 if self.representation=='minimal_onehot' else 165,
                    fingerprint=self.schema['fingerprint'])
