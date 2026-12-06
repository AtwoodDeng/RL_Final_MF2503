import csv
from pathlib import Path

class TrainingPlotter:
    def render(self,run_dir):
        from .config import OUT, REPO
        import matplotlib
        matplotlib.use('Agg')
        import matplotlib.pyplot as plt
        root=Path(run_dir).resolve()
        if not any(root.is_relative_to(base.resolve()) for base in (OUT, REPO/'Research/PVP/v2')):
            raise ValueError('Plots must stay under Research/PVP or out/BattleLab/rl')
        out=root/'plots'; out.mkdir(exist_ok=True)
        def read(name):
            p=root/'metrics'/name
            return list(csv.DictReader(p.open(encoding='utf-8'))) if p.exists() else []
        training=read('train.csv'); evaluation=read('eval.csv')
        fig,axes=plt.subplots(2,3,figsize=(15,8))
        for name in sorted({r['policy'] for r in evaluation}):
            rows=[r for r in evaluation if r['policy']==name and r['win_rate']]
            axes[0,0].plot([float(r['elapsed_seconds'])/60 for r in rows],[float(r['win_rate']) for r in rows],marker='o',label=name)
        axes[0,0].set_title('Validation win rate'); axes[0,0].set_ylim(-.05,1.05)
        if evaluation: axes[0,0].legend()
        for ax,keys in zip(list(axes.flat)[1:],[['mean_reward'],['policy_loss'],['value_loss'],['entropy'],['approx_kl','clip_fraction']]):
            for key in keys:
                rows=[r for r in training if r.get(key) not in ('',None)]
                ax.plot([float(r['elapsed_seconds'])/60 for r in rows],[float(r[key]) for r in rows],label=key)
            ax.set_title(' / '.join(keys)); ax.legend()
        for ax in axes.flat: ax.set_xlabel('Wall time (minutes)'); ax.grid(alpha=.2)
        fig.tight_layout(); fig.savefig(out/'training.png',dpi=140); plt.close(fig)
        if training:
            fig,ax=plt.subplots(figsize=(8,4))
            ax.plot([int(r['battle_calls']) for r in training],[float(r['mean_reward']) for r in training],marker='o')
            ax.set_xlabel('Actual training battle calls (cache excluded)'); ax.set_ylabel('Rolling training reward')
            ax.grid(alpha=.2); fig.tight_layout(); fig.savefig(out/'sample_efficiency.png',dpi=140); plt.close(fig)
        return out/'training.png'
