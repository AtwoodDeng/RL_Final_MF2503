"""Analyze completed, bounded runs; never launches training or simulations."""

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
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from level_challenge.config import REPO, OUT, read_json, write_json, file_hash
from level_challenge.records import now

OLD = {
    664111: OUT/'results/_local/20261202_225037_simple_664111_continue_10000_512bcd/analysis/combined_evaluations.json',
    664210: OUT/'results/_local/20261203_014222_simple_664210_10000_e06a9e/analysis/evaluations.json',
}
OLD_CONFIG = {
    664111: REPO/'Research/Learn/Train/20261202_214927_简单版_664111_5000步',
    664210: REPO/'Research/Learn/Train/20261203_001254_简单版_664210_10000步',
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('campaign', type=Path)
    args = parser.parse_args()
    campaign = args.campaign.resolve()
    overall = read_json(campaign/'analysis/result.json')
    assert overall['status'] == 'completed'
    assert all(overall['counts'][k] <= v for k,v in overall['limits'].items())
    with sqlite3.connect(campaign/'config/budget.sqlite') as db:
        actual = dict(db.execute('SELECT bucket,COUNT(*) FROM starts GROUP BY bucket'))
    actual['total'] = sum(actual.values())
    assert actual == overall['counts']
    output = REPO/'Research/Learn/Train'/f'{campaign.name[:15]}_技能参考R2_两关对比'
    output.mkdir(exist_ok=True)
    shutil.copy2(__file__, output/'report_source.py')
    write_json(output/'campaign_result.json', overall)
    comparisons, summaries, checks = [], [], {}
    paired = []
    fig, axes = plt.subplots(1, 2, figsize=(12, 4.5), constrained_layout=True)
    for ax, result in zip(axes, overall['stages']):
        assert result['steps'] == 10000 and result['updates'] == 100
        assert result['replayCount'] == 9 and result['saveLoadExact'] is True
        stage = result['stageId']
        run = Path(result['runPath'])
        new = read_json(run/'analysis/evaluations.json')
        old = [x for x in read_json(OLD[stage]) if x['step'] in range(0,10001,1000)]
        assert [x['step'] for x in old] == [x['step'] for x in new] == list(range(0,10001,1000))
        assert all(x['episodes'] == 400 for x in old+new)
        old_source = OLD_CONFIG[stage]
        old_files = {p.relative_to(old_source/'frozen/data').as_posix():file_hash(p)
                     for p in (old_source/'frozen/data').rglob('*') if p.is_file()}
        new_files = {p.relative_to(campaign/f'config/data_{stage}').as_posix():file_hash(p)
                     for p in (campaign/f'config/data_{stage}').rglob('*') if p.is_file()}
        assert old_files == new_files
        runtime = campaign/'config/runtime'
        core_equal = all(file_hash(runtime/name) == file_hash(old_source/'frozen/runtime'/name)
                         for name in ('P10Battle.Core.dll', 'P10Framework.dll'))
        assert core_equal
        checks[stage] = dict(dataFilesEqual=True, dataFileCount=len(old_files), engineDllsEqual=core_equal,
                             actualDataHashes=new_files,
                             historicalEvaluations=str(OLD[stage]), historicalEvaluationsSha256=file_hash(OLD[stage]))
        cases = read_json(run/'config/historical/evaluation_cases.json')
        assert cases == read_json(old_source/'config/evaluation_cases.json')
        for a,b in zip(old,new):
            rows = read_json(run/f'analysis/eval_{b["step"]:05d}_episodes.json')
            assert len(rows) == 400
            prior = {r['caseId']:r for r in a['rows']}
            assert set(prior) == {r['caseId'] for r in rows}
            for row in rows:
                assert (run/f'raw/eval_{b["step"]:05d}'/row['caseId']/'summary.json').is_file()
                before = prior[row['caseId']]
                assert before['seed'] == row['seed'] and before['teamId'] == row['teamId']
                paired.append(dict(stageId=stage, step=b['step'], caseId=row['caseId'], teamId=row['teamId'],
                                   seed=row['seed'], oldWin=int(before['reward']), newWin=row['winFlag'],
                                   oldTimeout=before['timeoutCountedAsFailure'], newTimeout=row['timeoutCountedAsFailure']))
            comparisons.append(dict(stageId=stage, step=b['step'], oldWins=int(a['wins']), newWins=b['wins'],
                                    oldRate=a['winRate'], newRate=b['winRate'], deltaPoints=100*(b['winRate']-a['winRate']),
                                    oldTimeouts=a['timeoutFailures'], newTimeouts=b['timeoutFailures'],
                                    referenceHits=b['referenceHits']))
        final_pairs = [p for p in paired if p['stageId']==stage and p['step']==10000]
        summary = dict(stageId=stage, oldFinal=old[-1]['winRate'], newFinal=new[-1]['winRate'],
                       deltaPoints=100*(new[-1]['winRate']-old[-1]['winRate']),
                       oldInitial=old[0]['winRate'], newInitial=new[0]['winRate'],
                       oldLearningGainPoints=100*(old[-1]['winRate']-old[0]['winRate']),
                       newLearningGainPoints=100*(new[-1]['winRate']-new[0]['winRate']),
                       newBest=max(new,key=lambda x:x['winRate']),
                       oldBest={k:v for k,v in max(old,key=lambda x:x['winRate']).items() if k != 'rows'},
                       changedToWin=sum(p['newWin']>p['oldWin'] for p in final_pairs),
                       changedToLoss=sum(p['newWin']<p['oldWin'] for p in final_pairs),
                       runPath=str(run), parameters=result['parameters'])
        summaries.append(summary)
        ax.plot([x['step'] for x in old],[100*x['winRate'] for x in old], 'o--', label='Historical baseline', color='#64748b')
        ax.plot([x['step'] for x in new],[100*x['winRate'] for x in new], 'o-', label='Skill reference + R2', color='#2563eb')
        ax.set(title=f'Stage {stage} | 400 fixed cases/checkpoint', xlabel='Training decisions', ylabel='Pass rate (%)')
        ax.set_ylim(0, max(50, 5+max(100*x['winRate'] for x in old+new)))
        ax.grid(alpha=.2)
        ax.legend(fontsize=8)
    fig.savefig(output/'comparison.png', dpi=170)
    fig.savefig(output/'comparison.svg')
    plt.close(fig)
    for filename, rows in [('comparison.csv',comparisons), ('paired_cases.csv',paired)]:
        with (output/filename).open('w',encoding='utf-8-sig',newline='') as stream:
            writer=csv.DictWriter(stream,fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(rows)
    write_json(output/'summary.json', summaries)
    write_json(output/'comparability_checks.json', checks)
    positives = sum(s['deltaPoints'] > 0 for s in summaries)
    verdict = ('本轮组合在两个关卡上没有带来一致提升。' if positives != len(summaries)
               else '本轮组合在两个关卡的最终检查点上均高于历史结果。')
    lines = ['# 技能历史参考 + R2：两关各10,000步对照', '', f'完成核对时间：{now()}。', '',
             verdict+'这不是同初始化消融，尚不能据此认定技能参考或R2本身有效/无效。', '',
             '两关均完成10,000个模型决策步、100次PPO更新；每1,000步评估400局，包含0步基线，共8,800局评估。', '',
             '|关卡|旧版10,000步|新版10,000步|差值|新版最佳检查点|', '|---|---:|---:|---:|---|']
    for s in summaries:
        lines.append(f'|{s["stageId"]}|{s["oldFinal"]:.2%}|{s["newFinal"]:.2%}|{s["deltaPoints"]:+.2f}个百分点|{s["newBest"]["step"]}步，{s["newBest"]["winRate"]:.2%}|')
    lines += ['', '![同一步数通过率对比](comparison.png)', '', '## 各检查点', '',
              '|步数|664111旧|664111新|差值（百分点）|664210旧|664210新|差值（百分点）|',
              '|---:|---:|---:|---:|---:|---:|---:|']
    for step in range(0,10001,1000):
        a,b=[x for x in comparisons if x['step']==step]
        lines.append(f'|{step}|{a["oldRate"]:.2%}|{a["newRate"]:.2%}|{a["deltaPoints"]:+.2f}|{b["oldRate"]:.2%}|{b["newRate"]:.2%}|{b["deltaPoints"]:+.2f}|')
    lines += ['', '## 如何解读', '',
              '这是单次初始化、固定评估集上的组合测试，不能区分技能参考、R2和网络初始化各自的贡献。新增分支改变同一随机种子下的参数初始化，因此还要看各自从0步到10,000步的变化：', '',
              '|关卡|旧版初始→最终|旧版训练变化|新版初始→最终|新版训练变化|同场景转赢/转输|', '|---|---|---:|---|---:|---|']
    for s in summaries:
        lines.append(f'|{s["stageId"]}|{s["oldInitial"]:.2%} → {s["oldFinal"]:.2%}|{s["oldLearningGainPoints"]:+.2f}个百分点|{s["newInitial"]:.2%} → {s["newFinal"]:.2%}|{s["newLearningGainPoints"]:+.2f}个百分点|{s["changedToWin"]}/{s["changedToLoss"]}|')
    lines += ['', '- Core与Framework DLL、所有数据快照文件、队伍和评估种子与对应历史实验一致；逐文件核对见 comparability_checks.json。研究Harness新增结算台账，版本不同。',
              '- 664111历史5,000步之后是续训，续训随机种子73404；新版从73403连续训练10,000步。664210旧版也是全新10,000步。',
              '- 也核对了12月3日晚较新的664210六千步复跑：0/2,000/4,000/6,000步分别为0.25%/26.00%/27.50%/26.00%，与这里旧版曲线的对应点相同。',
              '- 评估始终使用相同20队×20种子；不能把11轮当成4,400个独立泛化样本。最佳检查点在该评估集上选出，最终10,000步单独报告。',
              '- 技能输入为22张升级卡的历史总DPS参考，未测量的物理/法术/普攻/大招/被动/回血/供甲通道仍为缺失。benchmark模式保留场景不匹配标记，不表示在线预测已验证。',
              '- R2参数：normal=1、elite=3、boss=10、alpha=0.1、gamma=1；全局胜负奖励仍为赢1/未通过0，势函数在终点归零。通过率使用winFlag，未用中间奖励替代。',
              '- 模拟帧数/计步数上限按历史口径计未通过，并独立计数；其他错误中止。通用奖励接口仍拒绝技术终局，兼容仅作用于本实验。', '',
              '## 数量与验证', '',
              '|关卡|训练启动/上限|评估启动/上限|回放启动/上限|训练已结束局|训练超时|评估超时|模型参数|', '|---|---:|---:|---:|---:|---:|---:|---:|']
    for r in overall['stages']:
        s=r['stageId']; c=overall['counts']; limit=overall['limits']
        lines.append(f'|{s}|{c[f"{s}.train"]}/{limit[f"{s}.train"]}|{c[f"{s}.eval"]}/{limit[f"{s}.eval"]}|{c[f"{s}.replay"]}/{limit[f"{s}.replay"]}|{r["trainingCompletedEpisodes"]}|{r["trainingTimeoutFailures"]}|{r["evaluationTimeoutFailures"]}|{r["parameters"]:,}|')
    lines += ['', f'实际启动 {overall["counts"]["total"]} / 上限 {overall["limits"]["total"]}。SQLite预留发生在reset发送之前，失败不退还，预算不能修改；单进程，无自动重试。训练上限与评估额度相互隔离。',
              '', '每关9次回放均核对完整快照、编码观测和奖励累计状态；最终模型保存/读取参数逐位一致。模型参数有限且确实更新。该额度限制已接入本次专用入口，其他旧入口和技能batch仍待推广。',
              '', '初次运行在第281局因旧引擎将帧数上限写入errors而中止，随后从原始协议离线恢复281局评分，无重复模拟；中间一次恢复因已有日志目录冲突在新模拟前停止。所有attempt及原始数据保留，campaign预算未重置。', '',
              '## 证据与复现', '', f'- [本次campaign]({campaign.as_posix()})',
              f'- [实验总记录]({(OUT/"实验记录.md").as_posix()})',
              '- [逐检查点数据](comparison.csv)；[同场景逐局对比](paired_cases.csv)；[参数与数量](campaign_result.json)。',
              f'- [执行入口]({(REPO/"Research/Level/Script/Train/train_reference_comparison.py").as_posix()})：`--dry-run`只展开数量，`--options`保留两个独立开关。',
              '', '本轮为明确授权的工程实验，trainingEligible=false；未改写正式游戏配置或宣称通过正式训练准入。']
    for s in summaries:
        lines.append(f'- [{s["stageId"]} 原始记录、模型与评估]({Path(s["runPath"]).as_posix()})')
    (output/'结果报告.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    with (OUT/'实验记录.md').open('a',encoding='utf-8') as stream:
        stream.write(f'\n- {now()}：{campaign.name} 完成两关历史配对对比（仅离线分析，无新增模拟）；报告：{output / "结果报告.md"}。\n')
    print(output)


if __name__=='__main__':
    main()
