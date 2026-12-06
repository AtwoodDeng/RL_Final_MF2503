"""Bounded original PPO preparation checks. Never consumes held-out test cases."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import json
import random
import shutil
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from level_challenge.config import REPO,OUT,read_json,write_json,file_hash,digest
from level_challenge.records import now
from level_challenge.schema_minimal_events import create_schema
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.env import LevelEnv
from Train.train_reference_comparison import BoundedBridge,ComparisonReward,win_flag,allowed_timeout,validate_episode_return
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from Audit.audit_minimal_events import audit

ROOT=Path(read_json(OUT/'suite_original_preparation_latest.json')['path'])
STAGES=read_json(ROOT/'config/parameters.json')['stages']
RUNTIME=ROOT/'frozen/runtime/P10Battle.Harness.dll'
SNAPSHOT=ROOT/'frozen/data'
REWARD=read_json(REPO/'Research/Level/Script/configs/reward_original.json')


def note(text):
    with (OUT/'实验记录.md').open('a',encoding='utf-8') as stream:
        stream.write(f'- {now()} [{ROOT.name}]：{text}\n')


def budget():
    limits={'total':sum(103+102 for _ in STAGES)}
    for stage in STAGES:
        limits[f'{stage}.baseline']=100
        limits[f'{stage}.replay']=2
        limits[f'{stage}.smoke']=101
        limits[f'{stage}.inference']=2
    return RunBudget(ROOT/'config/preflight_budget.sqlite',limits)


def bridge(stage,kind,label):
    return BoundedBridge(RUNTIME,SNAPSHOT,ROOT/f'logs/{label}',timeout=120,snapshot_schema=4,
                         budget=budget(),bucket=f'{stage}.{kind}')


def encoder():
    schema=read_json(ROOT/'config/schema.json')
    return encoder_for(dict(obsVersion=schema['version'],representation=schema['representation'],
                           skillDamageInput=dict(enabled=False)),schema)[0]


def configuration(stage,index=1):
    return read_json(ROOT/f'config/stages/{stage}/train/Train{index:02d}.json')


def episode(b,enc,cfg,label,action_seed,model=None,actions=None):
    rng=random.Random(action_seed);used=[];observations=[];phases={};score=0.
    msg=b.reset(cfg,ROOT/f'raw/{label}',label,action_timeout=300)
    reward=ComparisonReward(REWARD);reward.reset(msg)
    while msg['type']=='decision':
        obs=enc.encode(msg['data']);observations.append(digest(msg['data']))
        phase=msg['data']['semantic']['eventPhase'];phases[phase]=phases.get(phase,0)+1
        legal=np.flatnonzero(obs['mask']).tolist()
        if actions is not None:action=actions[len(used)]
        elif model is not None:action=int(model.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))[0])
        else:action=rng.choice(legal)
        assert action in legal
        used.append(action);msg=b.step(action);score+=reward.step(msg)
    assert used, 'No controlled decision'
    if actions is not None:assert used==actions
    validate_episode_return(reward,score,msg)
    result=dict(config=cfg,actions=used,observations=observations,phases=phases,
                reward=score,win=win_flag(msg),timeout=allowed_timeout(msg),summary=msg['data']['summary'])
    write_json(ROOT/f'raw/{label}/verification.json',result)
    return result


def setup():
    note('准备验收：静态目录导出、原版V4编码；随机基准11关×50训练队×2种子=1100局；回放22局；每关100步PPO与加载推断，单关训练最多101次启动。并发上限4，测试阵容不运行。')
    for name in ['P10Battle.Core.dll','P10Framework.dll']:
        assert file_hash(RUNTIME.with_name(name))==file_hash(ROOT/'frozen/lib'/name)
    write_json(ROOT/'config/runtime_manifest.json',dict(files={p.name:file_hash(p) for p in RUNTIME.parent.iterdir() if p.is_file()},
               sources={p.name:file_hash(p) for p in (ROOT/'frozen/harness_source').glob('*.cs')},
               compatibilityPatch='Reject unused unseeded realRandom; calibrated Core unmodified'))
    from level_challenge.bridge import BattleBridge
    attempt=1+len(list((ROOT/'logs').glob('catalog*')))
    with BattleBridge(RUNTIME,SNAPSHOT,ROOT/f'logs/catalog_attempt{attempt}',timeout=120,snapshot_schema=4) as b:
        b.send({'type':'catalog'});msg=b.receive();assert msg['type']=='catalog'
    catalog=msg['data'];write_json(ROOT/'config/catalog.json',catalog)
    registry=audit(catalog,STAGES);write_json(ROOT/'config/registry.json',registry)
    schema=create_schema('minimal_events_embedding',registry);write_json(ROOT/'config/schema.json',schema)
    enc=encoder();write_json(ROOT/'analysis/observation.json',enc.describe())
    write_json(ROOT/'config/preflight_parameters.json',dict(stages=STAGES,baselinePerStage=100,smokeSteps=100,
               maxConcurrentBattles=4,automaticRetries=0,seedRole='preparation',testBattles=0,
               runtimeFiles=read_json(ROOT/'config/runtime_manifest.json')['files'],
               snapshotHash=read_json(SNAPSHOT/'manifest.json')['sha256'],schemaFingerprint=schema['fingerprint']))
    print('SETUP PASS',registry['capacities'],flush=True)


def baseline(stage):
    enc=encoder();seeds=read_json(ROOT/f'config/stages/{stage}/seeds.json')['preparation'][:2];rows=[]
    isolated_budget=RunBudget(ROOT/'config/isolated_baseline_budget.sqlite',
                             dict(total=1100,**{f'{s}.baseline':100 for s in STAGES}))
    with IsolatedBridge(BoundedBridge,RUNTIME,SNAPSHOT,ROOT/f'logs/isolated_baseline_{stage}',
                        timeout=120,snapshot_schema=4,budget=isolated_budget,bucket=f'{stage}.baseline') as b:
        enc.validate_bridge(b)
        for i in range(1,51):
            for j,seed in enumerate(seeds):
                cfg=configuration(stage,i);cfg.update(seed=seed,waveSeed=seed)
                label=f'isolated_baseline_{stage}_Train{i:02d}_S{j}'
                r=episode(b,enc,cfg,label,stage+i*101+j)
                rows.append(dict(teamId=f'Train{i:02d}',seed=seed,win=r['win'],timeout=r['timeout'],decisions=len(r['actions']),phases=r['phases']))
            if i%10==0:print(f'BASELINE {stage} {len(rows)}/100',flush=True)
    result=dict(stage=stage,episodes=len(rows),wins=sum(r['win'] for r in rows),
                winRate=sum(r['win'] for r in rows)/len(rows),timeouts=sum(r['timeout'] for r in rows),cases=rows)
    result['processIsolation']='fresh Core process per episode'
    write_json(ROOT/f'analysis/isolated_baseline_{stage}.json',result)
    note(f'随机基准{stage}完成：{result["wins"]}/100，超时{result["timeouts"]}；全部决策编码通过。')
    return result


def replay(stage):
    enc=encoder();cfg=configuration(stage);seed=read_json(ROOT/f'config/stages/{stage}/seeds.json')['preparation'][2]
    cfg.update(seed=seed,waveSeed=seed)
    existing=ROOT/f'raw/replay_{stage}_b/verification.json'
    if existing.exists():
        a=read_json(ROOT/f'raw/replay_{stage}_a/verification.json');z=read_json(existing)
    else:
        with bridge(stage,'replay',f'replay_{stage}_a') as b:a=episode(b,enc,cfg,f'replay_{stage}_a',stage)
        with bridge(stage,'replay',f'replay_{stage}_b') as b:z=episode(b,enc,cfg,f'replay_{stage}_b',stage,actions=a['actions'])
    def public_data(suffix):
        rows=[]
        for line in (ROOT/f'raw/replay_{stage}_{suffix}/protocol.ndjson').read_text(encoding='utf-8').splitlines():
            row=json.loads(line)
            if row['type']!='decision':continue
            data=row['data']
            # Distinct replay artifact names are echoed in ledger metadata only.
            if 'combatLedger' in data:
                ledger=data['combatLedger'];episode_id=ledger.pop('episodeId')
                assert episode_id==f'replay_{stage}_{suffix}'
                for fight in ledger['fights']:
                    assert fight['fightInstanceId'].startswith(episode_id+':fight:')
                    fight['fightInstanceId']=fight['fightInstanceId'][len(episode_id)+1:]
            rows.append(data)
        return rows
    keys=['completed','exitReason','timedOut','frames','winTeam','blocks']
    assert public_data('a')==public_data('b') and a['reward']==z['reward'] and a['actions']==z['actions']
    assert all(a['summary'].get(k)==z['summary'].get(k) for k in keys)
    write_json(ROOT/f'analysis/replay_{stage}.json',dict(passed=True,decisions=len(a['actions']),summaryFields=keys,
               excludedMetadata=['combatLedger.episodeId','fightInstanceId episode prefix','summary.realSeconds']))
    print(f'REPLAY {stage} PASS',flush=True)


def main():
    parser=argparse.ArgumentParser();parser.add_argument('mode',choices=['setup','baseline','replay'])
    parser.add_argument('--stage',type=int);args=parser.parse_args()
    if args.mode=='setup':setup();return
    selected=[args.stage] if args.stage else STAGES
    assert set(selected)<=set(STAGES)
    note(f'开始{args.mode}阶段，关卡{selected}；无自动重试。')
    if args.mode=='baseline':
        with ThreadPoolExecutor(max_workers=3) as pool:list(pool.map(baseline,selected))
    else:
        for stage in selected:globals()[args.mode](stage)


if __name__=='__main__':main()
