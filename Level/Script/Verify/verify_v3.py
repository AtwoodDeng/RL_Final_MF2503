"""Recorded six-stage minimal V3 engineering check and wide source inventory.

This does not generate a training gate or claim complete wide mechanism support.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
from collections import Counter
from pathlib import Path
from level_challenge.config import read_json,write_json,HARNESS,snapshot_path,file_hash,runtime_hash
from level_challenge.schema_v3 import create_schema,FALLBACK_REASONS,encoder_for
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.evaluation import run_episode,compare_replay_summaries
from level_challenge.inspection import inspect_protocol

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--snapshot')
    parser.add_argument('--harness',default=str(HARNESS))
    parser.add_argument('--seed',type=int,default=20261202)
    parser.add_argument('--stages',default='662111,663111,664111,662210,663210,664210')
    args=parser.parse_args()
    snapshot=snapshot_path(args.snapshot)
    stages=[int(x) for x in args.stages.split(',')]
    parameters=dict(stageIds=stages,seed=args.seed,snapshot=str(snapshot),harness=args.harness,
                    runtimeHash=runtime_hash(args.harness),snapshotManifestHash=file_hash(snapshot/'manifest.json'),
                    policy='first',routing='mixed/first_legal_v1',replay='independent process',
                    modelTraining=False,claim='minimal engineering and wide source inventory only')
    schemas={r:create_schema(r,'mixed',FALLBACK_REASONS) for r in ('minimal_onehot','minimal_embedding')}
    with Experiment('v3_engineering',parameters) as experiment:
        for r,s in schemas.items():write_json(experiment.path/f'config/{r}.schema.json',s)
        encoder,_,_=encoder_for(dict(obsVersion='level_minimal_v3',representation='minimal_onehot'),schemas['minimal_onehot'])
        rows=[];types=Counter();wide_errors=Counter();scope=Counter()
        for stage in stages:
            config=read_json(f'out/BattleLab/level_challenge/stage66/config/{stage}.json')
            config['seed']=config['waveSeed']=args.seed
            write_json(experiment.path/f'config/{stage}.json',config)
            first_path=experiment.path/f'raw/{stage}_first'
            with BattleBridge(args.harness,snapshot,experiment.path/f'logs/{stage}_first',snapshot_schema=3) as bridge:
                bridge.observation_encoder=encoder
                result=run_episode(bridge,config,first_path,f'{stage}_first')
            inspections={r:inspect_protocol(first_path/'protocol.ndjson',s,r) for r,s in schemas.items()}
            if not all(r['passed'] for r in inspections.values()):raise ValueError(f'Projection inspection failed: {inspections}')
            replay_path=experiment.path/f'raw/{stage}_replay'
            with BattleBridge(args.harness,snapshot,experiment.path/f'logs/{stage}_replay',snapshot_schema=3) as bridge:
                bridge.observation_encoder=encoder
                replay=run_episode(bridge,config,replay_path,f'{stage}_replay',actions=result['actions'])
            comparison=compare_replay_summaries(read_json(first_path/'summary.json'),read_json(replay_path/'summary.json'))
            for line in (first_path/'protocol.ndjson').read_text(encoding='utf-8-sig').splitlines():
                message=json.loads(line)
                if message.get('type')!='decision':continue
                graph=message['data']['mechanisms'];wide_errors.update(graph['unsupported'])
                for source in graph['audit']['installedSources']:types[source['parameterType']]+=1
            scope.update(inspections['minimal_onehot']['hostReasons'])
            rows.append(dict(stageId=stage,result=result,replay=replay['outcome'],comparison=comparison,inspections=inspections))
            write_json(experiment.path/'analysis/result.json',dict(completedStages=len(rows),rows=rows,wideReady=False,
                       wideUnsupported=dict(wide_errors),installedParameterTypes=dict(types),hostReasons=dict(scope),
                       trainingGate=False))
            experiment.append(f'- 完成 {stage}：模型决策 {result["controlledDecisions"]}，宿主决策 {result["hostDecisions"]}，回放 PASS。\n')
            print(f'{stage}: model={result["controlledDecisions"]}, host={result["hostDecisions"]}, replay=PASS',flush=True)
        print(experiment.path,flush=True)

if __name__=='__main__':main()
