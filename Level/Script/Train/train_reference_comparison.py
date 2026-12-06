"""Bounded two-stage engineering comparison against frozen historical runs.

Steps are model decisions, not battles. No formal training audit is bypassed:
this separate engineering entry point explicitly marks trainingEligible=False.
"""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import json
import math
import random
import re
import shutil
import time
from pathlib import Path

import numpy as np
import torch
from sb3_contrib import MaskablePPO
from stable_baselines3.common.callbacks import BaseCallback
from level_challenge.config import REPO, OUT, read_json, write_json, digest, file_hash
from level_challenge.records import Experiment, now
from level_challenge.bridge import BattleBridge
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.contracts import encoder_for
from level_challenge.reward_progress import ProgressReward, reward_contract, load_reward_config
from level_challenge.rewards import terminal_reward as strict_terminal_reward
from level_challenge.decision_router import DecisionRouter
from level_challenge.run_budget import RunBudget

HISTORIES = {
    664111: REPO/'Research/Learn/Train/20261202_214927_简单版_664111_5000步',
    664210: REPO/'Research/Learn/Train/20261203_001254_简单版_664210_10000步',
}
STEPS = list(range(0, 10001, 1000))
EXCLUDED = ['recorder', 'update_rows', 'update_path', 'hook']


def allowed_timeout(message):
    s = message['data']['summary']
    # Legacy Core reports the limit itself in errors; no unrelated error is waived.
    limit_errors = all(re.fullmatch(r'超过 max(?:Frames|Ticks)=\d+', e) for e in s.get('errors', []))
    return (s.get('timedOut') is True and limit_errors
            and s.get('exitReason') in ('MaxFramesExceeded', 'MaxTicksExceeded'))


def win_flag(message):
    return 0 if allowed_timeout(message) else int(strict_terminal_reward(message))


class ComparisonReward(ProgressReward):
    """Explicit legacy experiment convention; never modifies raw terminal data.

    Simulation limits count as failed outcomes; R1 retains settled combat points.
Protocol/action/other technical errors still abort. No fake combat is settled.
"""
    def step(self, message):
        if message['type'] != 'terminal' or not allowed_timeout(message):
            return super().step(message)
        if not self.started:
            raise ValueError('Timeout after trajectory ended')
        if self.config['mode'] in ('r1_equal', 'r1_weighted'):
            # Only this explicitly allowed legacy limit is a failed absorbing state.
            # Preserve newly settled wins; never award the unfinished fight or a bonus.
            settled = copy.deepcopy(message)
            settled['data']['summary'] = dict(completed=True, timedOut=False, errors=[], winTeam=2)
            return super().step(settled)
        if self.config['mode'] == 'r2':
            episode, rows = self._read(message)
            if episode != self.episode or any(rows.get(k) != v for k,v in self.seen.items()):
                raise ValueError('Ledger changed during timeout')
            reward = -self.potential
            self.seen = rows
        elif self.config['mode'] == 'r3':
            # R3 holds no ledger; the timeout is a terminal loss, so Phi drops to
            # zero and the unspent potential is withdrawn exactly once.
            reward = -self.potential
        else:
            reward = 0.
        self.started = False
        self.potential = 0.
        return reward


def validate_episode_return(tracker, score, message):
    mode = tracker.config['mode']
    if mode in ('r1_equal', 'r1_weighted'):
        expected = tracker.progress + tracker.config['terminalBonus'] * win_flag(message)
    elif mode == 'r3':
        # Phi(terminal) = 0, so the episode return is the terminal reward minus
        # the start potential. That offset is structural: translating it away
        # would make Phi depend on s_0 and break the potential-function theorem.
        expected = win_flag(message) - tracker.initial_potential
    else:
        expected = win_flag(message)
    if not math.isfinite(score) or abs(score - expected) > 1e-5:
        raise ValueError('Episode return does not match configured reward accounting')


