"""Train the previously measured high/low Adventure initializations for 10k steps."""
import argparse
import contextlib
import io
import json
import shutil
import subprocess
import sys
import time
from pathlib import Path
from types import SimpleNamespace

REPO = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
parser = argparse.ArgumentParser()
parser.add_argument('--package', type=Path, required=True)
parser.add_argument('--initial-run', type=Path, required=True)
parser.add_argument('--worker', type=int, choices=[20922505, 20922506])
parser.add_argument('--output', type=Path)
args = parser.parse_args()
args.package = args.package.resolve()
args.initial_run = args.initial_run.resolve()
sys.argv = [sys.argv[0], '--package', str(args.package), '--stage', '661301']
import Train.train_serial_stage_base as core
import torch
from stable_baselines3.common.save_util import load_from_zip_file

SEEDS = [20922505, 20922506]
STEPS = 10000


def inputs():
    old = args.initial_run / '661301'
    cfg = core.read_json(args.package / 'config/stages/661301/training.json')
    teams = core.read_json(old / 'config/teams.json')
    cases = core.read_json(old / 'config/cases.json')
    for j, case in enumerate(cases):
        case['actionSeed'] = core.ACTION_SEED + j
    seeds = core.read_json(args.package / 'config/stages/661301/seeds.json')
    schedule = [dict(episode=i+1, teamId=list(teams)[i%50], seed=seeds['train'][(i//50)%len(seeds['train'])],
                     waveSeed=seeds['train'][(i//50)%len(seeds['train'])]) for i in range(STEPS+1)]
    assert len(teams) == 50 and len(cases) == 500
    assert not set(seeds['train']) & {c['seed'] for c in cases}
    return old, cfg, teams, cases, schedule


def worker():
    root, seed = args.output, args.worker
    for folder in ('raw', 'logs', 'config', 'analysis'):
        (root / folder).mkdir(parents=True, exist_ok=True)
    old, cfg, teams, cases, schedule = inputs()
    schema = core.read_json(args.package / 'config/schema.json')
    reward = core.REWARDS['base']
    options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                   skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False), reward=reward)
    enc, _, contract = core.encoder_for(options, schema)
    index = SEEDS.index(seed) + 1
    label = f'init_{index:02d}_seed_{seed}'
    initial_model = old / f'analysis/{label}.zip'
    baseline = [json.loads(line) for line in (old / f'analysis/{label}.ndjson').read_text(encoding='utf-8').splitlines()]
    assert len(baseline) == 500 and sum(r['win'] for r in baseline) == (249 if index == 1 else 4)
    for name, value in [('teams', teams), ('evaluation_cases', cases), ('training_schedule', schedule),
                        ('schema', schema), ('options', options), ('reward', reward), ('training', cfg), ('contract', contract)]:
        core.write_json(root / f'config/{name}.json', value)
    shutil.copy2(initial_model, root / 'config/source_initial.zip')
    shutil.copy2(old / f'analysis/{label}.ndjson', root / 'analysis/initial_0.ndjson')
    budget = core.RunBudget(root / 'config/budget.sqlite', {'evaluation':500, '661301.train':10001, 'total':10501})
    arm = SimpleNamespace(path=root)
    arm.append = lambda text: (root / 'logs/evaluation_record.md').open('a', encoding='utf-8').write(text)
    env = recorder = None
    try:
        env = core.IsolatedScheduledEnv(arm, enc, teams, schedule, core.routing.HARNESS,
                                        args.package / 'frozen/data', budget, 661301, reward)
        model = core.RecordedPPO(core.CandidatePolicy, env, seed=seed, device='cpu', **cfg['ppo'],
                                 policy_kwargs=dict(network_version=contract['networkVersion'], representation=cfg['representation']))
        rng = core.rng_state()
        _, saved, _ = load_from_zip_file(initial_model, device='cpu')
        actual = model.policy.state_dict()
        assert actual.keys() == saved['policy'].keys()
        assert all(torch.equal(actual[k], v) for k, v in saved['policy'].items()), 'Initial weights do not match measured seed'
        model.policy.load_state_dict(saved['policy'], strict=True)
        model.policy.optimizer.load_state_dict(saved['policy.optimizer'])
        recorder = core.Recorder(arm)
        model.recorder = recorder
        model.update_rows = []
        model.update_path = root / 'analysis/updates.json'
        def hook(m):
            if m.num_timesteps % 1000 == 0:
                core.write_json(root / 'analysis/status.json', dict(phase='training', steps=m.num_timesteps,
                                 updates=len(m.update_rows), completedEpisodes=sum(r['terminal'] for r in recorder.rows), time=core.now()))
                print(f'{seed} TRAIN {m.num_timesteps}/{STEPS}', flush=True)
            if m.num_timesteps % 5000 == 0:
                m.save(root / f'analysis/checkpoint_{m.num_timesteps:05d}.zip', exclude=core.EXCLUDED)
        model.hook = hook
        model.save(root / 'analysis/initial.zip', exclude=core.EXCLUDED)
        core.restore_rng(rng)
        model.learn(STEPS, callback=recorder)
        assert model.num_timesteps == len(recorder.rows) == STEPS and len(model.update_rows) == 100
        assert all(torch.isfinite(p).all() for p in model.policy.parameters())
        model.save(root / 'analysis/final_10000.zip', exclude=core.EXCLUDED)
        env.suspend(STEPS)
        final = core.evaluate(arm, 'final_10000', enc, teams, cases, budget, reward, model=model)
        for row in baseline:
            row['fallbacks'] = []
        result = dict(seed=seed, initial=core.summarize(baseline), final=core.summarize(final),
                      paired=core.paired(final, baseline), initialCheckpointSha256=core.file_hash(initial_model),
                      initialWeightsMatched=True, trainingSteps=STEPS, updates=100, counts=budget.counts(),
                      startedTrainingEpisodes=env.serial, completedTrainingEpisodes=sum(r['terminal'] for r in recorder.rows),
                      trainingTimeouts=sum(r['timeoutCountedAsFailure'] for r in recorder.rows),
                      testTeamsUsed=0)
        assert budget.counts()['evaluation'] == 500
        core.write_json(root / 'analysis/result.json', result)
        core.write_json(root / 'analysis/status.json', dict(phase='complete', steps=STEPS, time=core.now()))
        print('COMPLETE '+json.dumps(result, ensure_ascii=False), flush=True)
    finally:
        if recorder: recorder.stream.close()
        if env: env.close()
        core.write_json(root / 'analysis/budget_counts.json', budget.counts())


def main():
    core.args.check_only = True
    with contextlib.redirect_stdout(io.StringIO()):
        core.main()
    old, cfg, teams, cases, schedule = inputs()
    params = dict(stage=661301, modelSeeds=SEEDS, initialRates=[.498,.008], stepsPerModel=STEPS,
                  sourcePackage=str(args.package), sourceInitialRun=str(args.initial_run), ppo=cfg['ppo'],
                  reward=core.REWARDS['base'], network='minimal_events_candidate_v4', workers=2,
                  torchThreadsPerWorker=1, evaluationEpisodesPerModel=500, evaluationSteps=[10000],
                  initialEvaluationReused=True, deterministicEvaluation=True, testTeamsUsed=0,
                  retries=0, actionTimeout=300, trainingScheduleIdentical=True,
                  trainingRng='Per model seed, restored to post-construction state as in original A training',
                  launchCommand=subprocess.list2cmdline([sys.executable,'-X','utf8','-B',str(Path(__file__).resolve()),
                      '--package',str(args.package),'--initial-run',str(args.initial_run)]))
    with core.Experiment('adventure_high_low_initial_10000', params) as exp:
        pointer = core.OUT / 'adventure_initial_pair_10000_latest.json'
        core.write_json(pointer, dict(path=str(exp.path), status='running'))
        shutil.copy2(__file__, exp.path / 'config/runner.py')
        shutil.copy2(REPO / 'Research/Level/Script/Train/train_serial_stage_base.py', exp.path / 'config/base_runner.py')
        shutil.copytree(core.source, exp.path / 'config/prepared_python', ignore=shutil.ignore_patterns('__pycache__'))
        children, handles, progress = [], [], {}
        try:
            for seed in SEEDS:
                handle = (exp.path / f'logs/{seed}.log').open('x', encoding='utf-8')
                handles.append(handle)
                command = [sys.executable,'-X','utf8','-B',str(Path(__file__).resolve()),'--package',str(args.package),
                           '--initial-run',str(args.initial_run),'--worker',str(seed),'--output',str(exp.path / str(seed))]
                children.append((seed, subprocess.Popen(command, stdout=handle, stderr=subprocess.STDOUT)))
            print('RUN '+str(exp.path), flush=True)
            while any(p.poll() is None for _, p in children):
                for seed, p in children:
                    if p.poll() not in (None, 0): raise RuntimeError(f'{seed} worker failed; see logs/{seed}.log')
                    status_path = exp.path / f'{seed}/analysis/status.json'
                    if status_path.exists():
                        try: status = core.read_json(status_path)
                        except json.JSONDecodeError: continue
                        key = (status.get('phase'), status.get('steps'))
                        if status.get('phase') == 'training' and progress.get(seed) != key:
                            progress[seed] = key
                            exp.append(f'- {core.now()} [{exp.id}]：seed {seed} 已训练{status["steps"]}步。\n')
                time.sleep(5)
            assert all(p.returncode == 0 for _, p in children)
            results = {s: core.read_json(exp.path / f'{s}/analysis/result.json') for s in SEEDS}
            core.write_json(exp.path / 'analysis/result.json', results)
            lines = ['# Adventure 两个初值训练10000步对照', '',
                     '原版A/V4/R0；各训练10000决策步、100次更新；相同训练场景调度；训练采样RNG沿用各自模型种子。',
                     '训练前复用已验证初始模型的500场结果；训练后使用完全相同的500个案例，确定性评估。', '',
                     '| 模型种子 | 初始通过率 | 10000步后 | 变化（百分点） | 新增通过 | 退步失败 |',
                     '|---|---:|---:|---:|---:|---:|']
            for seed, r in results.items():
                lines.append(f'| {seed} | {r["initial"]["winRate"]:.1%} | {r["final"]["winRate"]:.1%} | '
                             f'{r["paired"]["deltaPercentagePoints"]:+.1f} | {r["paired"]["aOnly"]} | {r["paired"]["bOnly"]} |')
            lines += ['', '这是两个训练随机种子的配对前后对照；不足以单独证明初始化权重的因果效应。评估使用训练队伍及保留战斗种子，不是独立队伍泛化测试。']
            (exp.path / 'analysis/report.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
            exp.append(f'- {core.now()} [{exp.id}]：两个模型各10000步完成，新增评估1000/1000场；[报告](results/_local/{exp.id}/analysis/report.md)。\n')
            core.write_json(pointer, dict(path=str(exp.path), status='complete'))
            print('\n'.join(lines), flush=True)
        except BaseException as exc:
            core.write_json(pointer, dict(path=str(exp.path), status='failed', error=str(exc)))
            raise
        finally:
            for _, p in children:
                if p.poll() is None: p.terminate(); p.wait()
            for handle in handles: handle.close()


if __name__ == '__main__':
    torch.set_num_threads(1)
    worker() if args.worker else main()
