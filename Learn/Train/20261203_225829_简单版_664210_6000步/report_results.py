from pathlib import Path
import json,shutil
HERE=Path(__file__).resolve().parent
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
state=read(HERE/'运行状态.json');run=Path(state['runPath']);r=read(run/'analysis/result.json');history=read(run/'analysis/evaluations.json');best=max(history,key=lambda h:h['winRate'])
lines=['# 664210 简单版 V4：6000步实验结果','',f'- 状态：{r["status"]}；6000决策，60次PPO更新；全新初始化，未载入664111权重。',f'- 初始通过率：{r["initialWinRate"]:.2%}；最终：{r["finalWinRate"]:.2%}；最佳：第{best["step"]}步 {best["winRate"]:.2%}。',f'- 训练耗时（含评估/重放/IO）：{r["totalSeconds"]:.2f}秒；评估耗时：{r["evaluationSeconds"]:.2f}秒。',f'- 20个664210专属队伍×固定20个种子，每2000步评估；含0步基线共4轮、1600场。',f'- 评估超时计失败：{r["evaluationTimeoutFailures"]}场；训练超时计失败：{r["trainingTimeoutFailures"]}局。所有评估分母保持400，不重跑超时案例。',f'- 训练结束局数：{r["trainingCompletedEpisodes"]}，训练胜局：{r["trainingWins"]:.0f}；收尾未学习决策：{r["drainUntrainedDecisions"]}。',f'- 原始运行目录：{run}', '', '|步数|胜场/400|通过率|超时计失败|','|---:|---:|---:|---:|']
for h in history:lines.append(f'|{h["step"]}|{h["wins"]:.0f}|{h["winRate"]:.2%}|{h["timeoutFailures"]}|')
lines+=['','## 曲线口径与限制','', '- loss每100决策更新一次，记录最后minibatch的PPO目标；不是每个决策都进行优化，不能要求loss单调下降。', '- 训练与评估种子隔离，但使用同一批队伍；固定评估集重复用于观察训练，尚无独立新种子泛化验证。', '- 使用准备阶段冻结的引擎和数据，未混入其他任务修复。超时按用户授权记失败，并不表示引擎缺陷已经修复；trainingEligible=false。', '- 原始summary、固定case/种子、逐步训练记录及最终模型保存加载一致性已核验；本轮无独立verification.json，状态重放次数见result.json的exactReplays。', '', '![loss与通过率](curves/training_results.png)']
text='\n'.join(lines)+'\n';(run/'analysis/result_report.md').write_text(text,encoding='utf-8');(HERE/'结果报告.md').write_text(text.replace('(curves/training_results.png)',f'(results/{run.name}/training_results.png)'),encoding='utf-8')
for name in ['plot_results.py','verify_results.py','report_results.py']:shutil.copy2(HERE/name,run/'analysis'/name)
with (HERE.parents[0]/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'\n- 664210运行 {r["runId"]} 完成：6000步，初始{r["initialWinRate"]:.2%}，最终{r["finalWinRate"]:.2%}，最佳{best["winRate"]:.2%}，1600场评估。报告：[{HERE.name}]({HERE.name}/结果报告.md)\n')
print(json.dumps(dict(result=r,bestStep=best['step'],bestRate=best['winRate'],verification=(read(run/'analysis/verification.json') if (run/'analysis/verification.json').exists() else None)),ensure_ascii=True))
