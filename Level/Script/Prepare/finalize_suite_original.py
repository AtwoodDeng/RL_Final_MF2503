"""Audit and publish a prepared package only after all eleven preflights pass."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import json
import importlib.metadata
import math
import shutil
import sys
from collections import Counter
from pathlib import Path
from level_challenge.config import REPO,OUT,read_json,write_json,file_hash
from level_challenge.records import now

root=Path(read_json(OUT/'suite_original_preparation_latest.json')['path'])
stages=read_json(root/'config/parameters.json')['stages']
metadata=read_json(root/'config/rosters.json');pool={str(r['heroId']):r for r in read_json(root/'config/hero_pool.json')['pool']}
assert len(metadata)==1100
report=[];total_starts=0
layout=root/'frozen/layout_battlejd.json'
shutil.copy2(REPO/'out/BattleLab/Data/layout_battlejd.json',layout)
source_layout_hash=file_hash(layout)
catalog=read_json(root/'config/catalog.json')
scope=[r for r in catalog['stages'] if r['stageId'] in stages]
assert len(scope)==11 and all(not r['warnings'] for r in scope)
current_coefficients=read_json(OUT/'results/_local/20261204_135537_suite_level70_80/analysis/all_coefficients.json')
fight_rows={f['id']:f for s in scope for w in s['waves'] for c in w['choices'] for f in c['fights']}
assert len(fight_rows)==123
import struct
for row in current_coefficients:
    f=fight_rows[row['eventId']]
    assert f['monsterLevel']==row['monsterLevel']
    for key in ['lifeCoef','attackCoef']:
        assert abs(f[key]-struct.unpack('<f',struct.pack('<f',row[key]))[0])<1e-5
for stage in stages:
    seen=set();baseline=read_json(root/f'analysis/isolated_baseline_{stage}.json')
    replay=read_json(root/f'analysis/replay_{stage}.json');smoke=read_json(root/f'analysis/smoke_{stage}.json')
    actual=read_json(Path(smoke['runPath'])/'config/parameters.json')
    assert actual['processIsolation']=='fresh Core process for every episode'
    assert baseline['episodes']==100 and replay['passed'] and smoke['passed'] and smoke['steps']==200 and smoke['replayCount']==1
    assert smoke['testCasesUsed']==0
    for split in ['train','test']:
        paths=sorted((root/f'config/stages/{stage}/{split}').glob('*.json'));assert len(paths)==50
        seeds=read_json(root/f'config/stages/{stage}/seeds.json')
        for i,path in enumerate(paths):
            cfg=read_json(path);us=cfg['playerUnits'];signature=tuple(sorted(u['unitId'] for u in us))
            assert len(us)==len(set(signature))==6 and signature not in seen;seen.add(signature)
            assert cfg['stageId']==stage and not cfg.get('waveCoefOverrides')
            assert file_hash(REPO/cfg['layoutFile'])==source_layout_hash if not Path(cfg['layoutFile']).is_absolute() else file_hash(cfg['layoutFile'])==source_layout_hash
            for index,u in enumerate(us):
                assert u['unitId'] in pool and u['equipSpecs']=='' and u['useTableProperty']
                assert 67<=u['level']<=80 and 1<=u['star']<=5
                expected=1 if index<3 else 2
                assert pool[u['unitId']]['chaseType']==expected
                assert u['posRow']==('Front' if expected==1 else 'Mid') and u['posIndex']==index%3+1
            levels=[u['level'] for u in us]
            assert 74<=sum(levels)/6<=76 and max(levels)/min(levels)<=1.2
            cfg['layoutFile']=str(layout);cfg['seed']=cfg['waveSeed']=seeds[split][i]
            write_json(path,cfg)
    sets=[set(values) for values in seeds.values()]
    assert sum(map(len,sets))==len(set.union(*sets))
    meta=[r for r in metadata if r['stage']==stage]
    assert len(meta)==100 and max(abs(r['powerDeviation']) for r in meta)<=.03
    cfgpath=root/f'config/stages/{stage}/training.json';cfg=read_json(cfgpath)
    cfg.update(engineeringPreflightPassed=True,readyForConfiguredOriginalExperiment=True,
               processIsolation='fresh Core process per episode',trainingEligible=False,
               runner=str(REPO/'Research/Level/Script/Train/train_suite_original.py'))
    write_json(cfgpath,cfg)
    total_starts+=smoke['budgetCounts']['total']
    report.append(dict(stage=stage,baselineWins=baseline['wins'],baselineEpisodes=100,
                       baselineTimeouts=baseline['timeouts'],smokeSteps=200,smokeStarts=smoke['budgetCounts']['total'],
                       smokeRun=smoke['runPath'],replayPassed=True))
assert file_hash(REPO/'out/BattleLab/Data/layout_battlejd.json')==source_layout_hash
script_root = REPO/'Research/Level/Script'
# Freeze the classified implementations, including cross-category imports.
# Explicit source directories avoid caches, generated C# build files and test artifacts.
source_paths = [path for folder in ('', 'level_challenge', 'offpolicy', 'Train', 'Prepare', 'Audit',
                                    'Evaluate', 'Verify', 'Calibration', 'Report')
                for path in sorted((script_root/folder).glob('*.py'))]
source_paths += [script_root/'configs/script_layout.json']
source_paths += [REPO/'Tools/BattleLab/batch/level/team_power.py',REPO/'Assets/Scripts/Info/HeroInfos.cs',
                 REPO/'Research/PVP/Script/requirements.lock.txt']
source_paths = list(dict.fromkeys(source_paths))
source_hashes={p.relative_to(REPO).as_posix():file_hash(p) for p in source_paths}
for path in source_paths:
    dst=root/'frozen/python_source'/path.relative_to(REPO);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,dst)
files={p.relative_to(root).as_posix():file_hash(p) for folder in ['frozen/data','frozen/runtime','config/stages']
       for p in (root/folder).rglob('*') if p.is_file()}
write_json(root/'config/python_environment.json',dict(python=sys.version,executable=sys.executable,
           packages={name:importlib.metadata.version(name) for name in ['torch','numpy','gymnasium','stable-baselines3','sb3-contrib']}))
for p in [layout,root/'config/schema.json',root/'config/registry.json',root/'config/rosters.json',root/'config/python_environment.json',root/'config/dotnet_runtimes.txt']:
    files[p.relative_to(root).as_posix()]=file_hash(p)
write_json(root/'config/prepared_manifest.json',dict(engineeringPreflightPassed=True,preparedAt=now(),files=files,
           sourceFiles=source_hashes,rosters=1100,trainTeams=550,testTeams=550,testBattles=0,
           formalTrainingStarted=False,trainingEligible=False,
           pendingLongRunSettings=['totalTimesteps','evaluationInterval','maxTrainStarts','validationSeedCount','finalTestEpisodesPerTeam']))
summary=dict(status='PREPARATION_COMPLETE',engineeringPreflightPassed=True,stages=report,trainTeams=550,testTeams=550,
             baselineEpisodes=1100,baselineTimeouts=sum(r['baselineTimeouts'] for r in report),
             deterministicReplayEpisodes=22,smokeSteps=2200,acceptedSmokeStarts=total_starts,
             testBattles=0,formalTrainingStarted=False,trainingEligible=False,
             limitations=['Original V4 does not explicitly encode current HP, stars, full build or total wave progress',
                          'Held-out teams have no outcomes and were not used to select models',
                          '667601 retained calibration exception remains',
                          'Legacy simulator-limit timeouts count as losses; other technical errors abort',
                          'Earlier shared-process baseline superseded; its raw records retained',
                          'Training readiness is original engineering workflow, not a fabricated full semantic gate'])
write_json(root/'analysis/result.json',summary)
align={r['stage']:r for r in read_json(root/'analysis/power_alignment.json')}
lines=['# 11关原始PPO准备完成','',f'完成时间：{now()}。正式长训练未启动。',
       '', '每关50个训练阵容、50个最终测试阵容，共1100份配置；同关100个六英雄组合互不重复。测试集未运行。',
       '等级67–80、均值74–76、最高/最低≤1.2；独立抽样1–5星，3前3后，无装备。英雄池为1011001–1011007、1012001–1012003、1013001–1013002（阵营11–14）。',
       '战力采用无装备、无账号研究加成的生产属性战力公式复刻，并以新版数据重算的原20队为参考分布；每队目标偏差≤3%。筛选后星级不保证严格均匀。',
       '', '## 冻结与算法',
       '新版123条战斗等级、生命和攻击系数已逐条核对；全部依赖bytes、交互程序、标定Core及布局文件已冻结。',
       '原版V4 Embedding网络、R0终局奖励；技能收益输入关闭、逐战奖励关闭。原版每100步更新，其他PPO参数沿用。',
       '每局独立Core进程；短训验证了200步、两次更新、中途评估后确定性恢复、保存加载和独立进程推断。',
       '', '|关卡|训练/测试队|组均战力差|目标战力最大偏差|随机通过/100|超时|短训/回放|',
       '|---|---|---:|---:|---:|---:|---|']
for r in report:
    a=align[r['stage']]
    lines.append(f'|{r["stage"]}|50/50|{a["splitMeanRelativeDifference"]:.2%}|{a["maxTargetDeviation"]:.2%}|{r["baselineWins"]}|{r["baselineTimeouts"]}|通过|')
lines += ['', '随机基准仅用于训练侧准备检查，每队2个种子；100局估计不代表正式测试成绩，也不能直接与旧20队标定通过率比较。',
          '', '## 入口与验收边界',
          '[训练/测试阵容及战力CSV](rosters.csv) · [战力分布核验](power_alignment.json) · [最终清单](../config/prepared_manifest.json)',
          '[各关配置](../config/stages/) · [原始验收数据](../raw/) · [验收汇总](result.json)',
          '正式运行入口：Research/Level/Script/Train/train_suite_original.py；需显式指定 package、stage、steps、eval-every、max-train-starts、validation-seeds。支持dry-run。',
          '训练中验证使用训练阵容和独立validation种子；最终50队test保留到最终评测。最终测试局数仍待指定。',
          '本包通过此前原始版实验入口的工程准备验收；通用训练器的全语义准入状态未改动。原版观测仍不显式包含当前HP、星级、完整构筑和总波进度。',
          '', '## 问题与保留证据',
          '目录导出已修正64位事件ID的32位别名误报；不修改战斗配置。',
          '早期同进程多局复用导致662301中途恢复的HP/战斗帧数不一致；已改为每局独立进程。旧1100局基准与失败短训保留，最终基准使用isolated_baseline文件。',
          '667601沿用用户已接受的17%候选及其局部精英下降偏差；本轮未重新调整关卡参数。']
(root/'analysis/准备报告.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
write_json(OUT/'suite_original_preparation_latest.json',dict(path=str(root),status='preparation_complete',report=str(root/'analysis/准备报告.md')))
with (OUT/'实验记录.md').open('a',encoding='utf-8') as stream:
    stream.write(f'- {now()} [{root.name}]：准备完成；11关各50训练+50测试，1100份配置静态校验通过；独立进程随机基准1100局、22局回放、每关200步及中途恢复/保存加载/独立推断通过。最终测试0局、正式长训练未启动。全部输入及源码指纹见config/prepared_manifest.json，报告analysis/准备报告.md。\n')
print(root/'analysis/准备报告.md')
