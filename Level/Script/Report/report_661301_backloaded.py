"""Reviewable single-stage result and paired old/new curves; no live writes."""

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
out=Path(read(ROOT/'out/BattleLab/stage66_event_suite/20261203_v1/pending_661301_backloaded.json')['path'])
final=read(out/'analysis/final.json');assert final['converged'] and final['checks']['passAll']
old=read(out/'raw/661301/previous_paired/result.json')
prior=read(out/'config/previous_final.json')
info=read(out/'config/stages.json')['661301'];new=final['result']
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei','axes.unicode_minus':False,'font.size':11,
                    'axes.spines.top':False,'axes.spines.right':False})
fig,(ax,bx)=plt.subplots(2,1,figsize=(12,10),layout='constrained')
xs=[0]+[w['wave'] for w in new['waves']]
ax.plot(xs,[1]+[w['cumulative'] for w in old['waves']],color='#a4adba',ls=':',lw=2,label='旧配置（同队伍、同种子）')
ax.plot(xs,[1]+[w['target'] for w in new['waves']],color='#9b75b2',ls='--',lw=1.8,label='新目标：前缓后陡')
ax.plot(xs,[1]+[w['cumulative'] for w in new['waves']],color='#277bc0',lw=2.5,label='新配置独立复核')
ax.axhspan(.1,.2,color='#e9f3ea')
for w in new['waves']:
    k=w['kind'];color={'normal':'#277bc0','elite':'#e29a26','boss':'#cf4663'}[k]
    ax.scatter(w['wave'],w['cumulative'],color=color,marker={'normal':'o','elite':'D','boss':'*'}[k],s=90,zorder=4)
    ax.annotate(f'{w["cumulative"]:.2%}',(w['wave'],w['cumulative']),xytext=(0,12),textcoords='offset points',ha='center')
ax.set(title='661301 奇遇专场：新旧累计通过率对比',ylabel='累计通过率',xlabel='关卡波次',ylim=(0,1.13),xticks=xs)
ax.yaxis.set_major_formatter(PercentFormatter(1));ax.legend(loc='lower left',frameon=False)
ax.grid(axis='y',alpha=.2)
levels=sorted({w['level'] for w in info['fights']})
for level in levels:
    waves=[w for w in info['fights'] if w['level']==level]
    bx.plot([w['wave'] for w in waves],[final['coefs'][str(w['eventId'])]['attackCoef'] for w in waves],
            marker='o',lw=2,label=f'怪物等级 {level}')
bx.set(title='同等级攻击系数顺序（按等级分色连线）',ylabel='AttackCoef',xlabel='关卡波次',xticks=xs[1:])
bx.legend(ncol=5,frameon=False);bx.grid(axis='y',alpha=.2)
fig.suptitle('真实跑测 · 20队 × 20种子 · 400局独立复核',fontsize=17,weight='bold')
fig.savefig(out/'analysis/comparison.png',dpi=160)
fig.savefig(out/'analysis/comparison.svg')
fig.savefig(out/'analysis/comparison.pdf')
lines=['# 661301 前缓后陡曲线：候选结果','',
       f'新配置独立复核：{new["wins"]}/{new["scheduled"]}胜，**{new["rate"]:.2%}**；超时{new["timeouts"]}，技术错误{len(new["technical"])}。',
       f'旧配置使用相同20队及相同种子的配对通过率：{old["rate"]:.2%}。两条曲线均为实际跑测。','',
       '当前为独立实验候选；未覆盖正式xlsx/bytes，其他10关未修改。','',
       f'非BOSS累计曲线最大偏差：{new["maxError"]:.2%}。同等级攻击系数递增、同小节精英下降更多、实测点位于首尾弦线上方：全部通过。',
       f'BOSS平均战斗时长：{new["waves"][-1]["meanSeconds"]:.2f}秒；时长仅作参考，本轮通过率优先。','',
       '![新旧曲线](comparison.png)','',
       '|波次|类型|怪物等级|目标通过率|新实测|旧实测（配对）|旧生命系数|新生命系数|旧攻击系数|新攻击系数|',
       '|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|']
for w,o,meta in zip(new['waves'],old['waves'],info['fights']):
    key=str(w['eventId']);a=prior['coefs'][key];b=final['coefs'][key]
    lines.append(f'|{w["wave"]}|{ {"normal":"普通","elite":"精英","boss":"BOSS"}[w["kind"]]}|{meta["level"]}|{w["target"]:.2%}|{w["cumulative"]:.2%}|{o["cumulative"]:.2%}|{a["lifeCoef"]:.6f}|{b["lifeCoef"]:.6f}|{a["attackCoef"]:.6f}|{b["attackCoef"]:.6f}|')
lines+=['','累计通过率 = 清除此战的局数 / 全部开局局数；连线只连接配置战斗检查点。','',
        f'[新配置原始验证](../raw/661301/{new["label"]}/result.json) · [旧配置配对结果](../raw/661301/previous_paired/result.json) · [完整系数](final.json) · [实验总记录](../../../../实验记录.md)','']
(out/'analysis/report.md').write_text('\n'.join(lines),encoding='utf-8')
print(out/'analysis/report.md')
