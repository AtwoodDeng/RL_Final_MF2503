"""Recorded V4 engineering experiment; does not bypass formal training gates."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import math
import random
import time
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from stable_baselines3.common.callbacks import BaseCallback
from level_challenge.schema_minimal_events import create_schema, REPRESENTATIONS
from level_challenge.contracts import encoder_for
from level_challenge.reward_progress import reward_contract
from level_challenge.config import read_json, write_json, HARNESS, OUT, snapshot_path, runtime_hash, file_hash
from level_challenge.records import Experiment, now
from level_challenge.bridge import BattleBridge
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.trainer import evaluate_model
from level_challenge.rewards import terminal_reward


class StepRecorder(BaseCallback):
    def __init__(self, path):
        super().__init__()
        self.path, self.rows = path, []

    def _on_step(self):
        data = self.locals
        row = dict(step=self.num_timesteps, action=int(data['actions'][0]),
                   reward=float(data['rewards'][0]), terminal=bool(data['dones'][0]),
                   value=float(data['values'].flatten()[0].item()),
                   logProbability=float(data['log_probs'].flatten()[0].item()),
                   loss=None, lossStatus='rollout collection; no optimizer update at this point',
                   lossDelta=None, lossDeltaFromStep=None,
                   summary=data['infos'][0].get('summary'))
        self.rows.append(row)
        write_json(self.path, self.rows)
        print(f'STEP {self.num_timesteps} reward={row["reward"]} value={row["value"]:.6f}', flush=True)
        return True


class RecordedPPO(MaskablePPO):
    def train(self):
        start = time.perf_counter()
        super().train()
        metrics = {k: float(v) if math.isfinite(float(v)) else None
                   for k, v in self.logger.name_to_value.items() if k.startswith('train/')}
        previous = self.update_rows[-1] if self.update_rows else None
        loss = metrics.get('train/loss')
        previous_loss = previous['metrics'].get('train/loss') if previous else None
        loss_delta = loss - previous_loss if loss is not None and previous_loss is not None else None
        self.update_rows.append(dict(step=self.num_timesteps, optimizerSeconds=time.perf_counter()-start,
                                     metrics=metrics, lossDelta=loss_delta,
                                     lossDeltaFromStep=previous['step'] if previous else None))
        write_json(self.update_path, self.update_rows)
        # Join real update metrics only to the rollout boundary, never forward-fill loss.
        self.recorder.rows[-1].update(loss=loss, lossStatus='after PPO update', updateMetrics=metrics,
                                     lossDelta=loss_delta, lossDeltaFromStep=previous['step'] if previous else None)
        write_json(self.recorder.path, self.recorder.rows)
        print(f'UPDATE {self.num_timesteps} loss={metrics.get("train/loss")}', flush=True)
        self.evaluate_hook(self)


def evaluate(exp, rep, model, encoder, cases, snapshot, seeds, history, reward_config=None):
    # Evaluation must not perturb the subsequent stochastic training rollout.
    states = random.getstate(), np.random.get_state(), torch.get_rng_state()
    mode = model.policy.training
    step = model.num_timesteps
    try:
        with BattleBridge(HARNESS, snapshot, exp.path/f'logs/{rep}/eval_{step:04d}', snapshot_schema=4) as bridge:
            rows = evaluate_model(model, bridge, encoder, cases, seeds,
                                  exp.path/f'raw/{rep}/eval_{step:04d}', f'eval_{step:04d}', artifacts='summary', reward_config=reward_config)
        result = dict(step=step, episodes=len(rows), wins=sum(r['winFlag'] for r in rows),
                      winRate=sum(r['winFlag'] for r in rows)/len(rows), rows=rows)
        result['winRateDeltaPercentagePoints'] = (result['winRate'] - history[-1]['winRate']) * 100 if history else None
        result['winRateDeltaFromBaselinePercentagePoints'] = (result['winRate'] - history[0]['winRate']) * 100 if history else 0.
        history.append(result)
        write_json(exp.path/f'analysis/{rep}/evaluations.json', history)
        print(f'EVAL {rep} step={step} wins={result["wins"]}/{len(rows)}', flush=True)
    finally:
        random.setstate(states[0]); np.random.set_state(states[1]); torch.set_rng_state(states[2])
        model.policy.set_training_mode(mode)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--snapshot', required=True)
    parser.add_argument('--steps', type=int, default=200)
    parser.add_argument('--representation', choices=['both', *REPRESENTATIONS], default='both')
    parser.add_argument('--options', help='JSON with independent reward and skillDamageInput switches')
    parser.add_argument('--registry', help='Audited static registry matching the frozen snapshot')
    args = parser.parse_args()
    options = read_json(args.options) if args.options else {}
    if set(options) - {'reward', 'skillDamageInput'}: parser.error('Unknown options key')
    reward_spec = reward_contract(options.get('reward'))
    if args.steps <= 0 or args.steps % 10:
        parser.error('--steps must be a positive multiple of 10')
    torch.set_num_threads(1)
    snapshot = snapshot_path(args.snapshot)
    selected_representations = REPRESENTATIONS if args.representation == 'both' else [args.representation]
    registry = read_json(args.registry) if args.registry else None
    schemas = [create_schema(rep, registry) for rep in selected_representations]
    if schemas[0]['registry']['dataFingerprint'] != read_json(snapshot/'manifest.json')['sha256']:
        raise ValueError('Registry/data mismatch')
    stages = [662111, 663111, 664111, 662210, 663210, 664210]
    cases = [read_json(OUT/f'stage66/config/{s}.json') for s in stages]
    parameters = dict(engineeringOnly=True, trainingEligible=False, freshInitialization=True,
        representations=list(selected_representations), timestepsPerRepresentation=args.steps, evaluationInterval=10, evaluationStages=stages,
        evaluationSeeds=[20261203, 20261204], trainStage=663111, trainSeeds=[20261202], modelSeed=73403,
        ppo=dict(n_steps=10, batch_size=10, n_epochs=2, gamma=1., gae_lambda=.95, learning_rate=.0003,
                 clip_range=.2, ent_coef=0., vf_coef=.5, max_grad_norm=.5),
        lossSemantics='PPO updates every 10 decisions; non-update steps have null loss; no smoothing',
        evaluation='deterministic; independent process; fixed seeds; no checkpoint selection; RNG restored',
        device='cpu', torchThreads=1, workers=1, retries=0, actionTimeoutSeconds=300,
        snapshot=str(snapshot), runtimeHash=runtime_hash(HARNESS), snapshotManifestHash=file_hash(snapshot/'manifest.json'),
        launchCommand=f'out/BattleLab/rl/.venv/Scripts/python.exe Research/Level/Script/Train/train_minimal_events_recorded.py --snapshot "{snapshot}" --steps {args.steps} --representation {args.representation}')
    parameters.update(options=options, reward=reward_spec)
    with Experiment(f'minimal_events_v4_{args.steps}step_curves', parameters) as exp:
        print(f'EXPERIMENT {exp.path}', flush=True)
        for case in cases:
            write_json(exp.path/f'config/stage_{case["stageId"]}.json', case)
        reports = []
        for schema in schemas:
            representation_start = time.perf_counter()
            rep = schema['representation']
            encoder, _, contract = encoder_for(dict(obsVersion=schema['version'], representation=rep, **options), schema)
            schema = encoder.schema
            write_json(exp.path/f'config/{rep}.schema.json', schema)
            write_json(exp.path/f'config/{rep}.options.json', dict(options=options, reward=reward_spec, contract=contract))
            if hasattr(encoder, 'library'): write_json(exp.path/f'config/{rep}.references.json', encoder.library)
            history = []
            with BattleBridge(HARNESS, snapshot, exp.path/f'logs/{rep}/train', snapshot_schema=4) as bridge:
                env = LevelEnv(bridge, encoder, [cases[1]], parameters['trainSeeds'], exp.path/f'raw/{rep}/train', options.get('reward'))
                model = RecordedPPO(CandidatePolicy, env, seed=73403, device='cpu',
                    policy_kwargs=dict(network_version=schema['networkVersion'], representation=rep), **parameters['ppo'])
                initial = [p.detach().clone() for p in model.policy.parameters()]
                model.update_rows = []
                model.update_path = exp.path/f'analysis/{rep}/updates.json'
                model.recorder = StepRecorder(exp.path/f'analysis/{rep}/training_steps.json')
                model.evaluate_hook = lambda m: evaluate(exp, rep, m, encoder, cases, snapshot, parameters['evaluationSeeds'], history, options.get('reward'))
                model.evaluate_hook(model)
                model.learn(args.steps, callback=model.recorder)
                assert model.num_timesteps == len(model.recorder.rows) == args.steps
                assert len(model.update_rows) == args.steps // 10
                assert [h['step'] for h in history] == list(range(0, args.steps+1, 10))
                assert all(r['hostDecisions'] == 0 for h in history for r in h['rows'])
                assert all(torch.isfinite(p).all() for p in model.policy.parameters())
                assert any(not torch.equal(a, b) for a, b in zip(initial, model.policy.parameters()))
                checkpoint = exp.path/f'analysis/{rep}/final_engineering_only.zip'
                model.save(checkpoint, exclude=['update_rows', 'update_path', 'recorder', 'evaluate_hook'])
                write_json(checkpoint.with_suffix('.manifest.json'), dict(contract=contract, reward=reward_spec,
                    runtimeHash=parameters['runtimeHash'], snapshotManifestHash=parameters['snapshotManifestHash']))
                loaded = MaskablePPO.load(checkpoint, device='cpu')
                for a, b in zip(model.policy.parameters(), loaded.policy.parameters()):
                    torch.testing.assert_close(a, b, rtol=0, atol=0)
                drain = 0
                while bridge.pending is not None:
                    obs = encoder.encode(bridge.pending['data'])
                    action, _ = loaded.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))
                    end = bridge.step(int(action)); drain += 1
                    if end['type'] == 'terminal': terminal_reward(end)
            report = dict(representation=rep, steps=model.num_timesteps, updates=len(model.update_rows),
                          evaluations=len(history), evaluatedEpisodes=sum(h['episodes'] for h in history),
                          before=history[0]['winRate'], after=history[-1]['winRate'],
                          secondsIncludingEvaluation=time.perf_counter()-representation_start,
                          drainUntrainedDecisions=drain, saveLoadExact=True, trainingEligible=False)
            reports.append(report)
            write_json(exp.path/'analysis/result.json', dict(engineeringOnly=True, reports=reports))
            exp.append(f'- {now()}：{rep} 完成 {args.steps} 步；{len(history)} 次固定评估；通过率 {report["before"]:.2%} → {report["after"]:.2%}。\n')
        print(f'RESULT {exp.path}', flush=True)


if __name__ == '__main__':
    main()
