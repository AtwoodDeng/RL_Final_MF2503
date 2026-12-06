"""Two isolated mixed stages: 40-case search, at most three 400-case validations."""
import sys, os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
os.environ['DOTNET_PROCESSOR_COUNT']='1'
import argparse, copy, math, shutil, subprocess, statistics, json
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
import Calibration.calibrate_event_suite as c
from Calibration.tune_661301_level70 import decode
import create_stage66_event_suite as migration

PREP=c.ROOT/'out/BattleLab/stage66_mixed30_50/preparation'
SOURCE=c.BASE/'results/_local/20261204_135537_suite_level70_80'
PAIRS={667301:667401,668301:668401}

def rows(directory,name):
    old=c.migration.table.TABLE_DIR
    try:
        c.migration.table.TABLE_DIR=str(directory)
        _,raw=c.migration.table._load(name+'.xlsx')
        return raw[1],{int(r[1]):dict(zip(raw[1],r)) for r in c.migration.table._split(raw)[1] if len(r)>1 and r[1].isdigit()}
    finally:c.migration.table.TABLE_DIR=old

def prepare():
    out=c.BASE/'results/_local'/(datetime.now().strftime('%Y%m%d_%H%M%S')+'_mixed30_target50')
    for folder in ['config','raw','logs','analysis','deployment/xlsx','deployment/bytes','deployment/backup']:
        (out/folder).mkdir(parents=True,exist_ok=False)
    c.note(out,'准备中：地区1/2混合30波，目标50%±5pp，非末战曲线±5pp，末战清除胜局均时25–45秒；20队×2种子调参；每关独立400局最多3次；最多30轮；4进程。')
    original=c.read(PREP/'manifest.json');data={};headers={}
    for n in original['tables']:headers[n],data[n]=rows(PREP/'xlsx',n)
    refs=c.read(SOURCE/'config/stages.json');infos={};changes={}
    for sid,refid in PAIRS.items():
        waves=sorted([r for r in data['MapLevel'].values() if int(r['Stage'])==sid],key=lambda r:int(r['Wellen']))
        dropped=[7,17] if sid==667301 else [29,30]
        kept=[r for r in waves if int(r['Wellen']) not in dropped]
        for r in waves:
            if int(r['Wellen']) in dropped:del data['MapLevel'][int(r['Id'])]
        fights=[]
        for i,w in enumerate(kept,1):
            oldwave=int(w['Wellen']);w.update(Wellen=i,NextId=int(kept[i]['Id']) if i<30 else 0,IsEnd=int(i==30),Name=f'测试_{sid}_混合_{i:02}波')
            for gid in str(w['EventGroupId']).split('|'):
                for mech,direct,target,weight in migration.segments(data['P10BattleEvent'][int(gid)]):
                    if mech!=1:continue
                    candidates=[data['P10BattleEventFight'][target]] if direct==1 else [r for r in data['P10BattleEventFight'].values() if int(r['EventLayerId'])==target and int(r['EventWeight'])>0]
                    assert len(candidates)==1,'Multi-branch combat needs explicit joint model'
                    r=candidates[0];kind={1:'normal',2:'elite',3:'boss'}[int(r['EventFightType'])]
                    fights.append(dict(wave=i,sourceWave=oldwave,eventId=int(r['Id']),kind=kind,weight=1 if kind=='normal' else 3,monster=data['LevelMonster'][int(r['MonsterGroupId'])]['Monster'],sourceLevel=int(r['MonsterLevel'])))
        assert len(kept)==30 and len(fights)==10 and fights[-1]['kind']=='boss'
        coefs={};total=sum(w['weight'] for w in fights);acc=0
        refcoefs=c.read(SOURCE/'analysis'/f'{refid}_final.json')['coefs']
        for i,w in enumerate(fights):
            r=data['P10BattleEventFight'][w['eventId']]
            # The established five-band gradient is frozen before any fitting.
            lv=[70,70,73,75,75,75,78,78,78,80][i]
            matching=[(j,f) for j,f in enumerate(refs[str(refid)]['fights']) if f['kind']==w['kind']]
            j,ref=min(matching,key=lambda p:abs(p[0]/(len(refs[str(refid)]['fights'])-1)-i/9))
            scale=math.sqrt(len(ref['monster'].split('|'))/len(w['monster'].split('|')))
            coef={k:round(v*scale*.8,6) for k,v in refcoefs[str(ref['eventId'])].items()}
            r.update(MonsterLevel=lv,LifeCoef=coef['lifeCoef'],AttackCoef=coef['attackCoef'])
            w['level']=lv;acc+=w['weight'];w['target']=1-.5*math.expm1(acc/total)/math.expm1(1)
            coefs[str(w['eventId'])]=coef
        # Initialization is explicit; subsequent moves enforce the 15% bound.
        previous={}
        for w in fights:
            key=str(w['eventId']);lv=w['level'];coefs[key]['attackCoef']=max(coefs[key]['attackCoef'],previous.get(lv,0)*1.001)
            previous[lv]=coefs[key]['attackCoef']
            data['P10BattleEventFight'][w['eventId']].update(LifeCoef=coefs[key]['lifeCoef'],AttackCoef=coefs[key]['attackCoef'])
        big=next(r for r in data['BigMapLevel'].values() if int(r['Stage'])==sid)
        big.update(Name=f'测试_地区{1 if sid==667301 else 2}混合30波_50%',CombatPower=0)
        infos[str(sid)]=dict(stage=sid,sourceStage=664111 if sid==667301 else 664210,referenceStage=refid,droppedSourceWaves=dropped,fights=fights,initialCoefs=coefs)
    manifest=copy.deepcopy(original)
    for n,entry in manifest['tables'].items():
        oldrecords=c.migration.records((PREP/'backup'/(n+'.bytes')).read_bytes())
        added=[r for key,r in data[n].items() if key not in oldrecords]
        for ext in ['.xlsx','.bytes']:shutil.copy2(PREP/'backup'/(n+ext),out/'deployment/backup'/(n+ext))
        migration.append_xlsx(PREP/'backup'/(n+'.xlsx'),out/'deployment/xlsx'/(n+'.xlsx'),headers[n],added)
        (out/'deployment/bytes'/(n+'.bytes')).write_bytes((PREP/'backup'/(n+'.bytes')).read_bytes()+b''.join(c.migration.encode(r,c.migration.fields_for(n)) for r in added))
        saved=rows(out/'deployment/xlsx',n)[1]
        assert len(saved)==len(data[n])
        for r in added:assert c.migration.encode(saved[int(r['Id'])],c.migration.fields_for(n))==c.migration.encode(r,c.migration.fields_for(n))
        entry.update(added=len(added),xlsx_prepared_sha256=c.migration.sha(out/'deployment/xlsx'/(n+'.xlsx')),bytes_prepared_sha256=c.migration.sha(out/'deployment/bytes'/(n+'.bytes')))
    for s in manifest['stages']:s['waves']=30
    c.dump(out/'deployment/manifest.json',manifest)
    # Freeze local data and the same tested random-policy runtime as prior calibration.
    latest=Path(c.read(c.BASE/'suite_original_preparation_latest.json')['path'])
    shutil.copytree(latest/'frozen/data',out/'snapshot')
    for p in (out/'deployment/bytes').glob('*.bytes'):shutil.copy2(p,out/'snapshot'/p.name)
    shutil.copytree(SOURCE/'harness',out/'harness')
    shutil.copy2(c.ROOT/'out/BattleLab/Data/layout_battlejd.json',out/'config/layout.json')
    teams=[]
    for sid,refid in PAIRS.items():
        group=[copy.deepcopy(t) for t in c.read(SOURCE/'config/teams.json')['teams'] if t['stage']==refid]
        assert len(group)==20
        for t in group:t['sourceStage']=refid;t['stage']=sid
        teams+=group
    c.dump(out/'config/teams.json',dict(teams=teams));c.dump(out/'config/stages.json',infos)
    files=c.datatable._hash_dir(out/'snapshot')
    c.dump(out/'snapshot/manifest.json',dict(version=out.name,files=files,sha256=c.datatable._aggregate(files)))
    c.dump(out/'config/parameters.json',dict(target=.5,band=[.45,.55],curveTolerance=.05,duration=[25,45],minDurationSamples=5,maxRounds=30,maxValidations=3,tuningSeeds=[3510001,3510002],validationSeedBases=[4510100,4510200,4510300],teamSeedOffset=1009,workers=4,maxStep=.15,coefBounds=[.000001,10000],snapshotHash=c.datatable._aggregate(files),runtimeHashes={p.name:c.migration.sha(p) for p in (out/'harness').glob('*.dll')},initialization='nearest kind/progress calibrated coefficients * sqrt(count ratio) * 0.8; explicit starting estimate',policy='BaselineRandom: uniform visible legal choices',independentCorePerEpisode=True))
    shutil.copy2(__file__,out/'config'/Path(__file__).name)
    c.dump(c.BASE/'mixed30_target50_latest.json',dict(path=str(out),status='prepared'))
    c.note(out,'准备完成；两关30波、各10战；队伍/梯度/镜像/运行库已冻结，正式表未改。')
    print(out,flush=True)
    return out

