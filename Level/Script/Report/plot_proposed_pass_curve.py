"""Concept only: back-loaded loss curve and same-level attack ordering."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

from pathlib import Path
import json
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.ticker import PercentFormatter

root = Path(__file__).resolve().parents[4]
out = root / 'Research/Level/Plan/curve_shape_preview'
out.mkdir(exist_ok=True)
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei','font.size':11,'axes.unicode_minus':False,
    'axes.spines.top':False,'axes.spines.right':False,'axes.edgecolor':'#ccd5df'})
wave = np.array([0,3,6,10,13,16,20,23,26,30])
weights = np.array([1,1,3,1,1,3,1,1,3])
s = np.r_[0,np.cumsum(weights)/weights.sum()]
rate = 1 - .85 * np.expm1(s) / np.expm1(1.)
attack = 1 + 1.5*(np.arange(1,10)/9)**1.4
colors = ['#277bc0' if w==1 else '#e29a26' for w in weights]
colors[-1] = '#cf4663'
fig, (ax,bx) = plt.subplots(2,1,figsize=(12,9),gridspec_kw={'height_ratios':[1.5,1]},layout='constrained')
fig.suptitle('目标形状示意：前缓后陡，精英波下降更多',fontsize=20,weight='bold')
ax.axhspan(.1,.2,color='#e9f3ea')
ax.plot(wave,rate,color='#277bc0',lw=2.5,label='拟议累计通过率（示意）')
ax.plot([0,30],[1,.15],color='#a3acb9',ls=':',lw=1.5,label='首尾直线参考')
for i in range(1,10):
    marker = '*' if i==9 else ('D' if weights[i-1]==3 else 'o')
    ax.scatter(wave[i],rate[i],c=colors[i-1],s=130 if i==9 else 55,marker=marker,zorder=4)
    ax.annotate(f'{rate[i]:.1%}',(wave[i],rate[i]),xytext=(0,12),textcoords='offset points',ha='center')
    if weights[i-1]==3:
        ax.annotate(('BOSS' if i==9 else '精英')+f'：下降 {(rate[i-1]-rate[i])*100:.1f} 个百分点',
                    (wave[i],rate[i]),xytext=(-110,-30),textcoords='offset points',color=colors[i-1],fontsize=10)
ax.set(xlim=(0,31),ylim=(0,1.12),ylabel='累计通过率',xlabel='关卡波次（30 波示例）')
ax.yaxis.set_major_formatter(PercentFormatter(1));ax.set_xticks(wave)
ax.grid(axis='y',color='#e7ecf2'); ax.legend(loc='lower left',frameon=False)
bx.plot(wave[1:],attack,color='#8159ae',lw=2.3)
for i in range(9):
    bx.scatter(wave[i+1],attack[i],c=colors[i],marker='*' if i==8 else ('D' if weights[i]==3 else 'o'),s=90,zorder=4)
bx.set(xlim=(0,31),ylim=(.9,2.85),xticks=wave[1:],xlabel='关卡波次',ylabel='攻击系数（示意值）',
       title='同等级、同基础攻击口径：前段攻击系数低，后段逐步提高')
bx.grid(axis='y',color='#e7ecf2')
bx.text(.02,.94,'蓝点：普通战   橙菱形：精英战   红星：BOSS\n攻击系数示意不代表实际标定值，也不能直接推算通关率。',
        transform=bx.transAxes,va='top',fontsize=10,color='#526174')
fig.savefig(out/'proposed_curve.png',dpi=160)
fig.savefig(out/'proposed_curve.svg')
rows=[dict(wave=int(wave[i]),kind='boss' if i==9 else ('elite' if weights[i-1]==3 else 'normal'),
           cumulative=float(rate[i]),dropPercentagePoints=float(100*(rate[i-1]-rate[i])),attackCoefIllustrative=float(attack[i-1])) for i in range(1,10)]
(out/'proposal.json').write_text(json.dumps(dict(illustrativeOnly=True,
    formula='P=1-0.85*(exp(s)-1)/(exp(1)-1); s=cumulative(normal:1, elite/boss:3)/totalWeight',
    note='Increasing losses: curve arches above endpoint chord. Elite weight 3; actual drop is nonlinear, not exactly 3x.',rows=rows),ensure_ascii=False,indent=2),encoding='utf-8')
print(out/'proposed_curve.png')
