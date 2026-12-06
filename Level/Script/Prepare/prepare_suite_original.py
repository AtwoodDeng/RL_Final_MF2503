"""Freeze the deployed suite and prepare disjoint 50/50 original-PPO rosters."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import csv
import functools
import itertools
import math
import random
import shutil
import sys
from collections import Counter
from pathlib import Path
import numpy as np
from Evaluate.evaluate_heldout_50x100 import frozen_rows, team_power
from level_challenge.config import REPO, OUT, read_json, write_json, file_hash, digest
from level_challenge.records import Experiment, now

SOURCE = OUT/'results/_local/20261204_135537_suite_level70_80'
STAGES = [661301,662301,663301,664301,665301,667401,667501,667601,668401,668501,668601]
SEED = 2026120423


def stats(values):
    return dict(mean=float(np.mean(values)), min=float(min(values)), max=float(max(values)),
                quantiles=[float(v) for v in np.quantile(values,[0,.25,.5,.75,1])])


def prepare():
    params = dict(stages=STAGES,trainTeamsPerStage=50,testTeamsPerStage=50,
                  generatorSeed=SEED,levelBounds=[67,80],meanLevelBounds=[74,76],stars=[1,5],
                  heroIdBoundsExclusive=[1000000,1100000],camps=[11,12,13,14],
                  powerTolerance=.03,referenceTeams=str(SOURCE/'config/teams.json'),
                  preparationOnly=True,formalTrainingStarted=False,workers=1,retries=0,
                  splitPolicy='Disjoint unordered hero compositions within each stage; test battles reserved',
                  powerScope='Production attribute-power formula without equipment or account research',
                  launchCommand='Research/Level/Script/Prepare/prepare_suite_original.py')
    with Experiment('suite_original_50train_50test_prepare',params) as exp:
        root=exp.path
        write_json(OUT/'suite_original_preparation_latest.json',dict(path=str(root),status='preparing'))
        snapshot=root/'frozen/data';snapshot.mkdir(parents=True)
        layout=root/'frozen/layout_battlejd.json'
        shutil.copy2(REPO/'out/BattleLab/Data/layout_battlejd.json',layout)
        live=REPO/'Assets/GameRes/DataTables'
        hashes={p.name:file_hash(p) for p in live.glob('*.bytes')}
        for name in hashes:shutil.copy2(live/name,snapshot/name)
        assert hashes=={p.name:file_hash(p) for p in live.glob('*.bytes')}
        assert hashes=={p.name:file_hash(p) for p in snapshot.glob('*.bytes')}
        sys.path.insert(0,str(REPO/'Tools/BattleLab/tools'))
        import datatable
        files=datatable._hash_dir(snapshot)
        write_json(snapshot/'manifest.json',dict(schema=1,kind='battlelab-dt-mirror',version=exp.id,
                   sha256=datatable._aggregate(files),files=files,totalBytes=sum(r['size'] for r in files.values()),source=str(live)))
        fights={r['Id']:r for r in frozen_rows(snapshot,'P10BattleEventFight')}
        import struct
        for row in read_json(SOURCE/'analysis/all_coefficients.json'):
            actual=fights[row['eventId']]
            assert actual['MonsterLevel']==row['monsterLevel']
            for field,key in [('LifeCoef','lifeCoef'),('AttackCoef','attackCoef')]:
                assert actual[field]==struct.unpack('<f',struct.pack('<f',row[key]))[0]
        # Exact calibrated Core/Framework; build the interaction harness separately.
        libs=root/'frozen/lib';libs.mkdir()
        for name in ['P10Battle.Core.dll','P10Framework.dll']:
            shutil.copy2(SOURCE/'harness'/name,libs/name)
        shutil.copy2(SOURCE/'config/FsBossMadService.cs',libs/'FsBossMadService.cs')
        write_json(root/'config/data_runtime.json',dict(snapshot=str(snapshot),snapshotHash=datatable._aggregate(files),
                   calibratedLibraries={p.name:file_hash(p) for p in libs.glob('*.dll')},deployedFightRows=123))
        cached=functools.lru_cache(None)(lambda name:frozen_rows(snapshot,name))
        team_power._load_rows=cached
        table=team_power._Tables()
        lv={(r['Lv'],r['Qua']):r for r in table.lvup};stars={(r['StarLv'],r['Qua']):r for r in table.starup}
        table.lvup_value=lambda l,q,a:team_power._find(lv.get((l,q),{}).get('ExtraProperty'),a)
        table.starup_value=lambda s,q,a:team_power._find(stars.get((s,q),{}).get('ExtraProperty'),a)
        cp=functools.lru_cache(None)(lambda h,l,s:table.hero_cp(h,l,s,''))
        units={r['Key']:r for r in cached('P10BattleUnit')}
        pool=[dict(heroId=h,name=r['Name'],camp=r['Camp'],chaseType=units[str(h)]['ChaseType'])
              for h,r in sorted(table.heroes.items()) if 1000000<h<1100000 and str(h) in units
              and r['Camp'] in [11,12,13,14] and units[str(h)]['ChaseType'] in [1,2]
              and not units[str(h)]['Model'].lower().startswith('yellow_')]
        from level_challenge.schema_v3 import HEROES
        assert {str(r['heroId']) for r in pool}<=set(HEROES)
        # Research is deliberately excluded, even if a profile is later populated.
        write_json(root/'config/hero_pool.json',dict(pool=pool,researchIncluded=False,
                   researchProfiles={str(r['heroId']):table.heroes[r['heroId']].get('ResearchPowerProfile','') for r in pool},
                   formulaSourceHash=file_hash(REPO/'Tools/BattleLab/batch/level/team_power.py'),
                   gameFormulaHash=file_hash(REPO/'Assets/Scripts/Info/HeroInfos.cs')))
        front=[r for r in pool if r['chaseType']==1];back=[r for r in pool if r['chaseType']==2]
        assert math.comb(len(front),3)*math.comb(len(back),3)>=100
        refs=read_json(SOURCE/'config/teams.json')['teams']
        allmeta=[];reports=[]
        for stage in STAGES:
            original=[r for r in refs if r['stage']==stage]
            reference=[sum(cp(int(u['heroId']),u['level'],u['star']) for u in r['units']) for r in original]
            assert len(reference)==20
            targets=np.quantile(reference,np.linspace(0,1,50)).tolist()
            template=read_json(REPO/f'Research/Level/Script/configs/event_suite/stage_{stage}.json')
            template['layoutFile']=str(layout)
            for key in ['waveCoefOverrides','snapshot','dataSnapshot','harness']:
                template.pop(key,None)
            seen=set();stage_meta=[]
            for split in ['train','test']:
                rng=random.Random(SEED+stage*100+(1 if split=='test' else 0))
                order=list(enumerate(targets));rng.shuffle(order)
                for slot,target in order:
                    for attempt in range(100000):
                        selected=rng.sample(front,3)+rng.sample(back,3)
                        signature=tuple(sorted(h['heroId'] for h in selected))
                        if signature in seen:continue
                        levels=[min(80,max(67,round(rng.gauss(75,4)))) for _ in range(6)]
                        if not 74<=sum(levels)/6<=76:continue
                        ss=[rng.randint(1,5) for _ in range(6)]
                        power=sum(cp(h['heroId'],l,s) for h,l,s in zip(selected,levels,ss))
                        if abs(power/target-1)>.03:continue
                        break
                    else:raise RuntimeError(f'Cannot match {stage}/{split}/{slot}, target={target}')
                    seen.add(signature)
                    roster=[dict(unitId=str(h['heroId']),unitKind='hero',posRow='Front' if i<3 else 'Mid',
                                 posIndex=i%3+1,level=l,star=s,useTableProperty=True,equipSpecs='')
                            for i,(h,l,s) in enumerate(zip(selected,levels,ss))]
                    tid=f'{split.title()}{slot+1:02d}'
                    cfg=dict(copy.deepcopy(template),name=f'original_{stage}_{tid}',stageId=stage,playerUnits=roster)
                    write_json(root/f'config/stages/{stage}/{split}/{tid}.json',cfg)
                    metadata=dict(stage=stage,split=split,teamId=tid,heroIds=list(signature),
                                  targetPower=target,actualPower=power,powerDeviation=power/target-1,
                                  meanLevel=sum(levels)/6,minLevel=min(levels),maxLevel=max(levels),units=roster,
                                  attempts=attempt+1)
                    stage_meta.append(metadata)
            train=[r for r in stage_meta if r['split']=='train'];test=[r for r in stage_meta if r['split']=='test']
            trainstats=stats([r['actualPower'] for r in train]);teststats=stats([r['actualPower'] for r in test])
            mean_delta=abs(trainstats['mean']/teststats['mean']-1)
            quantile_delta=max(abs(a/b-1) for a,b in zip(trainstats['quantiles'],teststats['quantiles']))
            assert mean_delta<=.03 and quantile_delta<=.06
            reports.append(dict(stage=stage,reference=stats(reference),train=trainstats,test=teststats,
                                splitMeanRelativeDifference=mean_delta,splitQuantileMaxRelativeDifference=quantile_delta,
                                maxTargetDeviation=max(abs(r['powerDeviation']) for r in stage_meta),
                                uniqueCompositions=len(seen),passed=True))
            allmeta.extend(stage_meta)
            # Seeds reserved for each role; no final test seed is consumed in preparation.
            base=stage*1000
            seeds=dict(train=list(range(base+100000000,base+100002000)),
                       validation=list(range(base+200000000,base+200000100)),
                       test=list(range(base+300000000,base+300000100)),
                       preparation=list(range(base+400000000,base+400000020)))
            assert len(set(itertools.chain.from_iterable(seeds.values())))==sum(map(len,seeds.values()))
            write_json(root/f'config/stages/{stage}/seeds.json',seeds)
            original_cfg=read_json(REPO/'Research/Learn/Train/20261202_214927_简单版_664111_5000步/config/experiment.json')
            options=dict(skillDamageInput=dict(enabled=False,mode='strict'),
                         reward=read_json(REPO/'Research/Level/Script/configs/reward_original.json'))
            write_json(root/f'config/stages/{stage}/training.json',dict(stageId=stage,
                       representation='minimal_events_embedding',obsVersion='level_minimal_events_v4',options=options,
                       ppo=original_cfg['ppo'],snapshot=str(snapshot),harness=str(root/'frozen/runtime/P10Battle.Harness.dll'),
                       schema=str(root/'config/schema.json'),trainDirectory=str(root/f'config/stages/{stage}/train'),
                       testDirectory=str(root/f'config/stages/{stage}/test'),seeds=str(root/f'config/stages/{stage}/seeds.json'),
                       totalTimesteps=None,evaluationInterval=None,finalTestEpisodesPerTeam=None,
                       readyForLongTraining=False,engineeringOnly=True,
                       validation='train rosters with validation seeds; test rosters final evaluation only',
                       timeoutPolicy='legacy maxFrames/maxTicks-only timeout counts as R0 loss; other errors abort'))
            print(f'PREPARED {stage} 50+50, max target error {reports[-1]["maxTargetDeviation"]:.3%}',flush=True)
        write_json(root/'config/rosters.json',allmeta)
        write_json(root/'analysis/power_alignment.json',reports)
        with (root/'analysis/rosters.csv').open('w',encoding='utf-8-sig',newline='') as stream:
            keys=['stage','split','teamId','targetPower','actualPower','powerDeviation','meanLevel','minLevel','maxLevel','heroIds']
            writer=csv.DictWriter(stream,fieldnames=keys);writer.writeheader()
            writer.writerows({k:r[k] for k in keys} for r in allmeta)
        write_json(root/'analysis/distributions.json',{split:dict(
            heroCounts=dict(Counter(u['unitId'] for r in allmeta if r['split']==split for u in r['units'])),
            levelCounts=dict(Counter(u['level'] for r in allmeta if r['split']==split for u in r['units'])),
            starCounts=dict(Counter(u['star'] for r in allmeta if r['split']==split for u in r['units']))) for split in ['train','test']})
        write_json(root/'analysis/result.json',dict(status='DATA_AND_ROSTERS_READY',rosters=1100,
                   staticChecksPassed=True,runtimePreflight='pending',testBattlesRun=0,formalTrainingStarted=False))
        write_json(OUT/'suite_original_preparation_latest.json',dict(path=str(root),status='data_and_rosters_ready'))
        print(root,flush=True)


if __name__=='__main__':prepare()
