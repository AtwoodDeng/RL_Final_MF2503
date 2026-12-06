"""Evaluate ten fresh V4 initializations per stage, without learning."""
import argparse
import copy
import hashlib
import importlib.metadata
import json
import shutil
import statistics
import subprocess
import sys
import time
from collections import Counter
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
OUT = REPO / 'out/BattleLab/level_challenge'
STAGES = {661301: 'Adventure', 664301: '阵营升级', 667501: '地区1五十波'}
parser = argparse.ArgumentParser()
parser.add_argument('--package', type=Path, required=True)
parser.add_argument('--worker', type=int, choices=STAGES)
parser.add_argument('--output', type=Path)
args = parser.parse_args()
package = args.package.resolve()
source = package / 'frozen/python_source/Research/Level/Script'
sys.path.insert(0, str(source))
from level_challenge import config as routing
routing.REPO, routing.OUT = REPO, OUT
from level_challenge.config import read_json, write_json, file_hash
from level_challenge.records import Experiment, now
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.env import LevelEnv
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from train_reference_comparison import BoundedBridge, RecordedPPO, win_flag, allowed_timeout, EXCLUDED
import numpy as np
import torch


def snapshot(stage):
    cfg = read_json(package / f'config/stages/{stage}/training.json')
    teams = {p.stem: read_json(p) for p in sorted((package / f'config/stages/{stage}/train').glob('*.json'))}
    seeds = read_json(package / f'config/stages/{stage}/seeds.json')
    assert len(teams) == 50 and not set(seeds['train']) & set(seeds['validation'])
    cases = [dict(caseId=f'{t}_V{i:03d}', teamId=t, seed=s, waveSeed=s)
             for t in teams for i, s in enumerate(seeds['validation'][:10])]
    assert len(cases) == 500
    return cfg, teams, cases


def worker():
    stage, root = args.worker, args.output
    for name in ('raw', 'logs', 'config', 'analysis'):
        (root / name).mkdir(parents=True, exist_ok=True)
    cfg, teams, cases = snapshot(stage)
    schema = read_json(package / 'config/schema.json')
    options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                   skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False), reward=cfg['options']['reward'])
    enc, _, contract = encoder_for(options, schema)
    for name, value in [('teams', teams), ('cases', cases), ('training', cfg), ('options', options), ('contract', contract)]:
        write_json(root / f'config/{name}.json', value)
    budget = RunBudget(root / 'config/budget.sqlite', {'evaluation': 5000, 'total': 5000})
    runtime, data = package / 'frozen/runtime/P10Battle.Harness.dll', package / 'frozen/data'
    stage_spec = next(s for s in read_json(package / 'config/catalog.json')['stages'] if s['stageId'] == stage)
    expected_fights = sum(bool(c['fights']) for w in stage_spec['waves'] for c in w['choices'])
    assert len(stage_spec['waves']) == (50 if stage == 667501 else 30)
    torch.set_num_threads(1)
    results = []
    for index in range(10):
        seed = 20261204 + stage + index
        label = f'init_{index + 1:02d}_seed_{seed}'
        bridge = IsolatedBridge(BoundedBridge, runtime, data, root / f'logs/{label}',
                                snapshot_schema=4, budget=budget, bucket='evaluation')
        env = LevelEnv(bridge, enc, list(teams.values()), [1], root / 'raw/unused_train', cfg['options']['reward'])
        try:
            model = RecordedPPO(CandidatePolicy, env, seed=seed, device='cpu', **cfg['ppo'],
                                policy_kwargs=dict(network_version=contract['networkVersion'], representation=cfg['representation']))
            model.save(root / f'analysis/{label}.zip', exclude=EXCLUDED)
            initial_weights = {k: v.clone() for k, v in model.policy.state_dict().items()}
            wins, timeouts, actions_count = 0, 0, Counter()
            outcomes = []
            with (root / f'analysis/{label}.ndjson').open('x', encoding='utf-8') as stream:
                for number, case in enumerate(cases, 1):
                    team = copy.deepcopy(teams[case['teamId']])
                    team.update(seed=case['seed'], waveSeed=case['waveSeed'])
                    msg = bridge.reset(team, root / f'raw/{label}/{case["caseId"]}', case['caseId'], action_timeout=300)
                    actions = []
                    while msg['type'] == 'decision':
                        obs = enc.encode(msg['data'])
                        action = int(model.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))[0])
                        assert obs['mask'][action]
                        actions.append(action)
                        actions_count[action] += 1
                        msg = bridge.step(action)
                    assert actions
                    win = win_flag(msg)
                    if win:
                        fights = [f for f in msg['data']['combatLedger']['fights'] if f['source'] == 'mainline']
                        assert len(fights) == expected_fights, (len(fights), expected_fights)
                    wins += win
                    timeouts += int(allowed_timeout(msg))
                    outcomes.append(win)
                    stream.write(json.dumps(dict(**case, modelSeed=seed, win=win, timeout=allowed_timeout(msg),
                                                 actions=actions, summary=msg['data']['summary']), ensure_ascii=False) + '\n')
                    stream.flush()
                    if number % 50 == 0:
                        write_json(root / 'analysis/status.json', dict(stage=stage, initialization=index+1, completed=number,
                                   wins=wins, totalCompleted=index*500+number, time=now()))
                        print(f'{stage} {label} {number}/500 wins={wins}', flush=True)
            assert model.num_timesteps == 0
            assert all(torch.equal(v, model.policy.state_dict()[k]) for k, v in initial_weights.items())
            row = dict(index=index+1, modelSeed=seed, episodes=500, wins=wins, winRate=wins/500,
                       timeouts=timeouts, actionCounts=dict(actions_count), weightsUnchanged=True, trainingSteps=0)
            # Original seed must reproduce the existing evaluation on identical cases.
            if index == 0 and stage != 667501:
                prior = read_json(OUT / f'serial_{stage}_A_latest.json')
                previous = read_json(Path(prior['path']) / 'analysis/base_0.json')
                current = [json.loads(line) for line in (root / f'analysis/{label}.ndjson').read_text(encoding='utf-8').splitlines()]
                assert len(previous) == len(current)
                row['reproducesPrior'] = all(a['caseId'] == b['caseId'] and a['win'] == b['win'] and a['actions'] == b['actions']
                                             for a, b in zip(previous, current))
                assert row['reproducesPrior'], 'Original initialization trajectory drift'
            results.append(row)
            write_json(root / 'analysis/results.json', results)
            print('INITIALIZATION_COMPLETE ' + json.dumps(row, ensure_ascii=False), flush=True)
        finally:
            env.close()
    assert budget.counts()['total'] == 5000
    rates = [r['winRate'] for r in results]
    write_json(root / 'analysis/result.json', dict(stage=stage, name=STAGES[stage], runs=results,
               mean=statistics.mean(rates), std=statistics.stdev(rates), min=min(rates), max=max(rates),
               median=statistics.median(rates), counts=budget.counts()))


