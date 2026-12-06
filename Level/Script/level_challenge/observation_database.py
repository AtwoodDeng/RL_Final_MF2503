"""V2 database adapter: separate personal/team benchmarks and AND prerequisites.

Unpublished draft records are rejected. Benchmark mode is historical evidence,
never an assertion that dummy-scene gains predict the current level encounter.
"""
import copy
import math
import numpy as np
from gymnasium import spaces
from .config import digest
from .skill_references import channel_values
from .observation_references import public_context_fingerprint

VERSION = 'level_skill_database_reference_v7'
NETWORK = 'minimal_events_database_candidate_v7'
DATABASE_VERSION = 'skill_database_reference_v2'
METRICS = ('totalDps','physical','magic','holy','otherType','attack','ultimate','passive','dot','otherSource','effectiveHeal','armorGiven')
SCOPES = ('self','team')
WIDTH = len(SCOPES)*len(METRICS)*6+10


class DatabaseEncoder:
    database_version, version, network = DATABASE_VERSION, VERSION, NETWORK
    metrics, width = METRICS, WIDTH

    def metric_vector(self, record):
        return [value for scope in SCOPES for metric in self.metrics
                for value in channel_values(record['metrics'].get(scope,{}).get(metric))]

    def has_metrics(self, vector):
        return any(vector[j] for j in range(3,144,6))

    def __init__(self, base, library, mode):
        if mode not in ('strict','benchmark'): raise ValueError('Unknown database mode')
        if library.get('version') != self.database_version or library.get('fingerprint') != digest({k:v for k,v in library.items() if k!='fingerprint'}):
            raise ValueError('Database version/fingerprint mismatch')
        if library.get('published') is not True: raise ValueError('Unpublished skill database')
        self.base, self.mode, self.library = base, mode, copy.deepcopy(library)
        self.representation, self.kmax = base.representation, base.kmax
        self.runtime_fingerprint = None
        self.records = {}
        for r in self.library['records']:
            if r.get('referenceEligible') is not True or r.get('status') != 'verified':
                raise ValueError('Unverified database reference')
            if r['pairedN'] < 30 or r['pairedN'] != r['plannedN']:
                raise ValueError('Incomplete 10-lineup/3-seed reference')
            if len(r.get('lineupIds',[])) != 10 or len(set(r['lineupIds'])) != 10 or len(r.get('seeds',[])) != 3 or len(set(r['seeds'])) != 3:
                raise ValueError('Missing reference coverage evidence')
            if r['ownerKind'] not in ('hero','camp'): raise ValueError('Unsupported database owner')
            self.metric_vector(r)
            self.records.setdefault(r['card'],[]).append(r)
        self.schema = dict(copy.deepcopy(base.schema),version=self.version,networkVersion=self.network,
            skillDamageInput=dict(enabled=True,mode=mode,width=self.width,scopes=list(SCOPES),metrics=list(self.metrics),
                propertyEffects='mask_when_reference_present_v1',referenceFingerprint=library['fingerprint']))
        self.schema['fingerprint'] = digest({k:v for k,v in self.schema.items() if k!='fingerprint'})
        self.space = spaces.Dict(dict(base.space.spaces,skill_reference=spaces.Box(-np.inf,np.inf,(self.kmax,self.width),np.float32)))

    def validate_bridge(self, bridge):
        self.base.validate_bridge(bridge)
        self.runtime_fingerprint = getattr(bridge,'runtime_fingerprint',None)

    def empty(self): return {k:np.zeros(s.shape,dtype=s.dtype) for k,s in self.space.spaces.items()}

    def encode(self,data):
        obs=self.base.encode(data);values=np.zeros((self.kmax,self.width),np.float32)
        selected=set(data.get('selectedSkills',[]))
        for raw in data.get('candidates',[]):
            i=raw['candidateIndex']
            if not 0<=i<self.kmax: raise ValueError('Database candidate index out of bounds')
            if not obs['mask'][i]: continue
            candidates=[]
            for r in self.records.get(raw.get('rawCardKey'),[]):
                owner=r['ownerKind'];semantic=data['semantic']['candidates'][i]
                if owner=='camp':
                    if semantic['category']!='CampSkill': continue
                else:
                    if str(raw.get('target'))!=str(r['subject']['unitId']): continue
                    if not any(str(u['unitId'])==str(r['subject']['unitId']) and u.get('alive') for u in data['team']): continue
                if not set(r['prerequisites']).issubset(selected): continue
                strict=(r.get('runtimeClosureVerified') is True and self.runtime_fingerprint is not None
                        and r.get('runtimeFingerprint')==self.runtime_fingerprint
                        and r.get('tableFingerprint')==self.base.schema['registry']['dataFingerprint']
                        and r.get('liveContextFingerprint')==public_context_fingerprint(data))
                if self.mode=='strict' and not strict: continue
                benchmark_profile = self.library.get('defaultProfilesByCard', {}).get(
                    r['card'], self.library['defaultProfiles'].get(owner))
                if self.mode=='benchmark' and r['profile']!=benchmark_profile: continue
                candidates.append((r,strict))
            # Never choose an arbitrary row when several contexts could apply.
            if len(candidates)!=1: continue
            r,strict=candidates[0];vector=self.metric_vector(r)
            present=self.has_metrics(vector)
            if not present: continue
            vector.extend([math.log1p(r['pairedN']),0.,0.,float(strict),1.,0.,1.,0.,float(r['ownerKind']=='hero'),float(r['ownerKind']=='camp')])
            values[i]=vector
            for j,effect in enumerate(data['semantic']['candidates'][i]['effects']):
                if effect['kind']=='PropertyModify': obs['effects'][i,j]=0.
        obs['skill_reference']=values
        return obs

    def describe(self):
        result=self.base.describe()
        result.update(shapes={k:list(v.shape) for k,v in self.space.spaces.items()},
            rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
            fingerprint=self.schema['fingerprint'],skillDamageInput=self.schema['skillDamageInput'])
        return result
