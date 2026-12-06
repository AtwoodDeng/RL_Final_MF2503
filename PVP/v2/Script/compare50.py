"""Post-hoc paired analysis of v1/v2 continuation runs; no new battles."""
import csv
import json
from pathlib import Path
from datetime import datetime
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt

ROOT=Path(__file__).resolve().parents[2]
RUNS={
    'v1':(ROOT/'results/_local/20261127_162120_account_early10',ROOT/'results/_local/20261127_170949_account_v1_recovery50'),
    'v2':(ROOT/'v2/results/_local/20261127_164052_stats_pca8_v2_early10',ROOT/'v2/results/_local/20261127_170933_stats_pca8_v2_recovery50'),
}

MIDDLE={'v1':ROOT/'results/_local/20261127_170223_account_v1_resume50',
        'v2':ROOT/'v2/results/_local/20261127_170152_stats_pca8_v2_resume50'}

def read_json(path):return json.loads(path.read_text(encoding='utf-8'))
def read_csv(path):
    with path.open(encoding='utf-8') as f:return list(csv.DictReader(f))

def main():
    output=RUNS['v2'][1]/'analysis'
    summaries={};tests={};training_ids={};fig,axes=plt.subplots(2,3,figsize=(14,8),layout='constrained')
    for version,(parent,run) in RUNS.items():
        summary=read_json(run/'analysis/summary.json');assert summary['training']['updates']==50
        assert read_json(run/'analysis/status.json')['status']=='complete'
        segments=[(parent,1,10),(MIDDLE[version],11,30),(run,31,50)]
        worker_ids=[]
        for worker in range(4):
            ids=[]
            for source,lo,hi in segments:
                with (source/f'raw/training/trajectories/worker_{worker}.jsonl').open(encoding='utf-8') as f:
                    part=[json.loads(line)['case_id'] for line in f]
                    ids.extend(part[:(hi-lo+1)*32])
            assert len(ids)==1600 and len(set(ids))==1600
            worker_ids.append(ids)
        training_ids[version]=worker_ids
        metrics=[r for source,lo,hi in segments for r in read_csv(source/'raw/training/metrics/train.csv') if lo<=int(r['update'])<=hi]
        assert [int(r['update']) for r in metrics]==list(range(1,51))
        ev={}
        for source,lo,hi in segments:
            for r in read_csv(source/'raw/training/metrics/eval.csv'):
                if r['policy']=='current' and lo-1<=int(r['update'])<=hi:ev[int(r['update'])]=float(r['win_rate'])
        rollouts=[]
        for source,lo,hi in segments:
            for u in range(lo,hi+1):
                with np.load(source/f'raw/training/rollouts/update_{u:06}.npz') as data:
                    returns=data['returns'].flatten();values=data['old_value'].flatten()
                    rollouts.append(dict(update=u,finite=bool(all(np.isfinite(data[k]).all() for k in data.files)),
                        explained_variance=float(1-np.var(returns-values)/np.var(returns))))
        x=[int(r['update']) for r in metrics]
        for ax,key,title in zip(axes.flat[:3],['policy_loss','value_loss','entropy'],['PPO policy loss','Value loss (changing rollout targets)','Action entropy']):
            ax.plot(x,[float(r[key]) for r in metrics],label=version);ax.set_title(title)
        axes[1,0].plot(x,[r['explained_variance'] for r in rollouts],label=version);axes[1,0].set_title('Value explained variance')
        axes[1,1].plot(x,[float(r['approx_kl']) for r in metrics],label=version);axes[1,1].set_title('Approximate KL')
        axes[1,2].plot(list(ev),list(ev.values()),'-o',label=version,markersize=4);axes[1,2].set_title('Fixed validation win rate (64 cases)');axes[1,2].set_ylim(0,1)
        best=Path(summary['training']['best']).name
        summaries[version]=dict(training=summary['training'],test=summary['test'],paired=summary['paired'],
            best_checkpoint=best,validation_by_update=ev,final_metrics=metrics[-1],
            last10_explained_variance_mean=float(np.mean([r['explained_variance'] for r in rollouts[-10:]])),
            last10_value_loss_mean=float(np.mean([float(r['value_loss']) for r in metrics[-10:]])),
            last10_value_loss_min=float(min(float(r['value_loss']) for r in metrics[-10:])),
            last10_value_loss_max=float(max(float(r['value_loss']) for r in metrics[-10:])),
            finite_rollouts=all(r['finite'] for r in rollouts),diagnostics=summary['diagnostics'])
        tests[version]=read_json(run/'raw/test/evaluation.json')
        (output/f'{version}_metrics_combined.json').write_text(json.dumps(dict(train=metrics,validation=ev,rollouts=rollouts),indent=2),encoding='utf-8')
    axes[1,0].axhline(0,color='gray',linestyle='--',alpha=.6)
    for ax in axes.flat:
        ax.grid(alpha=.2);ax.legend();ax.set_xlabel('Cumulative PPO update');ax.axvline(10,color='gray',linestyle=':',alpha=.5);ax.axvline(30,color='gray',linestyle=':',alpha=.5)
    fig.suptitle('PVP v1 vs v2: 50 updates each (dotted lines = continuation / intact-checkpoint recovery)',fontsize=15)
    fig.savefig(output/'v1_v2_50_curves.png',dpi=150);plt.close(fig)
    datasets=[read_json(run/'raw/training/manifest.json')['dataset'] for _,run in RUNS.values()]
    assert datasets[0]==datasets[1]
    pairs={};rng=np.random.default_rng(190)
    for name in ('current','best'):
        a={r['case_id']:r['reward'] for r in tests['v1']['rows'] if r['valid'] and r['policy']==name}
        b={r['case_id']:r['reward'] for r in tests['v2']['rows'] if r['valid'] and r['policy']==name}
        assert a.keys()==b.keys() and len(a)==128
        delta=np.array([b[k]-a[k] for k in sorted(a)])
        pairs[name]=dict(v2_minus_v1=float(delta.mean()),bootstrap95=np.quantile(rng.choice(delta,(4000,len(delta)),replace=True).mean(1),[.025,.975]).tolist())
    assert training_ids['v1']==training_ids['v2'],'Training account sequence differs'
    result=dict(versions=summaries,comparison=pairs,same_dataset=True,same_training_account_sequence=True,
                training_games_per_version=6400)
    (output/'comparison50.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(dict(comparison=pairs,versions={k:{x:v[x] for x in ('test','best_checkpoint','validation_by_update','last10_explained_variance_mean','last10_value_loss_mean','final_metrics')} for k,v in summaries.items()}),indent=2))
    for version,(_,run) in RUNS.items():
        with (run.parents[2]/'实验记录.md').open('a',encoding='utf-8') as f:
            f.write('\n- '+datetime.now().astimezone().isoformat()+' '+run.name+' 已完成离线50轮联合曲线分析；未新增训练/战斗；跨版本案例清单一致，结果与曲线见 '+str(output)+'。\n')

if __name__=='__main__':main()