class BoundedBridge(BattleBridge):
    def __init__(self, *args, budget, bucket, **kwargs):
        self.budget, self.bucket = budget, bucket
        super().__init__(*args, **kwargs)

    def reset(self, config, output, episode, **kwargs):
        self.budget.reserve(self.bucket, dict(episode=episode, output=str(output), stageId=config['stageId']))
        return super().reset(config, output, episode, **kwargs)


class ScheduledEnv(LevelEnv):
    def __init__(self, exp, encoder, teams, schedule, runtime, snapshot, budget, stage, reward):
        self.exp, self.teams, self.schedule = exp, teams, schedule
        self.runtime, self.snapshot, self.budget, self.stage = runtime, snapshot, budget, stage
        self.connection = max([int(p.name.split('_')[1]) for p in (exp.path/'logs').glob('train_*')], default=0)
        super().__init__(self.connect('train'), encoder, list(teams.values()), [1], exp.path/'raw/train', reward)
        self.reward_tracker = ComparisonReward(reward)
        self.actions, self.replays = [], []
        self.active_config = self.episode_name = None
        self.reference_hits = 0

    def connect(self, kind):
        self.connection += 1
        return BoundedBridge(self.runtime, self.snapshot, self.exp.path/f'logs/train_{self.connection:03d}',
                             snapshot_schema=4, budget=self.budget, bucket=f'{self.stage}.{kind}')

    def reset(self, *, seed=None, options=None):
        if self.serial >= len(self.schedule):
            raise ValueError('Training schedule exhausted; no auto extension')
        row = self.schedule[self.serial]
        self.serial += 1
        self.actions = []
        self.active_config = copy.deepcopy(self.teams[row['teamId']])
        self.active_config.update(seed=row['seed'], waveSeed=row['waveSeed'])
        self.episode_name = f'train_{self.serial:05d}_{row["teamId"]}'
        message = self.bridge.reset(self.active_config, self.output/self.episode_name,
                                    self.episode_name, action_timeout=300)
        self.router.records.clear()
        message, obs = self.router.advance(message, self.bridge)
        if message['type'] != 'decision' or self.router.records:
            raise ValueError('Expected controlled-only training episode')
        self.reward_tracker.reset(message)
        self.current = obs
        return obs, {'teamId':row['teamId']}

    def step(self, action):
        self.actions.append(int(action))
        self.reference_hits += int(np.count_nonzero(np.any(self.current.get('skill_reference', np.zeros((3,80))) != 0, axis=1)))
        result = super().step(action)
        if self.router.records:
            raise ValueError('Unexpected host fallback')
        return result

    def suspend(self, step):
        if self.bridge.pending is None:
            raise ValueError('Expected pending training decision')
        self.saved = dict(step=step, config=copy.deepcopy(self.active_config), actions=self.actions[:],
                          stateHash=digest(self.bridge.pending['data']), episode=self.episode_name,
                          rewardState=copy.deepcopy(self.reward_tracker.__dict__))
        write_json(self.exp.path/f'analysis/suspensions/{step:05d}.json', self.saved)
        self.bridge.close()

    def resume(self):
        saved = self.saved
        self.bridge = self.connect('replay')
        self.encoder.validate_bridge(self.bridge)
        # Reuse the logical episode ID so ledger identities and reward state remain exact.
        message = self.bridge.reset(saved['config'], self.exp.path/f'raw/replay/{saved["step"]:05d}',
                                    saved['episode'], action_timeout=300)
        for action in saved['actions']:
            if message['type'] != 'decision':
                raise ValueError('Replay terminated early')
            message = self.bridge.step(action)
        if message['type'] != 'decision' or digest(message['data']) != saved['stateHash']:
            raise ValueError('Full replay snapshot mismatch')
        obs = self.encoder.encode(message['data'])
        for key in self.current:
            np.testing.assert_array_equal(obs[key], self.current[key])
        if self.reward_tracker.__dict__ != saved['rewardState']:
            raise ValueError('Replay changed reward tracker')
        # Subsequent resets on this connection are new training starts, not replay starts.
        self.bridge.bucket = f'{self.stage}.train'
        self.replays.append(dict(step=saved['step'], actions=len(saved['actions']), exactSnapshot=True, rewardStateUnchanged=True))
        write_json(self.exp.path/'analysis/replays.json', self.replays)


