"""R3 short training: current source, real Core, R0 vs R3 paired on identical cases.

Purpose: prove the R3 pipeline runs end-to-end in real training (progress reaches
the critic, Phi is paid every step, episode return validates) before it can become
the default. Not a performance claim: 5,000 steps / single seed per arm is a
smoke-level comparison, reported as a paired delta without a significance claim.
"""
import argparse
import copy
import importlib.metadata
import json
import random
import shutil
import subprocess
import sys
import time
from collections import Counter
from pathlib import Path
from types import SimpleNamespace

REPO = Path(__file__).resolve().parents[4]
SCRIPT = REPO / 'Research/Level/Script'
sys.path.insert(0, str(SCRIPT))

from level_challenge import config as routing
from level_challenge.config import read_json, write_json, file_hash
from level_challenge.records import Experiment, now
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.reward_progress import reward_contract, load_reward_config
from Train.train_reference_comparison import (BoundedBridge, ComparisonReward, RecordedPPO,
                                              Recorder, win_flag, allowed_timeout,
                                              validate_episode_return, EXCLUDED)
import numpy as np
import torch

parser = argparse.ArgumentParser()
parser.add_argument('--package', type=Path, required=True)
parser.add_argument('--stage', type=int, default=664301)
parser.add_argument('--steps', type=int, default=5000)
parser.add_argument('--worker', choices=['r0', 'r3'])
parser.add_argument('--output', type=Path)
args = parser.parse_args()

PACKAGE = args.package.resolve()
STAGE, STEPS = args.stage, args.steps
MODEL_SEED = 73403
OUT = REPO / 'out/BattleLab/level_challenge'
routing.REPO, routing.OUT = REPO, OUT
HARNESS = PACKAGE / 'frozen/runtime/P10Battle.Harness.dll'
DATA = PACKAGE / 'frozen/data'
ARMS = {
    'r0': dict(enabled=False, mode='r0', weights={'normal': 1, 'elite': 3, 'boss': 10},
               alpha=1, terminalBonus=0, gamma=1),
    'r3': load_reward_config(SCRIPT / 'configs/reward_wave_potential.json'),
}


