"""Finish the first five existing evaluations without restarting any battle."""
import argparse
import json
import shutil
import sqlite3
import statistics
import subprocess
import time
from datetime import datetime
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('--run', type=Path, required=True)
p.add_argument('--coordinator', type=int, required=True)
p.add_argument('--workers', nargs=3, type=int, required=True)
a = p.parse_args()
root = a.run.resolve()
out = root.parents[2]
stages = [661301, 664301, 667501]
names = ['Adventure', '阵营升级', '地区1五十波']


def now():
    return datetime.now().astimezone().isoformat(timespec='seconds')


def record(message):
    with (out / '实验记录.md').open('a', encoding='utf-8') as f:
        f.write(f'- {now()}：{message}\n')


def write(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')


def process_identity(pid, stage=None):
    command = f'Get-CimInstance Win32_Process -Filter "ProcessId = {pid}" | Select-Object ProcessId,ParentProcessId,Name,CommandLine,CreationDate | ConvertTo-Json -Compress'
    query = subprocess.run(['powershell', '-NoProfile', '-Command', command], capture_output=True, text=True, check=True)
    item = json.loads(query.stdout)
    assert item['Name'].lower() == 'python.exe'
    assert 'evaluate_initial_seeds.py' in item['CommandLine']
    if stage is None:
        assert '--worker' not in item['CommandLine']
        assert '20261204_223800_suite_original_50train_50test_prepare_cbf9db' in item['CommandLine']
    else:
        assert f'--worker {stage} --output {root / str(stage)}' in item['CommandLine']
    return item


identities = {a.coordinator: process_identity(a.coordinator)}
for stage, pid in zip(stages, a.workers):
    identities[pid] = process_identity(pid, stage)
    assert identities[pid]['ParentProcessId'] == a.coordinator
write(root / 'config/verified_stop_processes.json', identities)


config = dict(time=now(), reason='用户因耗时将每关初始化数从10缩减为5', initializations=5,
              episodesPerInitialization=500, totalEpisodes=7500, coordinator=a.coordinator,
              workers=dict(zip(stages, a.workers)), restartBattles=False,
              method='Stop coordinator only; allow existing workers to finish five complete seeds, then terminate worker trees before further evaluation.')
write(root / 'config/scope_change_five.json', config)
shutil.copy2(__file__, root / 'config/finish_initial_five.py')
record(f'{root.name}：用户调整为每关5个种子、总7500场；保留全部已完成数据，不重跑；参数见config/scope_change_five.json。')
# /T is deliberately absent: the existing evaluation children keep running.
assert process_identity(a.coordinator)['CreationDate'] == identities[a.coordinator]['CreationDate']
stopped = subprocess.run(['taskkill', '/PID', str(a.coordinator), '/F'], capture_output=True, text=True)
(root / 'logs/coordinator_stop.log').write_text(stopped.stdout + stopped.stderr, encoding='utf-8')
if stopped.returncode:
    raise RuntimeError('Could not stop the coordinator; see coordinator_stop.log')
pending = dict(zip(stages, a.workers))
results = {}
print('SCOPE_CHANGED 5 seeds per stage, continuing existing workers', flush=True)
while pending:
    for stage, pid in list(pending.items()):
        path = root / f'{stage}/analysis/results.json'
        try:
            rows = json.loads(path.read_text(encoding='utf-8'))
        except (FileNotFoundError, json.JSONDecodeError):
            continue
        if len(rows) < 5:
            continue
        assert process_identity(pid, stage)['CreationDate'] == identities[pid]['CreationDate']
        ended = subprocess.run(['taskkill', '/PID', str(pid), '/T', '/F'], capture_output=True, text=True)
        (root / f'logs/{stage}_stop_after_five.log').write_text(ended.stdout + ended.stderr, encoding='utf-8')
        if ended.returncode:
            raise RuntimeError(f'Could not stop worker tree {pid}')
        assert len(rows) == 5
        assert all(r['episodes'] == 500 and r['trainingSteps'] == 0 and r['weightsUnchanged'] for r in rows)
        for row in rows:
            label = f'init_{row["index"]:02d}_seed_{row["modelSeed"]}'
            raw = [json.loads(line) for line in (root / f'{stage}/analysis/{label}.ndjson').read_text(encoding='utf-8').splitlines()]
            assert len(raw) == 500 and sum(r['win'] for r in raw) == row['wins']
        with sqlite3.connect(root / f'{stage}/config/budget.sqlite') as db:
            started = db.execute('SELECT COUNT(*) FROM starts').fetchone()[0]
        rates = [r['winRate'] for r in rows]
        result = dict(stage=stage, name=names[stages.index(stage)], runs=rows, mean=statistics.mean(rates),
                      std=statistics.stdev(rates), min=min(rates), max=max(rates), median=statistics.median(rates),
                      completedEpisodes=2500, startedEpisodes=started, extraStartedExcluded=started-2500)
        write(root / f'{stage}/analysis/result.json', result)
        write(root / f'{stage}/analysis/status.json', dict(status='complete', initializations=5, totalCompleted=2500, time=now()))
        results[stage] = result
        del pending[stage]
        record(f'{root.name}：{stage}前5个初始化全部完成，2500场；通过率{[r["winRate"] for r in rows]}；额外开始但不纳入统计{started-2500}场。')
        print('STAGE_COMPLETE ' + json.dumps(result, ensure_ascii=False), flush=True)
    if pending:
        time.sleep(.1)

write(root / 'analysis/result.json', results)
lines = ['# 五次策略初始化通过率评估', '',
         '按用户要求从10个种子缩减为5个。每关每个初始化500场，共7500场；使用50支训练队伍×10个固定验证种子。',
         '原版V4网络，确定性选项，训练步数0，未加载训练权重；全部评估前后权重不变。', '',
         '| 初始化 | Adventure 661301 | 阵营升级 664301 | 地区1五十波 667501 |', '|---|---:|---:|---:|']
for i in range(5):
    lines.append('| '+str(i+1)+' | '+' | '.join(f'{results[s]["runs"][i]["winRate"]:.1%}' for s in stages)+' |')
for label, key in [('均值', 'mean'), ('样本标准差', 'std'), ('最低', 'min'), ('最高', 'max')]:
    lines.append('| '+label+' | '+' | '.join(f'{results[s][key]:.1%}' for s in stages)+' |')
lines += ['', '标准差衡量5个初始化之间的波动（百分点），不是独立测试队伍上的泛化误差。',
          'Adventure和阵营升级首个初始化的500场动作和胜负均完全复现旧结果。', '',
          '## 初始化种子', '']
for s in stages:
    lines.append(f'- {s}：'+', '.join(str(r['modelSeed']) for r in results[s]['runs']))
extra = sum(r['extraStartedExcluded'] for r in results.values())
lines += ['', f'实际纳入统计7500场；停止边界额外开始而排除的场次：{extra}。原始记录保留。',
          '未重新运行已完成场次。原计划、参数变更及停止日志均保留在config和logs目录。']
(root / 'analysis/report.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
write(out / 'initial_seeds_10_latest.json', dict(path=str(root), status='complete', actualInitializations=5))
write(out / 'initial_seeds_5_latest.json', dict(path=str(root), status='complete', actualInitializations=5))
record(f'{root.name}：完成，实际5×3×500=7500场；[报告](results/_local/{root.name}/analysis/report.md)，原计划第6至10种子已取消。')
print('\n'.join(lines), flush=True)