class Recorder(BaseCallback):
    def __init__(self, exp):
        super().__init__()
        self.exp, self.rows = exp, []
        name = 'training_steps.ndjson' if not hasattr(exp, 'attempt') else f'training_steps_attempt_{exp.attempt}.ndjson'
        self.stream = (exp.path/'analysis'/name).open('x', encoding='utf-8')

    def _on_step(self):
        d = self.locals
        with torch.no_grad():
            probs = self.model.policy.get_distribution(d['obs_tensor'], action_masks=d['action_masks']).distribution.probs[0].cpu().tolist()
        summary = d['infos'][0].get('summary')
        row = dict(step=self.num_timesteps, action=int(d['actions'][0]), reward=float(d['rewards'][0]),
                   terminal=bool(d['dones'][0]), winFlag=d['infos'][0].get('winFlag'),
                   value=float(d['values'].flatten()[0]), probabilities=probs, summary=summary,
                   timeoutCountedAsFailure=bool(summary and allowed_timeout({'data':{'summary':summary}})))
        self.rows.append(row)
        self.stream.write(json.dumps(row, ensure_ascii=False, allow_nan=False)+'\n')
        self.stream.flush()
        return True


class RecordedPPO(MaskablePPO):
    def train(self):
        super().train()
        metrics = {k:float(v) if math.isfinite(float(v)) else None
                   for k,v in self.logger.name_to_value.items() if k.startswith('train/')}
        self.update_rows.append(dict(step=self.num_timesteps, metrics=metrics))
        write_json(self.update_path, self.update_rows)
        print(f'UPDATE step={self.num_timesteps} loss={metrics["train/loss"]}', flush=True)
        self.hook(self)


def recover_initial_evaluation(exp, encoder, cases, reward):
    """Re-score already completed raw episodes offline; never start simulations."""
    path = exp.path/'logs/eval_00000/transport.ndjson'
    if not path.exists():
        return []
    rows = []
    active = None
    for line in path.read_text(encoding='utf-8').splitlines():
        wire = json.loads(line)
        if wire['direction'] != 'receive':
            continue
        message = json.loads(wire['raw'])
        if message['type'] not in ('decision', 'terminal'):
            continue
        if message['type'] == 'decision':
            obs = encoder.encode(message['data'])
            hits = int(np.count_nonzero(np.any(obs.get('skill_reference', np.zeros((3,80))) != 0, axis=1)))
            if active is None:
                tracker = ComparisonReward(reward)
                tracker.reset(message)
                active = dict(episode=message['episodeId'], tracker=tracker, reward=0., decisions=1, hits=hits)
            else:
                active['reward'] += active['tracker'].step(message)
                active['decisions'] += 1
                active['hits'] += hits
        else:
            if active is None or active['episode'] != message['episodeId']:
                raise ValueError('Cannot recover incomplete raw evaluation')
            score = active['reward'] + active['tracker'].step(message)
            scenario = cases[len(rows)]
            validate_episode_return(active['tracker'], score, message)
            if scenario['caseId'] != message['episodeId']:
                raise ValueError('Recovered evaluation case/return mismatch')
            rows.append(dict(**scenario, winFlag=win_flag(message), reward=score, decisions=active['decisions'],
                             referenceHits=active['hits'], timeoutCountedAsFailure=allowed_timeout(message),
                             summary=message['data']['summary']))
            active = None
    if active is not None:
        raise ValueError('Cannot resume a partially executed evaluation case without explicit recovery')
    return rows


