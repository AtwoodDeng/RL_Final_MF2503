"""Recorded real-Core 10-decision engineering comparison; no formal training gate.

Each minimal representation starts fresh. Six stages and two held-out game seeds
are evaluated before/after. Incomplete wide sources are recorded, never zero-filled.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy
import math
import time

import torch
from sb3_contrib import MaskablePPO

from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS, OUT, file_hash, read_json, runtime_hash, snapshot_path, write_json
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.records import Experiment, now
from level_challenge.rewards import terminal_reward
from level_challenge.schema_v3 import FALLBACK_REASONS, create_schema, encoder_for
from level_challenge.trainer import evaluate_model


class MeasuredPPO(MaskablePPO):
    def train(self):
        start = time.perf_counter()
        super().train()
        metrics = {}
        for key, value in self.logger.name_to_value.items():
            if key.startswith('train/'):
                number = float(value)
                metrics[key] = number if math.isfinite(number) else None
        row = dict(step=self.num_timesteps, optimizerSeconds=time.perf_counter()-start,
                   elapsedTrainingSeconds=time.perf_counter()-self.measurement_start,
                   metrics=metrics)
        self.update_rows.append(row)
        write_json(self.metrics_path, self.update_rows)
        print(f'UPDATE step={self.num_timesteps} loss={metrics.get("train/loss")}', flush=True)


class MeasuredEnv(LevelEnv):
    def step(self, action):
        start = time.perf_counter()
        observation, reward, terminated, truncated, info = super().step(action)
        self.step_rows.append(dict(step=len(self.step_rows)+1, episode=self.serial,
                                   action=int(action), reward=float(reward), terminated=terminated,
                                   coreSeconds=time.perf_counter()-start,
                                   summary=info.get('summary')))
        write_json(self.steps_path, self.step_rows)
        return observation, reward, terminated, truncated, info


def evaluation_summary(rows):
    controlled = [r for r in rows if r['decisions'] > 0]
    return dict(episodes=len(rows), wins=sum(r['reward'] for r in rows),
                winRate=sum(r['reward'] for r in rows)/len(rows),
                modelDecisions=sum(r['decisions'] for r in rows),
                hostDecisions=sum(r['hostDecisions'] for r in rows),
                hostOnlyEpisodes=len(rows)-len(controlled),
                controlledEpisodes=len(controlled),
                controlledEpisodeWinRate=sum(r['reward'] for r in controlled)/len(controlled) if controlled else None)


def evaluate(exp, rep, phase, model, encoder, cases, seeds, snapshot):
    start = time.perf_counter()
    rows = []
    with BattleBridge(HARNESS, snapshot, exp.path/f'logs/{rep}/{phase}', snapshot_schema=3) as bridge:
        for case in cases:
            part = evaluate_model(model, bridge, encoder, [case], seeds,
                                  exp.path/f'raw/{rep}/{phase}', f'{phase}_{case["stageId"]}')
            rows.extend(part)
            write_json(exp.path/f'analysis/{rep}/{phase}_episodes.json', rows)
            print(f'{rep} {phase} stage={case["stageId"]} wins={sum(r["reward"] for r in part)}/{len(part)}', flush=True)
    result = dict(seconds=time.perf_counter()-start, rows=rows, **evaluation_summary(rows))
    write_json(exp.path/f'analysis/{rep}/{phase}.json', result)
    return result


def run_minimal(exp, rep, cases, snapshot, parameters):
    start = time.perf_counter()
    schema = create_schema(rep, 'mixed', FALLBACK_REASONS)
    encoder, _, _ = encoder_for(dict(obsVersion=schema['version'], representation=rep), schema)
    write_json(exp.path/f'config/{rep}.schema.json', schema)
    train_case = next(c for c in cases if c['stageId'] == 663111)
    # Model construction requires spaces only. Start the training process after
    # baseline evaluation so no live decision waits while evaluation runs.
    env = MeasuredEnv(None, encoder, [train_case], [parameters['trainGameSeed']], exp.path/f'raw/{rep}/train')
    env.step_rows = []
    env.steps_path = exp.path/f'analysis/{rep}/training_steps.json'
    model = MeasuredPPO(CandidatePolicy, env, seed=parameters['modelSeed'], device='cpu',
                        policy_kwargs=dict(network_version=schema['networkVersion'], representation=rep),
                        **parameters['ppo'])
    model.update_rows = []
    model.metrics_path = exp.path/f'analysis/{rep}/updates.json'
    initial = [p.detach().clone() for p in model.policy.parameters()]
    initial_checkpoint = exp.path/f'analysis/{rep}/initial_engineering_only.zip'
    model.save(initial_checkpoint, exclude=['update_rows', 'metrics_path'])
    pre = evaluate(exp, rep, 'before', model, encoder, cases, parameters['evaluationSeeds'], snapshot)
    with BattleBridge(HARNESS, snapshot, exp.path/f'logs/{rep}/train', snapshot_schema=3) as bridge:
        env.bridge = bridge
        model.measurement_start = time.perf_counter()
        model.learn(total_timesteps=10)
        training_seconds = time.perf_counter()-model.measurement_start
        assert model.num_timesteps == len(env.step_rows) == 10
        assert len(model.update_rows) == 2
        changed = any(not torch.equal(a, b) for a, b in zip(initial, model.policy.parameters()))
        if not changed or not all(torch.isfinite(p).all() for p in model.policy.parameters()):
            raise ValueError('Parameters did not update finitely')
        checkpoint = exp.path/f'analysis/{rep}/final_engineering_only.zip'
        model.save(checkpoint, exclude=['update_rows', 'metrics_path', 'measurement_start'])
        loaded = MaskablePPO.load(checkpoint, device='cpu')
        for a, b in zip(model.policy.parameters(), loaded.policy.parameters()):
            torch.testing.assert_close(a, b, rtol=0, atol=0)
        # Finish the pending game only to preserve a real terminal artifact. These
        # extra decisions are explicitly excluded from training steps/metrics.
        drain_start = time.perf_counter()
        drain = 0
        while bridge.pending is not None:
            message, obs = env.router.advance(bridge.pending, bridge)
            if message['type'] == 'terminal':
                terminal_reward(message)
                break
            action, _ = loaded.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))
            message = bridge.step(int(action))
            drain += 1
            if message['type'] == 'terminal':
                terminal_reward(message)
        drain_seconds = time.perf_counter()-drain_start
    post = evaluate(exp, rep, 'after', loaded, encoder, cases, parameters['evaluationSeeds'], snapshot)
    pairs = []
    for a, b in zip(pre['rows'], post['rows']):
        assert (a['stageId'], a['seed']) == (b['stageId'], b['seed'])
        pairs.append(dict(stageId=a['stageId'], seed=a['seed'], beforeWin=a['reward'], afterWin=b['reward'],
                          beforeModelDecisions=a['decisions'], afterModelDecisions=b['decisions']))
    first = model.update_rows[0]['metrics']['train/loss']
    last = model.update_rows[-1]['metrics']['train/loss']
    completed = [r for r in env.step_rows if r['terminated']]
    result = dict(representation=rep, status='completed', engineeringOnly=True, formalResumeCompatible=False,
                  actualSteps=model.num_timesteps, updates=len(model.update_rows), trainingSeconds=training_seconds,
                  totalSeconds=time.perf_counter()-start, drainSeconds=drain_seconds, drainUntrainedDecisions=drain,
                  dimensions=encoder.describe(), parameters=sum(p.numel() for p in model.policy.parameters()),
                  parameterUpdate=changed, saveLoadExact=True, lossFirstUpdate=first, lossLastUpdate=last,
                  lossDelta=last-first, lossDropPercent=(first-last)/abs(first)*100 if first else None,
                  lossInterpretation='Different rollouts: descriptive change, not convergence evidence or initial loss',
                  trainingCompletedEpisodes=len(completed), trainingWins=sum(r['reward'] for r in completed),
                  before=pre, after=post, paired=pairs, winRateDelta=post['winRate']-pre['winRate'],
                  improvedPairs=sum(r['afterWin'] > r['beforeWin'] for r in pairs),
                  regressedPairs=sum(r['afterWin'] < r['beforeWin'] for r in pairs))
    write_json(exp.path/f'analysis/{rep}/result.json', result)
    exp.append(f'- {now()}：{rep} 完成10步/2次更新；训练 {training_seconds:.3f}s；独立评估通过率 '
               f'{pre["winRate"]:.2%} → {post["winRate"]:.2%}；实际终局 {len(completed)} 个；排除收尾动作 {drain} 个。\n')
    return result


def probe_wide(exp, cases, snapshot, parameters):
    start = time.perf_counter()
    case = copy.deepcopy(next(c for c in cases if c['stageId'] == 663111))
    case['seed'] = case['waveSeed'] = parameters['trainGameSeed']
    with BattleBridge(HARNESS, snapshot, exp.path/'logs/wide_mechanism/probe', snapshot_schema=3) as bridge:
        message = bridge.reset(case, exp.path/'raw/wide_mechanism/probe', 'wide_probe', action_timeout=300)
        write_json(exp.path/'analysis/wide_mechanism/first_snapshot.json', message)
        mechanisms = message['data'].get('mechanisms', {})
        if mechanisms.get('status') == 'Complete':
            raise ValueError('Wide source status changed; re-audit before using this probe')
        result = dict(representation='wide_mechanism', status='blocked', requestedSteps=10, actualSteps=0,
                      dimensions=1974, mechanismStatus=mechanisms.get('status'),
                      reasons=mechanisms.get('unsupported'),
                      trainingSeconds=None, lossFirstUpdate=None, lossLastUpdate=None, winRateDelta=None,
                      probeSeconds=time.perf_counter()-start,
                      episodeAbortedAtFirstDecision=True,
                      reason='Complete mechanism exporter and audited graph registry are missing; no dummy graph training')
    write_json(exp.path/'analysis/wide_mechanism/result.json', result)
    exp.append(f'- {now()}：wide_mechanism 阻断，真实首个快照 status={result["mechanismStatus"]}；'
               '训练0/10步，缺少完整机制图与注册表；探针在首决策结束，不计为失败对局。\n')
    return result


def main():
    torch.set_num_threads(1)
    snapshot = snapshot_path()
    stages = [662111, 663111, 664111, 662210, 663210, 664210]
    cases = [read_json(OUT/f'stage66/config/{s}.json') for s in stages]
    parameters = dict(engineeringOnly=True, formalTrainingEligible=False,
                      purpose='10 real model decisions per minimal representation; honest wide readiness probe',
                      launchCommand='out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Verify/compare_v3_10steps.py',
                      representations=['minimal_onehot', 'minimal_embedding', 'wide_mechanism'],
                      trainStage=663111, trainGameSeed=20261202, modelSeed=73403,
                      evaluationStages=stages, evaluationSeeds=[20261203, 20261204],
                      requestedStepsPerRepresentation=10, stepUnit='model decision, excluding host and drain actions',
                      ppo=dict(n_steps=5, batch_size=5, n_epochs=1, gamma=1., gae_lambda=.95,
                               learning_rate=3e-4, clip_range=.2, ent_coef=.01, vf_coef=.5, max_grad_norm=.5),
                      evaluation='deterministic initial/final checkpoints; paired held-out seeds; no checkpoint selection',
                      routingMode='mixed', fallbackPolicy='first_legal_v1', fallbackReasons=list(FALLBACK_REASONS),
                      device='cpu', torchThreads=1, workers=1, retries=0, protocolTimeoutSeconds=60,
                      trainingActionTimeoutSeconds=300, evaluationActionTimeoutSeconds=10,
                      snapshot=str(snapshot), runtimeHash=runtime_hash(HARNESS),
                      snapshotManifestHash=file_hash(snapshot/'manifest.json'))
    with Experiment('v3_10step_compare', parameters) as exp:
        print(f'EXPERIMENT {exp.path}', flush=True)
        for case in cases:
            write_json(exp.path/f'config/stage_{case["stageId"]}.json', case)
        results = [probe_wide(exp, cases, snapshot, parameters)]
        write_json(exp.path/'analysis/result.json', dict(status='running', reports=results))
        for rep in ('minimal_onehot', 'minimal_embedding'):
            results.append(run_minimal(exp, rep, cases, snapshot, parameters))
            write_json(exp.path/'analysis/result.json', dict(status='running', reports=results))
        write_json(exp.path/'analysis/result.json', dict(status='partial_wide_blocked',
                   completedTrainingVariants=2, blockedTrainingVariants=1, totalTrainedSteps=20,
                   totalHeldOutEvaluationEpisodes=48, elapsedSeconds=time.monotonic()-exp.start, reports=results))
        exp.append(f'- {now()}：实验结束：两种极简各10步；48场训练前后独立种子评估；宽版0/10步，仍阻断。\n')
        print(f'RESULT {exp.path}', flush=True)


if __name__ == '__main__':
    main()
