"""Plot existing V3 observations; explicitly disclose missing V4 histories."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import csv
import json
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager

ROOT = Path(__file__).resolve().parents[4]
BASE = ROOT / 'out/BattleLab/level_challenge'
V3 = BASE / 'results/_local/20261202_200723_v3_10step_compare_dbe66f'
V4 = BASE / 'results/_local/20261202_211117_minimal_events_v4_ppo_smoke_28e30f'
OUT = V4 / 'analysis/plots_existing_history'
OUT.mkdir(exist_ok=True)
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family': 'Microsoft YaHei', 'axes.unicode_minus': False,
                     'font.size': 11, 'axes.spines.top': False, 'axes.spines.right': False})
read = lambda p: json.loads(p.read_text(encoding='utf-8-sig'))
reports = read(V3 / 'analysis/result.json')['reports']
fig, axs = plt.subplots(1, 2, figsize=(13, 5.6))
rows = []
for rep, label, color in [('minimal_onehot', 'One-hot', '#2563eb'),
                          ('minimal_embedding', 'Embedding', '#d97706')]:
    updates = read(V3 / f'analysis/{rep}/updates.json')
    report = next(r for r in reports if r['representation'] == rep)
    x = [u['step'] for u in updates]
    y = [u['metrics']['train/loss'] for u in updates]
    axs[0].plot(x, y, 'o--', color=color, label=label, linewidth=2, markersize=7)
    for a, b in zip(x, y):
        axs[0].annotate(f'{b:.4f}', (a, b), xytext=(0, 12), textcoords='offset points', ha='center', color=color)
        rows.append(['V3', rep, 'ppo_total_loss', a, b, ''])
    rates = [report[k]['winRate'] * 100 for k in ('before', 'after')]
    axs[1].plot([0, 10], rates, 'o--', color=color, label=label, linewidth=2, markersize=7)
    for step, rate, key in zip([0, 10], rates, ['before', 'after']):
        r = report[key]
        axs[1].annotate(f"{rate:.1f}% ({int(r['wins'])}/{r['episodes']})", (step, rate),
                        xytext=(0, 12), textcoords='offset points', ha='center', color=color)
        rows.append(['V3', rep, 'evaluation_win_rate', step, rate / 100, r['episodes']])
axs[0].set(title='PPO 总 loss · 仅 2 次更新记录', xlabel='训练决策步数', ylabel='Loss', xticks=[5, 10], xlim=(4, 11), ylim=(-.08, .66))
axs[1].set(title='固定评估集通过率 · 训练前 / 后', xlabel='训练决策步数', ylabel='通过率 (%)', xticks=[0, 10], xlim=(-2, 12), ylim=(0, 100))
for ax in axs:
    ax.grid(alpha=.18)
    ax.legend(loc='lower left' if ax == axs[1] else 'upper right')
fig.suptitle('V3 历史实验：loss 降低，通过率未变化', fontsize=17, fontweight='bold')
fig.text(.06, .10, '评估：6 个关卡 × 2 个固定种子，每种编码每次 12 局。虚线仅连接实测点，中间未测量。', fontsize=10)
fig.text(.06, .045, '注意：两个 loss 来自不同采样批次，不能证明收敛；本图不是最新 V4 的训练曲线。', fontsize=10, color='#555555')
fig.tight_layout(rect=[0, .15, 1, .92])
fig.savefig(OUT / 'v3_loss_winrate.png', dpi=180)
plt.close(fig)

v4 = read(V4 / 'analysis/result.json')['reports']
for r in v4:
    n = len(r['inference'])
    rows.append(['V4', r['representation'], 'evaluation_win_rate', r['steps'], sum(e['reward'] for e in r['inference']) / n, n])
with (OUT / 'observed_points.csv').open('w', encoding='utf-8-sig', newline='') as f:
    writer = csv.writer(f)
    writer.writerow(['version', 'representation', 'metric', 'step', 'value', 'evaluation_episodes'])
    writer.writerows(rows)
(OUT / 'sources.json').write_text(json.dumps({'v3': str(V3), 'v4': str(V4), 'v4_loss_history': None,
    'v4_before_evaluation': None, 'note': 'Existing data only; no retraining, smoothing or imputed points.'}, indent=2), encoding='utf-8')
print(OUT / 'v3_loss_winrate.png')
