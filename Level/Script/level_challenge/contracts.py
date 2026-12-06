"""Explicit observation selection and checkpoint compatibility; no implicit v1/v2 migration."""
from . import OBS_VERSION, ACTION_VERSION
from .config import digest, read_json
from .normalization import VERSION, VISIBILITY, EFFECT_VERSION

EVENT_CHECKS = ["stat", "comboSixDirectionsAndRepeat", "combo32MixedJobs",
                "adventureLegacyAndExternalMasks", "adventureCacheIsolation",
                "adventureDeferredSettlement", "scoutBranchRiskMatrix", "scoutHiddenStatePairs",
                "mixedEventReplay"]

def encoder_for(config, schema):
    version = config.get("obsVersion", OBS_VERSION)
    if version == 'level_minimal_events_v4':
        from .schema_minimal_events import encoder_for as v4_encoder
        from .observation_skill_value import attach_skill_value
        from .observation_state import attach_state_input
        from .observation_progress import attach_progress_input
        # All active skill-value inputs use the published nine-metric contract.
        result = attach_skill_value(v4_encoder(config,schema),config)
        return attach_progress_input(attach_state_input(result,config),config)
    if config.get('skillDamageInput', {}).get('enabled'):
        raise ValueError('Skill damage input requires level_minimal_events_v4')
    if version in ('level_minimal_v3','level_mechanism_v3'):
        from .schema_v3 import encoder_for as v3_encoder
        return v3_encoder(config,schema)
    if version == OBS_VERSION:
        if config.get("representation", "A") != "A":
            raise ValueError("B1 requires explicit level_structured_v2")
        from .observation import ObservationEncoder
        return ObservationEncoder(schema), 1, {"obsVersion":OBS_VERSION,"actionVersion":ACTION_VERSION}
    if version != VERSION or "representation" not in config:
        raise ValueError("Explicit supported obsVersion and representation required")
    from .observation_v2 import StructuredEncoder
    encoder = StructuredEncoder(schema, config["representation"])
    contract = dict(obsVersion=VERSION, actionVersion="candidate_index_events_v2", visibilityVersion=VISIBILITY,
                    effectSchemaVersion=EFFECT_VERSION, representation=encoder.representation,
                    schemaFingerprint=schema["fingerprint"], networkVersion="structured_candidate_v1")
    contract["representationFingerprint"] = digest({**contract, "shapes":encoder.describe()["shapes"],
                                                    "embeddingWidths":encoder.describe()["embeddingWidths"]})
    return encoder, 2, contract

def verify_event_gate(path, contract, runtime, snapshot_hash):
    gate = read_json(path)
    contract = dict(contract)
    if contract.get('obsVersion') == VERSION:
        contract.setdefault('visibilityVersion',VISIBILITY)
        contract.setdefault('effectSchemaVersion',EFFECT_VERSION)
    expected = {"runtimeHash":runtime, "snapshotManifestHash":snapshot_hash,
                "schemaFingerprint":contract["schemaFingerprint"], "obsVersion":contract['obsVersion'],
                "visibilityVersion":contract['visibilityVersion'],"effectSchemaVersion":contract['effectSchemaVersion']}
    if contract['obsVersion'] in ('level_minimal_v3','level_mechanism_v3','level_minimal_events_v4','level_minimal_events_reference_v5','level_minimal_events_reference_v6','level_skill_database_reference_v7'):
        expected.update(representationFingerprint=contract['representationFingerprint'],routingMode=contract['routingMode'])
    if any(gate.get(k) != v for k,v in expected.items()):
        raise ValueError("Event verification does not match current runtime/data/schema")
    if any(gate.get("checks", {}).get(k, {}).get("status") != "PASS" or
           not gate["checks"][k].get("evidence") for k in EVENT_CHECKS):
        raise ValueError("Four-event engineering verification incomplete")
    return gate
