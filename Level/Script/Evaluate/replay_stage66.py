"""Cross-process replay of a recorded stage66 acceptance run, pinned to its original data snapshot."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
from pathlib import Path
from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS,read_json,write_json,runtime_hash
from level_challenge.records import Experiment
from level_challenge.evaluation import run_episode,compare_replay_summaries,replay_snapshot

def decisions(path):
    return [replay_snapshot(m['data']) for m in (json.loads(l) for l in path.read_text(encoding='utf-8').splitlines()) if m['type']=='decision']

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--run',required=True)
    parser.add_argument('--fresh',action='store_true',help='Record a new baseline with the current runtime before replaying each stage')
    args=parser.parse_args()
    source=Path(args.run);params=read_json(source/'config/parameters.json');snapshot=Path(params['snapshot'])
    traces=sorted(source.glob('raw/*_12345_first/trace.json'))
    if len(traces)!=6:raise ValueError('Expected all six source stages')
    with Experiment('stage66_replay',dict(source=str(source),snapshot=str(snapshot),runtimeHash=runtime_hash(HARNESS),
            originalRuntimeHash=params['runtimeHash'],freshBaseline=args.fresh,episodes=12 if args.fresh else 6,retries=0,workers=1)) as exp:
        results=[]
        for trace in traces:
            old=read_json(trace);cfg=old['config'];label=f"s{cfg['stageId']}";out=exp.path/'raw'/label
            baseline=trace.parent
            if args.fresh:
                baseline=exp.path/'raw'/(label+'_baseline')
                with BattleBridge(HARNESS,snapshot,exp.path/'logs'/(label+'_baseline'),snapshot_schema=2) as bridge:
                    recorded=run_episode(bridge,cfg,baseline,label+'_baseline')
                old=dict(result=recorded)
            with BattleBridge(HARNESS,snapshot,exp.path/'logs'/label,snapshot_schema=2) as bridge:
                result=run_episode(bridge,cfg,out,label,actions=old['result']['actions'])
            comparison=compare_replay_summaries(read_json(baseline/'summary.json'),read_json(out/'summary.json'))
            if decisions(baseline/'protocol.ndjson')!=decisions(out/'protocol.ndjson'):raise ValueError('Decision replay mismatch')
            results.append(dict(stage=cfg['stageId'],decisionSnapshotsExact=True,summary=comparison))
            print(label,'PASS',flush=True)
        write_json(exp.path/'analysis/result.json',dict(passed=True,results=results));print(exp.path)

if __name__=='__main__':main()
