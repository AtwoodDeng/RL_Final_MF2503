import json
import math
import random
import copy
from pathlib import Path
from .config import read_json, write_json
from .rewards import terminal_reward, IncompleteEpisode


def replay_snapshot(data):
    """Normalize episode correlation only; retain every combat settlement field."""
    result = copy.deepcopy(data)
    ledger = result.get('combatLedger')
    if ledger:
        episode = ledger['episodeId']
        for fight in ledger['fights']:
            prefix = episode + ':'
            if not fight['fightInstanceId'].startswith(prefix):
                raise ValueError('Combat instance does not belong to replay episode')
            fight['fightInstanceId'] = '<episode>:' + fight['fightInstanceId'][len(prefix):]
        ledger['episodeId'] = '<episode>'
    return result

def choose(decision, policy, rng):
    data = decision["data"]
    legal = [i for i, valid in enumerate(data["mask"]) if valid]
    if not legal:
        raise ValueError("No legal actions")
    if policy == "first":
        return legal[0]
    if policy == "last":
        return legal[-1]
    if policy == "continueScout":
        semantic = data.get("semantic") or {}
        if semantic.get("eventPhase") == "ScoutDecision":
            return next(i for i in legal if semantic["candidates"][i]["actionKind"] == "ContinueScout")
        return legal[0]
    if policy == "random":
        # Sort by semantic identity so candidate permutations do not change the seeded baseline.
        return rng.choice(sorted(legal, key=lambda i: data["candidates"][i]["key"]))
    if policy == "rarityFirst":
        semantic = data.get("semantic") or {}
        if semantic.get("eventPhase") in ("AdventureChoice", "ScoutDecision"):
            return legal[0]  # Explicit mixed baseline: left Adventure / Stop Scout when legal.
        return min(legal, key=lambda i: (-data["candidates"][i]["rarity"], data["candidates"][i]["key"]))
    raise ValueError(f"Unknown policy {policy}")

