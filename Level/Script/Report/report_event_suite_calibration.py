"""Audit frozen rosters and export calibration evidence without running battles."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import csv
import shutil
import json
import subprocess
import os
from pathlib import Path

import Calibration.calibrate_event_suite as cal


def report(out):
    params = cal.read(out / 'config/parameters.json')
    source = cal.read(out / 'config/teams.json')
    stages = cal.read(out / 'config/stages.json')
    teams = source['teams']
    excluded = {h['heroId'] for h in source['excluded']}
    pool = {h['heroId']: h for h in source['pool']}
    assert len(teams) == 220
    for stage in params['stages']:
        selected = [t for t in teams if t['stage'] == stage]
        assert len(selected) == 20
        assert len({tuple(sorted(u['heroId'] for u in t['units'])) for t in selected}) == 20
        for t in selected:
            units = t['units']
            assert len(units) == len({u['heroId'] for u in units}) == 6
            assert not excluded.intersection(u['heroId'] for u in units)
            levels = [u['level'] for u in units]
            assert min(levels) >= 67 and max(levels) <= 80
            assert max(levels) / min(levels) <= 1.2
            assert 74 <= sum(levels) / 6 <= 76
            assert {(u['posRow'], u['posIndex']) for u in units} == {
                (row, index) for row in ('Front', 'Mid') for index in (1, 2, 3)}
            for u in units:
                assert 1 <= u['star'] <= 5 and not u['equipSpecs']
                assert u['chaseType'] == pool[u['heroId']]['chaseType']
                assert u['posRow'] == ('Front' if u['chaseType'] == 1 else 'Mid')
    analysis = out / 'analysis'
    cal.dump(analysis / 'roster_audit.json', dict(status='PASS', teams=220, heroes=1320,
        levelMin=min(u['level'] for t in teams for u in t['units']),
        levelMax=max(u['level'] for t in teams for u in t['units']),
        meanLevel=sum(u['level'] for t in teams for u in t['units']) / 1320,
        stars=sorted({u['star'] for t in teams for u in t['units']}), excluded=source['excluded']))
    with (analysis / 'teams.csv').open('w', encoding='utf-8-sig', newline='') as f:
        writer = csv.DictWriter(f, fieldnames=['stage', 'teamId'] + list(teams[0]['units'][0]))
        writer.writeheader()
        for t in teams:
            for u in t['units']: writer.writerow(dict(stage=t['stage'], teamId=t['teamId'], **u))
    finals = [cal.read(analysis / f'{s}_final.json') for s in params['stages']
              if (analysis / f'{s}_final.json').exists()]
    if len(finals) != 11:
        print(f'Roster audit PASS; {len(finals)}/11 final stage results available')
        return
    rows = []
    lines = ['# 66 测试关卡：固定队伍与随机策略标定', '',
        f'数据目录：`{out.name}`。实际结果，非理论估计。', '',
        '每关 20 支固定队伍，共 220 队；每队 6 人、3 前排 + 3 后排，按 ChaseType=1/2 分配。',
        '排除小黄人；角色独立随机 1–5 星，67–80 级，队均值 74–76，队内最高/最低等级不超过 1.2，无装备。', '',
        '累计通过率口径：清除此战的局数 / 全部开局局数。目标为 exp(-λ×累计权重)，普通权重 1、精英及 BOSS 权重 3；λ 使关底目标为 22.5%。',
        '早期每队 5 种子、每关 100 局；未收敛关的后续调参与独立验证扩大到每队 20 种子、400 局。下表列出实际验证局数。验收：非 BOSS 战斗波距目标不超过 5 个百分点；关底按用户单独指定的整关通过率 15%–30% 验收；无超时或技术错误。',
        '随机策略在可见合法选项中均匀抽样，Adventure 使用 seededRandom；没有使用学习模型。地区长关原事件组及风险插战保留。', '',
        '| 关卡 | 内容 | 本阶段采用轮次 | 结果批次 | 验证局数 | 本批通过率 | 非BOSS最大偏差（百分点） | BOSS 平均秒数 | 达标 |',
        '|---|---|---:|---|---:|---:|---:|---:|---|']
    for r in finals:
        s = stages[str(r['stage'])]; result = r['result']
        validation_path = Path(r.get('sourceValidation') or out / 'raw' / str(r['stage']) / result['label'] / 'result.json')
        validation_link = Path(os.path.relpath(validation_path, analysis)).as_posix()
        duration = result['waves'][-1]['meanSeconds']
        duration_text = f'{duration:.1f}' if duration is not None else '未到达'
        lines.append(f'| {r["stage"]} | {s["name"]} | {r.get("rounds", "—")} | '
                     f'[{result["label"]}]({validation_link}) | {result["scheduled"]} | {result["rate"]:.2%} | {result["maxError"] * 100:.2f} | '
                     f'{duration_text} | {r["converged"]} |')
        for w in result['waves']:
            coefs = r['coefs'][str(w['eventId'])]
            initial = s['initialCoefs'][str(w['eventId'])]
            original = s.get('originalCoefs', {}).get(str(w['eventId']),
                {k: round(v / 12, 6) for k, v in initial.items()})
            rows.append(dict(stage=r['stage'], wave=w['wave'], kind=w['kind'], eventId=w['eventId'],
                target=w['target'], cumulative=w['cumulative'], conditional=w['conditional'],
                attempted=w['attempted'], cleared=w['cleared'], meanSeconds=w['meanSeconds'],
                oldLifeCoef=original['lifeCoef'], oldAttackCoef=original['attackCoef'],
                **coefs))
    with (analysis / 'wave_coefficients.csv').open('w', encoding='utf-8-sig', newline='') as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0])); writer.writeheader(); writer.writerows(rows)
    lines += ['', '## 完整配置与证据', '',
        '- [220 队角色、站位、等级和星级](teams.csv)',
        '- [逐波原系数、最终系数、目标及实测通过率](wave_coefficients.csv)',
        '- [队伍规则校验](roster_audit.json)',
        '- [落表结构与引用核验](../deployment/live_verification.json)、[无覆盖回放](../deployment/replay/verification.json)、[最终审计](final_audit.json)',
        '- [本次数据目录](../)、[实验总记录](../../../../实验记录.md)',
        '- 各结果批次链接指向实际原始数据；同目录保留每局 summary、请求与响应。',
        '- 目标为有限样本统计曲线；实际单波可能有采样波动，普通与精英的 1:3 是指数衰减权重。',
        '- BOSS 时长另列；若与通过率冲突，以本次用户要求的通过率为优先。', '']
    if params.get('parentRun'):
        lines += ['## 站位修正与结果继承', '',
            '地区1的近战 BOSS 782102003 已改为前排1号位；原后排5号位改用远程怪物。所有11个关底阵型均按实际 ChaseType 校验，6个站位不重复。',
            '本次仅重调8个地区1关底；其余115场系数不变。地区2的三个400局结果直接继承前次已通过的验证，批次链接保留原始数据位置。',
            '各地区1关第一次复核沿用原独立验证种子，并校验所有非BOSS波的到达/清除计数与原结果完全一致；后续失败复核使用新的种子。', '']
    duration_failures = [str(r['stage']) for r in finals if not r['result']['durationOk']]
    if duration_failures:
        lines += ['时长参考范围25–45秒未全部达到：' + '、'.join(duration_failures) + '。本次按用户通过率要求优先验收，实际秒数见上表。', '']
    if params.get('targetOverall') == .15:
        lines = [line.replace('22.5%', '15%').replace('15%–30%', '10%–20%') for line in lines]
        lines = [('本次每关每批400局（20队×20种子），另用新种子独立验证400局；调参与验证争取13%–17%，用户验收范围10%–20%。非BOSS累计通过率距指数目标不超过5个百分点；不允许超时或技术错误。'
                  if line.startswith('早期每队 5 种子') else line) for line in lines]
    (analysis / 'report.md').write_text('\n'.join(lines), encoding='utf-8')
    print('Report saved:', analysis / 'report.md')


def export_configs(out, snapshot):
    """Publish playable rosters against installed coefficients, without overrides."""
    deployment = cal.read(out / 'deployment/manifest.json')
    for name, entry in deployment['tables'].items():
        assert cal.migration.sha(snapshot / (name + '.bytes')) == entry['bytes_prepared_sha256']
    source = cal.read(out / 'config/teams.json')
    config_root = cal.ROOT / 'Research/Level/Script/configs/event_suite'
    backup = out / 'deployment/backup/research_configs'
    if not backup.exists(): shutil.copytree(config_root, backup)
    index = cal.read(config_root / 'index.json')
    index.update(snapshot=str(snapshot.relative_to(cal.ROOT)).replace('\\', '/'),
                 calibration=str(out.relative_to(cal.ROOT)).replace('\\', '/'),
                 randomPolicyHarness=str((out / 'harness/P10Battle.Harness.dll').relative_to(cal.ROOT)).replace('\\', '/'),
                 perStageTeams=20, defaultTeam='T01', levelBounds=[67, 80], starBounds=[1, 5])
    for stage in index['stages']:
        selected = [t for t in source['teams'] if t['stage'] == stage['stage']]
        stage['teams'] = []
        for team in selected:
            cfg = cal.config(out, team, 810100, {})
            cfg.pop('waveCoefOverrides')
            path = config_root / 'teams' / str(stage['stage']) / (team['teamId'] + '.json')
            cal.dump(path, cfg)
            stage['teams'].append(str(path.relative_to(config_root)).replace('\\', '/'))
            if team['teamId'] == 'T01': cal.dump(config_root / stage['config'], cfg)
    cal.dump(config_root / 'index.json', index)
    roster_index = cal.ROOT / 'Research/Level/Script/BattleLab/event_suite_teams/index.json'
    roster_metadata = cal.read(roster_index)
    roster_metadata.update(run=str(out), snapshot=str(snapshot))
    cal.dump(roster_index, roster_metadata)
    print('Published 220 playable team configs and 11 defaults:', config_root)


def replay_installed(out, snapshot):
    """Replay one validated winning seed per stage using the installed tables."""
    target = out / 'deployment/replay'
    target.mkdir(parents=True, exist_ok=False)
    cal.note(out, '落表后回放准备：11关各选独立验证中的1个胜局，使用同步后的冻结表，移除全部系数覆盖，保留完整战斗日志。')
    teams = cal.read(out / 'config/teams.json')['teams']
    requests, expected = [], []
    for stage in cal.read(out / 'config/parameters.json')['stages']:
        final = cal.read(out / 'analysis' / f'{stage}_final.json')
        folder = (Path(final['sourceValidation']).parent if final.get('sourceValidation')
                  else out / 'raw' / str(stage) / final['result']['label'])
        winner = next(p for p in sorted(folder.glob('T*/*/summary.json'))
                      if cal.read(p)['winTeam'] == 1 and cal.read(p)['completed'])
        original = cal.read(winner)
        team = next(t for t in teams if t['stage'] == stage and t['teamId'] == winner.parent.parent.name)
        cfg = cal.config(out, team, int(winner.parent.name), {})
        cfg.pop('waveCoefOverrides')
        cfg['battleLog']['enabled'] = True
        requests.append(dict(config=cfg, outDir=str(target / str(stage))))
        expected.append(original)
    cal.dump(target / 'parameters.json', dict(snapshot=str(snapshot), count=11, overrides=False,
        sourceValidation=[r['config']['name'] for r in requests]))
    payload = ''.join(json.dumps(r) + '\n' for r in requests)
    (target / 'requests.ndjson').write_text(payload, encoding='utf-8')
    command = ['dotnet', str(out / 'harness/P10Battle.Harness.dll'), '--batch-stdin',
               '--repo-root', str(cal.ROOT), '--datatable-dir', str(snapshot)]
    with (target / 'responses.ndjson').open('w', encoding='utf-8') as stdout, (target / 'stderr.log').open('w', encoding='utf-8') as stderr:
        proc = subprocess.run(command, input=payload, text=True, encoding='utf-8', stdout=stdout, stderr=stderr,
                              timeout=600, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    assert proc.returncode == 0, proc.returncode
    results = []
    for req, previous in zip(requests, expected):
        actual = cal.read(Path(req['outDir']) / 'summary.json')
        assert actual['completed'] and actual['winTeam'] == 1 and not actual['timedOut'] and not actual['errors']
        assert actual['battleWaves'] == previous['battleWaves'], req['config']['stageId']
        results.append(dict(stage=req['config']['stageId'], status='PASS', identicalWaves=len(actual['battleWaves']),
                            seed=actual['seed'], snapshot=actual['dataTables']))
    cal.dump(target / 'verification.json', results)
    cal.note(out, '落表后回放完成：11/11关无覆盖回放成功，逐战斗波结果与独立验证完全一致。')
    print('Installed replay PASS:', len(results))


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--out', required=True, type=Path)
    p.add_argument('--snapshot', type=Path)
    p.add_argument('--replay', action='store_true')
    args = p.parse_args()
    report(args.out.resolve())
    if args.snapshot: export_configs(args.out.resolve(), args.snapshot.resolve())
    if args.replay:
        assert args.snapshot
        replay_installed(args.out.resolve(), args.snapshot.resolve())