def snapshot():
    cfg = read_json(PACKAGE / f'config/stages/{STAGE}/training.json')
    teams = {p.stem: read_json(p) for p in sorted((PACKAGE / f'config/stages/{STAGE}/train').glob('*.json'))}
    seeds = read_json(PACKAGE / f'config/stages/{STAGE}/seeds.json')
    assert len(teams) == 50
    assert not set(seeds['train']) & set(seeds['validation'])
    cases = [dict(caseId=f'{t}_V{i:03d}', teamId=t, seed=s, waveSeed=s, actionSeed=2026120501 + j)
             for j, t in enumerate(teams) for i, s in enumerate(seeds['validation'][:10])]
    assert len(cases) == 500
    schedule = [dict(episode=i + 1, teamId=list(teams)[i % 50],
                     seed=seeds['train'][(i // 50) % len(seeds['train'])],
                     waveSeed=seeds['train'][(i // 50) % len(seeds['train'])])
                for i in range(STEPS + 1)]
    return cfg, teams, seeds, cases, schedule


def options_for(cfg, reward):
    return dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False),
                progressInput=dict(enabled=False), reward=reward)


def evaluate(exp, label, enc, teams, cases, budget, reward, model=None):
    rows = []
    mode = model.policy.training if model else None
    with IsolatedBridge(BoundedBridge, HARNESS, DATA, exp.path / f'logs/{label}',
                        snapshot_schema=4, budget=budget, bucket='evaluation') as bridge:
        enc.validate_bridge(bridge)
        for case in cases:
            cfg = copy.deepcopy(teams[case['teamId']])
            cfg.update(seed=case['seed'], waveSeed=case['waveSeed'])
            msg = bridge.reset(cfg, exp.path / f'raw/{label}/{case["caseId"]}',
                               case['caseId'], action_timeout=300)
            tracker = ComparisonReward(reward)
            tracker.reset(msg)
            score, actions = 0., []
            action_rng = random.Random(case['actionSeed'])
            while msg['type'] == 'decision':
                obs = enc.encode(msg['data'])
                legal = np.flatnonzero(obs['mask']).tolist()
                if not legal:
                    raise ValueError('Decision has no legal action')
                if model is not None:
                    action = int(model.predict(obs, deterministic=True,
                                               action_masks=obs['mask'].astype(bool))[0])
                else:
                    action = action_rng.choice(legal)
                assert action in legal
                actions.append(action)
                msg = bridge.step(action)
                score += tracker.step(msg)
            assert actions
            validate_episode_return(tracker, score, msg)
            rows.append(dict(**case, win=win_flag(msg), reward=score, actions=actions,
                             timeout=allowed_timeout(msg),
                             summary=msg['data']['summary']))
    if model is not None:
        model.policy.set_training_mode(mode)
    return rows


def summarize(rows):
    n = len(rows)
    wins = sum(r['win'] for r in rows)
    return dict(episodes=n, wins=wins, winRate=wins / n,
                timeouts=sum(r['timeout'] for r in rows),
                rewardMean=float(np.mean([r['reward'] for r in rows])))


def paired(a, b):
    assert [r['caseId'] for r in a] == [r['caseId'] for r in b]
    diff = [x['win'] - y['win'] for x, y in zip(a, b)]
    return dict(cases=len(a), aOnly=sum(d == 1 for d in diff), bOnly=sum(d == -1 for d in diff),
                deltaPercentagePoints=100 * float(np.mean(diff)))


def worker():
    root, arm = args.output, args.worker
    for folder in ('raw', 'logs', 'config', 'analysis'):
        (root / folder).mkdir(parents=True, exist_ok=True)
    cfg, teams, seeds, cases, schedule = snapshot()
    schema = read_json(PACKAGE / 'config/schema.json')
    reward = ARMS[arm]
    options = options_for(cfg, reward)
    enc, _, contract = encoder_for(options, schema)
    assert contract['networkVersion'] == 'minimal_events_candidate_v4'
    for name, value in [('teams', teams), ('cases', cases), ('schedule', schedule),
                        ('schema', schema), ('options', options), ('reward', reward),
                        ('training', cfg), ('contract', contract)]:
        write_json(root / f'config/{name}.json', value)
    # Two evaluation batches per arm: the 0-step baseline and the final checkpoint.
    EVAL_EPISODES = 500
    budget = RunBudget(root / 'config/budget.sqlite',
                       {'evaluation': 2 * EVAL_EPISODES, f'{STAGE}.train': STEPS + 1,
                        'total': 2 * EVAL_EPISODES + STEPS + 1})
    torch.set_num_threads(1)
    exp = SimpleNamespace(path=root, append=lambda text: None)
    torch.manual_seed(MODEL_SEED)
    env = SimpleNamespace(path=root)
    env.serial = 0
    from Train.train_suite_original import IsolatedScheduledEnv
    env = IsolatedScheduledEnv(exp, enc, teams, schedule, HARNESS, DATA, budget, STAGE, reward)
    model = RecordedPPO(CandidatePolicy, env, seed=MODEL_SEED, device='cpu', **cfg['ppo'],
                        policy_kwargs=dict(network_version=contract['networkVersion'],
                                           representation=cfg['representation']))
    initial = {k: v.clone() for k, v in model.policy.state_dict().items() if torch.is_tensor(v)}
    recorder = Recorder(exp)
    model.recorder, model.update_rows = recorder, []
    model.update_path = root / 'analysis/updates.json'
    model.hook = lambda m: None
    model.save(root / 'analysis/initial.zip', exclude=EXCLUDED)
    env.bridge.close()

    initial_rows = evaluate(exp, 'initial_0', enc, teams, cases, budget, reward, model=model)
    env.bridge = env.connect('train')
    enc.validate_bridge(env.bridge)
    model.learn(STEPS, callback=recorder)
    assert model.num_timesteps == STEPS and len(model.update_rows) == STEPS // 100
    assert all(torch.isfinite(p).all() for p in model.policy.parameters())
    model.save(root / f'analysis/final_{STEPS:05d}.zip', exclude=EXCLUDED)
    env.suspend(STEPS)
    final_rows = evaluate(exp, f'final_{STEPS}', enc, teams, cases, budget, reward, model=model)

    rows = recorder.rows
    zero = sum(1 for r in rows if r['reward'] == 0)
    result = dict(arm=arm, stage=STAGE, steps=STEPS, modelSeed=MODEL_SEED, reward=reward,
                  rewardContract=reward_contract(reward),
                  initial=summarize(initial_rows), final=summarize(final_rows),
                  paired_within_arm=paired(final_rows, initial_rows),
                  trainingSteps=len(rows), updates=len(model.update_rows),
                  zeroRewardSteps=zero, zeroRewardRate=zero / max(len(rows), 1),
                  rewardSum=float(sum(r['reward'] for r in rows)),
                  completedEpisodes=sum(r['terminal'] for r in rows),
                  trainingTimeouts=sum(r['timeoutCountedAsFailure'] for r in rows),
                  weightsChanged=any(not torch.equal(v, model.policy.state_dict()[k])
                                     for k, v in initial.items()),
                  counts=budget.counts())
    write_json(root / 'analysis/result.json', result)
    write_json(root / f'analysis/initial_0.json', initial_rows)
    write_json(root / f'analysis/final_{STEPS}.json', final_rows)
    recorder.stream.close()
    env.close()
    print('COMPLETE ' + json.dumps({k: v for k, v in result.items()
                                    if k not in ('initial_0', 'final')}, ensure_ascii=False), flush=True)


def main():
    params = dict(stage=STAGE, steps=STEPS, arms=list(ARMS), modelSeed=MODEL_SEED,
                  stepsPerArm=STEPS, evaluationEpisodes=500, evaluationSteps=['initial_0', f'final_{STEPS}'],
                  evaluationBatchesPerArm=2,
                  rewardConfigs=ARMS, sourcePackage=str(PACKAGE), workers=2, device='cpu',
                  network='minimal_events_candidate_v4', stateInput=False, progressInput=False,
                  torchThreadsPerWorker=1, actionTimeout=300, retries=0, testTeamsUsed=0,
                  purpose='R3 pipeline smoke in real training; not a performance claim',
                  launchCommand=subprocess.list2cmdline([sys.executable, '-X', 'utf8', '-B',
                                                         str(Path(__file__).resolve()),
                                                         '--package', str(PACKAGE),
                                                         '--stage', str(STAGE),
                                                         '--steps', str(STEPS)]))
    with Experiment(f'r3_smoke_{STAGE}_{STEPS}', params) as exp:
        pointer = OUT / f'r3_smoke_{STAGE}_{STEPS}_latest.json'
        write_json(pointer, dict(path=str(exp.path), status='running'))
        shutil.copy2(__file__, exp.path / 'config/runner.py')
        ignore = shutil.ignore_patterns('__pycache__', '*.pyc', 'pytest-cache-files-*',
                                        '.pytest_cache', 'tests')
        shutil.copytree(SCRIPT, exp.path / 'config/current_python', ignore=ignore)
        children, handles = [], []
        try:
            for arm in ARMS:
                handle = (exp.path / f'logs/{arm}.log').open('x', encoding='utf-8')
                handles.append(handle)
                command = [sys.executable, '-X', 'utf8', '-B', str(Path(__file__).resolve()),
                           '--package', str(PACKAGE), '--stage', str(STAGE), '--steps', str(STEPS),
                           '--worker', arm, '--output', str(exp.path / arm)]
                children.append((arm, subprocess.Popen(command, stdout=handle, stderr=subprocess.STDOUT)))
            print('RUN ' + str(exp.path), flush=True)
            while any(p.poll() is None for _, p in children):
                for arm, p in children:
                    if p.poll() not in (None, 0):
                        raise RuntimeError(f'{arm} failed; see logs/{arm}.log')
                time.sleep(5)
            assert all(p.returncode == 0 for _, p in children)
            results = {arm: read_json(exp.path / f'{arm}/analysis/result.json') for arm in ARMS}
            write_json(exp.path / 'analysis/result.json', results)
            lines = ['# R3 短训对照（真实 Core，当前源码）', '',
                     f'舞台 {STAGE}；每臂 {STEPS} 决策步、{STEPS // 100} 次更新；'
                     f'单一模型种子 {MODEL_SEED}；500 个相同评估案例，确定性评估。',
                     '这**不是**性能结论：单种子、5,000 步只用于验证链路，配对差值不主张显著性。', '',
                     '| 臂 | 初始通过率 | 训练后 | 配对变化 | 仅A赢 | 仅B赢 | 零奖励步 | 平均回报 |',
                     '|---|---:|---:|---:|---:|---:|---:|---:|']
            for arm, r in results.items():
                p = r['paired_within_arm']
                lines.append(f'| {arm} | {r["initial"]["winRate"]:.1%} | {r["final"]["winRate"]:.1%} | '
                             f'{p["deltaPercentagePoints"]:+.1f}pp | {p["aOnly"]} | {p["bOnly"]} | '
                             f'{r["zeroRewardRate"]:.1%} | {r["final"]["rewardMean"]:+.3f} |')
            r0, r3 = results['r0'], results['r3']
            a0 = read_json(exp.path / f'r0/analysis/final_{STEPS}.json')
            a3 = read_json(exp.path / f'r3/analysis/final_{STEPS}.json')
            cross = paired(a3, a0)
            lines += ['', f'跨臂配对（R3 − R0，训练后）：**{cross["deltaPercentagePoints"]:+.1f}pp**'
                          f'（仅R3赢 {cross["aOnly"]} / 仅R0赢 {cross["bOnly"]}，n={cross["cases"]}）']
            lines += ['', '零奖励步比例是链路正确性的直接证据：R3 应为个位到三成，R0 应接近 100%。']
            (exp.path / 'analysis/report.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
            write_json(pointer, dict(path=str(exp.path), status='complete'))
            print('\n'.join(lines), flush=True)
        except BaseException as exc:
            write_json(pointer, dict(path=str(exp.path), status='failed', error=str(exc)))
            raise
        finally:
            for _, p in children:
                if p.poll() is None:
                    p.terminate()
                    p.wait()
            for handle in handles:
                handle.close()


if __name__ == '__main__':
    worker() if args.worker else main()