def run_episode(bridge, config, output, episode_id, policy="first", policy_seed=0, actions=None, pause_seconds=0):
    import time
    active_encoder=getattr(bridge,'observation_encoder',None)
    if hasattr(active_encoder,'validate_bridge'):active_encoder.validate_bridge(bridge)
    message = bridge.reset(config, output, episode_id)
    rng = random.Random(policy_seed)
    trace, observations = [], []
    coverage, forced = {}, 0
    from .decision_router import DecisionRouter
    encoder=getattr(bridge,'observation_encoder',None)
    router=DecisionRouter(encoder) if encoder else None
    host_count, model_count = 0,0
    while message["type"] == "decision":
        observations.append(message)
        phase = (message["data"].get("semantic") or {}).get("eventPhase", message["data"]["progress"]["phase"])
        coverage[phase] = coverage.get(phase, 0) + 1
        reasons=[]
        if router:
            encoded,reasons=router.classify(message['data'])
        hosted=bool(reasons)
        if hosted: host_count+=1
        else:
            model_count+=1
            forced += sum(message["data"]["mask"]) == 1
        if pause_seconds:
            time.sleep(pause_seconds)
        if actions is None:
            index = choose(message, 'first' if hosted else policy, rng)
        else:
            if len(trace) >= len(actions):
                raise ValueError("Replay ended before decision sequence")
            requested = actions[len(trace)]
            candidates = message["data"]["candidates"]
            if requested["candidateHash"] != message["data"]["candidateHash"]:
                raise ValueError("Replay candidate hash drift")
            matches = [i for i, c in enumerate(candidates) if c["key"] == requested["key"]]
            if len(matches) != 1:
                raise ValueError("Replay identity drift")
            index = matches[0]
            if hosted and index != next(i for i,m in enumerate(message['data']['mask']) if m):
                raise ValueError('Replay host routing drift')
        candidate = message["data"]["candidates"][index]
        trace.append({"decisionId": message["decisionId"], "candidateIndex": index, "key": candidate["key"],
                      "payload": candidate["payload"], "candidateHash": message["data"]["candidateHash"],
                      "controller":"host" if hosted else "model", "scopeReasons":reasons})
        if hosted and hasattr(bridge,'record_routing'):
            bridge.record_routing(trace[-1])
        message = bridge.step(index)
    if actions is not None and len(trace) != len(actions):
        raise ValueError("Replay has unused actions")
    summary = message["data"]["summary"]
    if summary != read_json(Path(output) / "summary.json"):
        raise ValueError("Python terminal and summary file differ")
    try:
        reward = terminal_reward(message)
        outcome = "win" if reward else "loss"
    except IncompleteEpisode:
        reward, outcome = None, "technical_failure" if not summary.get("timedOut") else "truncated"
    changes = []
    for before, after in zip(observations, bridge.applied):
        changes.append({"decisionId": before["decisionId"], "key": after["data"]["key"],
                        "teamChanged": before["data"]["team"] != after["data"]["team"],
                        "skillsChanged": before["data"]["selectedSkills"] != after["data"]["selectedSkills"],
                        "beforeFrame": before["data"]["progress"]["frame"], "afterFrame": after["data"]["frame"]})
    result = {"episodeId": episode_id, "stageId": config["stageId"], "seed": config["seed"],
              "waveSeed": config.get("waveSeed"), "policy": policy, "outcome": outcome, "reward": reward,
              "controlledDecisions": model_count, "hostDecisions":host_count,"coreDecisions":len(trace), "exitReason": summary["exitReason"],
              "choiceDecisions":model_count-forced,"forcedDecisions":forced,"eventCoverage":coverage,
              "rarityFallback":"Adventure:first legal; Scout:Stop if legal" if policy == "rarityFirst" else None,
              "frames": summary["frames"], "actions": trace, "changes": changes,
              "validation": {"terminalMatchesFile": True, "allActionsApplied": len(bridge.applied) == len(trace),
                             "independentEffectOracle": "NOT_COVERED", "effectiveHpDamage": "NOT_COVERED"}}
    write_json(Path(output) / "trace.json", {"config": config, "result": result})
    return result

def wilson(wins, n):
    if n == 0:
        return None
    z = 1.96
    p = wins / n
    denominator = 1 + z*z/n
    center = (p + z*z/(2*n)) / denominator
    half = z * math.sqrt(p*(1-p)/n + z*z/(4*n*n)) / denominator
    return [center-half, center+half]

def compare_replay_summaries(original, replay):
    # Explicit non-deterministic/label whitelist. No other fields are silently discarded.
    ignored = {"config", "realSeconds"}
    before = {key:value for key,value in original.items() if key not in ignored}
    after = {key:value for key,value in replay.items() if key not in ignored}
    if before != after:
        raise ValueError("Deterministic summary mismatch beyond config/realSeconds whitelist")
    return {"status":"PASS", "excludedFields":sorted(ignored), "comparedFields":sorted(before)}

def aggregate(results):
    groups = {}
    for result in results:
        groups.setdefault((result["stageId"], result["policy"]), []).append(result)
    return [{"stageId": stage, "policy": policy, "episodes": len(rows),
             "wins": sum(x["outcome"] == "win" for x in rows),
             "gameTerminals": sum(x["outcome"] in ("win", "loss") for x in rows),
             "winRateAllAttempts": sum(x["outcome"] == "win" for x in rows)/len(rows),
             "wilsonAllAttempts": wilson(sum(x["outcome"] == "win" for x in rows), len(rows)),
             "truncated": sum(x["outcome"] == "truncated" for x in rows),
             "technicalFailures": sum(x["outcome"] == "technical_failure" for x in rows),
             "meanDecisions": sum(x["controlledDecisions"] for x in rows)/len(rows)}
            for (stage, policy), rows in sorted(groups.items())]
