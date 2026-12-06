"""Raw V3 graph observation; all learned compression lives in the policy."""
import numpy as np
from gymnasium import spaces
from . import normalization as n
from .observation import scaled
from .observation_v2 import hot, optional
from .projection_minimal import validate_public
from .schema_v3 import validate_schema, HEROES, TARGET_TYPES
from .normalization_v3 import fill_graph

class MechanismEncoder:
    def __init__(self,schema):
        validate_schema(schema)
        if schema['representation']!='wide_mechanism': raise ValueError('Not a mechanism schema')
        self.schema=schema; self.representation='wide_mechanism'; self.kmax=3
        g=schema['graph'];N,M,Q=(g['capacities'][x] for x in ('nodes','edges','groups'))
        C,F,P,G=(len(g[x]) for x in ('categories','numericFields','edgeFields','groupFields'))
        shapes={'team_base':(6,35),'context':(45,),'candidate_base':(3,44),'mask':(3,),
                'node_values':(N,F),'node_field_mask':(N,C+F),'node_mask':(N,),
                'edge_values':(M,P),'edge_mask':(M,),'group_values':(Q,G),'group_mask':(Q,)}
        mapping={k:spaces.Box(-np.inf,np.inf,shape,np.float32) for k,shape in shapes.items()}
        ints={'hero_tokens':((6,),12),'node_kind':((N,),len(g['nodeKinds'])),
              'node_categories':((N,C),max([len(v['values']) for v in g['categories'].values()]+[0])),
              'edge_index':((M,2),N-1),'edge_kind':((M,),len(g['edgeKinds'])),
              'group_nodes':((Q,),N-1),'group_ids':((Q,),11)}
        mapping.update({k:spaces.Box(0,high,shape,np.int64) for k,(shape,high) in ints.items()})
        self.space=spaces.Dict(mapping)

    def empty(self): return {k:np.zeros(v.shape,dtype=v.dtype) for k,v in self.space.spaces.items()}

    def encode(self,data):
        s=validate_public(data);out=self.empty()
        for u in data['team']:
            props=u['properties'];i=u['slot']
            if n.number(props['HpMax'])!=n.number(u['hpMax']): raise ValueError('HpMax source mismatch')
            if u['posRow'] not in ('Front','Mid'): raise ValueError('Invalid roster row')
            pos=n.number(u['posIndex'])
            if pos not in (1,2,3): raise ValueError('Invalid roster position')
            out['team_base'][i]=[1,float(n.boolean(u['alive']))]+[scaled(n.number(u[k])) for k in ('level','star','hp','hpMax')]+[float(u['posRow']=='Front'),pos/3]+[scaled(n.number(props[p])) for p in n.UNIT_PROPERTIES]
            out['hero_tokens'][i]=HEROES.index(u['unitId'])+1
        def target(item):
            kind=n.enum(item['targetKind'],n.TARGETS)
            v=n.number(item['targetType'])
            if v!=int(v):raise ValueError('Noninteger target')
            return hot(f'{kind}:{int(v) if kind in ("Camp","Job") else 0}',TARGET_TYPES)
        wave=n.number(data['progress']['waveIndex']);visible=n.boolean(s['totalWaveVisible'])
        total=data['progress'].get('totalWaves');exists=visible and total is not None
        total=n.number(total) if exists else 0;valid=exists and total>0
        ri,rl=n.number(s['roundIndex']),n.number(s['roundLimit'])
        if ri!=int(ri) or rl!=int(rl) or not 0<=ri<rl:raise ValueError('Invalid event round')
        resources=data['resources']
        if resources['status']!='Valid':raise ValueError('Missing resources')
        risk=s['riskProbability']
        if risk is not None and not 0<=n.number(risk)<=1:raise ValueError('Invalid risk probability')
        if s['eventPhase']=='ScoutDecision' and risk is None:raise ValueError('Missing Scout risk')
        out['context']=np.array(hot(s['eventPhase'],n.PHASES)+[scaled(wave),scaled(total),float(exists),wave/total if valid else 0,float(valid),scaled(ri),scaled(rl)]+[scaled(n.number(resources[k])) for k in n.RESOURCES]+hot(s['directionType'],n.DIRECTIONS)+hot(s['targetKind'],n.TARGETS)+target(s)+optional(s['directionRarity'])+[float(risk is not None),risk or 0.],dtype=np.float32)
        for i,c in enumerate(s['candidates']):
            targets=n.slots(c['targets'])
            out['candidate_base'][i]=[1.]+hot(c['actionKind'],n.ACTIONS)+hot(c['category'],n.CATEGORIES)+hot(c['targetKind'],n.TARGETS)+hot(c['directionType'],n.DIRECTIONS)+target(c)+[float(j in targets) for j in range(6)]+optional(c['rarity'])
        out['mask'][:len(data['mask'])]=data['mask']
        fill_graph(out,data['mechanisms'],self.schema['graph'])
        return out

    def describe(self):
        return dict(representation=self.representation,shapes={k:list(v.shape) for k,v in self.space.spaces.items()},
                    rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),encodedScalars=1974,
                    fingerprint=self.schema['fingerprint'],graph=self.schema['graph'])
