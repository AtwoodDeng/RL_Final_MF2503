"""Frozen A-matched normalized-reward experiments; never reruns the baselines."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import csv
import contextlib
import io
import json
import sys
from pathlib import Path
import importlib.util
ARM='B'
if '--arm' in sys.argv:
    index=sys.argv.index('--arm');ARM=sys.argv[index+1];del sys.argv[index:index+2]
if ARM not in ('A','B','C'):raise ValueError('Expected B or C')
AUDIT=None
if '--audit' in sys.argv:
    index=sys.argv.index('--audit');AUDIT=Path(sys.argv[index+1]);del sys.argv[index:index+2]
import Train.train_serial_stage_base as core

import torch
from stable_baselines3.common.save_util import load_from_zip_file


def main():
    # Reuse the exact hash/version/roster checks used for the completed A runs.
    check_only=core.args.check_only
    core.args.check_only=True
    with contextlib.redirect_stdout(io.StringIO()) as output:
        core.main()
    parameters=json.loads(output.getvalue())
    core.args.check_only=check_only
    stage=core.STAGE
    prior=core.read_json(core.OUT/('hero_upgrade_A_latest.json' if stage==662301 else 'stat_reward_comparison_latest.json' if stage==663301 else f'serial_{stage}_A_latest.json'))
    assert prior['status']=='complete'
    a_path=Path(prior['path'])
    a_params=core.read_json(a_path/'config/parameters.json')
    assert a_params['sourcePackage']==str(core.package)
    cfg=core.read_json(core.package/f'config/stages/{stage}/training.json')
    schema=core.read_json(core.package/'config/schema.json')
    teams=core.read_json(a_path/'config/teams.json')
    cases=core.read_json(a_path/'config/evaluation_cases.json')
    schedule=core.read_json(a_path/'config/training_schedule.json')
    reward=core.REWARDS['base' if ARM=='A' else 'weighted']
    assert reward['gamma']==1 and reward['terminalBonus']==0 and reward['alpha']==1
    options=dict(obsVersion=cfg['obsVersion'],representation=cfg['representation'],
                 skillDamageInput=dict(enabled=False),stateInput=dict(enabled=False),reward=reward)
    enc,_,contract=core.encoder_for(options,schema)
    if ARM=='C':
        audit=core.read_json(AUDIT or core.OUT/'serial_BC_input_audit.json')
        empty_control=bool(AUDIT and stage in (661301,663301) and not audit['stages'][str(stage)]['eligible'])
        if not audit['stages'][str(stage)]['eligible'] and not empty_control:raise ValueError('No effective skill-value input for this stage')
        # Keep the base simulator, encoder and training algorithm frozen as for A/B.
        # Only the explicit nine-metric adapter and its network support are overlaid.
        for name in ('observation_gains','observation_skill_value','networks_minimal_events','policy'):
            fullname='level_challenge.'+name
            module_path=(Path(audit['overlayDirectory'])/f'{name}.py') if 'overlayDirectory' in audit else core.REPO/f'Research/Level/Script/level_challenge/{name}.py'
            if 'overlayHashes' in audit:assert core.file_hash(module_path)==audit['overlayHashes'][f'{name}.py']
            spec=importlib.util.spec_from_file_location(fullname,module_path)
            module=importlib.util.module_from_spec(spec);sys.modules[fullname]=module;spec.loader.exec_module(module)
        adapter=sys.modules['level_challenge.observation_skill_value']
        library=Path(audit['source'])
        assert core.file_hash(library)==audit['sha256'],'Value library changed after coverage audit'
        options['skillDamageInput']=dict(enabled=True,reference=str(library),mode='benchmark')
        enc,_,contract=adapter.attach_skill_value((enc,4,contract),options)
        core.CandidatePolicy=sys.modules['level_challenge.policy'].CandidatePolicy
    parameters.update(arms=[ARM],pendingArms=[],pendingReason=None,
                      stepsPerArm=15000,evaluationSteps=[15000],evaluationEpisodes=500,reusedA=str(a_path),reward=reward,contract=contract,
                      launchCommand=f'{sys.executable} -X utf8 -B {Path(__file__).resolve()} --package {core.package} --stage {stage} --arm {ARM}',
                      comparison='A:R0; B:normalized reward only; C:normalized reward plus skill value',
                      initialModelSha256=core.file_hash(a_path/'base/analysis/initial.zip'))
    if ARM=='C':parameters.update(librarySha256=core.file_hash(library),emptyReferenceControl=empty_control)
    assert parameters['modelSeed']==a_params['modelSeed']
    assert cfg['ppo']==a_params['ppo']
    if check_only:
        print(json.dumps(parameters,ensure_ascii=False,indent=2));return
    torch.set_num_threads(1)
    with core.Experiment(f'curve_{stage}_{ARM}_15000',parameters) as exp:
        sys.stdout=(exp.path/'logs/runner.stdout.log').open('x',encoding='utf-8',buffering=1)
        sys.stderr=(exp.path/'logs/runner.stderr.log').open('x',encoding='utf-8',buffering=1)
        pointer=core.OUT/f'curve15000_{stage}_{ARM}_latest.json'
        core.write_json(pointer,dict(path=str(exp.path),status='running'))
        print('RUN',exp.path,flush=True)
        for name,value in [('evaluation_cases',cases),('training_schedule',schedule),('teams',teams),
                           ('schema',schema),('reward',reward),('options',options)]:
            core.write_json(exp.path/f'config/{name}.json',value)
        core.shutil.copy2(__file__,exp.path/'config/runner.py')
        core.shutil.copy2(core.REPO/'Research/Level/Script/Train/train_serial_stage_base.py',exp.path/'config/base_runner.py')
        core.shutil.copytree(core.source,exp.path/'config/prepared_python',ignore=core.shutil.ignore_patterns('__pycache__'))
        core.shutil.copy2(core.REPO/f'Research/Level/Plan/{"2026-12-04" if stage==663301 else "2026-12-05"}_{core.PLAN_NAMES[stage]}基线与PPO5000步训练计划.md',exp.path/'config/plan.md')
        if ARM=='C':
            core.shutil.copy2(library,exp.path/'config/skill_references.json')
            core.write_json(exp.path/'config/input_audit.json',audit)
            if 'overlayDirectory' in audit:core.shutil.copytree(audit['overlayDirectory'],exp.path/'config/overlay')
        budget=core.RunBudget(exp.path/'config/budget.sqlite',{'evaluation':500,f'{stage}.train':15001,'total':15501})
        arm=core.SimpleNamespace(path=exp.path/ARM)
        for folder in ['raw','logs','analysis','config']:(arm.path/folder).mkdir(parents=True)
        env=recorder=None
        try:
            env=core.IsolatedScheduledEnv(arm,enc,teams,schedule,core.routing.HARNESS,core.package/'frozen/data',budget,stage,reward)
            model=core.RecordedPPO(core.CandidatePolicy,env,seed=core.MODEL_SEED,device='cpu',**cfg['ppo'],
                                   policy_kwargs=dict(network_version=contract['networkVersion'],representation=cfg['representation']))
            state=core.rng_state()
            _,saved,_=load_from_zip_file(a_path/'base/analysis/initial.zip',device='cpu')
            actual=model.policy.state_dict()
            if ARM in ('A','B'):assert actual.keys()==saved['policy'].keys()
            assert all(k in actual and torch.equal(actual[k],v) for k,v in saved['policy'].items()),'Common initial weight drift'
            model.policy.load_state_dict(saved['policy'],strict=(ARM in ('A','B')))
            if ARM in ('A','B'):model.policy.optimizer.load_state_dict(saved['policy.optimizer'])
            recorder=core.Recorder(arm)
            model.recorder=recorder;model.update_rows=[];model.update_path=arm.path/'analysis/updates.json';model.hook=lambda m:None
            training_points=[]
            episode_accumulator=0.
            def record_update(m):
                nonlocal episode_accumulator
                values=m.update_rows[-1]['metrics'];batch=recorder.rows[-100:];returns=[]
                for row in batch:
                    episode_accumulator+=row['reward']
                    if row['terminal']:
                        returns.append(episode_accumulator);episode_accumulator=0.
                point=dict(step=m.num_timesteps,completedEpisodes=len(returns),
                    meanTrainingNativeReward=sum(returns)/len(returns) if returns else None,
                    entropy=-values['train/entropy_loss'] if values.get('train/entropy_loss') is not None else None,
                    policy_loss=values.get('train/policy_gradient_loss'),value_loss=values.get('train/value_loss'),
                    approx_kl=values.get('train/approx_kl'),clip_fraction=values.get('train/clip_fraction'),
                    total_loss=values.get('train/loss'),explained_variance=values.get('train/explained_variance'))
                training_points.append(point)
                core.write_json(exp.path/'analysis/training_metrics_100.json',training_points)
                with (exp.path/'analysis/training_metrics_100.csv').open('w',encoding='utf-8-sig',newline='') as f:
                    writer=csv.DictWriter(f,fieldnames=list(point));writer.writeheader();writer.writerows(training_points)
                if m.num_timesteps%2500==0:m.save(arm.path/f'analysis/checkpoint_{m.num_timesteps:05d}.zip',exclude=core.EXCLUDED)
            model.hook=record_update
            model.save(arm.path/'analysis/initial.zip',exclude=core.EXCLUDED)
            core.restore_rng(state)
            model.learn(15000,callback=recorder)
            assert model.num_timesteps==len(recorder.rows)==15000 and len(model.update_rows)==150
            assert [r['step'] for r in training_points]==list(range(100,15001,100))
            assert all(torch.isfinite(p).all() for p in model.policy.parameters())
            env.suspend(15000)
            curve=[]
            def measure(step,rows):
                values=[]
                for row in rows:
                    path=exp.path/f'raw/{ARM}_{step}/{row["caseId"]}/protocol.ndjson'
                    with path.open('rb') as stream:
                        stream.seek(0,2);size=stream.tell();stream.seek(max(0,size-1048576));msg=json.loads(stream.read().splitlines()[-1])
                    assert msg['type']=='terminal'
                    seen=set();value=0.
                    for fight in msg['data']['combatLedger']['fights']:
                        key=fight['fightInstanceId']
                        if key in seen:continue
                        seen.add(key)
                        if fight['source']=='mainline' and fight['completed'] and fight['winTeam']==1:
                            value+=core.REWARDS['weighted']['weights'][fight['difficulty']]
                    if ARM!='A':assert abs(value-row['reward'])<1e-5
                    values.append(value)
                point=dict(step=step,**core.summarize(rows),meanNormalizedReward=sum(values)/len(values),meanNativeReward=sum(r['reward'] for r in rows)/len(rows))
                curve.append(point)
                core.write_json(exp.path/'analysis/curve.json',curve)
                core.write_json(exp.path/f'analysis/{ARM}_{step}_normalized.json',[dict(caseId=r['caseId'],win=r['win'],reward=v) for r,v in zip(rows,values)])
            for step in (15000,):
                _,checkpoint,_=load_from_zip_file(arm.path/f'analysis/checkpoint_{step:05d}.zip',device='cpu')
                model.policy.load_state_dict(checkpoint['policy'],strict=True)
                rows=core.evaluate(exp,f'{ARM}_{step}',enc,teams,cases,budget,reward,model=model)
                measure(step,rows)
            core.write_json(arm.path/'analysis/training_summary.json',dict(steps=15000,updates=150,
                            startedEpisodes=env.serial,completedEpisodes=sum(r['terminal'] for r in recorder.rows),
                            partialEpisodes=env.serial-sum(r['terminal'] for r in recorder.rows),
                            rewardSum=sum(r['reward'] for r in recorder.rows)))
            result=dict(passed=True,arm=ARM,testCasesUsed=0,counts=budget.counts(),curve=curve,
                        reward=reward,reusedA=str(a_path),initialWeightsMatchedA=True)
            if ARM=='C':
                assert empty_control or enc.coverage['nonzeroValueCandidates']>0
                result.update(inputCoverage=enc.coverage,emptyReferenceControl=empty_control,librarySha256=core.file_hash(library))
            assert budget.counts()['evaluation']==500
            core.write_json(exp.path/'analysis/result.json',result)
            from Train.render_ppo_diagnostics import render
            render(exp.path)
            core.write_json(pointer,dict(path=str(exp.path),status='complete'))
        except BaseException as exc:
            core.write_json(pointer,dict(path=str(exp.path),status='failed',error=str(exc)));raise
        finally:
            if recorder:recorder.stream.close()
            if env:env.close()
            core.write_json(exp.path/'analysis/budget_counts.json',budget.counts())

if __name__=='__main__':main()
