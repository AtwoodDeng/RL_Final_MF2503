"""Original V4/R0 PPO on a frozen suite package; held-out teams are never training inputs."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import importlib.metadata
import random
import sys
from pathlib import Path
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from level_challenge.config import OUT,read_json,write_json,file_hash
from level_challenge.records import Experiment
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from Train.train_reference_comparison import (ScheduledEnv,RecordedPPO,Recorder,BoundedBridge,ComparisonReward,
    validate_episode_return,win_flag,allowed_timeout,EXCLUDED)


class IsolatedScheduledEnv(ScheduledEnv):
    def connect(self,kind):
        self.connection+=1
        return IsolatedBridge(BoundedBridge,self.runtime,self.snapshot,self.exp.path/f'logs/train_{self.connection:03d}',
                              snapshot_schema=4,budget=self.budget,bucket=f'{self.stage}.{kind}')


def evaluate(exp,stage,model,enc,teams,cases,runtime,data,budget,reward,label,bucket='eval'):
    state=random.getstate(),np.random.get_state(),torch.get_rng_state();mode=model.policy.training;rows=[]
    try:
        with IsolatedBridge(BoundedBridge,runtime,data,exp.path/f'logs/{label}',snapshot_schema=4,
                           budget=budget,bucket=f'{stage}.{bucket}') as bridge:
            enc.validate_bridge(bridge)
            for case in cases:
                cfg=copy.deepcopy(teams[case['teamId']]);cfg.update(seed=case['seed'],waveSeed=case['seed'])
                msg=bridge.reset(cfg,exp.path/f'raw/{label}/{case["caseId"]}',case['caseId'],action_timeout=300)
                tracker=ComparisonReward(reward);tracker.reset(msg);score=0.;actions=[]
                while msg['type']=='decision':
                    obs=enc.encode(msg['data'])
                    action=int(model.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))[0])
                    assert obs['mask'][action]
                    actions.append(action);msg=bridge.step(action);score+=tracker.step(msg)
                assert actions
                validate_episode_return(tracker,score,msg)
                rows.append(dict(**case,win=win_flag(msg),reward=score,actions=actions,
                                 timeout=allowed_timeout(msg),summary=msg['data']['summary']))
        write_json(exp.path/f'analysis/{label}.json',rows)
        return rows
    finally:
        random.setstate(state[0]);np.random.set_state(state[1]);torch.set_rng_state(state[2]);model.policy.set_training_mode(mode)


def run(package,stage,steps,interval,train_limit,validation_seed_count,smoke):
    cfg=read_json(package/f'config/stages/{stage}/training.json')
    schema=read_json(package/'config/schema.json');seeds=read_json(package/f'config/stages/{stage}/seeds.json')
    teams={p.stem:read_json(p) for p in sorted((package/f'config/stages/{stage}/train').glob('*.json'))}
    assert len(teams)==50 and all(k.startswith('Train') for k in teams)
    options=cfg['options'];assert not options['skillDamageInput']['enabled'] and not options['reward']['enabled']
    enc,_,contract=encoder_for(dict(obsVersion=cfg['obsVersion'],representation=cfg['representation'],**options),schema)
    runtime=package/'frozen/runtime/P10Battle.Harness.dll';data=package/'frozen/data'
    if smoke:
        train_seeds=seeds['preparation'][3:10];val_seeds=[seeds['preparation'][11]];validation_teams=list(teams)[:2]
    else:
        train_seeds=seeds['train'];val_seeds=seeds['validation'][:validation_seed_count];validation_teams=list(teams)
        assert len(val_seeds)==validation_seed_count
    schedule=[dict(episode=i+1,teamId=list(teams)[i%50],seed=train_seeds[(i//50)%len(train_seeds)],
                   waveSeed=train_seeds[(i//50)%len(train_seeds)]) for i in range(train_limit)]
    cases=[dict(caseId=f'{t}_V{i:03d}',teamId=t,seed=s) for t in validation_teams for i,s in enumerate(val_seeds)]
    evaluation_steps=list(range(0,steps+1,interval))
    limits={f'{stage}.train':train_limit,f'{stage}.eval':len(cases)*len(evaluation_steps),
            f'{stage}.replay':max(0,len(evaluation_steps)-2),f'{stage}.inference':1}
    limits['total']=sum(limits.values())
    parameters=dict(stageId=stage,sourcePackage=str(package),steps=steps,ppo=cfg['ppo'],limits=limits,
                    options=options,contract=contract,modelSeed=20261204+stage,workers=1,retries=0,
                    engineeringOnly=True,trainingEligible=False,smoke=smoke,testCasesUsed=0,
                    evaluationSteps=evaluation_steps,validationCases=len(cases),trainLimit=train_limit,
                    processIsolation='fresh Core process for every episode')
    with Experiment('suite_original_'+('smoke' if smoke else 'train')+f'_{stage}',parameters) as exp:
        write_json(exp.path/'config/training_schedule.json',dict(episodes=schedule))
        write_json(exp.path/'config/evaluation_cases.json',cases);write_json(exp.path/'config/schema.json',schema)
        write_json(exp.path/'config/teams.json',teams)
        budget=RunBudget(exp.path/'config/budget.sqlite',limits)
        env=IsolatedScheduledEnv(exp,enc,teams,schedule,runtime,data,budget,stage,options['reward']);recorder=Recorder(exp)
        history=[]
        try:
            model=RecordedPPO(CandidatePolicy,env,seed=parameters['modelSeed'],device='cpu',**cfg['ppo'],
                              policy_kwargs=dict(network_version=schema['networkVersion'],representation=cfg['representation']))
            before=[p.detach().clone() for p in model.policy.parameters()]
            model.recorder=recorder;model.update_rows=[];model.update_path=exp.path/'analysis/updates.json'
            def check(m):
                step=m.num_timesteps
                checkpoint=exp.path/f'analysis/checkpoints/step_{step:05d}.zip';checkpoint.parent.mkdir(exist_ok=True)
                m.save(checkpoint,exclude=EXCLUDED)
                rows=evaluate(exp,stage,m,enc,teams,cases,runtime,data,budget,options['reward'],f'eval_{step:05d}')
                history.append(dict(step=step,episodes=len(rows),wins=sum(r['win'] for r in rows),
                                    winRate=sum(r['win'] for r in rows)/len(rows)))
                write_json(exp.path/'analysis/evaluations.json',history)
                return rows
            def hook(m):
                if m.num_timesteps%interval==0:
                    env.suspend(m.num_timesteps);check(m)
                    if m.num_timesteps<steps:env.resume()
            model.hook=hook
            # Do not keep an idle training process alive during initial evaluation.
            env.bridge.close()
            check(model)
            env.bridge=env.connect('train');enc.validate_bridge(env.bridge)
            model.learn(steps,callback=recorder)
            assert model.num_timesteps==len(recorder.rows)==steps
            assert len(model.update_rows)==steps//cfg['ppo']['n_steps']
            assert [r['step'] for r in history]==evaluation_steps
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            assert any(not torch.equal(a,b) for a,b in zip(before,model.policy.parameters()))
            loaded=MaskablePPO.load(exp.path/f'analysis/checkpoints/step_{steps:05d}.zip',device='cpu')
            assert all(torch.equal(a,b) for a,b in zip(model.policy.parameters(),loaded.policy.parameters()))
            inference=evaluate(exp,stage,loaded,enc,teams,cases[:1],runtime,data,budget,options['reward'],'loaded_inference','inference')
            original=read_json(exp.path/f'analysis/eval_{steps:05d}.json')[0]
            assert inference[0]['actions']==original['actions'] and inference[0]['reward']==original['reward']
            result=dict(passed=True,stage=stage,steps=steps,updates=len(model.update_rows),
                        parameterUpdate=True,saveLoadExact=True,independentInference=True,replayCount=len(env.replays),
                        testCasesUsed=0,budgetCounts=budget.counts(),history=history,runPath=str(exp.path),
                        engineeringOnly=True,trainingEligible=False,processIsolation='fresh Core process per episode')
            write_json(exp.path/'analysis/result.json',result)
            if smoke:write_json(package/f'analysis/smoke_{stage}.json',result)
            print(f'SUITE {stage} {steps} steps PASS',flush=True)
        finally:
            recorder.stream.close();env.close();write_json(exp.path/'analysis/budget_counts.json',budget.counts())


def main():
    p=argparse.ArgumentParser();p.add_argument('--package',type=Path,required=True);p.add_argument('--stage',type=int)
    p.add_argument('--smoke',action='store_true');p.add_argument('--dry-run',action='store_true')
    p.add_argument('--steps',type=int);p.add_argument('--eval-every',type=int);p.add_argument('--max-train-starts',type=int)
    p.add_argument('--validation-seeds',type=int)
    args=p.parse_args();package=args.package.resolve();stages=read_json(package/'config/parameters.json')['stages']
    if args.stage is not None:assert args.stage in stages;stages=[args.stage]
    if args.smoke:steps,interval,limit,nseeds=200,100,201,1
    else:
        if not all([args.steps,args.eval_every,args.max_train_starts,args.validation_seeds]):
            p.error('Explicit steps, eval-every, max-train-starts and validation-seeds required')
        steps,interval,limit,nseeds=args.steps,args.eval_every,args.max_train_starts,args.validation_seeds
        manifest=read_json(package/'config/prepared_manifest.json')
        assert manifest['engineeringPreflightPassed']
        for path,sha in manifest['files'].items():assert file_hash(package/path)==sha,path
        from level_challenge.config import REPO
        for path,sha in manifest['sourceFiles'].items():assert file_hash(REPO/path)==sha,path
        environment=read_json(package/'config/python_environment.json')
        assert sys.version==environment['python'],'Python version changed'
        for name,version in environment['packages'].items():
            assert importlib.metadata.version(name)==version,(name,'dependency version changed')
    assert steps>0 and interval>0 and steps%interval==0 and interval%100==0 and limit>0 and 1<=nseeds<=100
    if args.dry_run:
        print(dict(package=str(package),stages=stages,steps=steps,evaluationInterval=interval,
                   trainStartsPerStage=limit,validationSeeds=nseeds,testCasesUsed=0));return
    torch.set_num_threads(1)
    for stage in stages:
        previous=package/f'analysis/smoke_{stage}.json'
        if args.smoke and previous.exists():
            result=read_json(previous)
            actual=read_json(Path(result['runPath'])/'config/parameters.json')
            if actual.get('processIsolation')=='fresh Core process for every episode' and result.get('passed'):
                print(f'SKIP verified isolated smoke {stage}',flush=True);continue
        run(package,stage,steps,interval,limit,nseeds,args.smoke)


if __name__=='__main__':main()
