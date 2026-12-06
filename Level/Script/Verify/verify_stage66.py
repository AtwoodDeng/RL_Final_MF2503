"""Bounded full-episode acceptance suite; no learning-effectiveness claims or training gate bypass."""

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
from level_challenge.config import HARNESS,read_json,write_json,snapshot_path,file_hash,runtime_hash
from level_challenge.bridge import BattleBridge
from level_challenge.evaluation import run_episode,compare_replay_summaries
from level_challenge.observation_v2 import StructuredEncoder
from level_challenge.records import Experiment

def main():
    p=argparse.ArgumentParser();p.add_argument('--config',default='out/BattleLab/level_challenge/stage66/verification.json')
    p.add_argument('--snapshot');args=p.parse_args();spec=read_json(args.config)
    schema=read_json(spec['schema']);snapshot=snapshot_path(args.snapshot or spec.get('snapshot'))
    scope=read_json(spec['scope'])
    if scope['dataFingerprint'] != read_json(snapshot/'manifest.json')['sha256']: raise ValueError('Scope snapshot mismatch')
    encoders=[StructuredEncoder(schema,r) for r in ('A','B1')]
    configs=[read_json(path) for path in spec['configs']]
    parameters=dict(spec=spec,configs=configs,runtimeHash=runtime_hash(HARNESS),snapshot=str(snapshot),
        snapshotManifestHash=file_hash(snapshot/'manifest.json'),schemaFingerprint=schema['fingerprint'],workers=1,retries=0,
        episodes=sum(len(spec['seeds'])+len(spec.get('extraSeedsByStage',{}).get(str(c['stageId']),[])) for c in configs)*len(spec['policies']),
        scope='real Core engineering acceptance, not signal audit')
    with Experiment('stage66_acceptance',parameters) as exp:
        write_json(exp.path/'config/schema.json',schema);write_json(exp.path/'config/scope.json',scope)
        rows=[];errors=[];phases=Counter();effects=Counter();mining=0;directions=set();peak=Counter()
        for base in configs:
            for seed in spec['seeds']+spec.get('extraSeedsByStage',{}).get(str(base['stageId']),[]):
                for policy in spec['policies']:
                    cfg=copy.deepcopy(base);cfg['seed']=cfg['waveSeed']=seed
                    episode=f"s{cfg['stageId']}_{seed}_{policy}";out=exp.path/'raw'/episode
                    try:
                        with BattleBridge(HARNESS,snapshot,exp.path/'logs'/episode,snapshot_schema=2) as bridge:
                            row=run_episode(bridge,cfg,out,episode,policy=policy,policy_seed=seed)
                        rows.append(row)
                        for line in (out/'protocol.ndjson').read_text(encoding='utf-8').splitlines():
                            msg=json.loads(line)
                            if msg['type']!='decision':continue
                            data=msg['data'];s=data['semantic'];phases[s['eventPhase']]+=1
                            for enc in encoders:enc.encode(data)
                            peak['candidates']=max(peak['candidates'],len(s['candidates']))
                            peak['banked']=max(peak['banked'],len(s['banked']));peak['persistent']=max(peak['persistent'],len(s['persistent']))
                            for c in s['candidates']:
                                peak['effects']=max(peak['effects'],len(c['effects']))
                                if c['directionType']:directions.add(c['directionType'])
                                for e in c['effects']:effects[e['kind']]+=1
                        records=[json.loads(x)['record'] for x in (out/'decisions.ndjson').read_text(encoding='utf-8').splitlines()]
                        mining+=sum(r['policy']=='levelMiningRandom' for r in records)
                        if row['outcome'] not in ('win','loss'):raise ValueError(f"Incomplete episode: {row['outcome']}")
                        if not row['validation']['allActionsApplied']:raise ValueError('Unapplied action')
                        print(episode,row['outcome'],row['controlledDecisions'],flush=True)
                    except Exception as exc:
                        errors.append(dict(episode=episode,type=type(exc).__name__,error=str(exc)))
                        print(episode,'FAIL',str(exc),flush=True)
                    write_json(exp.path/'analysis/progress.json',dict(completed=len(rows),errors=errors))
        report=dict(passed=not errors and len(rows)==parameters['episodes'],episodes=rows,errors=errors,phases=dict(phases),
            effects=dict(effects),comboDirections=sorted(directions),miningHostSettlements=mining,peak=dict(peak),
            representations=[e.describe() for e in encoders],eventRows=scope['eventCounts'],
            claim='Scoped transport/observation acceptance. Sampled paths plus static catalog; not exhaustive branch settlement or learning efficacy.',
            trainingEligible=False)
        write_json(exp.path/'analysis/result.json',report)
        print(exp.path,flush=True)
        if errors:raise ValueError(f'{len(errors)} acceptance failures; see preserved result.json')

if __name__=='__main__':main()