def evaluate(exp, model, encoder, teams, cases, runtime, snapshot, budget, stage, reward, history):
    step, start = model.num_timesteps, time.perf_counter()
    state = random.getstate(), np.random.get_state(), torch.get_rng_state()
    mode = model.policy.training
    rows = recover_initial_evaluation(exp, encoder, cases, reward) if step == 0 else []
    resumed_count = len(rows)
    if step == 0 and budget.counts()[f'{stage}.eval'] != resumed_count:
        raise ValueError('Initial evaluation ledger and recovered raw episode counts disagree')
    try:
        checkpoint = exp.path/f'analysis/checkpoints/step_{step:05d}.zip'
        checkpoint.parent.mkdir(parents=True, exist_ok=True)
        if checkpoint.exists():
            if step != 0 or not rows:
                raise ValueError('Refusing to overwrite an existing checkpoint')
            saved = MaskablePPO.load(checkpoint, device='cpu')
            for a,b in zip(model.policy.parameters(), saved.policy.parameters()):
                torch.testing.assert_close(a,b,rtol=0,atol=0)
            write_json(exp.path/'analysis/eval_00000_recovered.json', rows)
        else:
            model.save(checkpoint, exclude=EXCLUDED)
        log_name = f'eval_{step:05d}' + (f'_attempt_{exp.attempt}' if resumed_count else '')
        with BoundedBridge(runtime, snapshot, exp.path/f'logs/{log_name}', snapshot_schema=4,
                           budget=budget, bucket=f'{stage}.eval', record_transport=True) as bridge:
            encoder.validate_bridge(bridge)
            router = DecisionRouter(encoder)
            for scenario in cases[resumed_count:]:
                cfg = copy.deepcopy(teams[scenario['teamId']])
                cfg.update(seed=scenario['seed'], waveSeed=scenario['waveSeed'])
                name = scenario['caseId']
                message = bridge.reset(cfg, exp.path/f'raw/eval_{step:05d}/{name}', name, artifacts='summary')
                router.records.clear()
                message, obs = router.advance(message, bridge)
                if message['type'] != 'decision':
                    raise ValueError('Evaluation without controlled decisions')
                tracker = ComparisonReward(reward)
                tracker.reset(message)
                episode_return = 0.
                count = hits = 0
                while message['type'] == 'decision':
                    hits += int(np.count_nonzero(np.any(obs.get('skill_reference', np.zeros((3,80))) != 0, axis=1)))
                    action, _ = model.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))
                    message = bridge.step(int(action))
                    message, obs = router.advance(message, bridge)
                    episode_return += tracker.step(message)
                    count += 1
                if router.records:
                    raise ValueError('Unexpected evaluation fallback')
                win = win_flag(message)
                validate_episode_return(tracker, episode_return, message)
                rows.append(dict(**scenario, winFlag=win, reward=episode_return, decisions=count,
                                 referenceHits=hits, timeoutCountedAsFailure=allowed_timeout(message),
                                 summary=message['data']['summary']))
                if len(rows) % 20 == 0:
                    write_json(exp.path/f'analysis/eval_{step:05d}_episodes.json', rows)
                    write_json(exp.path/'analysis/status.json', dict(stageId=stage, step=step, status='evaluating',
                               evaluationCompleted=len(rows), evaluationTotal=400, updatedAt=now(), counts=budget.counts()))
                    print(f'EVAL stage={stage} step={step} completed={len(rows)}/400 wins={sum(r["winFlag"] for r in rows)}', flush=True)
        if len(rows) != 400:
            raise ValueError('Incomplete fixed evaluation')
        result = dict(step=step, episodes=len(rows), wins=sum(r['winFlag'] for r in rows),
                      winRate=sum(r['winFlag'] for r in rows)/len(rows), seconds=time.perf_counter()-start,
                      timeoutFailures=sum(r['timeoutCountedAsFailure'] for r in rows),
                      referenceHits=sum(r['referenceHits'] for r in rows), recoveredWithoutRerun=resumed_count)
        history.append(result)
        write_json(exp.path/'analysis/evaluations.json', history)
        exp.append(f'- {now()}：{stage}，step={step}，{result["wins"]}/400，通过率 {result["winRate"]:.2%}；超时计未通过 {result["timeoutFailures"]}。\n')
    finally:
        random.setstate(state[0])
        np.random.set_state(state[1])
        torch.set_rng_state(state[2])
        model.policy.set_training_mode(mode)