def main():
    manifest = read_json(package / 'config/prepared_manifest.json')
    assert manifest['engineeringPreflightPassed']
    for name, sha in manifest['files'].items():
        assert file_hash(package / name) == sha, name
    for name, sha in manifest['sourceFiles'].items():
        assert file_hash(package / 'frozen/python_source' / name) == sha, name
    versions = read_json(package / 'config/python_environment.json')
    assert sys.version == versions['python']
    for name, version in versions['packages'].items():
        assert importlib.metadata.version(name) == version
    params = dict(stages=STAGES, initializations=10, episodesPerInitialization=500, totalEpisodes=15000,
                  modelSeeds={s: list(range(20261204+s, 20261204+s+10)) for s in STAGES},
                  sourcePackage=str(package), network='minimal_events_candidate_v4', trainingSteps=0,
                  deterministic=True, teamSplit='50 train teams with 10 fixed validation seeds; no test teams',
                  workers=3, torchThreadsPerWorker=1, actionTimeout=300, retries=0,
                  launchCommand=subprocess.list2cmdline([sys.executable, '-X', 'utf8', '-B', str(Path(__file__).resolve()), '--package', str(package)]))
    with Experiment('initial_seeds_10x3_15000eval', params) as exp:
        write_json(OUT / 'initial_seeds_10_latest.json', dict(path=str(exp.path), status='running'))
        shutil.copy2(__file__, exp.path / 'config/runner.py')
        shutil.copytree(source, exp.path / 'config/prepared_python', ignore=shutil.ignore_patterns('__pycache__'))
        shutil.copy2(package / 'config/prepared_manifest.json', exp.path / 'config/prepared_manifest.json')
        children, handles = [], []
        try:
            for stage in STAGES:
                handle = (exp.path / f'logs/{stage}.log').open('x', encoding='utf-8')
                handles.append(handle)
                command = [sys.executable, '-X', 'utf8', '-B', str(Path(__file__).resolve()), '--package', str(package),
                           '--worker', str(stage), '--output', str(exp.path / str(stage))]
                children.append((stage, subprocess.Popen(command, stdout=handle, stderr=subprocess.STDOUT)))
            print('RUN ' + str(exp.path), flush=True)
            while any(p.poll() is None for _, p in children):
                for stage, p in children:
                    if p.poll() not in (None, 0):
                        raise RuntimeError(f'{stage} failed with exit {p.returncode}; inspect logs/{stage}.log')
                time.sleep(5)
            assert all(p.returncode == 0 for _, p in children)
            results = {stage: read_json(exp.path / f'{stage}/analysis/result.json') for stage in STAGES}
            write_json(exp.path / 'analysis/result.json', results)
            lines = ['# 十次策略初始化通过率评估', '', '每关每个初始化500场；50支训练队伍×10个验证种子；确定性选项；训练步数0。', '',
                     '| 初始化 | Adventure | 阵营升级 | 地区1五十波 |', '|---|---:|---:|---:|']
            for i in range(10):
                lines.append('| '+str(i+1)+' | '+' | '.join(f'{results[s]["runs"][i]["winRate"]:.1%}' for s in STAGES)+' |')
            for label, key in [('均值','mean'), ('样本标准差','std'), ('最低','min'), ('最高','max')]:
                lines.append('| '+label+' | '+' | '.join(f'{results[s][key]:.1%}' for s in STAGES)+' |')
            (exp.path / 'analysis/report.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
            exp.append(f'- {now()}：完成15000/15000场；[详细报告](results/_local/{exp.id}/analysis/report.md)\n')
            write_json(OUT / 'initial_seeds_10_latest.json', dict(path=str(exp.path), status='complete'))
            print('\n'.join(lines), flush=True)
        except BaseException as exc:
            write_json(OUT / 'initial_seeds_10_latest.json', dict(path=str(exp.path), status='failed', error=str(exc)))
            raise
        finally:
            for _, p in children:
                if p.poll() is None:
                    p.terminate()
                    p.wait()
            for h in handles:
                h.close()


if __name__ == '__main__':
    worker() if args.worker else main()
