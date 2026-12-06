"""Use the existing locked SB3/MaskablePPO stack, with fail-closed dataset and checkpoint contracts."""
import copy
from pathlib import Path
from level_challenge import TASK, OBS_VERSION, ACTION_VERSION, REWARD_VERSION
from level_challenge.config import read_json, write_json, file_hash, runtime_hash, digest, validate_config, artifact_path
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.observation import ObservationEncoder
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.rewards import terminal_reward
from level_challenge.reward_progress import ProgressReward, reward_contract, LEDGER_MODES
from level_challenge.contracts import encoder_for, verify_event_gate

def config_identity(config):
    return digest({key:value for key,value in config.items() if key not in ("seed", "waveSeed", "name")})

def verify_training(config, harness, snapshot):
    if config.get("obsVersion") in ("level_structured_v2", "level_minimal_v3", "level_mechanism_v3", "level_minimal_events_v4") and any(not config.get(k) for k in
            ("schema","signalAudit","eventVerification","configs","representation")):
        raise ValueError("Structured template is not training-ready: completed schema, audits, event verification and configs required")
    schema = read_json(config["schema"])
    encoder, snapshot_schema, contract = encoder_for(config, schema)
    schema = encoder.schema
    if snapshot_schema == 4 and schema['registry']['dataFingerprint'] != read_json(snapshot / 'manifest.json')['sha256']:
        raise ValueError('V4 registry does not match frozen data')
    if snapshot_schema >= 3 and schema['routingMode'] == 'mixed' and config.get('ppo', {}).get('gamma',1.) != 1.:
        raise ValueError('Mixed V3 requires gamma=1')
    cases = [validate_config(read_json(path)) for path in config["configs"]]
    splits = {name:set(config[name + "Seeds"]) for name in ("train", "validation", "test")}
    if any(not values for values in splits.values()):
        raise ValueError("Every seed split must be explicit and nonempty")
    for first in splits:
        for second in splits:
            if first != second and splits[first] & splits[second]:
                raise ValueError("Seed split leakage")
    gate = read_json(config["signalAudit"])
    if 'reward' in config:
        reward_spec = reward_contract(config['reward'])
        if config.get('ppo', {}).get('gamma', 1.) != reward_spec['rewardConfig']['gamma']:
            raise ValueError('PPO/reward gamma mismatch')
        mode = reward_spec['rewardConfig']['mode']
        # R3 reads the public progress block, not the combat ledger, so it must
        # match the audited reward fingerprint but needs no ledger version. The
        # ledger gate applies only to the modes that actually consume a ledger.
        required = (('rewardFingerprint', 'combatLedgerVersion')
                    if mode in LEDGER_MODES else ('rewardFingerprint',))
        if mode != 'r0' and any(gate.get(k) != reward_spec[k] for k in required):
            raise ValueError('Progress reward requires an audited combat ledger and matching reward fingerprint')
    if gate.get("runtimeHash") != runtime_hash(harness):
        raise ValueError("Core/Framework/dependency version differs from audited runtime")
    if gate["harnessSha256"] != file_hash(harness) or gate["snapshotManifestHash"] != file_hash(snapshot / "manifest.json"):
        raise ValueError("Signal audit version does not match executable/data")
    if snapshot_schema >= 2:
        verify_event_gate(config["eventVerification"], contract, runtime_hash(harness), file_hash(snapshot / "manifest.json"))
        if gate.get("obsVersion") != contract["obsVersion"] or gate.get("schemaFingerprint") != schema["fingerprint"]:
            raise ValueError("Signal audit observation contract mismatch")
        if snapshot_schema >= 3 and any(gate.get(k)!=contract[k] for k in
                ('representationFingerprint','routingMode','representation','networkVersion','visibilityVersion','effectSchemaVersion')):
            raise ValueError('V3 signal audit representation/routing mismatch')
        if gate.get("confirmation", {}).get("status") != "PASS" or not gate["confirmation"].get("evidence"):
            raise ValueError("Independent learning-signal confirmation required")
        for seeds in splits.values():
            if seeds & set(gate["confirmation"].get("seeds", [])):
                raise ValueError("Confirmation seeds overlap training/validation/test")
    for seeds in splits.values():
        if seeds & set(gate["seeds"]):
            raise ValueError("Audit seeds must not overlap training/validation/test")
    eligible = {row["configIdentity"] for row in gate["cases"] if row["eligible"]}
    if any(config_identity(case) not in eligible for case in cases):
        raise ValueError("Configuration has not passed learning-signal audit")
    manifest = {"task": TASK, "obsVersion": OBS_VERSION, "actionVersion": ACTION_VERSION, "rewardVersion": REWARD_VERSION,
                "schemaFingerprint": schema["fingerprint"], "harnessSha256": file_hash(harness),
                "runtimeHash": runtime_hash(harness),
                "snapshotManifestHash": file_hash(snapshot / "manifest.json"),
                "configs": [config_identity(c) for c in cases], "seedSplits": {k:sorted(v) for k,v in splits.items()}}
    manifest.update(contract)
    if 'reward' in config:
        manifest.update(reward_spec)
    manifest["snapshotSchema"] = snapshot_schema
    if snapshot_schema >= 2:
        manifest["eventVerificationSha256"] = file_hash(config["eventVerification"])
        manifest["signalAuditSha256"] = file_hash(config["signalAudit"])
        manifest["modelConfigFingerprint"] = digest(config.get("ppo", {}))
    return encoder, cases, manifest

