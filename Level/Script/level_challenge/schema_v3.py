"""Explicit V3 representation contracts. No runtime fitting of identity vocabularies."""
import copy
from .config import digest
from . import normalization as n

HEROES = ['1011001','1011002','1011003','1011004','1011005','1011006','1011007',
          '1012001','1012002','1012003','1013001','1013002']
REPRESENTATIONS = ('minimal_onehot', 'minimal_embedding', 'wide_mechanism')
VISIBILITY = 'public_events_v3'
MINIMAL = 'level_minimal_v3'
WIDE = 'level_mechanism_v3'
TARGET_TYPES = sorted(['None:0','Hero:0'] + [f'Camp:{i}' for i in range(11,16)] + ['Job:1','Job:5','Job:6'])
FALLBACK_REASONS = ['scout_state', 'missing_real_rarity', 'non_percent_property',
                    'unsupported_property', 'incompatible_modifiers', 'non_property_effect']

def create_schema(representation, routing_mode='strict', fallback_reasons=(), graph=None):
    if representation not in REPRESENTATIONS:
        raise ValueError('Unknown V3 representation')
    if routing_mode not in ('strict','mixed') or (representation == 'wide_mechanism' and routing_mode != 'strict'):
        raise ValueError('Invalid V3 routing mode')
    reasons = sorted(set(fallback_reasons))
    if set(reasons)-set(FALLBACK_REASONS) or (routing_mode == 'strict' and reasons):
        raise ValueError('Invalid fallback reasons')
    wide = representation == 'wide_mechanism'
    if wide and not graph:
        raise ValueError('Wide schema requires audited graph fields and capacities')
    if not wide and graph is not None:
        raise ValueError('Minimal schema cannot include graph features')
    s = dict(version=WIDE if wide else MINIMAL, representation=representation, snapshotSchema=3,
             visibilityVersion=VISIBILITY, effectSchemaVersion='mechanism_graph_v3' if wide else 'percent_projection_v3',
             networkVersion=('mechanism_candidate_v3_instances' if 'rootInstanceCount' in graph['groupFields']
                             else 'mechanism_candidate_v3') if wide else 'minimal_candidate_v3',
             heroes=HEROES[:], properties=n.PROPERTIES[:], unitProperties=n.UNIT_PROPERTIES[:],
             targetTypes=TARGET_TYPES[:], heroEmbedding=8, candidates=3, roster=6,
             attributeLevelRule='breakthrough_step_0p4_v1', attributeLevelNormalization='identity',
             projectionVersion='direct_unit_pct_v1', routingMode=routing_mode,
             fallbackPolicy='first_legal_v1' if routing_mode == 'mixed' else None,
             fallbackReasons=reasons, maxHostSteps=10000, equipmentFeatures=False,
             graph=copy.deepcopy(graph))
    if wide:
        from .normalization_v3 import validate_graph_schema
        validate_graph_schema(s['graph'])
    s['fingerprint'] = digest(s)
    return s

def validate_schema(schema):
    if schema.get('fingerprint') != digest({k:v for k,v in schema.items() if k != 'fingerprint'}):
        raise ValueError('V3 schema fingerprint mismatch')
    rebuilt = create_schema(schema['representation'], schema['routingMode'], schema['fallbackReasons'], schema['graph'])
    if rebuilt != schema:
        raise ValueError('V3 schema definition mismatch')

def encoder_for(config, schema):
    validate_schema(schema)
    if config.get('obsVersion') != schema['version'] or config.get('representation') != schema['representation']:
        raise ValueError('Explicit V3 version/representation mismatch')
    if schema['version'] == MINIMAL:
        from .observation_minimal import MinimalEncoder
        encoder = MinimalEncoder(schema)
    else:
        from .observation_v3 import MechanismEncoder
        encoder = MechanismEncoder(schema)
    contract = dict(obsVersion=schema['version'], representation=schema['representation'],
                    actionVersion='candidate_index_events_v2', visibilityVersion=VISIBILITY,
                    effectSchemaVersion=schema['effectSchemaVersion'], networkVersion=schema['networkVersion'],
                    schemaFingerprint=schema['fingerprint'], routingMode=schema['routingMode'])
    contract['representationFingerprint'] = digest({**contract, 'description':encoder.describe()})
    return encoder, 3, contract
