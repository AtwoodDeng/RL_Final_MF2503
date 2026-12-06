"""Isolated single-stage preview of constrained, back-loaded survival targets."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import os
os.environ['P10_CALIBRATION_WORKERS']='4'
os.environ['P10_CALIBRATION_STAGE_WORKERS']='1'
os.environ['DOTNET_PROCESSOR_COUNT']='1'
import argparse
import copy
import math
import shutil
import subprocess
from datetime import datetime
from pathlib import Path
import Calibration.calibrate_event_suite as c

STAGE=661301

def prepare():
    source=Path(c.read(c.SUITE/'current_calibration.json')['path'])
    out=c.BASE/'results/_local'/(datetime.now().strftime('%Y%m%d_%H%M%S')+'_661301_backloaded')
    for name in ['config','raw','logs','analysis']: (out/name).mkdir(parents=True,exist_ok=False)
    c.note(out,'状态：准备中；661301前缓后陡曲线预览。终点15%，优化13%–17%；同等级AttackCoef递增；20队×20种子=400局，4战斗进程、1关调度。保留其他10关及现有事件组。')
    for name in ['teams.json']: shutil.copy2(source/'config'/name,out/'config'/name)
    # Freeze current sources and freshly built libraries, never reuse an old engine.
    src=out/'config/harness_source'; src.mkdir()
    lib=out/'config/lib';lib.mkdir()
    for folder in ['Tools/BattleLab/P10Battle.Harness','Research/Level/Script/Harness']:
        for p in (c.ROOT/folder).glob('*.cs'):shutil.copy2(p,src/p.name)
    shutil.copy2(c.ROOT/'Tools/BattleLab/batch/levelRL/BaselineRandom.cs',src/'BaselineRandom.cs')
    program=(src/'Program.cs').read_text(encoding='utf-8-sig')
    marker='responder = new AutoResponder(cfg, battle);'
    assert program.count(marker)==1
    program=program.replace(marker,marker+'\n        var baseline = new BaselineRandom(cfg.Seed, cfg.WaveSeed);\n        responder.ExternalContext = baseline.Context;\n        responder.ExternalChoose = baseline.Choose;\n        if (Environment.GetEnvironmentVariable("P10_TRACE_BOSSMAD") == "1") FsDebug.Set(new BossMadTraceLogger());')
    (src/'Program.cs').write_text(program,encoding='utf-8')
    (src/'BossMadTraceLogger.cs').write_text('''using System;
using FrameSyncBattle;
namespace P10Battle.Harness {
public sealed class BossMadTraceLogger : ILogger {
public void Log(object m, object p) { if (m?.ToString().Contains("[BossMad]")==true) Console.Error.WriteLine(m); }
public void LogWarning(object m, object p) { Log(m,p); }
public void LogError(object m, object p) { Log(m,p); }
}}
''',encoding='utf-8')
    for name in ['P10Framework.dll','P10Battle.Core.dll']:
        shutil.copy2(c.ROOT/'out/BattleLab/lib'/name,lib/name)
    (src/'Curve.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><AllowUnsafeBlocks>true</AllowUnsafeBlocks><AssemblyName>P10Battle.Harness</AssemblyName><DefineConstants>P10_BATTLE_LOG</DefineConstants><NoWarn>CS8632;CS0618</NoWarn></PropertyGroup><ItemGroup><Reference Include="P10Framework"><HintPath>../lib/P10Framework.dll</HintPath></Reference><Reference Include="P10Battle.Core"><HintPath>../lib/P10Battle.Core.dll</HintPath></Reference></ItemGroup></Project>''',encoding='utf-8')
    with (out/'logs/build.log').open('w',encoding='utf-8') as log:
        subprocess.run(['dotnet','build',str(src/'Curve.csproj'),'-c','Release','-o',str(out/'harness'),'--configfile',str(c.ROOT/'Tools/BattleLab/NuGet.config'),'-p:NuGetAudit=false'],stdout=log,stderr=subprocess.STDOUT,check=True)
    shutil.copytree(source/'deployment/snapshot',out/'snapshot')
    info=c.read(source/'config/stages.json')[str(STAGE)]
    old=c.read(source/'analysis'/f'{STAGE}_final.json')
    c.dump(out/'config/previous_final.json',old)
    total=sum(w['weight'] for w in info['fights']); acc=0; last=1.
    coefs=copy.deepcopy(old['coefs'])
    for i,w in enumerate(info['fights']):
        acc+=w['weight']; w['target']=1-.85*math.expm1(acc/total)/math.expm1(1)
        w['conditionalTarget']=w['target']/last; last=w['target']
        coefs[str(w['eventId'])]=dict(lifeCoef=round(coefs[str(w['eventId'])]['lifeCoef']*.75,6),attackCoef=25+3*i)
    info['initialCoefs']=coefs
    c.dump(out/'config/stages.json',{str(STAGE):info})
    params=dict(stages=[STAGE],teamsPerStage=20,policy='visible legal uniform random',
        initialRunsPerTeam=20,validationRunsPerTeam=20,seedPerTeamOffset=1009,
        tuneSeedStart=2310000,validationSeedStart=2810000,workers=4,stageWorkers=1,
        targetOverall=.15,overallBand=[.10,.20],optimizationBand=[.13,.17],
        curve='1-0.85*expm1(s)/expm1(1)',maxCumulativeError=.05,maxRounds=100,
        controller='damped per-wave pressure with same-level monotone attack projection',
        attackMinimumRelativeGap=.01,coefficientStep=.15,sourceRun=str(source),
        snapshot=str(out/'snapshot'),snapshotSha256=c.read(out/'snapshot/manifest.json')['sha256'],
        fps=15,maxFrames=90000,subprocessTimeoutSeconds=900,automaticRetries=0,
        runtimeHashes={p.name:c.migration.sha(p) for p in (out/'harness').glob('*.dll')},
        scriptHashes={p.name:c.migration.sha(p) for p in [Path(__file__),Path(c.__file__)]})
    c.dump(out/'config/parameters.json',params)
    for p in [Path(__file__),Path(c.__file__)]: shutil.copy2(p,out/'config'/p.name)
    shutil.copy2(c.ROOT/'Research/Level/LevelDesign.md',out/'config/LevelDesign.md')
    c.dump(c.SUITE/'pending_661301_backloaded.json',dict(path=str(out)))
    c.note(out,'状态：准备完成；最新源码Harness与新Core、队伍、数据已冻结，等待狂暴预检；只在独立实验中调参。')
    return out

def project(info,coefs):
    previous={}
    for w in info['fights']:
        key=str(w['eventId']); level=w['level']
        value=max(coefs[key]['attackCoef'],previous.get(level,0)*1.01)
        coefs[key]['attackCoef']=round(value,6); previous[level]=coefs[key]['attackCoef']
    return coefs

def audit(info,coefs,result):
    previous={}; monotone=True
    for w in info['fights']:
        a=coefs[str(w['eventId'])]['attackCoef']; level=w['level']
        if level in previous: monotone &= a >= previous[level]*1.01-1e-6
        previous[level]=a
    rates=[1]+[w['cumulative'] for w in result['waves']]
    drops=[rates[i]-rates[i+1] for i in range(len(rates)-1)]
    elite=all(drops[i]>max(drops[i-2:i]) for i in [2,5,8])
    arch=all(w['cumulative'] >= 1-(1-result['rate'])*w['wave']/30-1e-9 for w in result['waves'][:-1])
    return dict(attackOrdered=bool(monotone),eliteDropsLarger=elite,aboveEndpointChord=arch,
                drops=drops,passAll=bool(monotone and elite and arch and result['curveOk'] and result['rateOk'] and not result['timeouts'] and not result['technical']))

def run(out):
    info=c.read(out/'config/stages.json')[str(STAGE)]; params=c.read(out/'config/parameters.json')
    statepath=out/'analysis/state.json'
    state=c.read(statepath) if statepath.exists() else dict(coefs=info['initialCoefs'],iteration=0,validations=0,previous={},steps={})
    for iteration in range(state['iteration']+1,params['maxRounds']+1):
        coefs=project(info,copy.deepcopy(state['coefs']))
        result=c.batch(out,STAGE,coefs,list(range(2310000,2310020)),f'r{iteration:03}')
        checks=audit(info,coefs,result)
        if checks['passAll']:
            state['validations']+=1; start=2810000+state['validations']*100
            result=c.batch(out,STAGE,coefs,list(range(start,start+20)),f'validation{state["validations"]:02}')
            checks=audit(info,coefs,result)
            if checks['passAll']:
                c.dump(out/'analysis/final.json',dict(stage=STAGE,converged=True,coefs=coefs,result=result,checks=checks,rounds=iteration))
                old=c.read(out/'config/previous_final.json')['coefs']
                if not params.get('skipPreviousPaired'):
                    c.batch(out,STAGE,old,list(range(start,start+20)),'previous_paired')
                c.note(out,f'状态：跑测完成；独立400局通过率{result["rate"]:.2%}，曲线与攻击顺序及精英下降幅度均达标；候选配置尚未落表。')
                print('CONVERGED',out,flush=True); return
        nxt=copy.deepcopy(coefs)
        for i,w in enumerate(result['waves']):
            key=str(w['eventId']); delta=w['cumulative']-w['target']
            if params.get('bossLifeOnly') and w['kind']=='boss':
                if w['timeouts']:
                    same=[x for x in info['fights'][:-1] if x['level']==info['fights'][-1]['level']]
                    floor=max(coefs[str(x['eventId'])]['attackCoef']*1.01 for x in same)
                    nxt[key]['attackCoef']=round(max(floor,coefs[key]['attackCoef']*.85),6)
                elif abs(delta)>.01:
                    direction=1 if delta>0 else -1
                    step=state['steps'].get(key,.15)
                    if state['previous'].get(key,0) not in [0,direction]:step=max(.015,step/2)
                    state['steps'][key]=step;state['previous'][key]=direction
                    nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*(1+direction*step),6)
                continue
            if w['timeouts']:
                nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*.85,6)
                nxt[key]['attackCoef']=round(coefs[key]['attackCoef']*1.15,6)
                continue
            before=result['waves'][i-1]['cumulative'] if i else 1.
            if not w['attempted']: continue
            if before < w['target']-.02:
                # During a large level shift, enough arrivals can expose a second
                # independently over-hard fight even before its prefix converges.
                target_before=result['waves'][i-1]['target'] if i else 1.
                if not params.get('conditionalWarmup') or w['attempted']<40 or w['conditional']>=w['target']/target_before-.08:
                    continue
                delta=-.15
            if abs(delta)<(.01 if w['kind']=='boss' else (.045 if params.get('bossLifeOnly') else .02)): continue
            direction=1 if delta>0 else -1
            step=state['steps'].get(key,.15)
            if state['previous'].get(key,0) not in [0,direction]:step=max(.015,step/2)
            elif abs(delta)>.1:step=min(.15,step*1.25)
            state['steps'][key]=step;state['previous'][key]=direction
            if (w['meanSeconds'] or 0)>45:
                if direction>0:
                    nxt[key]['attackCoef']=round(coefs[key]['attackCoef']*(1+step),6)
                else:nxt[key]['lifeCoef']=round(coefs[key]['lifeCoef']*(1-step),6)
            else:
                factor=math.sqrt(1+direction*step)
                nxt[key]={k:round(max(.01,v*factor),6) for k,v in coefs[key].items()}
        nxt=project(info,nxt)
        state.update(coefs=nxt,iteration=iteration)
        c.dump(statepath,state)
        c.dump(out/'analysis/latest_checks.json',checks)
    c.note(out,'状态：未收敛；达到100轮上限，保留全部数据，未落表。')
    raise RuntimeError('Calibration did not converge')

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--resume',type=Path);p.add_argument('--prepare-only',action='store_true');args=p.parse_args()
    out=args.resume.resolve() if args.resume else prepare()
    print(out,flush=True)
    if not args.prepare_only:run(out)
