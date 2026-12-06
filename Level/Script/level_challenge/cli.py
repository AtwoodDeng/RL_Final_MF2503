import argparse
import copy
import sys
from pathlib import Path
from .bridge import BattleBridge
from .config import HARNESS, REPO, file_hash, runtime_hash, read_json, snapshot_path, validate_config, write_json, artifact_path
from .records import Experiment
from .evaluation import run_episode, aggregate, compare_replay_summaries

def main():
    parser = argparse.ArgumentParser(description="PvE level choices using the real BattleLab Core")
    parser.add_argument("command", choices=["run", "replay", "evaluate", "audit", "train", "validate", "catalog", "prepare", "schema", "inspect", "confirm"])
    parser.add_argument("--config", help="Harness stage JSON; train uses experiment JSON")
    parser.add_argument("--harness", default=str(HARNESS))
    parser.add_argument("--snapshot")
    parser.add_argument("--policy", choices=["first", "random", "realRandom", "rarityFirst"], default="first")
    parser.add_argument("--seeds", default="12345")
    parser.add_argument("--trace", help="trace.json for replay")
    parser.add_argument("--pause-seconds", type=float, default=0)
    parser.add_argument("--snapshot-schema", type=int, choices=[1,2,3,4], default=2)
    parser.add_argument("--schema", help="Frozen v2 schema (required for v2 audit/inspect)")
    parser.add_argument("--representation", choices=["A","B1","minimal_onehot","minimal_embedding","wide_mechanism","minimal_events_onehot","minimal_events_embedding"], default="A")
    parser.add_argument("--output", help="Schema/inspection output under out/BattleLab")
    args = parser.parse_args()
    if args.command == "confirm":
        if not args.config or not args.output: parser.error("confirm requires --config and --output")
        from .signal_confirmation import confirm_signal
        report=confirm_signal(read_json(args.config))
        write_json(artifact_path(args.output),report)
        print(report)
        return
    if args.command in ("schema", "inspect"):
        if not args.output: parser.error("--output required")
        from .schema import create_schema
        from .observation_v2 import StructuredEncoder
        if args.command == "schema":
            if not args.config: parser.error("schema requires explicit catalog/bounds --config")
            spec = read_json(args.config)
            if spec.get('representation') in ('minimal_events_onehot','minimal_events_embedding'):
                from .schema_minimal_events import create_schema as create_v4, encoder_for
                schema=create_v4(spec['representation'])
                encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=schema['representation']),schema)
                write_json(artifact_path(args.output),schema)
                print(encoder.describe())
                return
            if spec.get('representation') in ('minimal_onehot','minimal_embedding','wide_mechanism'):
                from .schema_v3 import create_schema as create_v3,encoder_for
                schema=create_v3(spec['representation'],spec.get('routingMode','strict'),spec.get('fallbackReasons',[]),spec.get('graph'))
                encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=schema['representation']),schema)
                write_json(artifact_path(args.output),schema)
                print(encoder.describe())
                return
            schema = create_schema(spec["heroes"], spec["skills"], spec["references"], spec["capacities"],
                                   spec["capacityEvidence"], spec["targetTypes"], spec.get("selections", []))
            write_json(artifact_path(args.output), schema)
            print({r:StructuredEncoder(schema,r).describe() for r in ("A","B1")})
        else:
            if not args.schema or not args.trace: parser.error("inspect requires --schema and --trace protocol.ndjson")
            from .inspection import inspect_protocol
            report = inspect_protocol(args.trace, read_json(args.schema), args.representation)
            write_json(artifact_path(args.output), report)
            print(report)
            if not report["passed"]: raise ValueError("Public observation inspection failed; see report")
        return
    if args.command in ("catalog", "prepare"):
        if args.command == "prepare" and not args.config:
            parser.error("prepare requires --config")
        snapshot = snapshot_path(args.snapshot)
        parameters = {"harnessSha256":file_hash(args.harness),"snapshot":str(snapshot), "battles":0}
        if args.config:
            parameters["prepareSpec"] = read_json(args.config)
        with Experiment("catalog_" + args.command, parameters) as experiment:
            with BattleBridge(args.harness, snapshot, experiment.path / "logs") as bridge:
                bridge.send({"type":"catalog"})
                message = bridge.receive()
                if message["type"] != "catalog":
                    raise ValueError("Expected catalog")
                write_json(experiment.path / "analysis/result.json", message["data"])
                if args.command == "prepare":
                    from .teams import prepare_cases
                    write_json(experiment.path / "analysis/catalog.json", message["data"])
                    prepared = prepare_cases(parameters["prepareSpec"], message["data"], experiment.path / "config/stages")
                    write_json(experiment.path / "analysis/result.json", prepared)
            print(experiment.path / "analysis/result.json")
        return
    if not args.config:
        parser.error("--config is required")
    config = read_json(args.config)
    if args.command == "train":
        from .trainer import train
        train(config, args.harness, snapshot_path(args.snapshot))
        return
    validate_config(config)
    if args.command == "validate":
        print("Python structure valid. Harness validates real stage/roster when started; not a combat result.")
        return
    snapshot = snapshot_path(args.snapshot)
    seeds = [int(value) for value in args.seeds.split(",")]
    parameters = {"command": sys.argv, "config": config, "harness": str(args.harness),
                  "harnessSha256": file_hash(args.harness), "snapshot": str(snapshot),
                  "runtimeHash": runtime_hash(args.harness),
                  "snapshotManifest": read_json(snapshot / "manifest.json"), "seeds": seeds,
                  "policy": args.policy, "workers": 1, "responseTimeoutSeconds": 60,
                  "actionTimeoutSeconds": 10, "retries": 0, "pauseSeconds": args.pause_seconds}
    parameters["snapshotSchema"] = args.snapshot_schema
    if args.command == "audit" and args.snapshot_schema >= 2 and not args.schema:
        parser.error("v2 audit requires a previously frozen --schema; it never fits test data")
    if args.pause_seconds < 0 or args.pause_seconds >= 10:
        parser.error("pause-seconds must be in [0,10)")
    v3_encoder=None
    if args.snapshot_schema in (3,4):
        if not args.schema: parser.error('V3 run/evaluate/audit/replay requires --schema')
        from .contracts import encoder_for
        frozen=read_json(args.schema)
        v3_encoder,_,_=encoder_for(dict(obsVersion=frozen['version'],representation=args.representation),frozen)
        parameters['schema']=frozen
    with Experiment("choice_" + args.command, parameters) as experiment:
        results = []
        with BattleBridge(args.harness, snapshot, experiment.path / "logs", snapshot_schema=args.snapshot_schema) as bridge:
            bridge.observation_encoder=v3_encoder
            if args.command == "replay":
                if not args.trace:
                    parser.error("replay requires --trace")
                old = read_json(args.trace)
                config = old["config"]
                seeds = [config["seed"]]
                policies = [old["result"]["policy"]]
            else:
                old = None
                policies = ["first", "random", "rarityFirst"] if args.command in ("evaluate", "audit") else [args.policy]
            for seed in seeds:
                for policy in policies:
                    cfg = copy.deepcopy(config)
                    cfg["seed"] = seed
                    if old is None:
                        cfg["waveSeed"] = seed
                    episode_id = f"{experiment.id}_{len(results):04d}"
                    output = experiment.path / "raw" / episode_id
                    write_json(experiment.path / "config" / (episode_id + ".json"), cfg)
                    result = run_episode(bridge, cfg, output, episode_id, policy, seed,
                                         old["result"]["actions"] if old else None, args.pause_seconds)
                    if old:
                        for field in ("outcome", "frames", "actions"):
                            if result[field] != old["result"][field]:
                                raise ValueError(f"Replay mismatch: {field}")
                        result["summaryReplay"] = compare_replay_summaries(read_json(Path(args.trace).with_name("summary.json")),
                                                                           read_json(output / "summary.json"))
                    results.append(result)
        report = {"results": results, "aggregate": aggregate(results)}
        if args.command == "audit":
            from .audit import analyze
            report["signalAudit"] = analyze(experiment, results, config, parameters["harnessSha256"],
                                             file_hash(snapshot / "manifest.json"), seeds, parameters["runtimeHash"],
                                             read_json(args.schema) if args.schema else None)
        write_json(experiment.path / "analysis/result.json", report)
        experiment.append(f"- 完成 {len(results)} 局；受控决策 {sum(x['controlledDecisions'] for x in results)} 次；截断/技术失败 {sum(x['outcome'] not in ('win','loss') for x in results)} 局。\n")
        print(experiment.path)
        print(report["aggregate"])
