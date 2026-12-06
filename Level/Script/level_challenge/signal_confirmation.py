"""Independent v2 signal review. Inputs are two completed audits and an event verification artifact."""
from .config import read_json, file_hash
from .contracts import verify_event_gate

def confirm_signal(spec):
    first,second=(read_json(spec[k]) for k in ("screeningAudit","confirmationAudit"))
    fields=("runtimeHash","harnessSha256","snapshotManifestHash","schemaFingerprint","obsVersion")
    if first.get('obsVersion') in ('level_minimal_v3','level_mechanism_v3','level_minimal_events_v4'):
        fields+=('visibilityVersion','effectSchemaVersion','representationFingerprint','representation','routingMode','networkVersion')
    if first.get("obsVersion") not in ("level_structured_v2","level_minimal_v3","level_mechanism_v3","level_minimal_events_v4") or any(first.get(k)!=second.get(k) or not first.get(k) for k in fields):
        raise ValueError("Independent audits must share v2 runtime/data/schema")
    if not first["seeds"] or not second["seeds"] or set(first["seeds"])&set(second["seeds"]):
        raise ValueError("Screening and confirmation seed sets must be nonempty and disjoint")
    verify_event_gate(spec["eventVerification"],first,first["runtimeHash"],first["snapshotManifestHash"])
    a={c["configIdentity"]:c for c in first["cases"]}; b={c["configIdentity"]:c for c in second["cases"]}
    if not a or set(a)!=set(b): raise ValueError("Audit configuration sets differ")
    cases=[]
    for key in a:
        reasons=[]
        for label,row in (("screen",a[key]),("confirm",b[key])):
            if row["completedPairedSeeds"]<10: reasons.append(label+": fewer than 10 completed paired seeds")
            if row["invalidAttempts"]/max(1,row["attempts"])>.05: reasons.append(label+": failure rate above 5%")
            if row["minChoiceDecisions"]<1: reasons.append(label+": no genuinely selectable decision")
            # Paired disagreement catches opposite-direction outcomes hidden by equal aggregate win rates.
            if row["pairedDisagreements"]<2: reasons.append(label+": fewer than two paired outcome changes")
        if first["schemaErrors"] or second["schemaErrors"]: reasons.append("unsupported observations")
        cases.append(dict(configIdentity=key,eligible=not reasons,reasons=reasons))
    return {**{k:first[k] for k in fields},"seeds":first["seeds"],"cases":cases,
            "thresholds":{"minPairsPerBatch":10,"maxFailureRate":.05,"minPairedDisagreementsPerBatch":2},
            "confirmation":{"status":"PASS" if all(c["eligible"] for c in cases) else "FAIL",
                            "seeds":second["seeds"],"method":"paired_outcome_confirmation_v1",
                            "evidence":{k:{"path":spec[k],"sha256":file_hash(spec[k])}
                                        for k in ("screeningAudit","confirmationAudit","eventVerification")}},
            "note":"Training eligibility only; not evidence of PPO improvement or statistical significance."}
