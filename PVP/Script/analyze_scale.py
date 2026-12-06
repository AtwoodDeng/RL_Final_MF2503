"""Analyze a completed preregistered scale experiment without rerunning models."""
import sys
sys.dont_write_bytecode=True
import csv,json,math
from pathlib import Path
from datetime import datetime
import numpy as np
from p10_pvp_rl.config import OUT

def exact_p(gain,loss):
    n=gain+loss
    return min(1.,2*sum(math.comb(n,k) for k in range(min(gain,loss)+1))/2**n) if n else 1.

def main(suite):
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    folders=sorted((OUT/'results/_local').glob(suite+'_seed*'))
    dest=OUT/'results/_local'/(suite+'_analysis'); dest.mkdir(exist_ok=True)
    rng=np.random.default_rng(941)
    stats=[]; fig,axes=plt.subplots(2,2,figsize=(13,9))
    for folder in folders:
        p=folder/'raw/test/evaluation.json'
        if not p.exists(): raise RuntimeError(f'Missing test result: {folder}')
        data=json.loads(p.read_text()); info=json.loads((folder/'analysis/summary.json').read_text())
        if not data['complete'] or info['training']['updates']!=20: raise RuntimeError('Incomplete experiment')
        rows=data['rows']; by={}
        for r in rows:
            if r['valid']: by.setdefault(r['policy'],{})[r['case_id']]=r['reward']
        item={'seed':info['seed'],'seconds':info['seconds'],
              'rates':{k:v['win_rate'] for k,v in data['summary'].items()},'pairs':{}}
        for other in ['initial','fixed_template','latest']:
            ids=sorted(set(by['current'])&set(by[other]))
            d=np.array([by['current'][c]-by[other][c] for c in ids])
            bootstrap=d[rng.integers(0,len(d),size=(10000,len(d)))].mean(1)
            g=int((d>0).sum()); l=int((d<0).sum())
            item['pairs'][other]={'n':len(d),'gain':g,'loss':l,'difference':float(d.mean()),
                'paired_bootstrap95':np.quantile(bootstrap,[.025,.975]).tolist(),'exact_mcnemar_p':exact_p(g,l)}
        train=list(csv.DictReader((folder/'raw/training/metrics/train.csv').open()))
        item['training_calls']=int(train[-1]['battle_calls']); item['training_cache_hits']=int(train[-1]['cache_hits'])
        item['training_errors']=int(train[-1]['errors'])
        ev=list(csv.DictReader((folder/'raw/training/metrics/eval.csv').open()))
        cr=[r for r in ev if r['policy']=='current']
        label=f'seed {info["seed"]}'
        axes[0,0].plot([int(r['update']) for r in cr],[float(r['win_rate']) for r in cr],marker='.',label=label)
        axes[1,0].plot([int(r['update']) for r in train],[float(r['value_loss']) for r in train],label=label)
        axes[1,1].plot([int(r['update']) for r in train],[float(r['entropy']) for r in train],label=label)
        item['validation_decreases']=sum(float(b['win_rate'])<float(a['win_rate']) for a,b in zip(cr,cr[1:]))
        item['test_unique_lineups']={k:len({tuple(r['slots']) for r in rows if r['policy']==k and r['valid']})
                                    for k in ['current','initial','latest','fixed_template']}
        from collections import Counter
        catalog_cases=[json.loads(line) for line in (folder/'raw/training/cases.jsonl').read_text().splitlines()]
        candidates=catalog_cases[0]['candidates']
        item['best_top_lineups']=[{'candidate_indices':list(slots),
            'hero_ids':[candidates[i]['hero_id'] for i in slots],'test_cases':count}
            for slots,count in Counter(tuple(r['slots']) for r in rows if r['policy']=='current' and r['valid']).most_common(3)]
        stats.append(item)
    for comparator in ['initial','fixed_template']:
        order=sorted(range(len(stats)),key=lambda i:stats[i]['pairs'][comparator]['exact_mcnemar_p'])
        adjusted=0
        for rank,i in enumerate(order):
            adjusted=max(adjusted,min(1,(len(stats)-rank)*stats[i]['pairs'][comparator]['exact_mcnemar_p']))
            stats[i]['pairs'][comparator]['holm_p_across_seeds']=adjusted
    x=np.arange(len(stats)); width=.2
    for j,key in enumerate(['initial','current','latest','fixed_template']):
        axes[0,1].bar(x+(j-1.5)*width,[s['rates'][key] for s in stats],width,label=key)
    axes[0,1].set_xticks(x,[str(s['seed']) for s in stats]); axes[0,1].set_ylim(0,1.05)
    for ax,title,y in [(axes[0,0],'Validation learning curves','Win rate'),(axes[0,1],'Held-out test (256 contexts)','Win rate'),
                       (axes[1,0],'Value loss','MSE'),(axes[1,1],'Policy entropy','Entropy')]:
        ax.set_title(title); ax.set_ylabel(y); ax.set_xlabel('Training seed' if ax==axes[0,1] else 'PPO update'); ax.grid(alpha=.2); ax.legend(fontsize=8)
    fig.tight_layout(); fig.savefig(dest/'comparison.png',dpi=150); plt.close(fig)
    (dest/'statistics.json').write_text(json.dumps(stats,indent=2),encoding='utf-8')
    lines=['# 扩大规模 RL 重复实验',f'\n生成时间：{datetime.now().astimezone().isoformat(timespec="seconds")}\n',
        '固定方案：5 个训练种子，共用 256/128/256 训练/验证/测试案例；每次 20 次 PPO 更新（2,560 场训练 episode）。候选与养成保持首版不变；best 只按验证集选取。每个测试上下文一个战斗 seed，随机基线独立重复 5 次。\n',
        '|训练 seed|初始模型|验证选 best|最终模型|固定模板|随机均值|best 对初始 增/损|best 对固定 增/损|',
        '|---|---:|---:|---:|---:|---:|---:|---:|']
    for s in stats:
        r=s['rates']; a=s['pairs']['initial']; b=s['pairs']['fixed_template']; rand=np.mean([v for k,v in r.items() if k.startswith('random_')])
        lines.append(f'|{s["seed"]}|{r["initial"]:.2%}|{r["current"]:.2%}|{r["latest"]:.2%}|{r["fixed_template"]:.2%}|{rand:.2%}|{a["gain"]}/{a["loss"]}|{b["gain"]}/{b["loss"]}|')
    initial_mean=np.mean([s['rates']['initial'] for s in stats]); best_mean=np.mean([s['rates']['current'] for s in stats])
    fixed_mean=np.mean([s['rates']['fixed_template'] for s in stats])
    improved=sum(s['rates']['current']>s['rates']['initial'] for s in stats)
    regressed=sum(s['rates']['latest']<s['rates']['current'] for s in stats)
    significant_fixed=sum(s['pairs']['fixed_template']['holm_p_across_seeds']<.05 for s in stats)
    lines+=['\n## 结论\n',
        f'- {improved}/{len(stats)} 组 best 超过初始模型；平均从 {initial_mean:.2%} 提升至 {best_mean:.2%}，增加 {(best_mean-initial_mean)*100:.2f} 个百分点。在当前固定英雄池/养成分布内，学习改进可重复。',
        f'- best 比固定模板平均高 {(best_mean-fixed_mean)*100:.2f} 个百分点，但逐种子精确配对检验经 Holm 校正后，仅 {significant_fixed}/{len(stats)} 组达到 p<0.05；尚未建立稳健超过固定模板的统计证据。',
        f'- {regressed}/{len(stats)} 组最终模型低于验证选 best，继续更新并不保证持续改善。交付应使用验证选优存档，并保留最终模型用于诊断。',
        f'- 共完成 {len(stats)*20} 轮 PPO、{len(stats)*2560:,} 场训练 episode，其中真实训练调用 {sum(s["training_calls"] for s in stats):,}，缓存命中 {sum(s["training_cache_hits"] for s in stats)}，训练错误 {sum(s["training_errors"] for s in stats)}；独立测试评估 {len(stats)*256*9:,} 次（包含跨运行复用的基线结果，不代表同等数量的独立案例）。',
        '- 下一阶段优先提高对手挑战性并增加候选池/养成变化，用无需学习的固定阵容搜索作为更强对照；不要只增加相同简单分布上的训练时长。该建议尚未实施。',
        '\n## 稳定性与统计\n']
    for k in ['initial','current','latest','fixed_template']:
        a=np.array([s['rates'][k] for s in stats]); lines.append(f'- {k}：跨训练种子均值 {a.mean():.2%}，标准差 {a.std(ddof=1):.2%}，范围 {a.min():.2%}–{a.max():.2%}。')
    for s in stats:
        lines.append(f'- seed {s["seed"]}：验证曲线下降 {s["validation_decreases"]} 次；best 测试集使用 {s["test_unique_lineups"]["current"]} 种阵容。')
        for other in ['initial','fixed_template']:
            p=s['pairs'][other]; lo,hi=p['paired_bootstrap95']
            lines.append(f'  - best 对 {other}：提升 {p["difference"]*100:.2f} 个百分点，配对 bootstrap 95% 区间 [{lo*100:.2f},{hi*100:.2f}]；精确 McNemar p={p["exact_mcnemar_p"]:.5g}，5 个种子内 Holm 校正 p={p["holm_p_across_seeds"]:.5g}。')
    lines+=['\n区间按测试上下文重采样，条件于本次模型和案例分布；5 个训练种子共用测试集，不能将其合并为 1,280 个独立案例。随机重复也不能扩大独立案例数。未校验陌生英雄、养成变化或 Unity 正式客户端。测试结果不用于本轮调参。',
             '\n## 是否根据对手改变阵容\n']
    for s in stats:
        lines.append(f'- seed {s["seed"]}：best 使用 {s["test_unique_lineups"]["current"]} 种阵容；最常用阵容为 {s["best_top_lineups"][0]}。')
    lines+=['\n如果 256 个不同对手下只输出一种阵容，说明本轮观测到的是固定配队优化，尚未展示针对对手的条件化决策；不能据此推断模型结构永远无法学习针对性策略。',
             '\n![实验曲线](comparison.png)\n', '\n## 运行目录\n']
    for f in folders: lines.append(f'- [{f.name}](../{f.name}/)')
    (dest/'report.md').write_text('\n'.join(lines),encoding='utf-8')
    with (OUT/'实验记录.md').open('a',encoding='utf-8') as f:
        f.write(f'\n- {datetime.now().astimezone().isoformat()} 汇总分析完成：[报告](results/_local/{dest.name}/report.md)，未重新运行模型。\n')
    print(dest)
    print(json.dumps(stats,indent=2))

if __name__=='__main__': main(sys.argv[1])
