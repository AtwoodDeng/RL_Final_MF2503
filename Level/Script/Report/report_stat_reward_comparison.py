"""Audit and report an existing stat reward comparison without new battles."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import csv
import json
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('run', type=Path)
    args = parser.parse_args()
    root = args.run.resolve()
    result = read(root/'analysis/result.json')
    assert result['passed'] and result['testCasesUsed']==0
    cases = read(root/'config/evaluation_cases.json')
    expected = [r['caseId'] for r in cases]
    assert len(expected)==len(set(expected))==500
    labels = ['random','fixed1','fixed2','fixed3','base_0','weighted_0','base_5000','weighted_5000']
    names = dict(random='随机',fixed1='固定第 1 项',fixed2='固定第 2 项',fixed3='固定第 3 项',
                 base_0='基础版：0 步',weighted_0='Reward 区分：0 步',
                 base_5000='基础版：5,000 步',weighted_5000='Reward 区分：5,000 步')
    all_rows = {}
    for label in labels:
        rows = read(root/f'analysis/{label}.json')
        assert [r['caseId'] for r in rows]==expected
        assert len(list((root/f'raw/{label}').glob('*/summary.json')))==500
        for row,case in zip(rows,cases):
            assert all(row[k]==v for k,v in case.items())
            assert row['summary']['completed'] or row['timeout']
            assert row['win'] in (0,1)
        all_rows[label] = rows
    assert result['counts']['evaluation']==4000
    assert all((a['actions'],a['win'])==(b['actions'],b['win'])
               for a,b in zip(all_rows['base_0'],all_rows['weighted_0']))
    training = {}
    for arm in ['base','weighted']:
        path = root/arm/'analysis'
        rows = [json.loads(line) for line in (path/'training_steps.ndjson').read_text(encoding='utf-8').splitlines()]
        updates = read(path/'updates.json')
        assert [r['step'] for r in rows]==list(range(1,5001))
        assert [r['step'] for r in updates]==list(range(100,5001,100))
        training[arm]=read(path/'training_summary.json')
        assert training[arm]['completedEpisodes']==sum(r['terminal'] for r in rows)
        assert training[arm]['startedEpisodes']==training[arm]['completedEpisodes']+1
        assert (path/'initial.zip').is_file() and (path/'final_05000.zip').is_file()
    assert sum(s['startedEpisodes'] for s in training.values())==result['counts']['663301.train']
    analysis = root/'analysis'
    with (analysis/'逐阵容通过率.csv').open('w',encoding='utf-8-sig',newline='') as stream:
        writer=csv.writer(stream);writer.writerow(['teamId',*labels])
        for team in sorted({c['teamId'] for c in cases}):
            writer.writerow([team,*[result['summary'][label]['teams'][team] for label in labels]])
    with (analysis/'逐局配对结果.csv').open('w',encoding='utf-8-sig',newline='') as stream:
        writer=csv.writer(stream);writer.writerow(['caseId','teamId','seed','waveSeed',*labels])
        for i,case in enumerate(cases):
            writer.writerow([case['caseId'],case['teamId'],case['seed'],case['waveSeed'],
                             *[all_rows[label][i]['win'] for label in labels]])
    lines=['# 属性升级专场基线与 PPO 5,000 步结果','',
           '关卡 663301；冻结的 50 个训练阵容 × validation 前 10 个种子，共 500 个配对组合。',
           '测试阵容与 test 种子使用数均为 0。每局独立战斗进程，CPU 单环境训练。','',
           '## 通过率','',
           '| 策略 | 通关局数 | 通过率 | 95% Wilson 区间 | 超时 | 回退次数 |',
           '|---|---:|---:|---:|---:|---:|']
    for label in labels:
        s=result['summary'][label];lo,hi=s['wilson95']
        lines.append(f'| {names[label]} | {s["wins"]}/500 | {s["winRate"]:.2%} | {lo:.2%}–{hi:.2%} | {s["timeouts"]} | {s["fallbacks"]} |')
    lines += ['', '## 配对差异','',
              '同一评测组合逐项比较；差值为前者通过率减后者通过率。','',
              '| 前者 | 后者 | 仅前者通关 | 仅后者通关 | 差值（百分点） |',
              '|---|---|---:|---:|---:|']
    for label,p in result['paired'].items():
        a,b=label.split('_vs_')
        lines.append(f'| {names[a]} | {names[b]} | {p["aOnly"]} | {p["bOnly"]} | {p["deltaPercentagePoints"]:+.2f} |')
    lines += ['', '## 训练与验收','',
              '| 版本 | 决策步 | 更新次数 | 启动局数 | 完整局数 | 截止时未完成局数 | 训练超时 | 累计奖励 |',
              '|---|---:|---:|---:|---:|---:|---:|---:|']
    for arm,s in training.items():
        lines.append(f'| {arm} | {s["steps"]} | {s["updates"]} | {s["startedEpisodes"]} | {s["completedEpisodes"]} | {s["partialEpisodes"]} | {s["timeouts"]} | {s["rewardSum"]:.6f} |')
    lines += ['', '- 两版初始权重与 500 局初始评测动作、胜负完全一致。',
              '- 仅在 0 和 5,000 步评测，无中途通过率评测或最佳模型挑选。',
              '- 共完成 4,000 局评测、10,000 决策步，无额外回放。最后未完成的训练局保留决策状态，未记作普通失败。',
              '- 基础版 R0；区分版普通 1/23、精英 3/23、BOSS 10/23，通关累计 22/23。',
              '- 使用准备包冻结源码；当前工作区 5 个文件的漂移清单保存在 config/parameters.json，未用于本轮训练。',
              '- 所有预定评测组合齐全，逐步记录与 50 次更新检查通过。','',
              '## 产物','',
              '- [完整统计与配对结果](result.json)',
              '- [逐阵容通过率](逐阵容通过率.csv) · [逐局配对结果](逐局配对结果.csv)',
              '- [共同初始模型](common_initial.zip)',
              '- [基础版最终模型](../base/analysis/final_05000.zip) · [区分版最终模型](../weighted/analysis/final_05000.zip)',
              '- [基线及评测原始记录](../raw/) · [实际参数](../config/parameters.json)',
              '- 各版本目录的 raw/train 保存训练战斗原始结果，analysis 保存逐步奖励、更新指标和最终未完成局状态。','',
              '这些区间描述固定训练阵容与保留种子的表现，不代表独立测试集泛化。单个模型随机种子不能证明奖励方案具有稳定优势。']
    (analysis/'报告.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    (analysis/'验收.json').write_text(json.dumps(dict(passed=True,evaluations=4000,decisionSteps=10000,
         updatesPerArm=50,training=training,testCasesUsed=0,extraReplays=0),ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(dict(summary={k:{q:v for q,v in s.items() if q!='teams'} for k,s in result['summary'].items()},
                         training=training,report=str(analysis/'报告.md')),ensure_ascii=False,indent=2))


if __name__=='__main__':main()
