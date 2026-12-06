"""Grouped analysis: three seeds of one opponent remain one sampling unit."""
import sys,json,csv
from pathlib import Path
from datetime import datetime
from collections import Counter
import numpy as np
from p10_pvp_rl.config import OUT

def main(path):
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    root=Path(path).resolve()
    summary_path=root/'analysis/run_summary_recovered.json'
    if not summary_path.exists():summary_path=root/'analysis/run_summary.json'
    overall=json.loads(summary_path.read_text())
    if not overall['complete']:raise ValueError('Incomplete suite: inspect failures before analysis')
    rng=np.random.default_rng(2026112715)
    def bootstrap(values):
        values=np.asarray(values)
        return np.quantile(values[rng.integers(0,len(values),(10000,len(values)))].mean(axis=1),[.025,.975]).tolist()
    def permutation(values):
        values=np.asarray(values);observed=abs(values.mean());extreme=0
        for _ in range(10):
            null=(values*rng.choice([-1,1],size=(5000,len(values)))).mean(axis=1)
            extreme+=int((abs(null)>=observed-1e-12).sum())
        return (extreme+1)/50001
    stats=[];fig,axes=plt.subplots(2,3,figsize=(17,9))
    for s in overall['runs']:
        folder=root/'raw'/f'seed{s["seed"]}'
        evaluation_path=folder/'test/evaluation_recovered.json'
        if not evaluation_path.exists():evaluation_path=folder/'test/evaluation.json'
        ev=json.loads(evaluation_path.read_text())
        by={}
        for r in ev['rows']:
            if r['valid']:by.setdefault(r['policy'],{})[r['case_id']]=r
        ids=sorted(by['current']);contexts=sorted({x.rsplit('_r',1)[0] for x in ids})
        assert len(contexts)==256 and len(ids)==768
        item={'seed':s['seed'],'seconds':s['seconds'],'rates':{k:v['win_rate'] for k,v in ev['summary'].items()},'pairs':{},'grouped_ci95':{},'by_replica':{},'unique_lineups':{}}
        for name,rows in by.items():
            grouped=[np.mean([rows[f'{c}_r{i}']['reward'] for i in range(3)]) for c in contexts]
            item['grouped_ci95'][name]=bootstrap(grouped)
            item['by_replica'][name]=[float(np.mean([rows[f'{c}_r{i}']['reward'] for c in contexts])) for i in range(3)]
            item['unique_lineups'][name]=len({tuple(r['slots']) for r in rows.values()})
        for name in ['initial','fixed_template','latest']:
            diff=np.array([by['current'][c]['reward']-by[name][c]['reward'] for c in ids])
            grouped=np.array([np.mean([by['current'][f'{c}_r{i}']['reward']-by[name][f'{c}_r{i}']['reward'] for i in range(3)]) for c in contexts])
            item['pairs'][name]={'games':768,'contexts':256,'gain':int(sum(diff>0)),'loss':int(sum(diff<0)),'difference':float(diff.mean()),'cluster_bootstrap95':bootstrap(grouped),'cluster_signflip_p':permutation(grouped)}
        best=Path(ev['checkpoints']['best']).name;item['best_update']=int(best.split('_')[1])
        top=Counter(tuple(r['slots']) for r in by['current'].values()).most_common(3)
        item['top_lineups']=[{'slots':list(k),'count':v} for k,v in top]
        t=list(csv.DictReader((folder/'training/metrics/train.csv').open()))
        v=list(csv.DictReader((folder/'training/metrics/eval.csv').open()))
        item['training_calls']=int(t[-1]['battle_calls']);item['cache_hits']=int(t[-1]['cache_hits']);item['errors']=int(t[-1]['errors'])
        item['final_metrics']={k:float(t[-1][k]) for k in ['policy_loss','value_loss','entropy','approx_kl','clip_fraction','mean_reward']}
        cr=[r for r in v if r['policy']=='current'];label=f'seed {s["seed"]}'
        axes[0,0].plot([int(r['update']) for r in cr],[float(r['win_rate']) for r in cr],marker='.',label=label)
        for ax,key in [(axes[1,0],'policy_loss'),(axes[1,1],'value_loss'),(axes[1,2],'entropy')]:
            ax.plot([int(r['update']) for r in t],[float(r[key]) for r in t],label=label)
        stats.append(item)
    # One family of ten primary comparisons: five seeds x initial/fixed.
    tests=[(s,n) for s in stats for n in ['initial','fixed_template']]
    tests.sort(key=lambda x:x[0]['pairs'][x[1]]['cluster_signflip_p']);last=0
    for rank,(s,n) in enumerate(tests):
        p=s['pairs'][n];last=max(last,min(1,(len(tests)-rank)*p['cluster_signflip_p']));p['holm_p_10_comparisons']=last
    x=np.arange(5)
    for j,n in enumerate(['initial','current','latest','fixed_template']):axes[0,1].bar(x+(j-1.5)*.2,[s['rates'][n] for s in stats],.2,label=n)
    axes[0,1].set_xticks(x,[str(s['seed']) for s in stats]);axes[0,1].set_ylim(0,1)
    for s in stats:axes[0,2].plot([1,2,3],s['by_replica']['current'],marker='o',label=f'seed {s["seed"]}')
    axes[0,0].set_ylim(0,1);axes[0,2].set_ylim(0,1);axes[0,2].set_xticks([1,2,3])
    for ax,title in zip(axes.flat,['Validation win rate (128 contexts)','Held-out test (256 contexts x 3 seeds)','Best policy: test seed groups','Policy loss','Value loss','Entropy']):
        ax.set_title(title);ax.legend(fontsize=8);ax.grid(alpha=.2)
    for ax in [axes[0,0],*axes[1,:]]:ax.set_xlabel('PPO update')
    axes[0,1].set_xlabel('Training seed');axes[0,2].set_xlabel('Battle/wave seed group')
    fig.tight_layout();fig.savefig(root/'analysis/comparison.png',dpi=150);plt.close(fig)
    (root/'analysis/statistics.json').write_text(json.dumps(stats,indent=2),encoding='utf-8')
    lines=['# 对决洗牌后五种子扩大 RL 实验','',f'生成时间：{datetime.now().astimezone().isoformat()}。总耗时 {overall["seconds"]/60:.2f} 分钟。','',
'## 方案与环境','',
'5个训练种子11/22/33/44/55，每个30次PPO更新、3840次完整配队，共19200次训练episode。数据种子2026112715，共用512训练、128验证、256独立测试对手。每个测试对手用3组战斗种子（原seed、+1000000、+2000000），waveSeed=battleSeed，覆盖不同单位轮询顺序。每个策略768次评估；模型只按验证集选best，不根据测试改参。', '',
'对决模式开启，生命×6、治疗/护甲×1，策略状态机每帧一次，开战单位洗牌；保留普攻计时提前0–0.2秒。固定12英雄、等级30、星0、装备260004强化10，按近战前排、远程后排选六人；并非双方镜像。4worker，CPU，每训练900秒预算含120秒收尾，独立测试600秒上限，无失败重试。新建模型；DLL/数据表/布局/Python与修改C#源码已快照，缓存按版本及实际配置隔离。', '',
'本轮相比小规模实验同时扩大样本、训练量并改变波次seed分布，不是单变量消融，不可将差异全部归因于增加训练。','',
'## 独立测试结果','', '| 训练seed | best更新 | 初始 | 验证最优best | 最终latest | 固定模板 | 随机均值 |','|---|---:|---:|---:|---:|---:|---:|']
    for s in stats:
        r=s['rates'];random=np.mean([r[f'random_{i}'] for i in [700,701,702]])
        lines.append(f'| {s["seed"]} | {s["best_update"]} | {r["initial"]:.2%} | {r["current"]:.2%} | {r["latest"]:.2%} | {r["fixed_template"]:.2%} | {random:.2%} |')
    lines+=['','## 稳定性与结论','']
    for name in ['initial','current','latest','fixed_template']:
        rates=np.array([s['rates'][name] for s in stats]);lines.append(f'- {name}：均值{rates.mean():.2%}，跨训练种子样本标准差{rates.std(ddof=1):.2%}，范围{rates.min():.2%}–{rates.max():.2%}。')
    for name,label in [('initial','初始模型'),('fixed_template','固定模板')]:
        improved=sum(s['rates']['current']>s['rates'][name] for s in stats)
        sig=sum(s['pairs'][name]['holm_p_10_comparisons']<.05 and s['pairs'][name]['difference']>0 for s in stats)
        delta=np.mean([s['pairs'][name]['difference'] for s in stats])
        lines.append(f'- best相对{label}：{improved}/5组胜率提高，平均净提升{delta*100:.2f}个百分点；10项比较Holm校正后，{sig}/5组有正向显著证据。')
    lines += [f'- {sum(s["rates"]["latest"]<s["rates"]["current"] for s in stats)}/5组最终模型测试胜率低于验证最优模型；不按测试结果更换交付模型。','',
'## 配对统计','',
'以对手上下文为重采样单位，将同一对手3个战斗种子的差值先平均；10000次分组bootstrap给出95%区间，50000次分组符号置换给出探索性双侧p值，5种子×2主要比较共同做Holm校正。5次训练共用测试集，不把3840次模型评估当作3840个独立对手。原evaluation.json内未分组Wilson区间仅为通用评估器输出，不用于本报告推断。','']
    for s in stats:
        for name in ['initial','fixed_template']:
            p=s['pairs'][name];lo,hi=p['cluster_bootstrap95']
            lines.append(f'- seed {s["seed"]}，best vs {name}：新增胜/败 {p["gain"]}/{p["loss"]}，净提升{p["difference"]*100:.2f}个百分点，分组95%区间[{lo*100:.2f}, {hi*100:.2f}]；p={p["cluster_signflip_p"]:.5g}，Holm p={p["holm_p_10_comparisons"]:.5g}。')
    lines+=['','## 策略多样性与轮询种子','']
    for s in stats:
        lines.append(f'- seed {s["seed"]}：best在768次测试中使用{s["unique_lineups"]["current"]}种阵容；三组战斗/波次seed胜率分别为'+', '.join(f'{x:.2%}' for x in s['by_replica']['current'])+'。')
    lines+=['','如果只输出少量或一种阵容，当前收益主要体现固定配队优化，不能宣称模型已学会针对不同对手调整。陌生英雄、候选池和养成变化、正式Unity客户端对拍均未验证。每个训练对手只有一个波次seed，独立测试覆盖3个未参与选模的种子组，仍不代表所有可能随机顺序。','',
'## 执行与诊断','',f'- 全部5组训练30次更新，测试各7策略×768次，共26880次策略评估（含缓存，不等同独立战斗调用）。实际训练战斗调用{sum(s["training_calls"] for s in stats)}，训练缓存命中{sum(s["cache_hits"] for s in stats)}，训练错误{sum(s["errors"] for s in stats)}。',f'- 原始唯一战斗请求/结果归档{overall["archived_unique_battles"]}条；raw/battle_requests_results.jsonl。','']
    for s in stats:lines.append(f'- seed {s["seed"]}最终诊断：'+', '.join(f'{k}={v:.5f}' for k,v in s['final_metrics'].items())+'。')
    lines+=['','![对比与曲线](analysis/comparison.png)','','## 产物','','- config/：方案、参数、DLL、表格、布局、源码及哈希。','- raw/seed*/training/：模型、观测rollout、轨迹、loss和验证记录。','- raw/seed*/test/：逐案例独立评估；test_cases.jsonl记录扩展战斗种子。','- analysis/statistics.json：分组统计；analysis/run_summary.json：执行摘要。','- logs/：每个训练seed的进程输出；实验总记录位于../../实验记录.md。']
    lines += ['',f'独立评估补跑：{overall.get("recovered_requests",0)}个失败请求以原配置单独重放一次；原始失败与evaluation.json保留，补齐结果单独保存。补跑耗时{overall.get("recovery_seconds",0):.1f}秒，不含在主实验耗时内。训练采样错误与独立评估错误分别记录，不把失败请求记为败局。']
    lines+=['','## 种子说明更正','',
    '配置waveSeed不等于最终波次RandSeed。P10WaveSeedProvider将battleSeed、waveSeed和波次上下文共同派生出RandSeed；因此上一轮配置waveSeed=1也会随battleSeed改变洗牌顺序。此前“固定waveSeed=1意味着固定轮询顺序”的解释有误。本轮新增的关键覆盖是同一测试对手使用3组种子，而非首次引入多种轮询顺序；本轮将配置waveSeed设为battleSeed也改变了种子派生输入。此更正不改变既有实验数据。']
    (root/'report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    with (OUT/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'\n- {datetime.now().astimezone().isoformat()} 五种子分组分析完成：[报告](results/_local/{root.name}/report.md)。未重跑训练。\n')
    print(json.dumps([{'seed':s['seed'],'rates':s['rates'],'pairs':s['pairs'],'lineups':s['unique_lineups']['current']} for s in stats],indent=2))
if __name__=='__main__':main(sys.argv[1])
