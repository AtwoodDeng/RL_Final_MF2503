"""Explicit real-Core integration check. Never imported or run by ordinary unit tests."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import sys
sys.dont_write_bytecode = True
import argparse
import copy
import time
from level_challenge.bridge import BattleBridge, ProtocolError
from level_challenge.config import HARNESS, read_json, snapshot_path, file_hash, write_json, runtime_hash
from level_challenge.records import Experiment
from level_challenge.evaluation import run_episode, compare_replay_summaries

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--config", required=True)
    parser.add_argument("--harness", default=str(HARNESS))
    parser.add_argument("--snapshot")
    parser.add_argument("--snapshot-schema",type=int,choices=[1,2],default=1)
    args = parser.parse_args()
    config = read_json(args.config)
    snapshot = snapshot_path(args.snapshot)
    params = {"config":config,"harness":args.harness,"harnessSha256":file_hash(args.harness),
              "runtimeHash":runtime_hash(args.harness),"snapshotManifestHash":file_hash(snapshot/"manifest.json"),
              "snapshot":str(snapshot),"snapshotSchema":args.snapshot_schema,"tests":["pause","replay","truncate","invalid","stale","cross_episode","eof","timeout"],
              "workers":1,"retries":0,"pauseSeconds":2,"actionTimeoutSeconds":1,"responseTimeoutSeconds":60}
    with Experiment("protocol_verification", params) as experiment:
        results = []
        with BattleBridge(args.harness, snapshot, experiment.path / "logs/normal",snapshot_schema=args.snapshot_schema) as bridge:
            first = run_episode(bridge, config, experiment.path / "raw/first", "first", pause_seconds=2)
            assert first["controlledDecisions"] > 0
            assert all(c["beforeFrame"] == c["afterFrame"] for c in first["changes"])
            results.append({"test":"pause", "status":"PASS", "result":first})
            replay = run_episode(bridge, config, experiment.path / "raw/replay", "replay", actions=first["actions"])
            assert all(first[key] == replay[key] for key in ("frames","actions","outcome"))
            replay["summaryReplay"] = compare_replay_summaries(read_json(experiment.path / "raw/first/summary.json"),
                                                               read_json(experiment.path / "raw/replay/summary.json"))
            results.append({"test":"replay", "status":"PASS", "result":replay})
            truncated = copy.deepcopy(config)
            truncated["maxFrames"] = 1
            result = run_episode(bridge, truncated, experiment.path / "raw/truncate", "truncate")
            assert result["outcome"] == "truncated" and result["reward"] is None
            results.append({"test":"truncate", "status":"PASS", "result":result})
        for case in ("invalid", "stale", "cross_episode", "eof", "timeout"):
            with BattleBridge(args.harness, snapshot, experiment.path / ("logs/" + case),snapshot_schema=args.snapshot_schema) as bridge:
                first = bridge.reset(config, experiment.path / ("raw/" + case), case, action_timeout=1)
                assert first["type"] == "decision"
                before = time.monotonic()
                if case == "eof":
                    bridge.process.stdin.close()
                elif case != "timeout":
                    message = {"type":"action", "episodeId":case, "decisionId":first["decisionId"],
                               "snapshotVersion":first["snapshotVersion"],"candidateIndex":0}
                    if case == "invalid": message["candidateIndex"] = 999
                    if case == "stale": message["decisionId"] += 1
                    if case == "cross_episode": message["episodeId"] = "another_episode"
                    bridge.send(message)  # Deliberately bypass client validation to test the server.
                try:
                    bridge.receive()
                    raise AssertionError("Server accepted invalid lifecycle")
                except ProtocolError as exc:
                    error = str(exc)
                    expected = {"invalid":"Illegal candidate", "stale":"Stale/cross", "cross_episode":"Stale/cross",
                                "eof":"Python EOF", "timeout":"ActionTimeout"}[case]
                    assert expected in error, error
                    assert time.monotonic()-before < 5
                    results.append({"test":case,"status":"PASS","error":error,"elapsedSeconds":time.monotonic()-before})
        write_json(experiment.path / "analysis/result.json", {"tests":results,"passed":len(results),
                    "scope":"Protocol/real stage integration; not the 22-run F1/F2/F3 effect oracle suite"})
        experiment.append(f"- 8/8 协议集成检查通过；未执行 PPO 训练及完整 F1/F2/F3 数值预期核验。\n")
        print(experiment.path)

if __name__ == "__main__":
    main()