def resume_record(path):
    exp = Experiment.__new__(Experiment)
    exp.path, exp.id = Path(path).resolve(), Path(path).name
    exp.start, exp.record = time.monotonic(), OUT/'实验记录.md'
    exp.parameters = read_json(exp.path/'config/parameters.json')
    exp.attempt = 1 + max([int(p.name.split('_')[1]) for p in (exp.path/'config').glob('attempt_*')], default=1)
    attempt = exp.path/f'config/attempt_{exp.attempt}'
    attempt.mkdir(exist_ok=False)
    shutil.copy2(__file__, attempt/'train_reference_comparison.py')
    exp.append(f'- {now()}：attempt {exp.attempt}，修正历史模拟上限提示的评分兼容；离线恢复已完成初始评估，不重跑、不增加预算。\n')
    return exp


def run_stage(campaign, stage, budget, options, resume=False, total_steps=10000, eval_interval=1000, train_limit=2000):
    if total_steps <= 0 or eval_interval <= 0 or total_steps % eval_interval or eval_interval % 100:
        raise ValueError("Steps must align with evaluation interval and 100-step PPO rollouts")
    evaluation_steps = list(range(0, total_steps + 1, eval_interval))
    source = HISTORIES[stage]
    cfg = read_json(source/'config/experiment.json')
    schema = read_json(source/'config/schema.json')
    seeds = read_json(source/'config/seeds.json')
    cases = read_json(source/'config/evaluation_cases.json')
    schedule = read_json(source/'config/training_schedule.json')['episodes']
    teams = {p.stem:read_json(p) for p in sorted((source/'config/teams').glob('*.json'))}
    assert len(cases) == 400 and len({r['caseId'] for r in cases}) == 400 and len(teams) == 20
    assert len(schedule) == 2000 and cfg['ppo']['n_steps'] == 100 and cfg['ppo']['gamma'] == 1
    assert all(c['stageId'] == stage for c in teams.values())
    schedule = [dict(schedule[i % len(schedule)], episode=i + 1) for i in range(train_limit)]
    runtime = campaign.path/'config/runtime/P10Battle.Harness.dll'
    snapshot = campaign.path/f'config/data_{stage}'
    if not resume and not snapshot.exists():
        shutil.copytree(source/'frozen/data', snapshot)
    encoder, _, contract = encoder_for(dict(obsVersion=schema['version'], representation=cfg['representation'], **options), schema)
    parameters = dict(stageId=stage, steps=total_steps, evaluationSteps=evaluation_steps, evaluationCases=400,
                      trainStartLimit=train_limit, schedulePolicy="Repeat frozen historical schedule cyclically; no evaluation seeds",
                      ppo=cfg['ppo'], modelSeed=seeds['modelSeed'], options=options,
                      rewardContract=reward_contract(options['reward']), contract=contract,
                      campaignId=campaign.id, budgetLimits=budget.limits, historicalSource=str(source),
                      runtime=str(runtime), snapshot=str(snapshot), workers=1, retries=0,
                      engineeringOnly=True, trainingEligible=False,
                      timeoutPolicy='Legacy simulation-limit timeout counts as absorbing zero score; raw summary retained; all other errors abort',
                      launchCommand=campaign.parameters.get('launchCommand',
                          'out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Train/train_reference_comparison.py'))
    existing = campaign.path/f'analysis/stage_{stage}.json'
    reward_mode = reward_contract(options['reward'])['rewardConfig']['mode']
    record = resume_record(read_json(existing)['runPath']) if resume else Experiment(f'reference_{reward_mode}_{stage}_{total_steps}', parameters)
    with record as exp:
        if not resume:
            shutil.copytree(source/'config', exp.path/'config/historical')
        write_json(exp.path/'config/training_schedule.json', dict(onExhaustion='error', episodes=schedule))
        write_json(exp.path/'config/schema.json', encoder.schema)
        write_json(exp.path/'config/observation.json', encoder.describe())
        write_json(exp.path/'config/runtime_hashes.json', {p.name:file_hash(p) for p in runtime.parent.iterdir() if p.is_file()})
        write_json(exp.path/'config/reference.json', encoder.library if hasattr(encoder, 'library') else None)
        write_json(campaign.path/f'analysis/stage_{stage}.json', dict(runPath=str(exp.path), status='running'))
        print(f'EXPERIMENT stage={stage} path={exp.path}', flush=True)
        env = recorder = None
        history = []
        start = time.perf_counter()
        try:
            env = ScheduledEnv(exp, encoder, teams, schedule, runtime, snapshot, budget, stage, options['reward'])
            model = RecordedPPO(CandidatePolicy, env, seed=seeds['modelSeed'], device='cpu',
                                policy_kwargs=dict(network_version=encoder.schema['networkVersion'], representation=cfg['representation']), **cfg['ppo'])
            initial = [p.detach().clone() for p in model.policy.parameters()]
            recorder = Recorder(exp)
            model.recorder, model.update_rows = recorder, []
            model.update_path = exp.path/'analysis/updates.json'
            def hook(m):
                if m.num_timesteps % eval_interval == 0:
                    env.suspend(m.num_timesteps)
                    evaluate(exp, m, encoder, teams, cases, runtime, snapshot, budget, stage, options['reward'], history)
                    if m.num_timesteps < total_steps:
                        env.resume()
            model.hook = hook
            evaluate(exp, model, encoder, teams, cases, runtime, snapshot, budget, stage, options['reward'], history)
            model.learn(total_steps, callback=recorder)
            assert model.num_timesteps == len(recorder.rows) == total_steps and len(model.update_rows) == total_steps // 100
            assert [h['step'] for h in history] == evaluation_steps
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            assert any(not torch.equal(a,b) for a,b in zip(initial, model.policy.parameters()))
            loaded = MaskablePPO.load(exp.path/f'analysis/checkpoints/step_{total_steps:05d}.zip', device='cpu')
            for a,b in zip(model.policy.parameters(), loaded.policy.parameters()):
                torch.testing.assert_close(a,b,rtol=0,atol=0)
            result = dict(status='completed', stageId=stage, runPath=str(exp.path), steps=total_steps, updates=total_steps // 100,
                          evaluationEpisodes=len(evaluation_steps) * 400, initialWinRate=history[0]['winRate'], finalWinRate=history[-1]['winRate'],
                          maxWinRate=max(h['winRate'] for h in history), seconds=time.perf_counter()-start,
                          parameters=sum(p.numel() for p in model.policy.parameters()),
                          trainingCompletedEpisodes=sum(r['terminal'] for r in recorder.rows),
                          trainingWins=sum(r['winFlag'] or 0 for r in recorder.rows),
                          trainingTimeoutFailures=sum(r['timeoutCountedAsFailure'] for r in recorder.rows),
                          evaluationTimeoutFailures=sum(h['timeoutFailures'] for h in history),
                          trainingReferenceHits=env.reference_hits, replayCount=len(env.replays),
                          saveLoadExact=True, trainingEligible=False, budgetCounts=budget.counts())
            write_json(exp.path/'analysis/result.json', result)
            write_json(exp.path/'analysis/status.json', result)
            write_json(campaign.path/f'analysis/stage_{stage}.json', result)
            return result
        finally:
            write_json(exp.path/'analysis/budget_counts.json', budget.counts())
            if recorder:
                recorder.stream.close()
            if env:
                env.close()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--options', type=Path, help='Independent reward and skillDamageInput switches')
    parser.add_argument('--reward-config', type=Path, help='Standalone reward JSON; overrides reward in --options')
    parser.add_argument('--dry-run', action='store_true')
    parser.add_argument('--resume-campaign', type=Path, help='Only supports recovery before the first training step')
    args = parser.parse_args()
    if args.resume_campaign:
        args.resume_campaign = args.resume_campaign.resolve()
    options = read_json(args.options) if args.options else dict(
        skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(REPO/'Docs/Analysis/Skill/Latest/skill_benchmark_reference_v1.json')),
        reward=load_reward_config(REPO/'Research/Level/Script/configs/reward_weighted.json'))
    if args.reward_config:
        options['reward'] = load_reward_config(args.reward_config)
    if set(options) != {'skillDamageInput', 'reward'}:
        raise ValueError('Expected exactly both switch configurations')
    reward_mode = reward_contract(options['reward'])['rewardConfig']['mode']
    limits = {'total':12818}
    for stage in HISTORIES:
        limits.update({f'{stage}.train':2000, f'{stage}.eval':4400, f'{stage}.replay':9})
    parameters = dict(stages=list(HISTORIES), stepsPerStage=10000, evaluationSteps=STEPS,
                      evaluationEpisodes=8800, limits=limits, workers=1, retries=0, options=options,
                      engineeringOnly=True, trainingEligible=False)
    if args.dry_run:
        print(json.dumps(parameters, ensure_ascii=False, indent=2))
        return
    torch.set_num_threads(1)
    # Verify historical engine identity before any simulation.
    runtime = REPO/'out/BattleLab/level_harness_historical_core'
    for stage, source in HISTORIES.items():
        for name in ('P10Battle.Core.dll', 'P10Framework.dll'):
            if file_hash(runtime/name) != file_hash(source/'frozen/runtime'/name):
                raise ValueError(f'Historical engine mismatch: {stage} {name}')
    if args.resume_campaign:
        old = read_json(args.resume_campaign/'config/parameters.json')
        if old['limits'] != limits or old['options'] != options:
            raise ValueError('Cannot change campaign budget or experiment options')
        budget = RunBudget(args.resume_campaign/'config/budget.sqlite', limits)
        counts = budget.counts()
        if counts['664111.train'] or counts['664111.replay'] or counts['664210.eval'] or counts['664210.train']:
            raise ValueError('Only initial evaluation recovery is supported')
        if (args.resume_campaign/'analysis/result.json').exists():
            raise ValueError('Campaign already complete')
    record = resume_record(args.resume_campaign) if args.resume_campaign else Experiment(f'reference_{reward_mode}_two_stage_campaign', parameters)
    with record as campaign:
        if args.resume_campaign:
            options = read_json(campaign.path/'config/effective_options.json')
        else:
            shutil.copytree(runtime, campaign.path/'config/runtime')
        if options['skillDamageInput']['enabled'] and not args.resume_campaign:
            reference = campaign.path/'config/skill_reference.json'
            shutil.copy2(options['skillDamageInput']['reference'], reference)
            options = copy.deepcopy(options)
            options['skillDamageInput']['reference'] = str(reference)
        write_json(campaign.path/'config/effective_options.json', options)
        write_json(campaign.path/'config/reward_effective.json', reward_contract(options['reward'])['rewardConfig'])
        write_json(OUT/'reference_comparison_latest.json', dict(campaignPath=str(campaign.path), startedAt=now()))
        budget = RunBudget(campaign.path/'config/budget.sqlite', limits)
        try:
            results = [run_stage(campaign, stage, budget, options, resume=bool(args.resume_campaign and stage == 664111)) for stage in HISTORIES]
            write_json(campaign.path/'analysis/result.json', dict(status='completed', stages=results, counts=budget.counts(), limits=limits))
        finally:
            write_json(campaign.path/'analysis/budget_counts.json', budget.counts())


if __name__ == '__main__':
    main()
