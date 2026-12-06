"""Frozen, explicit four-event minimal contract. No identity vocabulary fitting."""
import copy
from . import normalization as n
from .config import digest, read_json
from .schema_v3 import HEROES, TARGET_TYPES
from pathlib import Path

VERSION = 'level_minimal_events_v4'
VISIBILITY = 'public_minimal_events_v4'
NETWORK = 'minimal_events_candidate_v4'
REPRESENTATIONS = ('minimal_events_onehot', 'minimal_events_embedding')
REGISTRY = Path(__file__).resolve().parents[1] / 'configs/minimal_events_registry.json'
KINDS = ['None', 'PropertyModify', 'SkillTemplate', 'SkillGrant', 'SkillOffer', 'TicketGain', 'FightInsert', 'Damage']


def create_schema(representation, registry=None):
    if representation not in REPRESENTATIONS:
        raise ValueError('Unknown minimal events representation')
    registry = copy.deepcopy(registry if registry is not None else read_json(REGISTRY))
    if registry.get('fingerprint') != digest({k:v for k,v in registry.items() if k != 'fingerprint'}):
        raise ValueError('Registry fingerprint mismatch')
    if registry.get('status') != 'STATIC_DIRECT_SCOPE_VERIFIED' or registry['properties'] != n.PROPERTIES:
        raise ValueError('Unverified minimal events registry')
    s = dict(version=VERSION, representation=representation, snapshotSchema=4,
             visibilityVersion=VISIBILITY, networkVersion=NETWORK,
             effectSchemaVersion='minimal_typed_effects_v4', routingMode='strict', graph=None,
             heroes=HEROES[:], properties=n.PROPERTIES[:], targetTypes=TARGET_TYPES[:],
             registry=registry, heroEmbedding=8, candidates=3, roster=6,
             attributeLevelRule='breakthrough_step_0p4_v1', normalization='signed_log1p_units_v1')
    s['fingerprint'] = digest(s)
    return s


def validate_schema(schema):
    if schema != create_schema(schema['representation'], schema['registry']):
        raise ValueError('Minimal events schema mismatch')


def encoder_for(config, schema):
    validate_schema(schema)
    if config.get('obsVersion') != VERSION or config.get('representation') != schema['representation']:
        raise ValueError('Explicit V4 representation required')
    from .observation_minimal_events import MinimalEventsEncoder
    encoder = MinimalEventsEncoder(schema)
    contract = {k:schema[k] for k in ('representation','visibilityVersion','networkVersion','effectSchemaVersion','routingMode')}
    contract.update(obsVersion=VERSION, actionVersion='candidate_index_events_v2',schemaFingerprint=schema['fingerprint'])
    contract['representationFingerprint'] = digest({**contract, 'description':encoder.describe()})
    return encoder, 4, contract
