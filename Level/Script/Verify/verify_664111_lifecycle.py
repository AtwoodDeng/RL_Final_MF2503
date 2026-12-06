"""Replay the original timeout prefix against an explicitly selected isolated runtime."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
import os
import sys
from pathlib import Path
from level_challenge.config import REPO, read_json, write_json, file_hash
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--harness', type=Path, required=True)
    parser.add_argument('--purpose', default='664111_lifecycle_diagnostic')
    args = parser.parse_args()
    package = REPO/'Research/Learn/Train/20261202_214927_简单版_664111_5000步'
    old = REPO/'out/BattleLab/level_challenge/results/_local/20261202_215737_simple_664111_5000_09a807/raw/eval_00000/T13_0_202612200/protocol.ndjson'
    rows = [json.loads(x) for x in old.read_text(encoding='utf-8').splitlines()]
    decisions = [x for x in rows if x['type']=='decision']
    actions = [x['candidateIndex'] for x in rows if x['type']=='action']
    config = read_json(package/'config/teams/T13.json')
    config['seed'] = config['waveSeed'] = 202612200
    os.environ['P10_TRACE_LIFECYCLE'] = '1'
    params = dict(config=config, actions=actions, originalProtocol=str(old), originalSha256=file_hash(old),
                  harness=str(args.harness.resolve()), snapshot=str(package/'frozen/data'),
                  runtime={p.name:file_hash(p) for p in args.harness.parent.glob('*.dll')},
                  command=sys.argv, trace=True, policy='original prefix; stop at first new decision')
    with Experiment(args.purpose, params) as exp:
        with BattleBridge(args.harness.resolve(),package/'frozen/data',exp.path/'logs/replay',snapshot_schema=4) as bridge:
            msg = bridge.reset(config, exp.path/'raw/replay', 'diagnostic', action_timeout=300)
            for index, action in enumerate(actions):
                assert msg['type']=='decision', ('early terminal',index)
                assert msg['data']['candidateHash']==decisions[index]['data']['candidateHash'], ('candidate divergence',index)
                msg = bridge.step(action)
            write_json(exp.path/'analysis/result.json', msg)
        print(exp.path, flush=True)
        print(msg['type'], msg['data'].get('summary',{}).get('exitReason'), flush=True)

if __name__=='__main__': main()
