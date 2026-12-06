"""Published nine-metric skill values. Retired twelve-metric inputs are rejected."""
from pathlib import Path
import numpy as np
from .config import REPO, digest, read_json, file_hash
from .observation_gains import GainEncoder, METRICS, WIDTH

VERSION = 'level_minimal_events_skill_value_v11'
NETWORK = 'minimal_events_extra_candidate_v11'
DATABASE_ROOT = REPO/'Analysis/Data/Latest'
SCOPES = ('self','team')
CHANNELS = tuple(f'{s}.{m}' for s in SCOPES for m in METRICS)
TAIL = 10
MASK = 'mask_when_reference_present_v1'

def switch(value=None):
    value=dict(value or {})
    if set(value)-{'enabled','reference','mode','propertyEffects'}:
        raise ValueError('Unknown skillDamageInput option')
    result=dict(enabled=False,reference=None,mode='benchmark',propertyEffects=MASK)
    result.update(value)
    if type(result['enabled']) is not bool or result['mode'] not in ('strict','benchmark'):
        raise ValueError('Invalid skillDamageInput switch/mode')
    if result['enabled'] and result['propertyEffects']!=MASK:
        raise ValueError('Nine-metric skill values require property-channel masking')
    return result

def resolve_library_path(explicit=None):
    if explicit:
        path=Path(explicit)
        path=path if path.is_absolute() else REPO/path
        if not path.is_file():raise ValueError(f'Skill-value library not found: {path}')
        return path.resolve()
    pointer=read_json(DATABASE_ROOT/'database_manifest.json')
    manifest_path=DATABASE_ROOT/pointer['publishedManifest']
    if file_hash(manifest_path)!=pointer['manifestSha256']:
        raise ValueError('Published manifest fingerprint mismatch')
    manifest=read_json(manifest_path)
    path=manifest_path.parent/'skill_references.json'
    if manifest.get('published') is not True or file_hash(path)!=manifest['files']['skill_references.json']:
        raise ValueError('Published skill-value fingerprint mismatch')
    return path.resolve()

class SkillValueEncoder(GainEncoder):
    def __init__(self,base,library_path,property_effects=MASK,mode='benchmark'):
        if property_effects!=MASK:raise ValueError('Nine-metric values require property-channel masking')
        self.library_path=Path(library_path)
        library=read_json(self.library_path)
        if library.get('version')!='skill_gain_reference_v4':
            raise ValueError('Retired skill-value format: published nine-metric library required')
        super().__init__(base,library,mode)
        self.coverage=dict(source=str(self.library_path),records=len(library['records']),observations=0,
                           legalCandidates=0,referencedCandidates=0,nonzeroValueCandidates=0,byCategory={})
        self.schema.update(version=VERSION,networkVersion=NETWORK)
        self.schema['skillDamageInput'].update(libraryFingerprint=file_hash(self.library_path),libraryVersion=library['version'])
        self.schema['fingerprint']=digest({k:v for k,v in self.schema.items() if k!='fingerprint'})

    def encode(self,data):
        obs=super().encode(data)
        self.coverage['observations']+=1
        for raw in data.get('candidates',[]):
            i=raw['candidateIndex']
            if not obs['mask'][i]:continue
            category=data['semantic']['candidates'][i]['category']
            row=self.coverage['byCategory'].setdefault(category,dict(legal=0,hits=0))
            row['legal']+=1;self.coverage['legalCandidates']+=1
            block=obs['skill_reference'][i,:72].reshape(18,4)
            if np.any(block[:,2:]):
                row['hits']+=1;self.coverage['referencedCandidates']+=1
                self.coverage['nonzeroValueCandidates']+=int(np.any(block[:,:2]))
        return obs

def attach_skill_value(result,config):
    options=switch(config.get('skillDamageInput'))
    if not options['enabled']:return result
    base,snapshot,contract=result
    if snapshot!=4:raise ValueError('Skill value requires V4 snapshots')
    encoder=SkillValueEncoder(base,resolve_library_path(options['reference']),options['propertyEffects'],options['mode'])
    contract=dict(contract,obsVersion=VERSION,networkVersion=NETWORK,schemaFingerprint=encoder.schema['fingerprint'],
                  skillDamageInput=encoder.schema['skillDamageInput'])
    contract['representationFingerprint']=digest({k:v for k,v in contract.items() if k!='representationFingerprint'})
    return encoder,snapshot,contract
