"""Calibrate the remaining ten stages from the verified 661301 level70-80 result."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import os
os.environ['PYTHONIOENCODING']='utf-8'
import argparse,copy,math,shutil,random
from concurrent.futures import ThreadPoolExecutor,as_completed
from datetime import datetime
from pathlib import Path
import Calibration.tune_661301_level70 as m
t=m.t;c=t.c

def prepare():
    ref=Path(c.read(c.SUITE/'pending_661301_level70.json')['path'])
    source=Path(c.read(c.SUITE/'current_calibration.json')['path'])
    out=c.BASE/'results/_local'/(datetime.now().strftime('%Y%m%d_%H%M%S')+'_suite_level70_80')
    for part in ['config','raw','logs','analysis']:(out/part).mkdir(parents=True,exist_ok=False)
    c.note(out,'状态准备中：其余10关以661301已验证70–80级数值为初值，2关调度共用4战斗进程；每轮400局，独立400局复核；目标15%，全部怪物70–80级。')
    for part in ['harness','snapshot']:shutil.copytree(ref/part,out/part)
    for name in ['teams.json','core_source_manifest.json','FsBossMadService.cs','LevelDesign.md']:
        shutil.copy2(ref/'config'/name,out/'config'/name)
    reference=c.read(ref/'analysis/final.json');refinfo=c.read(ref/'config/stages.json')['661301']
    c.dump(out/'config/reference_final.json',reference)
    infos=c.read(source/'config/stages.json');infos['661301']=refinfo
    fields=c.migration.fields_for('P10BattleEventFight')
    records=c.migration.records((out/'snapshot/P10BattleEventFight.bytes').read_bytes())
    groups={k:m.decode(v,c.migration.fields_for('LevelMonster')) for k,v in c.migration.records((out/'snapshot/LevelMonster.bytes').read_bytes()).items()}
    changes={}
    for sid,info in infos.items():
        waves=info['fights'];lo=min(w['level'] for w in waves);hi=max(w['level'] for w in waves)
        total=sum(w['weight'] for w in waves);acc=0;before=1.;coefs={};origins={}
        for i,w in enumerate(waves):
            key=str(w['eventId']);old=w['level']
            level=old if sid=='661301' else int(70+10*(old-lo)/(hi-lo)+.5)
            assert 70<=level<=80
            row=m.decode(records[w['eventId']],fields);row['MonsterLevel']=level
            w.update(level=level,monster=groups[int(row['MonsterGroupId'])]['Monster'])
            acc+=w['weight'];w['target']=1-.85*math.expm1(acc/total)/math.expm1(1)
            w['conditionalTarget']=w['target']/before;before=w['target']
            if sid=='661301':
                coefs[key]=copy.deepcopy(reference['coefs'][key])
                row.update(LifeCoef=coefs[key]['lifeCoef'],AttackCoef=coefs[key]['attackCoef'])
            else:
                candidates=[(j,r) for j,r in enumerate(refinfo['fights']) if r['kind']==w['kind']]
                j,r=min(candidates,key=lambda pair:abs(pair[0]/8-i/(len(waves)-1)))
                factor=len(r['monster'].split('|'))/len(w['monster'].split('|'))
                coefs[key]={k:round(v*math.sqrt(factor),6) for k,v in reference['coefs'][str(r['eventId'])].items()}
                origins[key]=dict(referenceEventId=r['eventId'],countRatio=factor,rule='nearest normalized fight progress of same kind; coefficient * sqrt(referenceCount/currentCount)')
            records[w['eventId']]=c.migration.encode(row,fields)
            changes[key]=dict(stage=int(sid),wave=w['wave'],oldLevel=old,level=level)
        info['initialCoefs']=t.project(info,coefs);info['initialSources']=origins
        for w in waves:
            w.update(info['initialCoefs'][str(w['eventId'])])
    (out/'snapshot/P10BattleEventFight.bytes').write_bytes(b''.join(records.values()))
    files=c.datatable._hash_dir(out/'snapshot');manifest=c.read(out/'snapshot/manifest.json')
    manifest.update(version=out.name,source=str(ref/'snapshot'),files=files,sha256=c.datatable._aggregate(files),totalBytes=sum(x['size'] for x in files.values()))
    c.dump(out/'snapshot/manifest.json',manifest)
    c.dump(out/'config/stages.json',infos);c.dump(out/'config/level_changes.json',changes)
    params=c.read(ref/'config/parameters.json')
    params.update(stages=[int(s) for s in infos if s!='661301'],referenceRun=str(ref),sourceRun=str(source),stageWorkers=2,workers=4,maxRounds=150,
        controller='cumulative error feedback, damped 15% max step, conditional warmup >=40 arrivals, same-level attack order',
        conditionalWarmup=True,snapshot=str(out/'snapshot'),snapshotSha256=manifest['sha256'],
        monsterLevelsByStage={sid:[w['level'] for w in info['fights']] for sid,info in infos.items()},
        scriptHashes={p.name:c.migration.sha(p) for p in [Path(__file__),Path(t.__file__),Path(m.__file__),Path(c.__file__)]})
    c.dump(out/'config/parameters.json',params)
    for p in [Path(__file__),Path(t.__file__),Path(m.__file__),Path(c.__file__)]:shutil.copy2(p,out/'config'/p.name)
    for name,sha in params['runtimeHashes'].items():assert c.migration.sha(out/'harness'/name)==sha
    c.dump(out/'analysis/661301_final.json',dict(reference,referenceRun=str(ref),reused=True))
    c.dump(c.SUITE/'pending_suite_level70.json',dict(path=str(out)))
    c.note(out,'状态运行中：已冻结123条战斗等级，661301复用已验证结果；10关初值仅是估计，待真实跑测。事件/怪物阵容/220组队伍不变，独立快照未写正式表。')
    return out

def audit(info,coefs,r):
    previous={};ordered=True
    for w in info['fights']:
        a=coefs[str(w['eventId'])]['attackCoef'];lv=w['level']
        if lv in previous:ordered &= a>=previous[lv]*1.01-1e-6
        previous[lv]=a
    rates=[1]+[w['cumulative'] for w in r['waves']];drops=[a-b for a,b in zip(rates,rates[1:])]
    elite=all(drops[i]>max(drops[max(0,i-2):i]) for i,w in enumerate(info['fights']) if w['kind'] in ['elite','boss'])
    length=info['fights'][-1]['wave']
    arch=all(w['cumulative']>=1-(1-r['rate'])*w['wave']/length-1e-9 for w in r['waves'][:-1])
    return dict(attackOrdered=bool(ordered),eliteDropsLarger=elite,aboveEndpointChord=arch,drops=drops,
        passAll=bool(ordered and elite and arch and r['curveOk'] and r['rateOk'] and not r['timeouts'] and not r['technical']))

def tune(out,stage):
    info=c.read(out/'config/stages.json')[str(stage)];params=c.read(out/'config/parameters.json')
    finalpath=out/'analysis'/f'{stage}_final.json'
    if finalpath.exists():return c.read(finalpath)
    statepath=out/'analysis'/f'{stage}_state.json'
    state=c.read(statepath) if statepath.exists() else dict(coefs=info['initialCoefs'],iteration=0,validations=0,previous={},steps={})
    for iteration in range(state['iteration']+1,params['maxRounds']+1):
        coefs=t.project(info,copy.deepcopy(state['coefs']))
        r=c.batch(out,stage,coefs,list(range(2310000,2310020)),f'r{iteration:03}')
        checks=audit(info,coefs,r)
        if checks['passAll']:
            state['validations']+=1;start=2810000+state['validations']*100
            validation_seeds=list(range(start,start+20))
            if stage==667601 and params.get('scatteredValidationSeeds'):
                validation_seeds=random.Random(start).sample(range(3000000,1000000000),20)
            r=c.batch(out,stage,coefs,validation_seeds,f'validation{state["validations"]:02}')
            checks=audit(info,coefs,r)
            if checks['passAll']:
                final=dict(stage=stage,converged=True,coefs=coefs,result=r,checks=checks,rounds=iteration)
                c.dump(finalpath,final);c.note(out,f'{stage}完成，独立400局{r["rate"]:.2%}，零超时，曲线/攻击顺序/精英下降检查均通过。')
                return final
        nxt=copy.deepcopy(coefs)
        for i,w in enumerate(r['waves']):
            key=str(w['eventId']);delta=w['cumulative']-w['target']
            if stage==667601 and w['wave']<48 and not w['timeouts'] and abs(delta)<.04:
                continue
            if w['wave'] in params.get('attackOnlyWavesByStage',{}).get(str(stage),[]):
                if w['timeouts']:
                    nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*.85,6)
                    continue
                if abs(delta)<.02:continue
                direction=1 if delta>0 else -1;step=state['steps'].get(key,.15)
                if state['previous'].get(key,0) not in [0,direction]:step=max(.015,step/2)
                state['steps'][key]=step;state['previous'][key]=direction
                nxt[key]['attackCoef']=round(coefs[key]['attackCoef']*(1+direction*step),6)
                if stage==667601 and w['wave']==48 and delta>.02:
                    nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*1.025,6)
                    nxt[key]['attackCoef']=coefs[key]['attackCoef']
                if stage==667601 and w['wave']==60 and delta>.02:
                    # Attack-only has reached a response plateau at 18.25%.
                    # Keep attack fixed while moving life in small increments.
                    nxt[key]['attackCoef']=coefs[key]['attackCoef']
                    nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*1.025,6)
                continue
            if w['wave'] in params.get('lifeOnlyWavesByStage',{}).get(str(stage),[]):
                if w['timeouts']:
                    nxt[key]['attackCoef']=round(coefs[key]['attackCoef']*.85,6)
                    continue
                if abs(delta)<(.01 if w['kind']=='boss' else .02):continue
                direction=1 if delta>0 else -1;step=state['steps'].get(key,.15)
                if state['previous'].get(key,0) not in [0,direction]:step=max(.015,step/2)
                state['steps'][key]=step;state['previous'][key]=direction
                nxt[key]['lifeCoef']=round(max(.0001,coefs[key]['lifeCoef']*(1+direction*step)),6)
                continue
            if w['timeouts']:
                nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*.85,6)
                nxt[key]['attackCoef']=round(coefs[key]['attackCoef']*1.15,6);continue
            if not w['attempted']:continue
            before=r['waves'][i-1]['cumulative'] if i else 1.
            if before<w['target']-.02:
                target_before=r['waves'][i-1]['target'] if i else 1.
                if w['attempted']<40 or w['conditional']>=w['target']/target_before-.08:continue
                delta=-.15
            if abs(delta)<(.01 if w['kind']=='boss' else .02):continue
            direction=1 if delta>0 else -1;step=state['steps'].get(key,.15)
            if state['previous'].get(key,0) not in [0,direction]:step=max(.015,step/2)
            elif abs(delta)>.1:step=min(.15,step*1.25)
            state['steps'][key]=step;state['previous'][key]=direction
            if (w['meanSeconds'] or 0)>45:
                field='attackCoef' if direction>0 else 'lifeCoef'
                nxt[key][field]=round(max(.0001,coefs[key][field]*(1+direction*step)),6)
            else:
                # Both coefficients may use the full allowed 15% step during
                # large mismatches; damped small errors retain the gentler split.
                factor=(1+direction*step) if abs(delta)>.06 else math.sqrt(1+direction*step)
                nxt[key]={k:round(max(.0001,v*factor),6) for k,v in coefs[key].items()}
        if stage==667601 and params.get('randomTailAnchor'):
            nxt=copy.deepcopy(params['randomTailAnchor'])
            rng=random.Random(66130100+iteration)
            for wave in [48,52,56,60]:
                key=str(stage*1000+wave)
                for field in ['lifeCoef','attackCoef']:
                    nxt[key][field]=round(nxt[key][field]*rng.uniform(.94,1.06),6)
        state.update(coefs=t.project(info,nxt),iteration=iteration)
        c.dump(statepath,state);c.dump(out/'analysis'/f'{stage}_checks.json',checks)
    c.note(out,f'{stage}达到轮数上限，未收敛，未落表。')
    return dict(stage=stage,converged=False)

def run(out):
    stages=c.read(out/'config/parameters.json')['stages']
    failures=[]
    with ThreadPoolExecutor(max_workers=2) as pool:
        tasks={pool.submit(tune,out,s):s for s in stages}
        for f in as_completed(tasks):
            try:
                r=f.result()
                if not r['converged']:failures.append(tasks[f])
            except Exception as e:
                failures.append(tasks[f]);c.note(out,f'{tasks[f]}运行失败：{e!r}')
    c.dump(out/'analysis/completion.json',dict(completed=not failures,failedStages=failures,finishedAt=c.now()))
    c.note(out,f'批次结束，未完成关卡{failures}。')
    if failures:raise RuntimeError(failures)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--resume',type=Path);args=p.parse_args()
    out=args.resume.resolve() if args.resume else prepare();print(out,flush=True);run(out)
