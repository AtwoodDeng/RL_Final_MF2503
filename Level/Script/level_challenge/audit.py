import json
from pathlib import Path
from .config import digest, write_json
from .observation import fit_schema, ObservationEncoder

def config_identity(config):
    return digest({key:value for key,value in config.items() if key not in ("seed", "waveSeed", "name")})

def analyze(experiment, results, config, harness_hash, snapshot_hash, seeds, runtime_hash, frozen_schema=None):
    decisions = []
    for path in (experiment.path / "raw").glob("*/protocol.ndjson"):
        for line in path.read_text(encoding="utf-8").splitlines():
            message = json.loads(line)
            if message["type"] == "decision":
                decisions.append(message["data"])
    v3 = bool(frozen_schema) and frozen_schema.get('snapshotSchema') in (3,4)
    v2 = bool(frozen_schema) or any(d.get("schemaVersion") == 2 for d in decisions)
    schema = frozen_schema if v2 else fit_schema(decisions) if decisions else None
    errors = []
    if schema:
        if v3:
            from .contracts import encoder_for
            encoder,_,contract=encoder_for(dict(obsVersion=schema['version'],representation=schema['representation']),schema)
        elif v2:
            from .observation_v2 import StructuredEncoder
            encoder = StructuredEncoder(schema)
        else: encoder = ObservationEncoder(schema)
        for index, decision in enumerate(decisions):
            try:
                from .decision_router import DecisionRouter
                DecisionRouter(encoder).classify(decision)
            except (ValueError, KeyError, TypeError) as exc:
                errors.append({"index": index, "error": str(exc)})
        write_json(experiment.path / "analysis/schema.json", schema)
    first = {r["seed"]:r for r in results if r["policy"] == "first"}
    random = {r["seed"]:r for r in results if r["policy"] == "random"}
    pairs = sorted(first.keys() & random.keys())
    complete = [r for r in results if r["policy"] in ("first", "random")]
    invalid = sum(r["outcome"] not in ("win", "loss") for r in complete)
    delta = abs(sum(first[s]["outcome"] == "win" for s in pairs)-sum(random[s]["outcome"] == "win" for s in pairs))/max(1,len(pairs))
    reasons = []
    if len(pairs) < 10: reasons.append("fewer than 10 independent paired audit seeds")
    if invalid/max(1,len(complete)) > .05: reasons.append("more than 5% truncated/technical outcomes")
    if not complete or any(r["controlledDecisions"] == 0 for r in complete): reasons.append("zero controlled decisions")
    if delta < .1: reasons.append("first/random win-rate difference below 10 percentage points")
    if errors or not schema: reasons.append("required observation fields unsupported/missing")
    if v2: reasons.append("v2 requires separate engineering verification and independent signal confirmation")
    gate = {"harnessSha256": harness_hash, "runtimeHash":runtime_hash, "snapshotManifestHash": snapshot_hash, "seeds": seeds,
            "thresholds": {"minPairs": 10, "maxFailureRate": .05, "minWinRateDelta": .1},
            "cases": [{"configIdentity": config_identity(config), "eligible": not reasons, "reasons": reasons,
                       "pairedSeeds": len(pairs), "winRateDelta": delta,
                       "completedPairedSeeds":sum(first[s]["outcome"] in ("win","loss") and random[s]["outcome"] in ("win","loss") for s in pairs),
                       "attempts":len(complete),"invalidAttempts":invalid,
                       "minChoiceDecisions":min((r.get("choiceDecisions",r["controlledDecisions"]) for r in complete),default=0),
                       "pairedDisagreements": sum(first[s]["outcome"] in ("win","loss") and random[s]["outcome"] in ("win","loss")
                                                  and first[s]["outcome"] != random[s]["outcome"] for s in pairs)}],
            "schemaErrors": errors, "note": "Screening only; independent confirmation still needed before scientific claims."}
    if v2:
        gate.update(obsVersion="level_structured_v2", schemaFingerprint=schema["fingerprint"] if schema else None,
                    confirmation={"status":"NOT_RUN","seeds":[],"evidence":[]},
                    engineering={"observationPassed":bool(schema) and not errors,
                                 "executionAndDeferredEffects":"NOT_VERIFIED"})
    if v3: gate.update(contract)
    write_json(experiment.path / "analysis/signal_audit.json", gate)
    return gate
