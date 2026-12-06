"""Frozen single-policy 6000-decision run. Evaluation pauses use verified deterministic replay."""
import copy
import json
import math
import random
import shutil
import sys
import time
from pathlib import Path
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
sys.path.insert(0,str(HERE/'reference'))
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from stable_baselines3.common.callbacks import BaseCallback
from level_challenge import config as lc
lc.REPO=ROOT; lc.OUT=ROOT/'out/BattleLab/level_challenge'
lc.HARNESS=HERE/'frozen/runtime/P10Battle.Harness.dll'
from level_challenge.config import read_json,write_json,file_hash,digest
from level_challenge.records import Experiment,now
from level_challenge.bridge import BattleBridge
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.schema_minimal_events import encoder_for
from level_challenge.trainer import evaluate_model
from level_challenge.rewards import terminal_reward as strict_terminal_reward
from level_challenge import env as env_module, trainer as trainer_module

def timeout_failure(message):
    s=message['data']['summary']
    return s.get('timedOut') is True and s.get('exitReason') in ('MaxFramesExceeded','MaxTicksExceeded')

def terminal_reward(message):
    # Explicit user override for this experiment only; preserve the original summary.
    if timeout_failure(message):return 0.
    return strict_terminal_reward(message)

env_module.terminal_reward=terminal_reward
trainer_module.terminal_reward=terminal_reward

class ExperimentBridge(BattleBridge):
    def __init__(self,*args,**kwargs):
        self.terminal_outcomes=[]
        super().__init__(*args,**kwargs)
    def _next(self,expected_applied=None):
        m=super()._next(expected_applied)
        if m['type']=='terminal':
            self.terminal_outcomes.append(dict(timeoutCountedAsFailure=timeout_failure(m),
                exitReason=m['data']['summary'].get('exitReason')))
        return m

SNAPSHOT=HERE/'frozen/data'
EXCLUDED=['recorder','update_rows','update_path','hook']

class ScheduledEnv(LevelEnv):
    def __init__(self,exp,encoder,teams,schedule):
        self.exp=exp;self.teams=teams;self.schedule=schedule;self.connection=0
        bridge=self.connect()
        super().__init__(bridge,encoder,list(teams.values()),[1],exp.path/'raw/train')
        self.actions=[];self.active_config=None;self.suspended=None;self.replays=[]

    def connect(self):
        self.connection+=1
        return ExperimentBridge(lc.HARNESS,SNAPSHOT,self.exp.path/f'logs/train_{self.connection:03d}',snapshot_schema=4)

    def reset(self,*,seed=None,options=None):
        row=self.schedule[self.serial]
        self.serial+=1;self.actions=[]
        self.active_config=copy.deepcopy(self.teams[row['teamId']])
        self.active_config['seed']=row['seed'];self.active_config['waveSeed']=row['waveSeed']
        episode=f'train_{self.serial:05d}_{row["teamId"]}'
        message=self.bridge.reset(self.active_config,self.output/episode,episode,action_timeout=300)
        self.router.records.clear()
        message,obs=self.router.advance(message,self.bridge)
        if message['type']!='decision':raise ValueError('Training episode has no controlled decision')
        self.current=obs
        return obs,{'teamId':row['teamId']}

    def step(self,action):
        self.actions.append(int(action))
        return super().step(action)

    def suspend(self,step):
        if self.bridge.pending is None:raise ValueError('Expected live training decision')
        self.suspended=dict(step=step,config=copy.deepcopy(self.active_config),actions=self.actions[:],
                            stateHash=digest(self.bridge.pending['data']),episode=self.serial)
        write_json(self.exp.path/f'analysis/suspensions/{step:05d}.json',self.suspended)
        self.bridge.close()

    def resume(self):
        saved=self.suspended
        if saved is None:return
        self.bridge=self.connect();self.encoder.validate_bridge(self.bridge)
        name=f'resume_{saved["step"]:05d}_episode_{self.serial:05d}'
        message=self.bridge.reset(saved['config'],self.exp.path/'raw/replay'/name,name,action_timeout=300)
        for action in saved['actions']:
            if message['type']!='decision':raise ValueError('Replay terminated early')
            message=self.bridge.step(action)
        if message['type']!='decision' or digest(message['data'])!=saved['stateHash']:
            raise ValueError('Replay pending snapshot mismatch')
        obs=self.encoder.encode(message['data'])
        for key in self.current:np.testing.assert_array_equal(obs[key],self.current[key])
        self.replays.append(dict(step=saved['step'],episode=self.serial,actionsReplayed=len(saved['actions']),exactSnapshot=True))
        write_json(self.exp.path/'analysis/replays.json',self.replays)
        self.suspended=None