def evaluate_model(model, bridge, encoder, cases, seeds, output, prefix, artifacts="full", reward_config=None):
    if hasattr(encoder,'validate_bridge'):encoder.validate_bridge(bridge)
    from level_challenge.decision_router import DecisionRouter
    router=DecisionRouter(encoder)
    rows = []
    for c, base in enumerate(cases):
        for seed in seeds:
            config = copy.deepcopy(base)
            config["seed"] = config["waveSeed"] = seed
            episode = f"{prefix}_{c}_{seed}"
            message = bridge.reset(config, output / episode, episode, artifacts=artifacts)
            count = 0
            router.records.clear()
            message, obs = router.advance(message,bridge)
            tracker = ProgressReward(reward_config)
            episode_return = 0.
            if message['type'] == 'decision':
                tracker.reset(message)
            else:
                episode_return = terminal_reward(message)
                if tracker.config['mode'] != 'r0':
                    raise ValueError('No controlled decision in progress-reward evaluation')
            while message["type"] == "decision":
                action, _ = model.predict(obs, deterministic=True, action_masks=obs["mask"].astype(bool))
                message = bridge.step(int(action))
                message, obs = router.advance(message,bridge)
                episode_return += tracker.step(message)
                count += 1
            rows.append({"stageId": config["stageId"], "seed": seed, "reward": episode_return,
                         "winFlag": int(terminal_reward(message)), "decisions": count, "hostDecisions":len(router.records)})
    return rows

