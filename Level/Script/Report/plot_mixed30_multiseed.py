"""Offline plots of recorded six-run PPO metrics; never starts training."""
import argparse
import csv
import json
from pathlib import Path
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.ticker import PercentFormatter, MaxNLocator


def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def main(root):
    queue = read(root/'analysis/queue.json')
    assert queue['status'] == 'complete' and len(queue['completed']) == 6
    out = root/'analysis/plots'
    out.mkdir(exist_ok=True)
    colors = ['#2563eb', '#e87924', '#169b81']
    plt.rcParams.update({'font.family':'DejaVu Sans','font.size':10,
        'axes.spines.top':False,'axes.spines.right':False,'axes.titleweight':'bold',
        'axes.labelcolor':'#475569','axes.edgecolor':'#cbd5e1','grid.color':'#e2e8f0',
        'figure.facecolor':'#f8fafc','axes.facecolor':'white','savefig.facecolor':'#f8fafc'})
    panels = [('winRate','Validation pass rate','Pass rate'),
        ('entropy','Policy entropy','Entropy (nats)'),
        ('approx_kl','Approximate KL divergence','Approx. KL'),
        ('policy_gradient_loss','Policy gradient loss','Loss'),
        ('value_loss','Value loss','Loss'),('loss','Total loss (logged)','Loss'),
        ('explained_variance','Value explained variance','Explained variance'),
        ('clip_fraction','Clip fraction','Fraction'),
        ('mean_eval_reward','Mean validation reward','Normalized reward')]
    training_csv=[]; eval_csv=[]; series={}
    for job in queue['completed']:
        stage,seed=job['stage'],job['seed'];path=Path(job['path'])
        updates=read(path/'analysis/updates.json')
        assert [u['step'] for u in updates]==list(range(100,10001,100))
        train=[]
        for u in updates:
            row={'stage':stage,'seed':seed,'step':u['step']}
            row.update({k.removeprefix('train/'):v for k,v in u['metrics'].items()})
            row['entropy']=-row['entropy_loss'] if row['entropy_loss'] is not None else None
            train.append(row);training_csv.append(row)
        ev=[]
        for point in job['curve']:
            cases=read(path/f'analysis/eval_{point["step"]:05d}.json')
            assert len(cases)==500 and sum(c['win'] for c in cases)==point['wins']
            row=dict(stage=stage,seed=seed,**point,mean_eval_reward=float(np.mean([c['reward'] for c in cases])))
            ev.append(row);eval_csv.append(row)
        series[(stage,seed)]=(train,ev)
    for name,rows in [('training_metrics.csv',training_csv),('evaluation_metrics.csv',eval_csv)]:
        with (out/name).open('w',encoding='utf-8-sig',newline='') as f:
            w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

    def style(ax,key):
        ax.grid(True,alpha=.8,linewidth=.7);ax.set_axisbelow(True)
        ax.set_xlim(0,10000);ax.set_xticks(range(0,10001,2000));ax.set_xlabel('Training decision steps')
        if key in ('winRate','clip_fraction'):
            ax.yaxis.set_major_formatter(PercentFormatter(1))
        if key in ('winRate','mean_eval_reward'):ax.set_ylim(0,1)
        elif key=='clip_fraction':ax.set_ylim(-.005,.105)
        elif key in ('approx_kl','policy_gradient_loss'):
            ax.ticklabel_format(axis='y',style='sci',scilimits=(0,0))
        ax.yaxis.set_major_locator(MaxNLocator(6))

    seeds=sorted({j['seed'] for j in queue['completed']})
    for stage in (667301,668301):
        fig,axes=plt.subplots(3,3,figsize=(17,12))
        for ax,(key,title,ylabel) in zip(axes.flat,panels):
            for color,seed in zip(colors,seeds):
                train,ev=series[(stage,seed)]
                is_eval=key in ('winRate','mean_eval_reward');rows=ev if is_eval else train
                ys=[np.nan if r.get(key) is None else r[key] for r in rows]
                ax.plot([r['step'] for r in rows],ys,color=color,label=f'Seed {seed}',
                        lw=2 if is_eval else 1.25,alpha=.95 if is_eval else .85,
                        marker='o' if is_eval else None,markersize=4)
            ax.set_title(title,loc='left',pad=12);ax.set_ylabel(ylabel);style(ax,key)
            if key=='clip_fraction':
                maximum=max(r[key] for seed in seeds for r in series[(stage,seed)][0] if r.get(key) is not None)
                ax.set_ylim(-max(.002,maximum*.08),max(.02,maximum*1.2))
                if maximum==0:ax.text(.5,.6,'All 300 recorded updates: clip fraction = 0',transform=ax.transAxes,ha='center',fontsize=9,color='#64748b')
        fig.suptitle(f'Stage {stage} | PPO training diagnostics',x=.055,ha='left',fontsize=22,fontweight='bold',y=.98)
        handles,labels=axes[0,0].get_legend_handles_labels()
        fig.legend(handles,labels,loc='upper right',bbox_to_anchor=(.97,.982),ncol=3,frameon=False)
        fig.text(.055,.935,'Normalized reward + v9-RH state + 82-dim skill value  |  3 initialization seeds  |  10,000 decision steps',color='#475569',fontsize=11)
        fig.text(.055,.018,'Raw logs, no smoothing. Training metrics every 100 steps; validation every 2,000 steps, 500 fixed cases per point.\nEntropy = -entropy_loss (nats); KL is approximate. Validation uses training rosters with held-out environment seeds.',color='#64748b',fontsize=10)
        fig.tight_layout(rect=(.025,.06,.985,.92),h_pad=2.1,w_pad=2.3)
        for ext in ('png','pdf'):fig.savefig(out/f'stage_{stage}_diagnostics.{ext}',dpi=180)
        plt.close(fig)

    fig,axes=plt.subplots(1,2,figsize=(14,5.8))
    for ax,stage in zip(axes,(667301,668301)):
        vals=[]
        for color,seed in zip(colors,seeds):
            ev=series[(stage,seed)][1];x=[r['step'] for r in ev];y=[r['winRate'] for r in ev];vals.append(y)
            ax.plot(x,y,'o-',color=color,lw=1.7,label=f'Seed {seed}')
        mean=np.mean(vals,axis=0)
        ax.plot(x,mean,'D--',color='#172033',lw=2.4,markersize=5,label='3-seed mean')
        ax.annotate(f'Mean at 10k: {mean[-1]:.1%}',(10000,mean[-1]),xytext=(-8,-32),textcoords='offset points',ha='right',fontweight='bold')
        ax.set_title(f'Stage {stage}',loc='left',fontsize=16);ax.set_ylabel('Pass rate');style(ax,'winRate')
        ax.legend(loc='lower right',fontsize=8,frameon=True,facecolor='white',edgecolor='#e2e8f0')
    fig.suptitle('Validation pass rate | 6 completed PPO runs',x=.06,ha='left',fontsize=20,fontweight='bold')
    fig.text(.06,.025,'500 fixed cases per checkpoint. Lines connect measured checkpoints; no interpolation measurements.\nTraining rosters + held-out environment seeds; these are validation results, not unseen-roster generalization.',fontsize=9,color='#64748b')
    fig.tight_layout(rect=(.02,.09,.99,.94))
    for ext in ('png','pdf'):fig.savefig(out/f'pass_rate_comparison.{ext}',dpi=180)
    plt.close(fig)
    (out/'README.md').write_text('# 六次 PPO 训练曲线\n\n纯离线分析既有结果，未启动或重跑训练。\n\n- `pass_rate_comparison.png/pdf`：两关通过率与三种子均值。\n- `stage_667301_diagnostics.png/pdf`、`stage_668301_diagnostics.png/pdf`：九项指标。\n- `training_metrics.csv`：600个实际训练记录，间隔100步；保留原始entropy_loss，并增加其相反数entropy（自然对数，nats）。\n- `evaluation_metrics.csv`：36个评估点，各500局；评估reward按逐局原始结果计算。\n\n图中均为原始曲线，无平滑；连线不代表额外采样。KL为SB3的approx_kl。各loss采用SB3实际记录口径，total loss不是将图中的平均policy/value loss简单相加。\n\n验证使用20个训练阵容×25个保留环境种子，不代表未见阵容的泛化。\n',encoding='utf-8')
    with (root.parents[2]/'实验记录.md').open('a',encoding='utf-8') as f:
        from datetime import datetime
        f.write(f'\n- {datetime.now().astimezone().isoformat()} [{root.name}]：离线绘制六训练曲线，未重跑；分析输出 analysis/plots/，600个训练记录、36个验证点，含PNG/PDF与CSV。\n')
    print(out)


if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('run',type=Path);main(p.parse_args().run.resolve())
