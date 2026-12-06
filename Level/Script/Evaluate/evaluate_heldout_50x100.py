"""Held-out 50x100 paired checkpoint evaluation; hard limit 20,000 starts."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy, functools, json, math, random, re, shutil, sys
from pathlib import Path
from Train.train_original_100k import OPTIONS
from Train.train_reference_comparison import (HISTORIES, BoundedBridge, DecisionRouter, RunBudget,
    Experiment, encoder_for, win_flag, allowed_timeout, REPO, OUT, read_json, write_json,
    file_hash, now, MaskablePPO, torch)
sys.path.insert(0, str(REPO/'Tools/BattleLab/batch/level'))
import types
# Only the CP formula is reused; all table reads below use frozen binary tables.
sys.modules["common"] = types.ModuleType("common")
import team_power
sys.path.insert(0, str(REPO/'Tools/TmpParse'))
from dump_skillparam import Reader

SEED = 2026120417

def frozen_rows(snapshot, name):
    code = (REPO/f'Assets/Scripts/DataTable/DR{name}.cs').read_text(encoding='utf-8-sig')
    fields = re.findall(r'(\w+) = binaryReader\.(Read\w+)\(\);', code)
    assert fields
    data = (snapshot/f'{name}.bytes').read_bytes()
    head = Reader(data); rows = []
    while head.pos < len(data):
        size = head.read_7bit_int(); end = head.pos + size; row = {}
        for key, typ in fields:
            if typ == 'ReadString': value = head.read_string()
            elif typ == 'ReadSingle': value = head.read_float()
            elif typ in ('Read7BitEncodedInt32','Read7BitEncodedInt64'):
                value = head.read_7bit_int(); bits = 32 if typ.endswith('32') else 64
                if value >= 1 << (bits-1): value -= 1 << bits
            else: raise ValueError(typ)
            row['Id' if key == 'm_Id' else key] = value
        assert head.pos == end, (name, head.pos, end)
        rows.append(row)
    return rows

def make_teams(stage, snapshot, source):
    team_power._load_rows = lambda name: frozen_rows(snapshot, name)
    table = team_power._Tables()
    lv = {(r['Lv'],r['Qua']):r for r in table.lvup}
    stars = {(r['StarLv'],r['Qua']):r for r in table.starup}
    table.lvup_value = lambda l,q,a: team_power._find(lv.get((l,q),{}).get('ExtraProperty'),a)
    table.starup_value = lambda s,q,a: team_power._find(stars.get((s,q),{}).get('ExtraProperty'),a)
    cp = functools.lru_cache(None)(lambda h,l,s: table.hero_cp(h,l,s,''))
    unitrows = {str(r['Key']):r for r in frozen_rows(snapshot,'P10BattleUnit')}
    pool = [dict(heroId=h,name=r['Name'],camp=r['Camp'],chaseType=unitrows.get(str(h),{}).get('ChaseType'))
            for h,r in sorted(table.heroes.items()) if 1000000<h<2000000 and r['Camp'] in (11,12,13,14)]
    front = [h for h in pool if h['chaseType']==1]; back = [h for h in pool if h['chaseType']==2]
    target = next(r['CombatPower'] for r in frozen_rows(snapshot,'BigMapLevel') if r['Stage']==stage)
    template = read_json(next((source/'config/teams').glob('*.json')))
    signature = lambda us: tuple(sorted((u['unitId'],u['level'],u['star'],u['posRow'],u['posIndex']) for u in us))
    seen = {signature(read_json(p)['playerUnits']) for p in (source/'config/teams').glob('*.json')}
    teams = {}; metadata = []
    for index in range(50):
        rng = random.Random(SEED+stage*100+index)
        for attempt in range(10000):
            chosen = rng.sample(front,3)+rng.sample(back,3); ss=[rng.randint(1,5) for _ in chosen]
            if sum(cp(h['heroId'],1,s) for h,s in zip(chosen,ss))>target*1.03: continue
            total = lambda ls: sum(cp(h['heroId'],l,s) for h,l,s in zip(chosen,ls,ss))
            anchor = min(range(1,81), key=lambda l:abs(total([l]*6)-target))
            low, high = max(1,math.ceil(anchor*.8)), min(80,math.floor(anchor*1.2))
            levels = [rng.randint(low,high) for _ in chosen]
            for _ in range(480):
                current = abs(total(levels)-target); moves=[]
                for i in range(6):
                    for d in (-1,1):
                        if low<=levels[i]+d<=high:
                            c=levels.copy();c[i]+=d;moves.append((abs(total(c)-target),rng.random(),c))
                if not moves or min(moves)[0]>=current-1e-8: break
                levels=min(moves)[2]
            if abs(total(levels)-target)/target>.03: continue
            units=[dict(unitId=str(h['heroId']),posRow='Front' if i<3 else 'Mid',posIndex=i%3+1,
                        useTableProperty=True,level=l,star=s,equipSpecs='') for i,(h,l,s) in enumerate(zip(chosen,levels,ss))]
            if signature(units) in seen: continue
            seen.add(signature(units));break
        else: raise ValueError('Bounded roster generation exhausted')
        key=f'N{index+1:02d}'; teams[key]=dict(copy.deepcopy(template),name=f'heldout_{stage}_{key}',playerUnits=units)
        metadata.append(dict(teamId=key,targetPower=target,actualPower=total(levels),deviation=(total(levels)-target)/target,
                             anchorLevel=anchor,levelBounds=[low,high],units=units))
    return teams,metadata

def run():
    torch.set_num_threads(1)
    parent=Path(read_json(OUT/'original_100k_latest.json')['campaignPath'])
    trained={r['stageId']:Path(r['runPath']) for r in read_json(parent/'analysis/result.json')['stages']}
    limits={f'{s}.{label}':5000 for s in HISTORIES for label in ('best','final')};limits['total']=20000
    params=dict(stages=list(HISTORIES),teamsPerStage=50,seedsPerTeam=100,limits=limits,workers=1,retries=0,
                rosterSeed=SEED,options=OPTIONS,sourceCampaign=str(parent),deterministic=True,
                sampling='6 unique heroes, Camp 11-14, ChaseType 1 Front x3 / 2 Mid x3; uniform 1-5 stars conditioned on feasible power; anchor level +/-20%, power error <=3%; no equipment',
                environment='Frozen training tables and runtime; fps/healing/maxFrames inherited',
                launchCommand='out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Evaluate/evaluate_heldout_50x100.py')
    with Experiment('heldout_50x100_best_final',params) as exp:
        write_json(OUT/'heldout_50x100_latest.json',dict(path=str(exp.path)))
        shutil.copytree(parent/'config/runtime',exp.path/'config/runtime')
        runtime=exp.path/'config/runtime/P10Battle.Harness.dll'
        budget=RunBudget(exp.path/'config/budget.sqlite',limits); results=[]; allrows={}
        # Prepare every case before starting the first simulation.
        prepared={}
        for si,(stage,source) in enumerate(HISTORIES.items()):
            snapshot=exp.path/f'config/data_{stage}';shutil.copytree(source/'frozen/data',snapshot)
            teams,meta=make_teams(stage,snapshot,source)
            cases=[dict(caseId=f'{stage}_{key}_{i:03d}',teamId=key,seed=710000000+si*100000+j*100+i,
                        waveSeed=710000000+si*100000+j*100+i) for j,key in enumerate(teams) for i in range(100)]
            old={r['seed'] for r in read_json(source/'config/training_schedule.json')['episodes']+read_json(source/'config/evaluation_cases.json')}
            assert not old.intersection(c['seed'] for c in cases)
            schema=read_json(source/'config/schema.json');cfg=read_json(source/'config/experiment.json')
            encoder,_,contract=encoder_for(dict(obsVersion=schema['version'],representation=cfg['representation'],**OPTIONS),schema)
            hist=read_json(trained[stage]/'analysis/evaluations.json'); best=max(hist,key=lambda r:r['winRate'])['step']
            checkpoints={}
            for label,step in [('best',best),('final',100000)]:
                path=exp.path/f'config/models/{stage}_{label}.zip';path.parent.mkdir(exist_ok=True)
                shutil.copy2(trained[stage]/f'analysis/checkpoints/step_{step:05d}.zip',path)
                checkpoints[label]=dict(path=str(path),step=step,sha256=file_hash(path))
            write_json(exp.path/f'config/cases_{stage}.json',dict(teams=teams,teamMetadata=meta,cases=cases,models=checkpoints,contract=contract))
            write_json(exp.path/f'config/schema_{stage}.json',schema)
            prepared[stage]=(snapshot,teams,cases,encoder,checkpoints)
            print(f'PREPARED stage={stage} teams=50 cases=5000 maxPowerError={max(abs(m["deviation"]) for m in meta):.6f}',flush=True)
        for stage,(snapshot,teams,cases,encoder,checkpoints) in prepared.items():
            for label,checkpoint in checkpoints.items():
                bucket=f'{stage}.{label}';model=MaskablePPO.load(checkpoint['path'],device='cpu');rows=[]
                with BoundedBridge(runtime,snapshot,exp.path/f'logs/{bucket}',snapshot_schema=4,budget=budget,bucket=bucket,record_transport=True) as bridge:
                    encoder.validate_bridge(bridge);router=DecisionRouter(encoder)
                    for case in cases:
                        config=dict(copy.deepcopy(teams[case['teamId']]),seed=case['seed'],waveSeed=case['waveSeed'])
                        router.records.clear();message,obs=router.advance(bridge.reset(config,exp.path/f'raw/{bucket}/{case["caseId"]}',case['caseId'],artifacts='summary'),bridge)
                        actions=[]
                        while message['type']=='decision':
                            action,_=model.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool));actions.append(int(action))
                            message,obs=router.advance(bridge.step(int(action)),bridge)
                        assert not router.records
                        row=dict(**case,winFlag=win_flag(message),timeoutCountedAsFailure=allowed_timeout(message),actions=actions,summary=message['data']['summary'])
                        rows.append(row)
                        with (exp.path/f'analysis/{bucket}.ndjson').open('a',encoding='utf-8') as stream:stream.write(json.dumps(row,ensure_ascii=False)+'\n')
                        if len(rows)%100==0:
                            print(f'EVAL {bucket} {len(rows)}/5000 wins={sum(r["winFlag"] for r in rows)}',flush=True)
                            write_json(exp.path/'analysis/status.json',dict(bucket=bucket,completed=len(rows),counts=budget.counts(),time=now()))
                        if len(rows)%1000==0:exp.append(f'- {now()}：{bucket} {len(rows)}/5000。\n')
                result=dict(stage=stage,model=label,step=checkpoint['step'],episodes=len(rows),wins=sum(r['winFlag'] for r in rows),timeouts=sum(r['timeoutCountedAsFailure'] for r in rows))
                result['winRate']=result['wins']/len(rows);results.append(result);allrows[bucket]=rows
                write_json(exp.path/'analysis/results_partial.json',results)
        assert budget.counts()['total']==20000
        paired=[]
        for stage in HISTORIES:
            a,b=allrows[f'{stage}.best'],allrows[f'{stage}.final']
            assert [r['caseId'] for r in a]==[r['caseId'] for r in b]
            for key in prepared[stage][1]:
                x=[r for r in a if r['teamId']==key];y=[r for r in b if r['teamId']==key]
                paired.append(dict(stage=stage,teamId=key,bestWins=sum(r['winFlag'] for r in x),finalWins=sum(r['winFlag'] for r in y),
                                   bestOnly=sum(u['winFlag'] and not v['winFlag'] for u,v in zip(x,y)),finalOnly=sum(v['winFlag'] and not u['winFlag'] for u,v in zip(x,y))))
        write_json(exp.path/'analysis/result.json',dict(status='completed',results=results,pairedTeams=paired,counts=budget.counts()))
        lines=['# 新阵容独立评测：50 阵容 × 100 种子','', '每关 5000 个配对案例；两个模型共 20000 局。沿用冻结训练环境，确定性选择；模拟时限计未通过。','', '|关卡|模型|训练步数|通过局数|通过率|超时未通过|','|---|---|---:|---:|---:|---:|']
        for r in results:lines.append(f'|{r["stage"]}|{r["model"]}|{r["step"]}|{r["wins"]}/5000|{r["winRate"]:.2%}|{r["timeouts"]}|')
        (exp.path/'analysis/结果报告.md').write_text('\n'.join(lines),encoding='utf-8')
        print(json.dumps(results),flush=True)

if __name__=='__main__':run()
