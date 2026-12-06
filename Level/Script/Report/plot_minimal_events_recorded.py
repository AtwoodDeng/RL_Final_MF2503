"""Render recorded V4 training metrics without smoothing or imputing missing loss."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import csv
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from level_challenge.config import read_json, write_json


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('run', type=Path)
    args = parser.parse_args()
    run = args.run.resolve()
    out = run/'analysis/curves'
    out.mkdir(exist_ok=True)
    font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
    plt.rcParams.update({'font.family':'Microsoft YaHei', 'axes.unicode_minus':False,
                         'font.size':11, 'axes.spines.top':False, 'axes.spines.right':False})
    fig, axs = plt.subplots(2, 2, figsize=(13, 9))
    table, summary = [], []
    for rep, label, color in [('minimal_events_onehot', 'One-hot', '#2563eb'),
                              ('minimal_events_embedding', 'Embedding', '#d97706')]:
        updates = read_json(run/f'analysis/{rep}/updates.json')
        evaluations = read_json(run/f'analysis/{rep}/evaluations.json')
        steps = read_json(run/f'analysis/{rep}/training_steps.json')
        for ax, metric in [(axs[0,0], 'train/loss'), (axs[1,0], 'train/value_loss'),
                           (axs[1,1], 'train/policy_gradient_loss')]:
            ax.plot([r['step'] for r in updates], [r['metrics'][metric] for r in updates],
                    'o-', color=color, label=label, markersize=4, linewidth=1.6)
        rates = [r['winRate']*100 for r in evaluations]
        axs[0,1].plot([r['step'] for r in evaluations], rates, 'o-', color=color,
                      label=f'{label}: {rates[0]:.1f}% → {rates[-1]:.1f}%', markersize=4)
        completed = [r for r in steps if r['terminal']]
        summary.append(dict(representation=rep, steps=len(steps), updates=len(updates),
            evaluationRounds=len(evaluations), evaluationEpisodes=sum(r['episodes'] for r in evaluations),
            initialWinRate=evaluations[0]['winRate'], finalWinRate=evaluations[-1]['winRate'],
            minWinRate=min(rates)/100, maxWinRate=max(rates)/100,
            firstLoss=updates[0]['metrics']['train/loss'], lastLoss=updates[-1]['metrics']['train/loss'],
            completedTrainingEpisodes=len(completed), trainingWins=sum(r['reward'] for r in completed)))
        for r in updates:
            for metric, value in r['metrics'].items():
                table.append([rep, r['step'], metric, value, ''])
        for r in evaluations:
            table.append([rep, r['step'], 'evaluation/win_rate', r['winRate'], r['episodes']])
        # Per-stage paired outcomes are preserved alongside the aggregate chart.
        with (out/f'{rep}_evaluation_episodes.csv').open('w', newline='', encoding='utf-8-sig') as f:
            writer = csv.writer(f); writer.writerow(['step','stageId','seed','reward','decisions','hostDecisions'])
            for r in evaluations:
                for e in r['rows']:
                    writer.writerow([r['step'],e['stageId'],e['seed'],e['reward'],e['decisions'],e['hostDecisions']])
    titles = ['PPO 总 loss（实际更新点）', '固定评估集通过率（每次 12 局）',
              '价值函数 loss', '策略梯度 loss']
    for ax, title in zip(axs.flat, titles):
        ax.set(title=title, xlabel='训练决策步数')
        ax.grid(alpha=.18); ax.legend(fontsize=9)
    axs[0,1].set(ylim=(0,100), ylabel='通过率 (%)')
    fig.suptitle('V4 · 两种编码各训练 200 步', fontsize=18, fontweight='bold')
    fig.text(.06, .055, '每 10 步进行一次 PPO 更新及独立评估；第 0 步为基线。6 关卡 × 2 固定种子；曲线未经平滑。', fontsize=10)
    fig.text(.06, .025, '工程实验：同一训练关卡 / 种子；固定小样本评估不代表泛化能力。不同批次的 loss 不要求单调下降。', fontsize=10, color='#555555')
    fig.tight_layout(rect=[0,.085,1,.95])
    fig.savefig(out/'v4_loss_winrate.png', dpi=180)
    fig.savefig(out/'v4_loss_winrate.svg')
    with (out/'metrics.csv').open('w', newline='', encoding='utf-8-sig') as f:
        writer = csv.writer(f); writer.writerow(['representation','step','metric','value','episodes']); writer.writerows(table)
    write_json(out/'summary.json', summary)
    print(summary)
    print(out/'v4_loss_winrate.png')


if __name__ == '__main__':
    main()
