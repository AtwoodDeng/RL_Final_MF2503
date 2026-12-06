"""Finite v2 real-Core observation probe. Never promotes this smoke check to a training gate."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
from collections import Counter
from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS, read_json, snapshot_path, runtime_hash, file_hash, write_json
from level_challenge.evaluation import run_episode
from level_challenge.normalization import normalize
from level_challenge.records import Experiment

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--config", required=True)
    parser.add_argument("--snapshot")
    parser.add_argument("--harness", default=str(HARNESS))
    parser.add_argument("--policy", choices=["first","continueScout"],default="first")
    args=parser.parse_args()
    config=read_json(args.config); snapshot=snapshot_path(args.snapshot)
    parameters=dict(config=config,snapshot=str(snapshot),harness=args.harness,runtimeHash=runtime_hash(args.harness),
                    snapshotManifestHash=file_hash(snapshot/"manifest.json"),episodes=1,workers=1,retries=0,
                    responseTimeoutSeconds=60,actionTimeoutSeconds=10,policy=args.policy,snapshotSchema=2,
                    scope="read-only public projection probe; no training or independent effect oracle")
    with Experiment("events_v2_probe",parameters) as experiment:
        write_json(experiment.path/"config/stage.json",config)
        with BattleBridge(args.harness,snapshot,experiment.path/"logs",snapshot_schema=2) as bridge:
            result=run_episode(bridge,config,experiment.path/"raw/probe","probe",policy=args.policy)
        errors=[]; counts=Counter(); effects=Counter()
        for line in (experiment.path/"raw/probe/protocol.ndjson").read_text(encoding="utf-8").splitlines():
            message=json.loads(line)
            if message["type"]!="decision": continue
            data=message["data"]; semantic=data["semantic"]
            counts[semantic["eventPhase"]]+=1
            for effect in semantic["persistent"]+semantic["banked"]+[e for c in semantic["candidates"] for e in c["effects"]]:
                effects[effect["kind"]+":"+effect["status"]]+=1
            try: normalize(data)
            except (KeyError,TypeError,ValueError) as exc:
                errors.append(dict(decisionId=message["decisionId"],phase=semantic["eventPhase"],error=str(exc)))
        report=dict(episode=result,phases=dict(counts),effects=dict(effects),projectionErrors=errors,
                    observationPassed=bool(counts) and not errors,engineeringGate="NOT_VERIFIED",trainingEligible=False)
        write_json(experiment.path/"analysis/result.json",report)
        print(experiment.path)
        print(json.dumps({k:report[k] for k in ("phases","effects","projectionErrors","observationPassed")},ensure_ascii=False))

if __name__=="__main__": main()
