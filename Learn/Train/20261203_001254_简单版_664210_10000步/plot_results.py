"""Plot completed checkpoints and export paired evaluation data."""
import csv
import json
import shutil
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager

HERE=Path(__file__).resolve().parent
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
run=Path(read(HERE/'运行状态.json')['runPath'])
history=read(run/'analysis/evaluations.json')
updates=read(run/'analysis/updates.json') if (run/'analysis/updates.json').exists() else []
out=run/'analysis/curves';out.mkdir(exist_ok=True)
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei','axes.unicode_minus':False,
                     'font.size':10,'axes.spines.top':False,'axes.spines.right':False})
fig,axs=plt.subplots(2,2,figsize=(14,9))
axs[0,0].plot([u['step'] for u in updates],[u['metrics']['train/loss'] for u in updates],color='#2563eb',marker='.',label='PPO 总 loss')
axs[0,0].set(title='训练 loss · 每100决策更新',xlabel='训练决策步数',ylabel='Loss')
steps=[h['step'] for h in history];rates=[h['winRate']*100 for h in history]
axs[0,1].plot(steps,rates,'o-',color='#2563eb',label='通过率')
axs[0,1].plot(steps,[h['timeoutFailures']/4 for h in history],'s--',color='#d97706',label='超时占比（已计失败）')
for x,y in zip(steps,rates):axs[0,1].annotate(f'{y:g}%',(x,y),xytext=(0,8),textcoords='offset points',ha='center',fontsize=8)
axs[0,1].set(title='固定400场评估 · 每1000决策一次',xlabel='训练决策步数',ylabel='比例 (%)',ylim=(0,100))
axs[0,1].legend()
axs[1,0].plot([u['step'] for u in updates],[u['metrics']['train/value_loss'] for u in updates],color='#d97706')
axs[1,0].set(title='价值函数 loss',xlabel='训练决策步数',ylabel='Loss')
teams=[f'T{i:02d}' for i in range(1,21)]
def team_rates(h):return [sum(r['reward'] for r in h['rows'] if r['teamId']==t)*5 for t in teams]
before=team_rates(history[0]);after=team_rates(history[-1])
axs[1,1].bar([i-.2 for i in range(20)],before,width=.4,color='#94a3b8',label='初始')
axs[1,1].bar([i+.2 for i in range(20)],after,width=.4,color='#2563eb',label=f'第{history[-1]["step"]}步')
axs[1,1].set(title='各队通过率 · 每队20个固定种子',xticks=list(range(20)),xticklabels=teams,ylim=(0,100),ylabel='通过率 (%)')
axs[1,1].tick_params(axis='x',rotation=60);axs[1,1].legend()
for ax in axs.flat:ax.grid(axis='y',alpha=.18);ax.set_axisbelow(True)
fig.suptitle(f'简单版 V4 Embedding · 664210 · {history[-1]["step"]}步',fontsize=18,fontweight='bold')
fig.text(.06,.035,'同一20队 × 20种子，超时按失败计入400场分母；训练/评估种子隔离。曲线未平滑；不同检查点重复评估相同场景。',fontsize=10)
fig.tight_layout(rect=[0,.07,1,.95]);fig.savefig(out/'training_results.png',dpi=180);fig.savefig(out/'training_results.svg')
with (out/'evaluations.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['step','wins','episodes','winRate','timeoutFailures','improvedVsInitial','regressedVsInitial','seconds'])
 for h in history:w.writerow([h['step'],h['wins'],h['episodes'],h['winRate'],h['timeoutFailures'],h.get('improved',0),h.get('regressed',0),h['seconds']])
with (out/'paired_cases.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['step','caseId','teamId','seed','reward','timeoutCountedAsFailure','exitReason'])
 for h in history:
  for r in h['rows']:w.writerow([h['step'],r['caseId'],r['teamId'],r['seed'],r['reward'],r['timeoutCountedAsFailure'],r['exitReason']])
with (out/'training_metrics.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['step','metric','value'])
 for u in updates:
  for k,v in u['metrics'].items():w.writerow([u['step'],k,v])
dest=HERE/'results'/run.name;dest.mkdir(parents=True,exist_ok=True)
for p in out.iterdir():
 if p.is_file():shutil.copy2(p,dest/p.name)
shutil.copy2(__file__,out/'plot_results.py')
print(out/'training_results.png')
