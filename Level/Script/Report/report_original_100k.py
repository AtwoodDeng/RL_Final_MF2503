"""Offline report for bounded original-policy 100k campaigns."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import csv
import shutil
import sqlite3
import math
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from level_challenge.config import REPO, OUT, read_json, write_json, file_hash
from level_challenge.records import now


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('campaign', type=Path)
    args = parser.parse_args()
    campaign = args.campaign.resolve()
    overall = read_json(campaign/'analysis/result.json')
    assert overall['status'] == 'completed'
    with sqlite3.connect(campaign/'config/budget.sqlite') as db:
        counts = dict(db.execute('SELECT bucket,COUNT(*) FROM starts GROUP BY bucket'))
    counts['total'] = sum(counts.values())
    assert counts == overall['counts']
    assert all(counts[k] <= v for k,v in overall['limits'].items())
    output = REPO/'Research/Learn/Train'/f'{campaign.name[:15]}_原版双关100000步_随机基准'
    output.mkdir(exist_ok=True)
    shutil.copy2(__file__, output/'report_source.py')
    write_json(output/'campaign_result.json', overall)
    summary, rows, paired, checks, training_metrics = [], [], [], {}, []
    fig, axes = plt.subplots(1, 2, figsize=(13, 4.8), constrained_layout=True)
    for ax, result in zip(axes, overall['stages']):
        stage = result['stageId']
        run = Path(result['runPath'])
        baseline = read_json(campaign/f'analysis/random_{stage}.json')
        baseline_rows = read_json(campaign/f'analysis/random_{stage}_episodes.json')
        cases = read_json(run/'config/historical/evaluation_cases.json')
        assert len(baseline_rows) == len(cases) == 400
        baseline_by_id = {r['caseId']:r for r in baseline_rows}
        assert len(baseline_by_id) == 400
        parameters = read_json(run/'config/parameters.json')
        assert parameters['options']['reward']['enabled'] is False
        assert parameters['options']['skillDamageInput']['enabled'] is False
        assert parameters['rewardContract']['rewardConfig']['mode'] == 'r0'
        assert parameters['contract']['obsVersion'] == 'level_minimal_events_v4'
        assert result['steps'] == 100000 and result['updates'] == 1000
        assert result['trainingReferenceHits'] == 0 and result['replayCount'] == 19
        assert result['saveLoadExact'] and result['parameters'] == 126634
        hist = read_json(run/'analysis/evaluations.json')
        updates = read_json(run/'analysis/updates.json')
        assert len(updates) == 1000
        for update in updates:
            metrics = update['metrics']
            training_metrics.append(dict(stage=stage, step=update['step'],
                entropy=-metrics['train/entropy_loss'], approx_kl=metrics['train/approx_kl'],
                clip_fraction=metrics['train/clip_fraction'], value_loss=metrics['train/value_loss'],
                explained_variance=metrics['train/explained_variance'],
                policy_gradient_loss=metrics['train/policy_gradient_loss'], loss=metrics['train/loss'],
                learning_rate=metrics['train/learning_rate'], clip_range=metrics['train/clip_range']))
        assert [h['step'] for h in hist] == list(range(0,100001,5000))
        source = Path(parameters['historicalSource'])
        hashes = lambda path: {p.relative_to(path).as_posix():file_hash(p) for p in path.rglob('*') if p.is_file()}
        assert hashes(source/'frozen/data') == hashes(campaign/f'config/data_{stage}')
        assert all(file_hash(source/'frozen/runtime'/name) == file_hash(campaign/'config/runtime'/name)
                   for name in ('P10Battle.Core.dll','P10Framework.dll'))
        train_seeds = {r['seed'] for r in read_json(run/'config/training_schedule.json')['episodes']}
        assert not train_seeds.intersection(c['seed'] for c in cases)
        for item in hist:
            episodes = read_json(run/f'analysis/eval_{item["step"]:05d}_episodes.json')
            assert len(episodes) == 400 and {r['caseId'] for r in episodes} == set(baseline_by_id)
            improved = regressed = 0
            for episode, case in zip(episodes, cases):
                base = baseline_by_id[episode['caseId']]
                assert all(episode[k] == base[k] == case[k] for k in ('caseId','teamId','seed','waveSeed'))
                assert abs(episode['reward'] - episode['winFlag']) < 1e-5
                assert (run/f'raw/eval_{item["step"]:05d}/{episode["caseId"]}/summary.json').is_file()
                improved += int(not base['winFlag'] and episode['winFlag'])
                regressed += int(base['winFlag'] and not episode['winFlag'])
                paired.append(dict(stage=stage, step=item['step'], caseId=episode['caseId'],
                                   randomWin=base['winFlag'], modelWin=episode['winFlag']))
            assert sum(r['winFlag'] for r in episodes) == item['wins']
            rows.append(dict(stage=stage, step=item['step'], wins=item['wins'], episodes=400,
                             winRate=item['winRate'], randomWinRate=baseline['winRate'],
                             differencePP=100*(item['winRate']-baseline['winRate']),
                             randomLossToWin=improved, randomWinToLoss=regressed,
                             timeoutFailures=item['timeoutFailures']))
        best = max(hist, key=lambda h:h['winRate'])
        summary.append(dict(stage=stage, baseline=baseline, initial=hist[0], final=hist[-1],
                            best=best, result=result))
        checks[stage] = dict(snapshotAndEngineMatch=True, seedSetsDisjoint=True, casesMatched=400,
                             checkpoints=21, modelParameters=result['parameters'],
                             referenceHits=result['trainingReferenceHits'], exactReplays=result['replayCount'])
        ax.plot([h['step'] for h in hist], [100*h['winRate'] for h in hist], '-o', markersize=3,
                label='Original PPO (both switches off)', color='#2563eb')
        ax.axhline(100*baseline['winRate'], color='#d97706', linestyle='--',
                   label=f'Uniform random: {100*baseline["winRate"]:.2f}%')
        ax.set(title=f'Stage {stage}', xlabel='Training decisions', ylabel='Clear rate (%)', ylim=(0,100))
        ax.grid(alpha=.2)
        ax.legend(loc='best', fontsize=8)
    fig.savefig(output/'comparison.png', dpi=170)
    fig.savefig(output/'comparison.svg')
    plt.close(fig)
    diagnostics, panels = plt.subplots(2,3,figsize=(14,8),constrained_layout=True)
    for panel, metric in zip(panels.flat, ['entropy','approx_kl','clip_fraction','value_loss','explained_variance','policy_gradient_loss']):
        for stage in (664111,664210):
            data = [r for r in training_metrics if r['stage']==stage]
            # Non-overlapping means of 10 PPO updates = 1,000 decisions.
            points=[]
            for i in range(0,len(data),10):
                group=data[i:i+10]
                values=[r[metric] for r in group if r[metric] is not None and math.isfinite(r[metric])]
                points.append((group[-1]['step'],sum(values)/len(values) if values else float('nan')))
            panel.plot([p[0] for p in points],[p[1] for p in points],label=str(stage))
        if metric=='approx_kl':panel.set_yscale('symlog',linthresh=1e-6)
        if metric=='explained_variance':panel.set_yscale('symlog',linthresh=1)
        panel.set(title=metric,xlabel='Training decisions (1,000-step means)')
        panel.grid(alpha=.2);panel.legend(fontsize=8)
    diagnostics.savefig(output/'training_diagnostics.png',dpi=170)
    diagnostics.savefig(output/'training_diagnostics.svg')
    plt.close(diagnostics)
    for name, data in [('checkpoints.csv',rows),('paired_cases.csv',paired),('training_metrics.csv',training_metrics)]:
        with (output/name).open('w',encoding='utf-8-sig',newline='') as stream:
            writer=csv.DictWriter(stream,fieldnames=list(data[0]))
            writer.writeheader();writer.writerows(data)
    write_json(output/'summary.json',summary)
    write_json(output/'verification.json',checks)
    lines=['# 原版策略：两关各100,000步，与随机策略对照','',f'完成核对：{now()}。','',
           '逐波奖励关闭（R0：通关1、未通过0）；技能伤害历史关闭；原版V4网络126,634参数。',
           '沿用历史冻结关卡、Core/Framework和20支固定队伍。随机策略在当前合法选项中均匀抽样，各400局；PPO按确定性动作评估，同样使用20队×20种子。','',
           '|关卡|随机基准|0步|100,000步|比随机提高|最佳检查点|',
           '|---|---:|---:|---:|---:|---|']
    for s in summary:
        lines.append(f'|{s["stage"]}|{s["baseline"]["winRate"]:.2%}|{s["initial"]["winRate"]:.2%}|{s["final"]["winRate"]:.2%}|{100*(s["final"]["winRate"]-s["baseline"]["winRate"]):+.2f}个百分点|{s["best"]["step"]:,}步，{s["best"]["winRate"]:.2%}|')
    lines += ['', '![通过率曲线](comparison.png)', '', '|训练步数|664111通过率|664210通过率|','|---:|---:|---:|']
    for step in range(0,100001,5000):
        rate={r['stage']:r['winRate'] for r in rows if r['step']==step}
        lines.append(f'|{step:,}|{rate[664111]:.2%}|{rate[664210]:.2%}|')
    lines += ['', '## 口径与数量', '',
              '- 每关100,000决策步、1,000次PPO更新；每5,000步评估400局，含0步共21次。共16,800局模型评估、800局随机基准。',
              '- 随机动作种子与战斗种子独立；每个评估案例只采样一条随机动作轨迹。评估种子与训练种子分离，但队伍相同，不代表未见队伍的泛化表现。',
              '- 训练沿用原版超参数与模型种子73403，历史2,000局训练日程按原顺序循环，开局上限每关20,000。',
              '- 使用同一固定评估集重复测量；最佳检查点由该评估集选出，最终100,000步结果单独报告。单训练种子，不据此宣称统计显著。',
              '- 模拟帧数/计步数上限按历史口径计未通过；其他技术错误中止，无自动重试。',
              f'- 实际启动{counts["total"]:,} / 总硬上限{overall["limits"]["total"]:,}，单进程；分桶记录见campaign_result.json。',
              '- 38次暂停回放均保持完整快照、观测及奖励状态一致，最终模型保存读取参数逐位一致。', '',
              f'[原始campaign]({campaign.as_posix()})；[实验总记录]({(OUT/"实验记录.md").as_posix()})。',
              '[每5,000步数据](checkpoints.csv)；[逐局随机/模型配对](paired_cases.csv)；[验证](verification.json)。']
    lines += ['', '## PPO训练诊断', '', '![PPO训练诊断](training_diagnostics.png)', '',
              '[原始训练指标CSV](training_metrics.csv)：每100步记录一次，每关1,000行；图上每1,000步取10次更新均值。',
              '熵取entropy_loss的相反数；KL是PPO更新前后策略的近似KL，裁剪比例记录概率比超出裁剪区间的样本比例。不同状态的合法动作数可能不同，原始熵未按动作数归一化。',
              'KL和解释方差使用对称对数坐标，以保留接近零及大幅负值；缺失/非有限解释方差不参与均值。',
              '逐步动作概率、动作、奖励、价值预测保留在各运行analysis/training_steps.ndjson；各次更新原始指标在analysis/updates.json。']
    (output/'结果报告.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    with (OUT/'实验记录.md').open('a',encoding='utf-8') as stream:
        stream.write(f'\n- {now()}：{campaign.name} 离线结果核对完成，报告：{output / "结果报告.md"}；未新增模拟。\n')
    print(output)


if __name__ == '__main__':
    main()
