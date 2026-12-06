"""Execute one frozen stage: four baselines and A. Value+normalized-reward B remains pending."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import importlib.metadata
import json
import math
import random
import shutil
import sys
from collections import Counter
from pathlib import Path
from types import SimpleNamespace

REPO = Path(__file__).resolve().parents[4]
OUT = REPO / 'out/BattleLab/level_challenge'
parser = argparse.ArgumentParser()
parser.add_argument('--package', type=Path, required=True)
parser.add_argument('--check-only', action='store_true')
parser.add_argument('--stage', type=int, required=True, choices=[663301,662301,661301,664301,665301,667601,668601])
args = parser.parse_args()
package = args.package.resolve()
# Import the exact prepared implementation, with only output/root routing rebound.
source = package / 'frozen/python_source/Research/Level/Script'
sys.path.insert(0, str(source))
from level_challenge import config as routing
routing.REPO, routing.OUT = REPO, OUT
routing.HARNESS = package / 'frozen/runtime/P10Battle.Harness.dll'
from level_challenge.config import read_json, write_json, file_hash
from level_challenge.records import Experiment, now
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.reward_progress import load_reward_config
# Older immutable packages keep these modules at the Script root.
if (source/'Train/train_suite_original.py').is_file():
    from Train.train_suite_original import IsolatedScheduledEnv
    from Train.train_reference_comparison import (BoundedBridge, ComparisonReward, RecordedPPO, Recorder,
                                            win_flag, allowed_timeout, validate_episode_return, EXCLUDED)
else:
    from train_suite_original import IsolatedScheduledEnv
    from train_reference_comparison import (BoundedBridge, ComparisonReward, RecordedPPO, Recorder,
                                            win_flag, allowed_timeout, validate_episode_return, EXCLUDED)

import numpy as np
import torch

STAGE, STEPS, MODEL_SEED, ACTION_SEED = args.stage, 5000, 20261204 + args.stage, 2026120501
LONG = STAGE in (667601,668601)
EXPECTED = {'normal':10 if LONG else 6, 'elite':4 if LONG else 2, 'boss':1}
DENOMINATOR = 32 if LONG else 23
PLAN_NAMES = {663301:'属性升级专场',662301:'英雄升级专场',661301:'Adventure专场',664301:'阵营升级专场',665301:'Combo专场',667601:'地区1地区2六十波',668601:'地区1地区2六十波'}
PENDING_REASON = ('Adventure/Combo dedicated value library and encoding not validated' if STAGE in (661301,665301)
                  else 'Latest skill value adoption standard explicitly marks reference library unpublished draft')


def rng_state():
    return random.getstate(), np.random.get_state(), torch.get_rng_state()


def restore_rng(state):
    random.setstate(state[0]); np.random.set_state(state[1]); torch.set_rng_state(state[2])


def evaluate(exp, label, enc, teams, cases, budget, reward, model=None, position=None):
    state = rng_state()
    mode = model.policy.training if model else None
    rows = []
    try:
        with IsolatedBridge(BoundedBridge, routing.HARNESS, package/'frozen/data',
                            exp.path/f'logs/{label}', snapshot_schema=4,
                            budget=budget, bucket='evaluation') as bridge:
            enc.validate_bridge(bridge)
            with (exp.path/f'analysis/{label}.ndjson').open('x', encoding='utf-8') as stream:
                for case in cases:
                    cfg = copy.deepcopy(teams[case['teamId']])
                    cfg.update(seed=case['seed'], waveSeed=case['waveSeed'])
                    msg = bridge.reset(cfg, exp.path/f'raw/{label}/{case["caseId"]}',
                                       case['caseId'], action_timeout=300)
                    tracker = ComparisonReward(reward); tracker.reset(msg)
                    audit = ComparisonReward(REWARDS['weighted']); audit.reset(msg)
                    score, actions, fallbacks = 0., [], []
                    action_rng = random.Random(case['actionSeed'])
                    while msg['type'] == 'decision':
                        obs = enc.encode(msg['data'])
                        legal = np.flatnonzero(obs['mask']).tolist()
                        if not legal:
                            raise ValueError('Decision has no legal action')
                        if model is not None:
                            action = int(model.predict(obs, deterministic=True,
                                                       action_masks=obs['mask'].astype(bool))[0])
                        elif position is None:
                            action = action_rng.choice(legal)
                        else:
                            action = position if position in legal else legal[0]
                            if action != position:
                                fallbacks.append(dict(decision=len(actions), requested=position,
                                                      selected=action, reason='requested position not legal'))
                        assert action in legal
                        actions.append(action)
                        msg = bridge.step(action)
                        score += tracker.step(msg); audit.step(msg)
                    assert actions
                    validate_episode_return(tracker, score, msg)
                    win = win_flag(msg)
                    if win:
                        counts = Counter(r['difficulty'] for r in msg['data']['combatLedger']['fights']
                                         if r['source'] == 'mainline')
                        assert counts == EXPECTED, counts
                        assert abs(audit.progress - (1 if LONG else 22/23)) < 1e-6
                    row = dict(**case, win=win, reward=score, actions=actions, fallbacks=fallbacks,
                               timeout=allowed_timeout(msg), summary=msg['data']['summary'])
                    rows.append(row)
                    stream.write(json.dumps(row, ensure_ascii=False)+'\n'); stream.flush()
                    if len(rows) % 50 == 0:
                        write_json(exp.path/'analysis/status.json', dict(phase=label, completed=len(rows),
                                   total=500, time=now(), counts=budget.counts()))
                        print(f'{label} {len(rows)}/500 wins={sum(r["win"] for r in rows)}', flush=True)
        assert len(rows) == 500
        write_json(exp.path/f'analysis/{label}.json', rows)
        exp.append(f'- {now()}：{label} 完成，{sum(r["win"] for r in rows)}/500。\n')
        return rows
    finally:
        restore_rng(state)
        if model is not None: model.policy.set_training_mode(mode)


def summarize(rows):
    n = len(rows); wins = sum(r['win'] for r in rows); p = wins/n; z = 1.959963984540054
    center = (p+z*z/(2*n))/(1+z*z/n)
    half = z*math.sqrt(p*(1-p)/n+z*z/(4*n*n))/(1+z*z/n)
    return dict(episodes=n, wins=wins, winRate=p, wilson95=[center-half, center+half],
                timeouts=sum(r['timeout'] for r in rows), fallbacks=sum(len(r['fallbacks']) for r in rows),
                teams={t:sum(r['win'] for r in rows if r['teamId']==t)/10 for t in sorted({r['teamId'] for r in rows})})


def paired(a, b):
    assert [r['caseId'] for r in a] == [r['caseId'] for r in b]
    return dict(cases=len(a), aOnly=sum(x['win'] and not y['win'] for x,y in zip(a,b)),
                bOnly=sum(y['win'] and not x['win'] for x,y in zip(a,b)),
                deltaPercentagePoints=100*(sum(x['win']-y['win'] for x,y in zip(a,b)))/len(a))


REWARDS = {arm:load_reward_config(REPO/f'Research/Level/Script/configs/{name}.json')
           for arm,name in [('base','reward_original'),('weighted','reward_weighted_div23')]}
REWARDS['weighted']['weights'] = {k:v/DENOMINATOR for k,v in [('normal',1),('elite',3),('boss',10)]}


def main():
    manifest = read_json(package/'config/prepared_manifest.json')
    assert manifest['engineeringPreflightPassed']
    for name, sha in manifest['files'].items(): assert file_hash(package/name)==sha, name
    for name, sha in manifest['sourceFiles'].items():
        assert file_hash(package/'frozen/python_source'/name)==sha, name
    versions = read_json(package/'config/python_environment.json')
    assert sys.version == versions['python']
    for name, version in versions['packages'].items():
        assert importlib.metadata.version(name)==version, name
    cfg = read_json(package/f'config/stages/{STAGE}/training.json')
    schema = read_json(package/'config/schema.json')
    seeds = read_json(package/f'config/stages/{STAGE}/seeds.json')
    teams = {p.stem:read_json(p) for p in sorted((package/f'config/stages/{STAGE}/train').glob('*.json'))}
    assert len(teams)==50 and all(t.startswith('Train') for t in teams)
    assert not set(seeds['train']) & set(seeds['validation'])
    cases = [dict(caseId=f'{t}_V{i:03d}', teamId=t, seed=s, waveSeed=s, actionSeed=ACTION_SEED+j*10+i)
             for j,t in enumerate(teams) for i,s in enumerate(seeds['validation'][:10])]
    assert len(cases)==500
    schedule = [dict(episode=i+1, teamId=list(teams)[i%50], seed=seeds['train'][(i//50)%len(seeds['train'])],
                     waveSeed=seeds['train'][(i//50)%len(seeds['train'])]) for i in range(STEPS+1)]
    options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                   skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False), reward=REWARDS['base'])
    enc, _, contract = encoder_for(options, schema)
    catalog = read_json(package/'config/catalog.json')
    stage = next(s for s in catalog['stages'] if s['stageId']==STAGE)
    assert sum(bool(c['fights']) for w in stage['waves'] for c in w['choices'])==sum(EXPECTED.values())
    drift = [name for name,sha in manifest['sourceFiles'].items() if not (REPO/name).is_file() or file_hash(REPO/name)!=sha]
    parameters = dict(arms=['A'], pendingArms=['B'], pendingReason=PENDING_REASON, stageId=STAGE, stepsPerArm=STEPS, evaluationEpisodes=3000, testCasesUsed=0,
                      ppo=cfg['ppo'], rewards=REWARDS, modelSeed=MODEL_SEED, actionSeed=ACTION_SEED,
                      sourcePackage=str(package), sourceImplementation=str(source), currentSourceDrift=drift,
                      contract=contract, workers=1, device='cpu', retries=0, decisionTimeout=300,
                      processIsolation='fresh Core process per episode', evaluationSteps=[0,5000],
                      launchCommand=f'{sys.executable} -B {Path(__file__).resolve()} --package {package} --stage {STAGE}')
    if args.check_only:
        print(json.dumps(parameters,ensure_ascii=False,indent=2)); return
    torch.set_num_threads(1)
    with Experiment(f'serial_{STAGE}_baselines_A_5000', parameters) as exp:
        sys.stdout = (exp.path/'logs/runner.stdout.log').open('x', encoding='utf-8', buffering=1)
        sys.stderr = (exp.path/'logs/runner.stderr.log').open('x', encoding='utf-8', buffering=1)
        print('RUN', exp.path, flush=True)
        write_json(OUT/f'serial_{STAGE}_A_latest.json', dict(path=str(exp.path), status='running'))
        for name,value in [('evaluation_cases',cases),('training_schedule',schedule),('teams',teams),
                           ('schema',schema),('prepared_manifest',manifest),('frozen_stage',stage)]:
            write_json(exp.path/f'config/{name}.json',value)
        shutil.copytree(source,exp.path/'config/prepared_python', ignore=shutil.ignore_patterns('__pycache__'))
        shutil.copy2(__file__,exp.path/'config/runner.py')
        shutil.copy2(REPO/f'Research/Level/Plan/2026-12-05_{PLAN_NAMES[STAGE]}基线与PPO5000步训练计划.md',exp.path/'config/plan.md')
        limits = {'evaluation':3000, f'{STAGE}.train':(STEPS+1), 'total':3000+(STEPS+1)}
        budget = RunBudget(exp.path/'config/budget.sqlite',limits)
        results, models, envs, recorders, states, arm_exps = {}, {}, {}, {}, {}, {}
        try:
            for label,position in [('random',None),('fixed1',0),('fixed2',1),('fixed3',2)]:
                results[label] = evaluate(exp,label,enc,teams,cases,budget,REWARDS['base'],position=position)
            for arm,reward in [('base',REWARDS['base'])]:
                arm_exp = SimpleNamespace(path=exp.path/arm)
                for folder in ['raw','logs','analysis','config']:(arm_exp.path/folder).mkdir(parents=True)
                arm_exps[arm] = arm_exp
                env = IsolatedScheduledEnv(arm_exp,enc,teams,schedule,routing.HARNESS,package/'frozen/data',budget,STAGE,reward)
                envs[arm] = env
                model = RecordedPPO(CandidatePolicy,env,seed=MODEL_SEED,device='cpu',**cfg['ppo'],
                                    policy_kwargs=dict(network_version=schema['networkVersion'],representation=cfg['representation']))
                models[arm] = model; states[arm] = rng_state()
                recorder = Recorder(arm_exp); recorders[arm] = recorder
                model.recorder=recorder; model.update_rows=[]; model.update_path=arm_exp.path/'analysis/updates.json'
                model.hook=lambda m:None
                model.save(arm_exp.path/'analysis/initial.zip', exclude=EXCLUDED)
                env.bridge.close()
                results[arm+'_0'] = evaluate(exp,arm+'_0',enc,teams,cases,budget,reward,model=model)
            shutil.copy2(arm_exps['base'].path/'analysis/initial.zip',exp.path/'analysis/common_initial.zip')
            for arm,reward in [('base',REWARDS['base'])]:
                env, model, recorder = envs[arm], models[arm], recorders[arm]
                restore_rng(states[arm])
                env.bridge=env.connect('train'); enc.validate_bridge(env.bridge)
                model.learn(STEPS,callback=recorder)
                assert model.num_timesteps==len(recorder.rows)==STEPS and len(model.update_rows)==50
                assert all(torch.isfinite(p).all() for p in model.policy.parameters())
                model.save(arm_exps[arm].path/'analysis/final_05000.zip',exclude=EXCLUDED)
                env.suspend(STEPS)
                results[arm+'_5000']=evaluate(exp,arm+'_5000',enc,teams,cases,budget,reward,model=model)
                write_json(arm_exps[arm].path/'analysis/training_summary.json',dict(steps=STEPS,updates=50,
                           startedEpisodes=env.serial, completedEpisodes=sum(r['terminal'] for r in recorder.rows),
                           partialEpisodes=env.serial-sum(r['terminal'] for r in recorder.rows), rewardSum=sum(r['reward'] for r in recorder.rows),
                           timeouts=sum(r['timeoutCountedAsFailure'] for r in recorder.rows)))
            assert budget.counts()['evaluation']==3000
            summary={label:summarize(rows) for label,rows in results.items()}
            pairs={f'{a}_vs_{b}':paired(results[a],results[b]) for a,b in
                   [('base_5000','base_0')]
                   +[(a,b) for a in ['base_5000'] for b in ['random','fixed1','fixed2','fixed3']]}
            write_json(exp.path/'analysis/result.json',dict(passed=True,summary=summary,paired=pairs,
                       counts=budget.counts(),testCasesUsed=0,arms=['A'],pendingArms=['B']))
            lines=[f'# {STAGE}：四种基线与 A 版 PPO 5,000 步','',
                   '| 策略 | 通关 | 通过率 | 95% Wilson 区间 | 超时 |','|---|---:|---:|---:|---:|']
            for label,s in summary.items():
                lo,hi=s['wilson95'];lines.append(f'| {label} | {s["wins"]}/500 | {s["winRate"]:.2%} | {lo:.2%}–{hi:.2%} | {s["timeouts"]} |')
            lines += ['', 'A 版完成 5,000 决策步、50 次更新。B 版价值输入依赖待准备，实际启动时必须使用归一化 Reward；测试阵容使用数为 0。',
                      '逐阵容通过率、配对胜负差异、预算见 result.json；逐步奖励及训练局数见各版本 analysis。',
                      '本轮仅反映固定训练阵容与保留种子，单个模型种子不构成奖励方案稳定优势的证据。']
            (exp.path/'analysis/报告.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
            write_json(OUT/f'serial_{STAGE}_A_latest.json',dict(path=str(exp.path),status='complete'))
        except BaseException as exc:
            write_json(OUT/f'serial_{STAGE}_A_latest.json',dict(path=str(exp.path),status='failed',error=str(exc)))
            raise
        finally:
            for recorder in recorders.values():recorder.stream.close()
            for env in envs.values():env.close()
            write_json(exp.path/'analysis/budget_counts.json',budget.counts())


if __name__ == '__main__':main()