def batch(out,sid,coefs,seeds,label,runtime=None,allow_invalid=False):
    folder=out/'raw'/str(sid)/label;folder.mkdir(parents=True,exist_ok=True)
    overrides=c.read(out/'config/parameters.json').get('tuningCasesByStage',{}).get(str(sid),{}) if len(seeds)==2 else {}
    if (folder/'result.json').exists():
        saved=c.read(folder/'parameters.json');assert saved['coefs']==coefs and saved['seeds']==seeds
        assert saved.get('perTeamSeedOverrides',{})==overrides
        result=c.read(folder/'result.json')
        if (result['timeouts'] or result['technical']) and not allow_invalid:raise RuntimeError(f'Invalid cached batch {folder}')
        return result
    teams=[t for t in c.read(out/'config/teams.json')['teams'] if t['stage']==sid]
    assert len(teams)==20 and len(seeds) in (2,5,20)
    runtime=runtime or out/'harness/P10Battle.Harness.dll'
    c.dump(folder/'parameters.json',dict(coefs=coefs,seeds=seeds,perTeamSeedOverrides=overrides,policy='uniform visible legal',scheduled=len(teams)*len(seeds),runtime=str(runtime),runtimeSha256=c.migration.sha(runtime)))
    jobs=[]
    for i,t in enumerate(teams):
        actual_seeds=overrides.get(t['teamId'],[seed+i*1009 for seed in seeds]);assert len(actual_seeds)==len(seeds)
        for actual in actual_seeds:
            p=folder/t['teamId']/str(actual);p.mkdir(parents=True,exist_ok=True)
            cfg=c.config(out,t,actual,coefs);cfg['layoutFile']=str(out/'config/layout.json')
            c.dump(p/'config.json',cfg);jobs.append((p,cfg))
    def one(job):
        p,cfg=job
        if (p/'summary.json').exists():return
        req=json.dumps(dict(config=cfg,outDir=str(p)))+'\n'
        with (p/'stdout.log').open('w',encoding='utf-8') as stdout,(p/'stderr.log').open('w',encoding='utf-8') as stderr:
            r=subprocess.run(['dotnet',str(runtime),'--batch-stdin','--repo-root',str(c.ROOT),'--datatable-dir',str(out/'snapshot')],input=req,text=True,encoding='utf-8',stdout=stdout,stderr=stderr,timeout=180,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        assert r.returncode==0,(p,r.returncode)
    with ThreadPoolExecutor(max_workers=4) as pool:list(pool.map(one,jobs))
    info=c.read(out/'config/stages.json')[str(sid)]
    stats={w['eventId']:dict(w,attempted=0,cleared=0,seconds=[]) for w in info['fights']}
    wins=0;timeouts=[];technical=[]
    for p,cfg in jobs:
        s=c.read(p/'summary.json')
        if s.get('timedOut'):timeouts.append(str(p))
        if s.get('errors') or not s.get('completed'):technical.append(dict(path=str(p),errors=s.get('errors'),exit=s.get('exitReason')))
        wins+=bool(s.get('completed') and s.get('winTeam')==1 and not s.get('timedOut'))
        seen=set()
        for w in s.get('battleWaves',[]):
            if w['eventId'] not in stats:continue
            assert w['eventId'] not in seen,'Repeated fixed fight';seen.add(w['eventId'])
            st=stats[w['eventId']];st['attempted']+=1;st['cleared']+=bool(w['cleared'])
            if w['cleared']:st['seconds'].append(w['logicSeconds'])
    n=len(jobs);waves=[]
    for w in stats.values():
        secs=sorted(w.pop('seconds'));w.update(cumulative=w['cleared']/n,conditional=w['cleared']/w['attempted'] if w['attempted'] else None,meanSeconds=statistics.mean(secs) if secs else None,durationN=len(secs),minSeconds=min(secs) if secs else None,medianSeconds=statistics.median(secs) if secs else None,p90Seconds=secs[min(len(secs)-1,int(.9*(len(secs)-1)))] if secs else None,maxSeconds=max(secs) if secs else None)
        waves.append(w)
    rate=wins/n;z=1.96;center=(rate+z*z/(2*n))/(1+z*z/n);half=z*math.sqrt(rate*(1-rate)/n+z*z/(4*n*n))/(1+z*z/n)
    previous={};ordered=True
    for w in waves:
        a=coefs[str(w['eventId'])]['attackCoef'];ordered &= a>=previous.get(w['level'],0)-1e-8;previous[w['level']]=a
    last=waves[-1];checks=dict(overall=.45<=rate<=.55,curve=max(abs(w['cumulative']-w['target']) for w in waves)<=.05+1e-9,duration=last['durationN']>=5 and 25<=last['meanSeconds']<=45,attackOrdered=ordered,clean=not timeouts and not technical)
    r=dict(stage=sid,label=label,scheduled=n,wins=wins,rate=rate,wilson95=[center-half,center+half],waves=waves,timeouts=timeouts,technical=technical,checks=checks,passed=all(checks.values()),coefs=coefs)
    c.dump(folder/'result.json',r)
    print(sid,label,'rate',rate,'curve',[round(w['cumulative'],3) for w in waves],'lastSeconds',last['meanSeconds'],'checks',checks,flush=True)
    c.note(out,f'{sid}/{label} {n}局：{wins}/{n}，末战胜局均时{last["meanSeconds"]}秒；检查{checks}')
    if (timeouts or technical) and not allow_invalid:raise RuntimeError(f'Invalid batch {folder}; no fitting from technical failures')
    return r

def propose(info,coefs,result,state):
    nxt=copy.deepcopy(coefs);prev=1.;targetprev=1.
    for i,w in enumerate(result['waves']):
        key=str(w['eventId']);error=w['cumulative']-w['target'];cumulative_error=error
        # Correct local survival while retaining cumulative accountability.
        if prev<w['target']-.03:
            error=(w['conditional'] or 0)-w['target']/targetprev if w['attempted']>=5 else 0
        prev=w['cumulative'];targetprev=w['target']
        direction=1 if error>0 else -1
        step=state['steps'].get(key,.15)
        if state['directions'].get(key,direction)!=direction:step=max(.0125,step*.6)
        elif abs(error)>.12:step=min(.15,step*1.2)
        if abs(cumulative_error)>.05:step=max(.05,step)
        state['steps'][key]=step;state['directions'][key]=direction
        pressure=direction*step if abs(error)>.012 else 0
        life=pressure*.5;attack=pressure*.7
        secs=w['meanSeconds']
        if i==len(result['waves'])-1 and secs:
            duration=max(-.15,min(.15,math.log(35/secs)*.5))
            life=duration;attack=pressure-duration*.5
            if key in state.get('lifeCeilings',{}) and duration>0 and coefs[key]['lifeCoef']>=state['lifeCeilings'][key]*.999:
                life=0;attack=pressure+duration*.5
        elif secs and secs>45:
            life=min(life,-.08);attack=pressure*.8+.04
        for field,delta in [('lifeCoef',life),('attackCoef',attack)]:
            nxt[key][field]=max(.000001,min(10000,coefs[key][field]*(1+max(-.15,min(.15,delta)))))
        if key in state.get('lifeCeilings',{}):
            nxt[key]['lifeCoef']=min(nxt[key]['lifeCoef'],state['lifeCeilings'][key])
    # Feasible monotonic projection within each variable's step interval.
    groups={}
    for w in info['fights']:groups.setdefault(w['level'],[]).append(str(w['eventId']))
    for keys in groups.values():
        ceilings={};limit=float('inf')
        for key in reversed(keys):limit=min(limit,coefs[key]['attackCoef']*1.15);ceilings[key]=limit
        floor=0
        for key in keys:
            floor=max(floor,coefs[key]['attackCoef']*.85)
            assert floor<=ceilings[key]+1e-9
            nxt[key]['attackCoef']=min(ceilings[key],max(floor,nxt[key]['attackCoef']));floor=nxt[key]['attackCoef']
    for key in coefs:
        for field in coefs[key]:
            nxt[key][field]=round(nxt[key][field],8)
            assert .849999<=nxt[key][field]/coefs[key][field]<=1.150001
    return nxt

def run(out,selected=None):
    params=c.read(out/'config/parameters.json');infos=c.read(out/'config/stages.json')
    c.note(out,f"运行中：真实Core，每局独立进程，串行两关，每批4进程，调参40局/复核{20*params.get('validationSeedsPerTeam',5)}局。")
    for sid in selected or PAIRS:
        info=infos[str(sid)];sp=out/'analysis'/f'{sid}_state.json';fp=out/'analysis'/f'{sid}_final.json'
        if fp.exists() and c.read(fp)['converged']:continue
        if fp.exists():
            shutil.copy2(fp,fp.with_name(fp.stem+f'_before_resume_{datetime.now():%H%M%S}.json'))
            fp.unlink()
        state=c.read(sp) if sp.exists() else dict(iteration=0,validations=0,coefs=info['initialCoefs'],steps={},directions={})
        if state.get('lastValidation') and not state.get('validationBias') and not state.get('tuningSeedRevision'):
            v=state['lastValidation']
            paired=[c.read(p) for p in (out/'raw'/str(sid)).glob('r*/result.json') if c.read(p)['coefs']==v['coefs']]
            if paired:
                tr=paired[-1]
                state['validationBias']=dict(waves=[vw['cumulative']-tw['cumulative'] for vw,tw in zip(v['waves'],tr['waves'])],overall=v['rate']-tr['rate'])
        for iteration in range(state['iteration']+1,params['maxRounds']+1):
            if state['validations']>=params['maxValidations']:break
            coefs=state['coefs'];r=batch(out,sid,coefs,params.get('tuningSeedsByStage',{}).get(str(sid),params['tuningSeeds']),f'r{iteration:03}')
            state['iteration']=iteration;state['lastResult']=r
            search=copy.deepcopy(r)
            if state.get('validationBias'):
                for w,bias in zip(search['waves'],state['validationBias']['waves']):
                    w['cumulative']=max(0,min(1,w['cumulative']+bias))
                search['rate']=max(0,min(1,r['rate']+state['validationBias']['overall']))
                search['passed']=bool(.45<=search['rate']<=.55 and max(abs(w['cumulative']-w['target']) for w in search['waves'])<=.05+1e-9 and r['checks']['duration'] and r['checks']['clean'] and r['checks']['attackOrdered'])
            if search['passed']:
                if state['validations']>=params['maxValidations']:break
                idx=state['validations'];state['validations']+=1;c.dump(sp,state)
                base=params['validationSeedBases'][idx]
                v=batch(out,sid,coefs,list(range(base,base+params.get('validationSeedsPerTeam',5))),f'validation{idx+1:02}')
                state['lastValidation']=v
                state['validationBias']=dict(waves=[vw['cumulative']-tw['cumulative'] for vw,tw in zip(v['waves'],r['waves'])],overall=v['rate']-r['rate'])
                if v['passed']:
                    c.dump(fp,dict(stage=sid,converged=True,coefs=coefs,result=v,rounds=iteration,validations=state['validations']))
                    c.dump(sp,state);break
                # Validation guides a small-step correction; all further search stays at 40 cases.
                search=v
                if state['validations']>=params['maxValidations']:c.dump(sp,state);break
            state['coefs']=propose(info,coefs,search,state);c.dump(sp,state)
        if not fp.exists():
            def score(r):
                excess=sum(max(0,abs(w['cumulative']-w['target'])-.05) for w in r['waves'])
                sec=r['waves'][-1]['meanSeconds']
                return (bool(r['timeouts'] or r['technical']),excess+max(0,abs(r['rate']-.5)-.05)*3+(max(0,25-sec,sec-45)/100 if sec is not None else 1))
            tested=[c.read(p) for p in (out/'raw'/str(sid)).glob('*/result.json')]
            best=min(tested,key=score)
            c.dump(fp,dict(stage=sid,converged=False,result=best,coefs=best['coefs'],lastValidation=state.get('lastValidation'),rounds=state['iteration'],validations=state['validations'],reason='budget exhausted; no acceptance relaxation'))
        c.note(out,f'{sid}阶段结束：{c.read(fp)["converged"]}，复核{state["validations"]}/3')
    c.dump(out/'analysis/completion.json',dict(finishedAt=c.now(),stages={str(s):c.read(out/'analysis'/f'{s}_final.json')['converged'] for s in PAIRS if (out/'analysis'/f'{s}_final.json').exists()}))

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('mode',choices=['prepare','run']);p.add_argument('--out',type=Path);p.add_argument('--stage',type=int,choices=list(PAIRS));a=p.parse_args()
    if a.mode=='prepare':prepare()
    else:run(a.out.resolve(),[a.stage] if a.stage else None)
