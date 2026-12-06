"""Render pass-rate, attack and life coefficient curves for the level 70-80 run."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import json
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.ticker import PercentFormatter

ROOT=Path(__file__).resolve().parents[4]
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
out=Path(read(ROOT/'out/BattleLab/stage66_event_suite/20261203_v1/pending_661301_level70.json')['path'])
final=read(out/'analysis/final.json');assert final['converged'] and final['checks']['passAll']
info=read(out/'config/stages.json')['661301'];r=final['result'];coefs=final['coefs']
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei','axes.unicode_minus':False,'font.size':11,'axes.spines.top':False,'axes.spines.right':False})
xs=[w['wave'] for w in info['fights']]; labels=[f'{w["wave"]}\nLv{w["level"]}' for w in info['fights']]
fig,axes=plt.subplots(3,1,figsize=(12,13),layout='constrained')
ax=axes[0]
ax.plot([0]+xs,[1]+[w['target'] for w in r['waves']],'--',color='#9b75b2',label='目标：前缓后陡',lw=2)
ax.plot([0]+xs,[1]+[w['cumulative'] for w in r['waves']],color='#277bc0',label='400局独立复核',lw=2.3)
ax.axhspan(.1,.2,color='#e9f3ea');ax.set(ylim=(0,1.12),ylabel='累计通过率',title=f'通过率：{r["wins"]}/{r["scheduled"]} = {r["rate"]:.2%}')
ax.yaxis.set_major_formatter(PercentFormatter(1));ax.legend(frameon=False,loc='lower left')
for a,field,title,color in [(axes[1],'attackCoef','攻击系数 AttackCoef','#d67e28'),(axes[2],'lifeCoef','生命系数 LifeCoef','#369a7c')]:
    values=[coefs[str(w['eventId'])][field] for w in info['fights']]
    a.plot(xs,values,color=color,lw=2.2);a.set(title=title,ylabel='系数（倍）',ylim=(0,max(values)*1.22))
    for x,y in zip(xs,values):a.annotate(f'{y:.3f}',(x,y),xytext=(0,12),textcoords='offset points',ha='center')
for i,w in enumerate(info['fights']):
    color={'normal':'#277bc0','elite':'#e29a26','boss':'#cf4663'}[w['kind']]
    marker={'normal':'o','elite':'D','boss':'*'}[w['kind']]
    vals=[r['waves'][i]['cumulative'],coefs[str(w['eventId'])]['attackCoef'],coefs[str(w['eventId'])]['lifeCoef']]
    for a,y in zip(axes,vals):a.scatter(w['wave'],y,color=color,marker=marker,s=85,zorder=3)
    ax.annotate(f'{vals[0]:.2%}',(w['wave'],vals[0]),xytext=(0,12),textcoords='offset points',ha='center')
for a in axes:a.set_xticks(xs,labels);a.grid(axis='y',alpha=.2);a.set_xlabel('关卡波次 / 怪物等级')
fig.suptitle('661301 奇遇专场 · 怪物70–80级\n普通● / 精英◆ / BOSS★ · 狂暴开启',fontsize=17,weight='bold')
for ext in ['png','svg','pdf']:fig.savefig(out/f'analysis/curves.{ext}',dpi=150)
lines=['# 661301：70–80级怪物重新标定','',f'独立复核：{r["wins"]}/{r["scheduled"]}，**{r["rate"]:.2%}**；超时{r["timeouts"]}，技术错误{len(r["technical"])}。',
f'前8战累计通过率最大偏差{r["maxError"]*100:.2f}个百分点；攻击顺序、精英下降、首尾弦线检查均通过。',
f'BOSS平均战斗时长{r["waves"][-1]["meanSeconds"]:.2f}秒；本轮通过率优先，默认25–45秒时长是否满足：{r["durationOk"]}。',
'沿用20队、1–5星、67–80级、随机策略，最多4战斗进程。等级配置已写入本次独立快照；未覆盖正式关卡表。',
'系数是对各等级基础属性的倍率，跨等级不等同于实际攻击或生命；生命系数不要求单调。','',
'![通过率、攻击、生命系数曲线](curves.png)','',
'|波次|类型|怪物等级|目标通过率|实测通过率|生命系数|攻击系数|',
'|---:|---|---:|---:|---:|---:|---:|']
for w,s in zip(info['fights'],r['waves']):
    k=str(w['eventId']);a=coefs[k]
    lines.append(f'|{w["wave"]}|{ {"normal":"普通","elite":"精英","boss":"BOSS"}[w["kind"]]}|{w["level"]}|{s["target"]:.2%}|{s["cumulative"]:.2%}|{a["lifeCoef"]:.6f}|{a["attackCoef"]:.6f}|')
lines+=['','[原始验证](../raw/661301/'+r['label']+'/result.json) · [完整配置](final.json) · [实验总记录](../../../../实验记录.md)']
(out/'analysis/report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print(out/'analysis/report.md')
