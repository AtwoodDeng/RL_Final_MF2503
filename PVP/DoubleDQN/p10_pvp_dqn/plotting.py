import json
from . import RESULTS


def plot(run):
    run = run.resolve()
    if not run.is_relative_to(RESULTS.resolve()):
        raise ValueError('Plot output must remain under DoubleDQNResults')
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    def rows(name):
        path = run / 'analysis' / name
        return [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()] if path.exists() else []
    training, evaluations = rows('train.jsonl'), rows('evaluations.jsonl')
    if not training:
        raise ValueError('No training measurements to plot')
    figure, axes = plt.subplots(2, 2, figsize=(11, 7))
    updates = [r for r in training if 'td_loss' in r]
    axes[0, 0].plot([r['elapsed_seconds'] for r in training], [r['mean_reward'] for r in training], alpha=.3, label='Batch reward')
    for name in sorted({k for r in evaluations for k in r['summary']}):
        valid = [r for r in evaluations if r['complete'] and name in r['summary']]
        axes[0, 0].plot([r['seconds'] for r in valid], [r['summary'][name]['win_rate'] for r in valid], marker='o', label=name)
    axes[0, 0].set_title('Validation and training reward'); axes[0, 0].set_xlabel('Wall seconds')
    axes[0, 0].legend()
    axes[0, 1].plot([r['updates'] for r in updates], [r['td_loss'] for r in updates])
    axes[0, 1].set_title('TD loss'); axes[0, 1].set_xlabel('Gradient updates')
    axes[1, 0].plot([r['episodes'] for r in training], [r['epsilon'] for r in training])
    axes[1, 0].set_title('Exploration'); axes[1, 0].set_xlabel('Complete episodes')
    for key in ('collection_seconds', 'update_seconds', 'evaluation_seconds', 'checkpoint_seconds'):
        axes[1, 1].plot([r['elapsed_seconds'] for r in training], [r[key] for r in training], label=key.replace('_seconds', ''))
    axes[1, 1].set_title('Cumulative time breakdown'); axes[1, 1].set_xlabel('Wall seconds'); axes[1, 1].legend()
    for axis in axes.flat: axis.grid(alpha=.2)
    figure.tight_layout()
    path = run / 'analysis/training.png'
    figure.savefig(path, dpi=140); plt.close(figure)
    return path