class Recorder(BaseCallback):
    def __init__(self,exp,env):
        super().__init__();self.exp=exp;self.env=env;self.rows=[]
        self.path=exp.path/'analysis/training_steps.json'
        self.stream=(exp.path/'analysis/training_steps.ndjson').open('x',encoding='utf-8')
    def _on_step(self):
        d=self.locals
        with torch.no_grad():
            probs=self.model.policy.get_distribution(d['obs_tensor'],action_masks=d['action_masks']).distribution.probs[0].cpu().tolist()
        sorted_probs=sorted(probs,reverse=True)
        summary=d['infos'][0].get('summary')
        row=dict(step=self.num_timesteps,action=int(d['actions'][0]),reward=float(d['rewards'][0]),
                 terminal=bool(d['dones'][0]),value=float(d['values'].flatten()[0]),
                 logProbability=float(d['log_probs'].flatten()[0]),probabilities=probs,
                 topTwoProbabilityGap=sorted_probs[0]-sorted_probs[1],loss=None,
                 lossStatus='no update at collection time',
                 timeoutCountedAsFailure=bool(summary and timeout_failure({'data':{'summary':summary}})),
                 summary=None if summary is None else {k:summary.get(k) for k in ['completed','timedOut','winTeam','exitReason','frames','realSeconds']})
        self.rows.append(row);self.stream.write(json.dumps(row,ensure_ascii=False,allow_nan=False)+'\n');self.stream.flush()
        return True


class PPO(MaskablePPO):
    def train(self):
        start=time.perf_counter();super().train()
        metrics={k:float(v) if math.isfinite(float(v)) else None for k,v in self.logger.name_to_value.items() if k.startswith('train/')}
        self.update_rows.append(dict(step=self.num_timesteps,optimizerSeconds=time.perf_counter()-start,metrics=metrics))
        write_json(self.update_path,self.update_rows)
        self.recorder.rows[-1].update(loss=metrics['train/loss'],lossStatus='after actual PPO update',updateMetrics=metrics)
        write_json(self.recorder.path,self.recorder.rows)
        print(f'UPDATE step={self.num_timesteps} loss={metrics["train/loss"]}',flush=True)
        self.hook(self)


