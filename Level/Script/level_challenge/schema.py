"""Freeze the entire event union once. Limits are explicit supported bounds, never inferred from test data."""
from .config import digest
from . import normalization as n

LIMITS = ("candidates", "effects", "persistent", "banked")

def create_schema(heroes, skills, references, capacities, capacity_evidence, target_types=(), selections=()):
    if set(capacities) != set(LIMITS) or any(type(v) is not int or v < 1 for v in capacities.values()):
        raise ValueError("Explicit positive capacities for all four event domains required")
    if not capacity_evidence or set(capacity_evidence) != {"Stat", "Combo", "Adventure", "Scout"} or any(not v for v in capacity_evidence.values()):
        raise ValueError("Capacity evidence for four events required")
    vocab = {"heroes": sorted(set(heroes)), "skills": sorted(set(skills)), "references": sorted(set(references)), "selections":sorted(set(selections))}
    if any(not isinstance(k, str) or "AutoGen" in k for values in vocab.values() for k in values):
        raise ValueError("Vocabulary must use stable semantic references")
    schema = dict(version=n.VERSION, visibilityVersion=n.VISIBILITY, effectSchemaVersion=n.EFFECT_VERSION,
                  capacities=dict(capacities), capacityEvidence=capacity_evidence, **vocab,
                  properties=n.PROPERTIES, unitProperties=n.UNIT_PROPERTIES, phases=n.PHASES,
                  parameters=n.PARAMETERS, targetTypes=sorted(set(["None:0", "Hero:0", *target_types])),
                  parameterCategories=n.CATEGORY_PARAMETERS, numericParameters=n.NUMERIC_PARAMETERS, damageTagBits=n.TAG_BITS,
                  tokenConvention={"padding":0,"unknown":1,"effectNotApplicable":2},
                  categoricalFields={"actions":n.ACTIONS,"categories":n.CATEGORIES,"effectKinds":n.KINDS,
                                     "slots":n.SLOTS,"timings":n.TIMINGS,"conditions":n.CONDITIONS,
                                     "scopes":n.SCOPES,"targets":n.TARGETS,"directions":n.DIRECTIONS,
                                     "operations":list(range(6))},
                  normalization="signed_log1p_except_progress_probability_position_v1",
                  equipmentFeatures=False, embeddingWidths={"hero":8,"property":8,"operation":4})
    schema["fingerprint"] = digest(schema)
    return schema

def validate_schema(schema):
    if schema.get("fingerprint") != digest({k:v for k,v in schema.items() if k != "fingerprint"}):
        raise ValueError("Schema fingerprint mismatch")
    rebuilt = create_schema(schema["heroes"], schema["skills"], schema["references"], schema["capacities"], schema["capacityEvidence"], schema["targetTypes"], schema["selections"])
    if rebuilt != schema: raise ValueError("Schema definition/version mismatch")

def vocabulary_from_public_states(states):
    heroes, skills, refs = set(), set(), set()
    for state in states:
        for unit in state["team"]:
            heroes.add(unit["hero"]); skills.update(unit["skills"])
        for e in state["persistent"] + state["banked"] + [e for c in state["candidates"] for e in c["effects"]]:
            if e["reference"]: refs.add(e["reference"])
    return sorted(heroes), sorted(skills), sorted(refs)