def train(config, harness, snapshot):
    from sb3_contrib import MaskablePPO
    from stable_baselines3.common.callbacks import BaseCallback
    encoder, cases, manifest = verify_training(config, harness, snapshot)
    parameters = {"training": config, "manifest": manifest, "harness": str(harness), "snapshot": str(snapshot),
                  "workers": 1, "retries": 0}
    with Experiment("choice_train", parameters) as experiment:
        write_json(experiment.path / "config/schema.json", encoder.schema)
        if hasattr(encoder, 'library'):
            write_json(experiment.path / "config/skill_reference.json", encoder.library)
        output = experiment.path / "raw"
        write_json(experiment.path / "config/representation.json", encoder.describe() if hasattr(encoder, "describe") else manifest)
        for i, case in enumerate(cases): write_json(experiment.path / f"config/stage_{i}.json", case)
        with BattleBridge(harness, snapshot, experiment.path / "logs/train", snapshot_schema=manifest["snapshotSchema"]) as bridge:
            env = LevelEnv(bridge, encoder, cases, config["trainSeeds"], output / "train", config.get('reward'))
            ppo = {"learning_rate": 3e-4, "n_steps": 1024, "batch_size": 128, "n_epochs": 4,
                   "gamma": 1., "gae_lambda": .95, "clip_range": .2, "ent_coef": .01, "max_grad_norm": .5}
            ppo.update(config.get("ppo", {}))
            if config.get("resume"):
                previous = Path(config["resume"])
                if read_json(previous.with_suffix(".manifest.json")) != manifest:
                    raise ValueError("Incompatible checkpoint task/SAR/schema/data/config/seed splits")
                model = MaskablePPO.load(previous, env=env, device=config.get("device", "cpu"))
            else:
                policy_kwargs = {}
                if manifest['snapshotSchema'] >= 3:
                    policy_kwargs = dict(network_version=encoder.schema['networkVersion'],
                                         representation=encoder.representation,graph_config=encoder.schema['graph'])
                model = MaskablePPO(CandidatePolicy, env, policy_kwargs=policy_kwargs, seed=config.get("seed", 20261127), device=config.get("device", "cpu"), **ppo)
            checkpoint_dir = experiment.path / "analysis/checkpoints"
            write_json(experiment.path / "analysis/model.json", {"parameters":sum(p.numel() for p in model.policy.parameters()), "manifest":manifest})
            checkpoint_dir.mkdir(parents=True)

            class CheckpointCallback(BaseCallback):
                def __init__(self):
                    super().__init__()
                    self.paths = []
                def _on_step(self):
                    return True
                def _on_rollout_start(self):
                    # Called before another rollout, after the preceding on-policy update.
                    if self.num_timesteps:
                        self.save_checkpoint()
                def save_checkpoint(self):
                    path = checkpoint_dir / f"step_{self.num_timesteps}.zip"
                    self.model.save(path)
                    write_json(path.with_suffix(".manifest.json"), manifest)
                    self.paths.append(path)
                def _on_training_end(self):
                    self.save_checkpoint()

            callback = CheckpointCallback()
            try:
                model.learn(total_timesteps=int(config.get("totalTimesteps", 20000)), callback=callback,
                            reset_num_timesteps=not bool(config.get("resume")))
            except BaseException:
                # Never save a partially collected invalid rollout as a resumable good checkpoint.
                write_json(experiment.path / "analysis/aborted.json", {"timesteps": model.num_timesteps, "trajectoryValid": False})
                raise
            model.save(checkpoint_dir / "final.zip")
            write_json(checkpoint_dir / "final.manifest.json", manifest)
        # Evaluate after closing the live training process: no pending game decision can time out
        # while validation runs. Test seeds are never used for checkpoint selection.
        best_score, best_path, validation = -1., None, []
        for index, path in enumerate(callback.paths):
            candidate = MaskablePPO.load(path, device=config.get("device", "cpu"))
            with BattleBridge(harness, snapshot, experiment.path / f"logs/validation_{index}", snapshot_schema=manifest["snapshotSchema"]) as evaluator:
                rows = evaluate_model(candidate, evaluator, encoder, cases, config["validationSeeds"],
                                      output / "validation", f"v{index}", artifacts="summary", reward_config=config.get('reward'))
            score = sum(r["winFlag"] for r in rows)/len(rows)
            validation.append({"checkpoint":str(path),"score":score,"rows":rows})
            if score > best_score:
                best_score, best_path = score, path
            write_json(experiment.path / "analysis/validation.json", validation)
        best = MaskablePPO.load(best_path, device=config.get("device", "cpu"))
        best.save(checkpoint_dir / "best.zip")
        write_json(checkpoint_dir / "best.manifest.json", manifest)
        with BattleBridge(harness, snapshot, experiment.path / "logs/test", snapshot_schema=manifest["snapshotSchema"]) as evaluator:
            rows = evaluate_model(best, evaluator, encoder, cases, config["testSeeds"], output / "test", "test", artifacts="summary", reward_config=config.get('reward'))
        write_json(experiment.path / "analysis/result.json", {"manifest": manifest, "test": rows,
                   "timesteps": model.num_timesteps, "claim": "seen stages, held-out seeds; not cross-stage generalization"})
        print(experiment.path)
