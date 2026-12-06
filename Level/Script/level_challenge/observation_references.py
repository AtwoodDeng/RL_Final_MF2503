"""Opt-in, independently versioned candidate benchmark branch for V4.

Strict mode masks any unverified transfer. Benchmark mode exposes historical
measurements, explicitly retaining scene/prerequisite mismatch indicators.
"""
import copy
import numpy as np
from gymnasium import spaces
from .config import digest, read_json
from .skill_references import VERSION as REFERENCE_VERSION, CHANNELS, QUALITY, WIDTH, reference_vector

VERSION = 'level_minimal_events_reference_v6'
NETWORK = 'minimal_events_reference_candidate_v6'
MASK, ADDITIVE = 'mask_when_reference_present_v1', 'additive_v1'


def input_config(value=None):
    value = dict(value or {})
    if set(value) - {'enabled', 'reference', 'mode', 'propertyEffects'}:
        raise ValueError('Unknown skillDamageInput option')
    result = dict(enabled=False, mode='strict', reference=None, propertyEffects=MASK)
    result.update(value)
    if type(result['enabled']) is not bool or result['mode'] not in ('strict', 'benchmark'):
        raise ValueError('Invalid skill damage input switch/mode')
    if result['propertyEffects'] not in (MASK, ADDITIVE):
        raise ValueError('Invalid skill damage propertyEffects mode')
    return result


class ReferenceEncoder:
    def __init__(self, base, library, mode, property_effects=MASK):
        if library.get('version') != REFERENCE_VERSION or library.get('fingerprint') != digest({k:v for k,v in library.items() if k != 'fingerprint'}):
            raise ValueError('Reference schema/fingerprint mismatch')
        if library.get('width') != WIDTH or library.get('channels') != list(CHANNELS) or library.get('qualityFields') != list(QUALITY):
            raise ValueError('Reference channel order mismatch')
        if mode not in ('strict', 'benchmark'): raise ValueError('Unknown reference match mode')
        if property_effects not in (MASK, ADDITIVE): raise ValueError('Unknown property effect mode')
        self.base, self.mode, self.property_effects = base, mode, property_effects
        self.representation, self.kmax = base.representation, base.kmax
        self.library = copy.deepcopy(library)
        self.records = {r['card']:r for r in self.library['records']}
        if len(self.records) != len(self.library['records']): raise ValueError('Duplicate reference card')
        for record in self.records.values():
            if record['pairedN'] < 10: raise ValueError('Incomplete paired reference')
            reference_vector(record, compatible=True)  # Validate even if currently unreachable.
        self.schema = dict(copy.deepcopy(base.schema), version=VERSION, networkVersion=NETWORK,
                           skillDamageInput=dict(enabled=True, mode=mode, width=WIDTH,
                                                 propertyEffects=property_effects,
                                                 referenceFingerprint=library['fingerprint']))
        self.schema['fingerprint'] = digest({k:v for k,v in self.schema.items() if k != 'fingerprint'})
        self.space = spaces.Dict(dict(base.space.spaces,
            skill_reference=spaces.Box(-np.inf, np.inf, (self.kmax, WIDTH), np.float32)))
        self.runtime_fingerprint = None

    def validate_bridge(self, bridge):
        self.base.validate_bridge(bridge)
        self.runtime_fingerprint = getattr(bridge, 'runtime_fingerprint', None)

    def empty(self):
        return {k:np.zeros(s.shape, dtype=s.dtype) for k,s in self.space.spaces.items()}

    def encode(self, data):
        obs = self.base.encode(data)
        values = np.zeros((self.kmax, WIDTH), np.float32)
        selected = set(data.get('selectedSkills', []))
        for raw in data.get('candidates', []):
            i = raw['candidateIndex']
            if not 0 <= i < self.kmax: raise ValueError('Reference candidate index out of bounds')
            if not obs['mask'][i]: continue
            record = self.records.get(raw.get('rawCardKey'))
            if not record: continue
            subject = record.get('subject')
            if not subject or str(raw.get('target')) != str(subject['unitId']): continue
            target = next((u for u in data['team'] if str(u['unitId']) == str(subject['unitId']) and u.get('alive')), None)
            if target is None: continue
            prerequisite = record['parent'] == 'base' or record['parent'] in selected
            strict = (bool(record.get('runtimeClosureVerified')) and self.runtime_fingerprint is not None
                      and record.get('runtimeFingerprint') == self.runtime_fingerprint
                      and record.get('dataFingerprint') == self.base.schema['registry']['dataFingerprint']
                      and record.get('liveContextFingerprint') == public_context_fingerprint(data)
                      and prerequisite and all(target.get(k) == subject[k] for k in ('level','star')))
            if self.mode == 'strict' and not strict: continue
            vector = reference_vector(record, compatible=True)
            vector[72 + QUALITY.index('sceneMatch')] = float(strict)
            vector[72 + QUALITY.index('prerequisiteMatch')] = float(prerequisite)
            values[i] = vector
            # Replace this candidate's property channel only when a measured
            # reference is actually supplied. Keep Core snapshots untouched and
            # zero the whole row (including presence) so pooling cannot leak it.
            # Additive mode keeps the real property row and only adds the prior.
            if self.property_effects == MASK and any(vector[channel * 6 + 3] for channel in range(len(CHANNELS))):
                for j, effect in enumerate(data['semantic']['candidates'][i]['effects']):
                    if effect['kind'] == 'PropertyModify':
                        obs['effects'][i, j] = 0.
        obs['skill_reference'] = values
        return obs

    def describe(self):
        result = self.base.describe()
        result.update(shapes={k:list(v.shape) for k,v in self.space.spaces.items()},
                      rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                      fingerprint=self.schema['fingerprint'], skillDamageInput=self.schema['skillDamageInput'])
        return result


def public_context_fingerprint(data):
    # Only currently visible state; no seed, future rewards, monsters or outcomes.
    return digest(dict(team=data['team'], selectedSkills=sorted(data.get('selectedSkills', [])),
                       stageId=data.get('progress', {}).get('stageId')))


def attach_reference_input(result, config):
    options = input_config(config.get('skillDamageInput'))
    if not options['enabled']:
        return result
    # No explicit file means the single-switch loader (observation_skill_value)
    # owns this input; do not raise on the legacy path.
    if not options['reference']:
        return result
    base, snapshot, contract = result
    if snapshot != 4: raise ValueError('Skill damage input requires the V4 base encoder')
    library = read_json(options['reference'])
    if library.get('version') == 'skill_gain_reference_v4':
        from .observation_gains import GainEncoder
        encoder = GainEncoder(base, library, options['mode'])
    elif library.get('version') == 'skill_database_reference_v2':
        from .observation_database import DatabaseEncoder
        encoder = DatabaseEncoder(base, library, options['mode'])
    else:
        encoder = ReferenceEncoder(base, library, options['mode'], options['propertyEffects'])
    contract = dict(contract, obsVersion=encoder.schema['version'], networkVersion=encoder.schema['networkVersion'],
                    schemaFingerprint=encoder.schema['fingerprint'],
                    skillDamageInput=encoder.schema['skillDamageInput'])
    contract['representationFingerprint'] = digest({k:v for k,v in contract.items() if k != 'representationFingerprint'})
    return encoder, snapshot, contract