def evaluate(exp,model,encoder,teams,eval_cases,history):
    step=model.num_timesteps;start=time.perf_counter()
    state=random.getstate(),np.random.get_state(),torch.get_rng_state();mode=model.policy.training
    rows=[]
    try:
        checkpoint=exp.path/f'analysis/checkpoints/step_{step:05d}.zip'
        model.save(checkpoint,exclude=EXCLUDED)
        with ExperimentBridge(lc.HARNESS,SNAPSHOT,exp.path/f'logs/eval_{step:05d}',snapshot_schema=4) as bridge:
            for team_id,case in teams.items():
                scenarios=[c for c in eval_cases if c['teamId']==team_id]
                part=evaluate_model(model,bridge,encoder,[case],[c['seed'] for c in scenarios],
                                    exp.path/f'raw/eval_{step:05d}',team_id,artifacts='summary')
                for scenario,r,outcome in zip(scenarios,part,bridge.terminal_outcomes[-len(part):]):
                    r.update(teamId=team_id,caseId=scenario['caseId'])
                    r.update(outcome)
                    if r['hostDecisions']:raise ValueError('Unexpected fallback during evaluation')
                rows.extend(part)
                write_json(exp.path/f'analysis/eval_{step:05d}_episodes.json',rows)
                write_json(HERE/'运行状态.json',dict(status='evaluating',runId=exp.id,runPath=str(exp.path),
                    step=step,evaluationCompleted=len(rows),evaluationTotal=400,updatedAt=now()))
                print(f'EVAL step={step} team={team_id} wins={sum(r["reward"] for r in part)}/20 completed={len(rows)}/400',flush=True)
        assert len(rows)==400
        result=dict(step=step,episodes=400,wins=sum(r['reward'] for r in rows),
                    winRate=sum(r['reward'] for r in rows)/400,seconds=time.perf_counter()-start,rows=rows,
                    timeoutFailures=sum(r['timeoutCountedAsFailure'] for r in rows))
        if history:
            baseline={r['caseId']:r['reward'] for r in history[0]['rows']}
            result.update(improved=sum(r['reward']>baseline[r['caseId']] for r in rows),
                          regressed=sum(r['reward']<baseline[r['caseId']] for r in rows))
        history.append(result);write_json(exp.path/'analysis/evaluations.json',history)
        exp.append(f'- {now()}：step={step}，400局评估通过率 {result["winRate"]:.2%}；超时计失败 {result["timeoutFailures"]} 局；耗时 {result["seconds"]:.2f}s。\n')
        with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:
            f.write(f'- {now()}：第 {step} 步评估，{result["wins"]:.0f}/400，{result["winRate"]:.2%}，超时计失败 {result["timeoutFailures"]} 局，耗时 {result["seconds"]:.1f}s。\n')
    finally:
        random.setstate(state[0]);np.random.set_state(state[1]);torch.set_rng_state(state[2]);model.policy.set_training_mode(mode)


