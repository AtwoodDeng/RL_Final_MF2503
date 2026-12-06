"""Recorded V4 live coverage and independent-process deterministic replay."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import json
from collections import Counter
import numpy as np
from level_challenge.config import read_json,write_json,HARNESS,snapshot_path,file_hash,runtime_hash
from level_challenge.schema_minimal_events import create_schema,encoder_for,REPRESENTATIONS
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.evaluation import run_episode,compare_replay_summaries,replay_snapshot


def decisions(path):
    return [replay_snapshot(m['data']) for line in path.read_text(encoding='utf-8-sig').splitlines()
            if (m:=json.loads(line)).get('type')=='decision']


def coverage(data,encoders):
    phases={};collisions=[]
    for index,d in enumerate(data):
        observations=[e.encode(d) for e in encoders]
        if any(not e.space.contains(o) for e,o in zip(encoders,observations)):raise ValueError('Observation shape mismatch')
        o=observations[0];legal=[i for i,m in enumerate(d['mask']) if m]
        # The effect encoder is a set pool: ordering alone cannot distinguish choices.
        signatures=[(o['candidates'][i].tobytes(),tuple(sorted(row.tobytes() for row in o['effects'][i] if row[0]))) for i in legal]
        unique=len(set(signatures));phase=d['semantic']['eventPhase'];c=phases.setdefault(phase,Counter())
        c['decisions']+=1;c['multiLegal']+=len(legal)>1;c['distinguishable']+=unique>1
        c['omittedMechanismDecisions']+=any(e['kind']=='SkillTemplate' for candidate in d['semantic']['candidates'] for e in candidate['effects'])
        if len(legal)>1 and unique==1:
            c['allSameEncoding']+=1;collisions.append(dict(index=index,phase=phase,
                kinds=[[e['kind'] for e in candidate['effects']] for candidate in d['semantic']['candidates']]))
            if phase=='ComboDirection':raise ValueError('Indistinguishable Combo direction')
    return dict(phases={k:dict(v) for k,v in phases.items()},collisions=collisions)


def main():
    p=argparse.ArgumentParser();p.add_argument('--snapshot',required=True)
    p.add_argument('--seeds',default='20261203,20261204');p.add_argument('--policies',default='first,continueScout,random')
    p.add_argument('--stages',default='662111,663111,664111,662210,663210,664210');a=p.parse_args()
    snapshot=snapshot_path(a.snapshot);schemas=[create_schema(r) for r in REPRESENTATIONS]
    if schemas[0]['registry']['dataFingerprint']!=read_json(snapshot/'manifest.json')['sha256']:raise ValueError('Registry/data mismatch')
    encoders=[encoder_for(dict(obsVersion=s['version'],representation=s['representation']),s)[0] for s in schemas]
    seeds=[int(x) for x in a.seeds.split(',')];policies=a.policies.split(',');stages=[int(x) for x in a.stages.split(',')]
    parameters=dict(stageIds=stages,seeds=seeds,policies=policies,policySeed='same as game seed',workers=1,retries=0,
                    snapshot=str(snapshot),runtimeHash=runtime_hash(HARNESS),snapshotManifestHash=file_hash(snapshot/'manifest.json'),
                    replay='each episode in independent process',engineeringOnly=True,trainingEligible=False)
    with Experiment('minimal_events_v4_verify',parameters) as exp:
        for s in schemas:write_json(exp.path/f'config/{s["representation"]}.schema.json',s)
        rows=[]
        for stage in stages:
            for seed in seeds:
                for policy in policies:
                    cfg=read_json(f'out/BattleLab/level_challenge/stage66/config/{stage}.json');cfg['seed']=cfg['waveSeed']=seed
                    name=f'{stage}_{seed}_{policy}';write_json(exp.path/f'config/{name}.json',cfg)
                    path=exp.path/f'raw/{name}'
                    with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{name}',snapshot_schema=4) as b:
                        b.observation_encoder=encoders[0];result=run_episode(b,cfg,path,name,policy,seed)
                    if result['hostDecisions'] or result['outcome'] not in ('win','loss'):raise ValueError('Incomplete strict episode')
                    original=decisions(path/'protocol.ndjson');stats=coverage(original,encoders)
                    replay_path=exp.path/f'raw/{name}_replay'
                    with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{name}_replay',snapshot_schema=4) as b:
                        b.observation_encoder=encoders[0]
                        run_episode(b,cfg,replay_path,name+'_replay',policy,seed,actions=result['actions'])
                    compare_replay_summaries(read_json(path/'summary.json'),read_json(replay_path/'summary.json'))
                    if original!=decisions(replay_path/'protocol.ndjson'):raise ValueError('Public snapshot replay mismatch')
                    rows.append(dict(stageId=stage,seed=seed,policy=policy,outcome=result['outcome'],
                                     modelDecisions=result['controlledDecisions'],hostDecisions=0,replay='PASS',**stats))
                    write_json(exp.path/'analysis/result.json',dict(engineeringOnly=True,trainingEligible=False,
                               episodes=len(rows),replays=len(rows),rows=rows,dimensions=[e.describe() for e in encoders]))
            print(f'{stage} completed',flush=True)
        print(exp.path,flush=True)

if __name__=='__main__':main()
