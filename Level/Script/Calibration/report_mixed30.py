"""Report and prepare tested coefficients for the two new mixed stages."""
import sys,copy,math,csv,shutil,json,subprocess
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Calibration import tune_mixed30 as m
c=m.c

def report(out):
    infos=c.read(out/'config/stages.json');results={}
    lines=['# 地区1/2混合30波：随机策略50%标定','',
           '固定20队；每轮20队×2种子=40局；按用户最新要求，后续独立复测20队×5种子=100局，历史400局复测保留，每关累计最多3次。每局独立Core进程，4战斗进程。',
           '目标50%（45%–55%），累计曲线 k=1、普通权重1、精英/BOSS权重3，各战目标±5pp；末战清除胜局均时25–45秒。同等级攻击非递减、每轮系数变化≤15%。','',
           '地区1复制664111并去掉原第7、17波采矿；地区2复制664210并去掉原第29、30波重复奇遇。源关实际32波，新关30波，各保留10场战斗。',
           '怪物等级使用70/70/73/75/75/75/78/78/78/80；地区1、2分别复用667401、668401的原20支固定队。','',
           '|关卡|状态|通过率|95% Wilson区间|样本|末战胜局均时|复测次数|','|---|---|---|---|---|---|---|']
    allrows=[]
    for sid in m.PAIRS:
        f=c.read(out/'analysis'/f'{sid}_final.json');r=f['result'];results[str(sid)]=f
        lines.append(f'|{sid}|{"达标" if f["converged"] else "预算耗尽未达标"}|{r["rate"]:.2%}|{r["wilson95"][0]:.2%}–{r["wilson95"][1]:.2%}|{r["scheduled"]}|{r["waves"][-1]["meanSeconds"]}|{f["validations"]}/3|')
        for w in r['waves']:
            coef=r['coefs'][str(w['eventId'])];initial=infos[str(sid)]['initialCoefs'][str(w['eventId'])]
            allrows.append(dict(stage=sid,wave=w['wave'],kind=w['kind'],eventId=w['eventId'],level=w['level'],target=w['target'],actual=w['cumulative'],conditional=w['conditional'],cleared=w['cleared'],scheduled=r['scheduled'],meanSeconds=w['meanSeconds'],medianSeconds=w['medianSeconds'],p90Seconds=w['p90Seconds'],minSeconds=w['minSeconds'],maxSeconds=w['maxSeconds'],durationN=w['durationN'],initialLife=initial['lifeCoef'],initialAttack=initial['attackCoef'],**coef))
    for sid,f in results.items():
        r=f['result'];lines+=['',f'## {sid}',f'- 实际批次：`{r["label"]}`；检查：`{r["checks"]}`。',f'- 超时 {len(r["timeouts"])}；技术错误 {len(r["technical"])}。',f'- [原始批次](../raw/{sid}/{r["label"]}/result.json)']
        lines+=['','|历史复测|样本|通过率|有效性|验收|','|---|---|---|---|---|']
        for path in sorted((out/'raw'/sid).glob('validation*/result.json')):
            v=c.read(path)
            lines.append(f'|{v["label"]}|{v["scheduled"]}|{v["rate"]:.2%}|超时{len(v["timeouts"])}，技术错误{len(v["technical"])}|{v["passed"]}|')
        lines+=['','含超时的历史批次不作为有效通过率；最终复测未达标时，配置仅供研究复现，不能标为50%难度已标定。']
    lines+=['','置信区间只描述当前固定队伍与种子样本，不代表所有阵容；未达标不能解释为无解。',
            '[配置与冻结队伍](../config/) · [全部逐局原始数据](../raw/) · [逐战系数与统计](waves.csv)']
    (out/'analysis/report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    with (out/'analysis/waves.csv').open('w',encoding='utf-8-sig',newline='') as file:
        writer=csv.DictWriter(file,fieldnames=list(allrows[0]));writer.writeheader();writer.writerows(allrows)
    try:
        import matplotlib
    except ImportError:
        c.dump(out/'analysis/plot_status.json',dict(available=False,reason='matplotlib unavailable; complete curve data exported to waves.csv'))
        return results
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    fig,axes=plt.subplots(2,2,figsize=(13,8))
    for row,(sid,f) in enumerate(results.items()):
        ws=f['result']['waves'];x=[0]+[w['wave'] for w in ws]
        axes[row,0].plot(x,[1]+[w['target'] for w in ws],'--',label='Target')
        axes[row,0].plot(x,[1]+[w['cumulative'] for w in ws],'o-',label='Observed')
        axes[row,0].set(title=f'{sid} cumulative survival',xlabel='Wave',ylabel='Fraction',ylim=(0,1.05));axes[row,0].legend();axes[row,0].grid(alpha=.3)
        for field in ['lifeCoef','attackCoef']:
            axes[row,1].plot(x[1:],[f['result']['coefs'][str(w['eventId'])][field] for w in ws],'o-',label=field)
        axes[row,1].set(title=f'{sid} tested coefficients',xlabel='Wave');axes[row,1].legend();axes[row,1].grid(alpha=.3)
    fig.tight_layout();fig.savefig(out/'analysis/curves.png',dpi=150);plt.close(fig)
    return results

def research_configs(out,results):
    """Publish reproducible research candidates without implying live-table acceptance."""
    target=c.ROOT/'Research/Level/Script/configs/mixed30_target50'
    index=dict(snapshot=str(out/'snapshot'),harness=str(out/'harness/P10Battle.Harness.dll'),run=str(out),policy='seededRandom',target=.5,liveTablesUpdated=False,stages=[])
    teams=c.read(out/'config/teams.json')['teams']
    for sid,f in results.items():
        paths=[]
        for team in [t for t in teams if t['stage']==int(sid)]:
            cfg=c.config(out,team,3510001,f['coefs']);cfg['layoutFile']=str(out/'config/layout.json')
            cfg['snapshot']=index['snapshot'];cfg['harness']=index['harness']
            path=target/'teams'/sid/(team['teamId']+'.json');c.dump(path,cfg);paths.append(str(path))
            if team['teamId']=='T01':c.dump(target/f'stage_{sid}.json',cfg)
        index['stages'].append(dict(stage=int(sid),waves=30,teams=paths,accepted=f['converged'],validationRate=f['result']['rate'],validationCases=f['result']['scheduled'],validationChecks=f['result']['checks']))
    c.dump(target/'index.json',index)
    (target/'README.md').write_text('# 地区1/2混合30波研究配置\n\n每关20支固定队伍，使用独立冻结数据及真实Core，随机选择策略。配置携带已测系数覆盖。\n\n正式表尚未写入。验收状态和通过率见 index.json；未达标配置仅供研究复现，不能视为50%难度已标定。\n\n后续复测100局（20队×5种子），历史400局保留；每关累计最多3次。\n',encoding='utf-8')
    c.dump(c.BASE/'mixed30_target50_latest.json',dict(path=str(out),status='research_candidates',index=str(target/'index.json'),accepted={sid:f['converged'] for sid,f in results.items()}))

def deployment(out,results):
    assert all(f['converged'] for f in results.values()),'Not all stages accepted'
    dep=out/'deployment';manifest=c.read(dep/'manifest.json');name='P10BattleEventFight'
    header,rows=m.rows(dep/'xlsx',name)
    for f in results.values():
        for key,coef in f['coefs'].items():rows[int(key)].update(LifeCoef=coef['lifeCoef'],AttackCoef=coef['attackCoef'])
    before=c.migration.records((dep/'backup'/(name+'.bytes')).read_bytes())
    added=[r for key,r in rows.items() if key not in before]
    m.migration.append_xlsx(dep/'backup'/(name+'.xlsx'),dep/'xlsx'/(name+'.xlsx'),header,added)
    (dep/'bytes'/(name+'.bytes')).write_bytes((dep/'backup'/(name+'.bytes')).read_bytes()+b''.join(c.migration.encode(r,c.migration.fields_for(name)) for r in added))
    manifest['tables'][name].update(xlsx_prepared_sha256=c.migration.sha(dep/'xlsx'/(name+'.xlsx')),bytes_prepared_sha256=c.migration.sha(dep/'bytes'/(name+'.bytes')))
    c.dump(dep/'manifest.json',manifest)
    checks={}
    for name,entry in manifest['tables'].items():
        saved=m.rows(dep/'xlsx',name)[1];old=m.rows(dep/'backup',name)[1]
        records=c.migration.records((dep/'bytes'/(name+'.bytes')).read_bytes());before=c.migration.records((dep/'backup'/(name+'.bytes')).read_bytes())
        assert all(saved[k]==r for k,r in old.items())
        assert all(records[k]==r for k,r in before.items())
        assert all(records[k]==c.migration.encode(r,c.migration.fields_for(name)) for k,r in saved.items() if k not in before)
        checks[name]=dict(added=len(saved)-len(old),originalRowsUnchanged=True,newXlsxBytesMatch=True)
    c.dump(dep/'verification.json',checks)

def install(out):
    """Only explicit CLI install; append prepared private rows, then verify live bytes."""
    dep=out/'deployment'
    assert (dep/'verification.json').exists()
    c.migration.apply(dep)
    manifest=c.read(dep/'manifest.json')
    for name,entry in manifest['tables'].items():
        assert c.migration.sha(c.migration.DT/(name+'.xlsx'))==entry['xlsx_prepared_sha256']
        assert c.migration.sha(c.ROOT/'Assets/GameRes/DataTables'/(name+'.bytes'))==entry['bytes_prepared_sha256']
    mirror=out/'deployment/snapshot'
    shutil.copytree(out/'snapshot',mirror)
    for p in (dep/'bytes').glob('*.bytes'):shutil.copy2(p,mirror/p.name)
    files=c.datatable._hash_dir(mirror)
    c.dump(mirror/'manifest.json',dict(schema=1,kind='battlelab-dt-mirror',version=out.name+'_deployed',files=files,fileCount=len(files),sha256=c.datatable._aggregate(files)))
    c.dump(dep/'live_verification.json',dict(passed=True,verifiedAt=c.now(),tables=list(manifest['tables']),newStages=list(m.PAIRS),originalRowsUnchanged=True))
    teams=c.read(out/'config/teams.json')['teams'];target=c.ROOT/'Research/Level/Script/configs/mixed30_target50'
    index=dict(snapshot=str(mirror),harness=str(out/'harness/P10Battle.Harness.dll'),run=str(out),policy='seededRandom',target=.5,stages=[])
    for sid in m.PAIRS:
        paths=[]
        for team in [t for t in teams if t['stage']==sid]:
            cfg=c.config(out,team,3510001,{})
            cfg['layoutFile']=str(out/'config/layout.json')
            cfg['snapshot']=str(mirror);cfg['harness']=index['harness']
            path=target/'teams'/str(sid)/(team['teamId']+'.json');c.dump(path,cfg);paths.append(str(path))
            if team['teamId']=='T01':c.dump(target/f'stage_{sid}.json',cfg)
        index['stages'].append(dict(stage=sid,waves=30,teams=paths,validation=c.read(out/'analysis'/f'{sid}_final.json')['result']['rate']))
    c.dump(target/'index.json',index)
    c.note(out,'已落表并回读核验：独立新增行写入xlsx/bytes；已冻结落表镜像，待无覆盖回放。')

def replay(out):
    checks=[]
    for sid in m.PAIRS:
        f=c.read(out/'analysis'/f'{sid}_final.json');assert f['converged']
        folder=out/'raw'/str(sid)/f['result']['label']
        original=next((folder/'T01').glob('*/summary.json'))
        cfg=c.read(original.parent/'config.json');assert cfg['waveCoefOverrides']
        cfg['waveCoefOverrides']=[]
        target=out/'deployment/replay'/str(sid);target.mkdir(parents=True,exist_ok=False)
        c.dump(target/'config.json',cfg)
        with (target/'stdout.log').open('w',encoding='utf-8') as stdout,(target/'stderr.log').open('w',encoding='utf-8') as stderr:
            subprocess.run(['dotnet',str(out/'harness/P10Battle.Harness.dll'),'--batch-stdin','--repo-root',str(c.ROOT),'--datatable-dir',str(out/'deployment/snapshot')],input=json.dumps(dict(config=cfg,outDir=str(target)))+'\n',text=True,encoding='utf-8',stdout=stdout,stderr=stderr,check=True,timeout=180,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        old=c.read(original);new=c.read(target/'summary.json')
        for field in ['completed','winTeam','timedOut','frames','battleWaves','errors']:
            assert old[field]==new[field],(sid,field)
        checks.append(dict(stage=sid,passed=True,source=str(original),seed=cfg['seed'],noOverrides=True))
    c.dump(out/'deployment/replay/verification.json',checks)
    c.dump(c.BASE/'mixed30_target50_latest.json',dict(path=str(out),status='deployed_verified',index=str(c.ROOT/'Research/Level/Script/configs/mixed30_target50/index.json')))
    c.note(out,'完成：两关各1局无系数覆盖部署回放与独立验收逐战/胜负/帧数一致；正式xlsx、bytes、冻结运行配置已可用。')

if __name__=='__main__':
    out=Path(sys.argv[1]).resolve()
    if '--install' in sys.argv:install(out)
    elif '--replay' in sys.argv:replay(out)
    else:
        results=report(out)
        research_configs(out,results)
        if all(f['converged'] for f in results.values()):deployment(out,results)
        c.note(out,'报告已生成：analysis/report.md；正式表尚未写入。')
