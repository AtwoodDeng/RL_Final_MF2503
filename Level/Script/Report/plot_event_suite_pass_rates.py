"""Plot existing independent validation results; never launch new battles."""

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
from matplotlib.lines import Line2D
from matplotlib.ticker import PercentFormatter, MultipleLocator
from matplotlib.backends.backend_pdf import PdfPages

ROOT = Path(__file__).resolve().parents[4]
pointer = ROOT / 'out/BattleLab/stage66_event_suite/20261203_v1/current_calibration.json'
def read(path): return json.loads(path.read_text(encoding='utf-8-sig'))
run = Path(read(pointer)['path'])
dest = run / 'analysis/pass_rate_curves'
dest.mkdir(exist_ok=False)
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei', 'axes.unicode_minus':False,
    'font.size':10, 'axes.spines.top':False, 'axes.spines.right':False,
    'axes.edgecolor':'#ccd4df', 'text.color':'#233047', 'axes.labelcolor':'#526174',
    'xtick.color':'#526174', 'ytick.color':'#526174', 'savefig.facecolor':'white'})
stages = read(run / 'config/stages.json')
ids = read(run / 'config/parameters.json')['stages']
colors = {'normal':'#277bc0', 'elite':'#e49b28', 'boss':'#cf4663'}
markers = {'normal':'o', 'elite':'D', 'boss':'*'}
labels = {'normal':'普通战', 'elite':'精英战', 'boss':'关底 BOSS'}
legend = [Line2D([0],[0], color='#277bc0', lw=2, label='实测累计通过率'),
          Line2D([0],[0], color='#8392a5', lw=1.6, ls='--', label='指数目标曲线')]
legend += [Line2D([0],[0], color='white', marker=markers[k], markerfacecolor=colors[k],
                   markersize=9, label=labels[k]) for k in colors]

def draw(ax, stage, detailed=False):
    final = read(run / 'analysis' / f'{stage}_final.json')
    result = final['result']; waves = result['waves']
    assert final['converged'] and result['scheduled'] == 400 and not result['timeouts']
    assert all(abs(w['cumulative'] - w['cleared']/400) < 1e-10 for w in waves)
    xs = [0] + [w['wave'] for w in waves]
    ys = [1.] + [w['cumulative'] for w in waves]
    targets = [1.] + [w['target'] for w in waves]
    name = stages[str(stage)]['name']
    ax.axhspan(.10, .20, color='#e8f3e9', zorder=0)
    ax.axhline(.15, color='#7fa98a', lw=.8, alpha=.7, zorder=1)
    ax.plot(xs, targets, '--', color='#8392a5', lw=1.5, zorder=2)
    ax.plot(xs, ys, color='#277bc0', lw=2, zorder=3)
    for w in waves:
        k = w['kind']
        ax.scatter(w['wave'], w['cumulative'], marker=markers[k], c=colors[k],
                   s=110 if k=='boss' else 30, edgecolors='white', linewidths=.6, zorder=4)
        if detailed:
            ax.annotate(f'{w["cumulative"]:.1%}', (w['wave'], w['cumulative']),
                        xytext=(0, 10), textcoords='offset points', ha='center', fontsize=9)
    ax.annotate(f'{result["rate"]:.2%}', (xs[-1], ys[-1]), xytext=(-5,-20),
                textcoords='offset points', ha='right', color=colors['boss'], weight='bold', fontsize=11)
    ax.set_title(f'{stage} · {name} · {xs[-1]} 波', loc='left', fontsize=11 if not detailed else 15, pad=12)
    ax.set_xlim(0, xs[-1]+2); ax.set_ylim(0,1.06)
    ax.yaxis.set_major_formatter(PercentFormatter(1))
    ax.yaxis.set_major_locator(MultipleLocator(.2))
    ax.xaxis.set_major_locator(MultipleLocator(5 if xs[-1] <= 40 else 10))
    ax.grid(axis='y', color='#e6ebf1', lw=.7)
    ax.set_xlabel('关卡波次'); ax.set_ylabel('累计通过率')
    return result

fig, axes = plt.subplots(4, 3, figsize=(17,17))
for ax, stage in zip(axes.flat, ids): draw(ax, stage)
axes.flat[-1].axis('off')
axes.flat[-1].text(.03,.92, '读取口径', fontsize=16, weight='bold', va='top')
axes.flat[-1].text(.03,.77,
    '每关 20 支固定队伍 × 20 个种子 = 400 局\n'
    '累计通过率 = 清除此战局数 / 全部开局局数\n\n'
    '标记点为配置战斗结束后的实测值。\n'
    '点间连线仅用于阅读，不代表逐事件波测量。\n'
    '长关包含原事件组及风险插战的影响。\n\n'
    '指数目标：普通权重 1，精英 / BOSS 权重 3\n'
    '关底目标 15%；绿色区域为 10%–20%。\n'
    '全部使用最终独立验证批次，未重新跑测。',
    fontsize=10.5, va='top', linespacing=1.8)
fig.suptitle('11 个测试关卡 · 随机策略累计通过率', fontsize=23, weight='bold', y=.985)
fig.legend(handles=legend, loc='upper center', bbox_to_anchor=(.5,.958), ncol=5, frameon=False)
fig.tight_layout(rect=(.015,.01,.985,.935), h_pad=2.7, w_pad=2)
fig.savefig(dest / 'overview.png', dpi=150)
fig.savefig(dest / 'overview.pdf')
plt.close(fig)
with PdfPages(dest / 'all_stages.pdf') as pdf:
    for stage in ids:
        fig, ax = plt.subplots(figsize=(12,6.7))
        result = draw(ax, stage, True)
        fig.legend(handles=legend, loc='upper center', bbox_to_anchor=(.5,.91), ncol=5, frameon=False)
        fig.text(.09,.025, f'独立验证：400 局 | 批次：{result["label"]} | 通过率口径：清除此战局数 / 全部开局局数；连线仅连接战斗检查点。', fontsize=9)
        fig.tight_layout(rect=(.015,.065,.985,.86))
        fig.savefig(dest / f'{stage}.png', dpi=160)
        fig.savefig(dest / f'{stage}.svg')
        pdf.savefig(fig)
        plt.close(fig)
lines = ['# 关卡累计通过率曲线', '', '来自本轮最终独立验证，每关400局。未启动新跑测。', '',
         '![总览](overview.png)', '', '[全部关卡 PDF](all_stages.pdf) · [总览 PDF](overview.pdf)', '']
for stage in ids:
    lines += [f'## {stage} · {stages[str(stage)]["name"]}', '', f'![{stage}]({stage}.png)', '', f'[矢量图]({stage}.svg)', '']
(dest / 'README.md').write_text('\n'.join(lines), encoding='utf-8')
print(dest)
