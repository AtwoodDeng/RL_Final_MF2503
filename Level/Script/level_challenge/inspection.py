"""Read-only inspection of recorded decisions; never fits vocabulary or changes the schema."""
import json
from collections import Counter
from pathlib import Path
from .observation_v2 import StructuredEncoder

def inspect_protocol(path, schema, representation="A"):
    if schema.get('snapshotSchema') in (3,4):
        from .contracts import encoder_for
        encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=representation),schema)
    else: encoder = StructuredEncoder(schema, representation)
    from .decision_router import DecisionRouter
    router=DecisionRouter(encoder)
    hosted,model=Counter(),0
    phases, errors, count = Counter(), [], 0
    for line_number, line in enumerate(Path(path).read_text(encoding="utf-8-sig").splitlines(), 1):
        message = json.loads(line)
        if message.get("type") != "decision": continue
        count += 1
        phases[message["data"].get("semantic", {}).get("eventPhase", "Missing")] += 1
        try:
            encoded,reasons = router.classify(message["data"])
            if encoded is None: hosted.update(reasons)
            else:
                model+=1
                if not encoder.space.contains(encoded): raise ValueError("Encoded state outside declared space")
        except (ValueError, KeyError, TypeError) as exc:
            errors.append({"line":line_number,"decisionId":message.get("decisionId"),"error":str(exc)})
    return dict(passed=count > 0 and not errors, decisions=count, phases=dict(phases), errors=errors,
                modelDecisions=model,hostReasons=dict(hosted),representation=encoder.describe(), scope="observation only; not execution/learning evidence")
