import json,shutil
from pathlib import Path
HERE=Path(__file__).resolve().parent
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
s=read(HERE/'运行状态.json');run=Path(s['runPath'])
r=read(run/'analysis/result.json');h=read(run/'analysis/combined_evaluations.json');u=read(run/'analysis/combined_updates.json')
best=max(h,key=lambda x:x['winRate']);last=h[-1]
lines=['# 简单版 664111 续训 10000 步结果','',f'- 状态：完成，从第5000步继续至15000步，新增10000个训练决策、100次PPO更新。',f'- 续训基线：31%；最终：{last["winRate"]:.2%}；全部检查点最佳：第{best["step"]}步 {best["winRate"]:.2%}。',f'- 未训练基线：6%；本次净变化：{(last["winRate"]-.31)*100:+.2f}个百分点。',f'- 本次有效运行耗时：{r["totalSeconds"]:.1f}秒；其中评估 {r["evaluationSeconds"]:.1f}秒。',f'- 本次21轮评估、8400场（包含5000步恢复复核400场），固定20队×20种子；评估超时计失败 {r["evaluationTimeoutFailures"]} 场，训练超时 {r["trainingTimeoutFailures"]} 场。',f'- 原始数据：{run}', '', '## 恢复与验证','', '- 原检查点的模型、优化器和未结束对局均恢复；5000步400场复核胜负逐场一致。', '- 原检查点未保存随机状态，续训使用新种子73404；这不是不间断训练的逐位重现。新增检查点保存随机状态。', '- 首次启动在训练前因新 Monitor 的 needs_reset 标记失败，原始记录保留；修正后本次独立运行完成。首个跨断点对局的 Monitor 汇总只含续训段，逐步训练奖励和原始轨迹另行保留。', '- 完整状态重放、逐步记录、评估固定种子、原始summary和最终模型保存读取一致性，见 analysis/verification.json。', '', '## 通过率','', '|累计步数|通过场数/400|通过率|超时计失败|','|---:|---:|---:|---:|']
for x in h:lines.append(f'|{x["step"]}|{x["wins"]:.0f}|{x["winRate"]:.2%}|{x["timeoutFailures"]}|')
lines+=['','## 说明','', '- PPO loss 每100个决策更新一次；曲线有波动，不能用loss下降直接推断通过率提升。', '- 全部检查点复用相同评估场景，结果用于检查训练趋势；未做独立新种子泛化评估。', '- 仍采用用户授权的超时计失败口径；引擎超时问题未在本轮修复。', '', '![训练曲线](curves/training_results.png)']
text='\n'.join(lines)+'\n'
(run/'analysis/result_report.md').write_text(text,encoding='utf-8')
(HERE/'续训10000步结果报告.md').write_text(text.replace('(curves/training_results.png)',f'(results/{run.name}/training_results.png)'),encoding='utf-8')
doc=HERE.parents[3]/'Docs/Specs/2026-12-02_简单版664111_续训10000步报告.md'
# Docs/Specs copy is published separately through the workspace file tool.
for filename in ['verify_continuation.py','plot_continuation.py','report_continuation.py']:shutil.copy2(HERE/filename,run/'analysis'/filename)
print(json.dumps(dict(finalRate=last['winRate'],bestStep=best['step'],bestRate=best['winRate'],seconds=r['totalSeconds'],verification=read(run/'analysis/verification.json'))))