def main():
    torch.set_num_threads(1)
    manifest=read_json(HERE/'initialization_manifest.json')
    for name,sha in manifest['filesSha256'].items():
        if file_hash(HERE/name)!=sha:raise ValueError(f'Frozen initialization changed: {name}')
    cfg=read_json(HERE/'config/experiment.json');schema=read_json(HERE/'config/schema.json')
    seeds=read_json(HERE/'config/seeds.json');eval_cases=read_json(HERE/'config/evaluation_cases.json')
    schedule=read_json(HERE/'config/training_schedule.json')['episodes']
    teams={p.stem:read_json(p) for p in sorted((HERE/'config/teams').glob('*.json'),key=lambda p:int(p.stem[1:]))}
    encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=cfg['representation']),schema)
    parameters=dict(**cfg,engineeringOnly=True,launchCommand=f'out/BattleLab/rl/.venv/Scripts/python.exe "{__file__}"',
        modelSeed=seeds['modelSeed'],trainingSeeds=seeds['training'],evaluationSeeds=seeds['evaluation'],
        schemaFingerprint=schema['fingerprint'],initializationManifestSha256=file_hash(HERE/'initialization_manifest.json'),
        actualHarness=str(lc.HARNESS),actualSnapshot=str(SNAPSHOT),trainingPause='close and deterministic action-prefix replay; exact full pending snapshot checked',
        trainingActionTimeoutSeconds=300,evaluationActionTimeoutSeconds=10,protocolTimeoutSeconds=60)
    parameters.update(status='STARTING',readyToLaunch=True,pending=[],
        timeoutPolicy='User explicitly authorizes MaxFramesExceeded/MaxTicksExceeded counted as loss=0 in training and evaluation; other errors abort',
        reward='terminal win=1; battle loss or explicitly allowed simulation timeout=0; other technical errors abort',
        preflight='Full 400-case step-0 evaluation validates all 20 rosters before first training update')
    with Experiment('simple_664210_6000',parameters) as exp:
        print(f'EXPERIMENT {exp.path}',flush=True)
        shutil.copytree(HERE/'config',exp.path/'config/initialized')
        shutil.copytree(HERE/'reference',exp.path/'config/actual_reference')
        shutil.copy2(__file__,exp.path/'config/run.py')
        write_json(exp.path/'config/frozen_files.json',manifest)
        with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:
            f.write(f'\n## {exp.id}\n\n- {now()}：全新初始化664210（6000步/每2000步评估），沿用授权的超时计失败口径；数据目录：{exp.path}\n- 参数及源码已归档，单策略6000步、4次400场评估；开始前先完成固定基线评估。\n')
        write_json(HERE/'运行状态.json',dict(status='starting',runId=exp.id,runPath=str(exp.path),updatedAt=now()))
        env=None;recorder=None;start=time.perf_counter();history=[]
        try:
            env=ScheduledEnv(exp,encoder,teams,schedule)
            model=PPO(CandidatePolicy,env,seed=seeds['modelSeed'],device='cpu',
                policy_kwargs=dict(network_version=schema['networkVersion'],representation=cfg['representation']),**cfg['ppo'])
            initial=[p.detach().clone() for p in model.policy.parameters()]
            recorder=Recorder(exp,env);model.recorder=recorder;model.update_rows=[];model.update_path=exp.path/'analysis/updates.json'
            def hook(m):
                write_json(HERE/'运行状态.json',dict(status='training',runId=exp.id,runPath=str(exp.path),step=m.num_timesteps,updatedAt=now()))
                if m.num_timesteps in cfg['evaluationSteps']:
                    env.suspend(m.num_timesteps)
                    torch.save(dict(python=random.getstate(),numpy=np.random.get_state(),torch=torch.get_rng_state()),exp.path/f'analysis/suspensions/rng_{m.num_timesteps:05d}.pt')
                    evaluate(exp,m,encoder,teams,eval_cases,history)
                    env.resume()
            model.hook=hook
            evaluate(exp,model,encoder,teams,eval_cases,history)
            model.learn(cfg['totalTimesteps'],callback=recorder)
            assert model.num_timesteps==len(recorder.rows)==6000
            assert len(model.update_rows)==60
            assert [x['step'] for x in history]==cfg['evaluationSteps']
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            assert any(not torch.equal(a,b) for a,b in zip(initial,model.policy.parameters()))
            loaded=MaskablePPO.load(exp.path/'analysis/checkpoints/step_06000.zip',device='cpu')
            for a,b in zip(model.policy.parameters(),loaded.policy.parameters()):torch.testing.assert_close(a,b,rtol=0,atol=0)
            drain=0
            while env.bridge.pending is not None:
                obs=encoder.encode(env.bridge.pending['data'])
                action,_=loaded.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                end=env.bridge.step(int(action));drain+=1
                if end['type']=='terminal':terminal_reward(end)
            total=time.perf_counter()-start
            result=dict(status='completed',runId=exp.id,steps=6000,updates=60,evaluationEpisodes=1600,
                initialWinRate=history[0]['winRate'],finalWinRate=history[-1]['winRate'],
                maxWinRate=max(x['winRate'] for x in history),totalSeconds=total,
                evaluationSeconds=sum(x['seconds'] for x in history),
                nonEvaluationSeconds=total-sum(x['seconds'] for x in history),
                trainingCompletedEpisodes=sum(r['terminal'] for r in recorder.rows),
                trainingWins=sum(r['reward'] for r in recorder.rows),drainUntrainedDecisions=drain,
                trainingTimeoutFailures=sum(r['timeoutCountedAsFailure'] for r in recorder.rows),
                evaluationTimeoutFailures=sum(h['timeoutFailures'] for h in history),
                exactReplays=len(env.replays),saveLoadExact=True,trainingEligible=False)
            write_json(exp.path/'analysis/result.json',result);write_json(HERE/'结果.json',result)
            write_json(HERE/'运行状态.json',dict(**result,runPath=str(exp.path),updatedAt=now()))
            with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'- {now()}：完成；总耗时 {total:.1f}s；结果见结果.json。\n')
            print(f'RESULT {exp.path}',flush=True)
        except BaseException as exc:
            write_json(HERE/'运行状态.json',dict(status='failed',runId=exp.id,runPath=str(exp.path),error=str(exc),updatedAt=now()))
            with (HERE/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'- {now()}：失败：{exc}\n')
            raise
        finally:
            if recorder:recorder.stream.close()
            if env:env.close()

if __name__=='__main__':main()
