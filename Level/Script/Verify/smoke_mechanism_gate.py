"""End-to-end check of the wide-mechanism readiness gate on the six frozen stages.

Deliberately avoids the ML stack (gymnasium / stable-baselines3) so it can run anywhere the
harness runs: it drives the protocol directly and only reads mechanism conversion results.
The full `verify_mechanisms_v3.py` audit additionally exercises the minimal projection and
replay neutrality, which is a different question.

What it answers, per decision, and nothing more:
  * did the frozen contract load at all
  * did the graph come out Complete or Incomplete
  * if Incomplete, which blockers fired and how often
  * how much of the declared capacity was actually used

Usage
  python -B Research/Level/Script/Verify/smoke_mechanism_gate.py
  python -B Research/Level/Script/Verify/smoke_mechanism_gate.py --mechanism-schema none   # unfrozen fallback
  python -B Research/Level/Script/Verify/smoke_mechanism_gate.py --stages 662111
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
import os
from collections import Counter
from pathlib import Path

from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS, OUT, read_json, runtime_hash, snapshot_path, write_json
from level_challenge.evaluation import run_episode
from level_challenge.records import Experiment, now

SCRIPT_ROOT = Path(__file__).resolve().parents[1]
DEFAULT_SCHEMA = SCRIPT_ROOT / 'configs/mechanism_fields.json'
STAGES = [662111, 663111, 664111, 662210, 663210, 664210]


def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument('--stages', type=int, nargs='*', default=STAGES)
    parser.add_argument('--harness', type=Path, default=HARNESS)
    parser.add_argument('--mechanism-schema', default=str(DEFAULT_SCHEMA),
                        help="Frozen contract path, or 'none' to audit the unfrozen fallback")
    parser.add_argument('--seed', type=int, default=20261202)
    parser.add_argument('--policy', default='first')
    args = parser.parse_args(argv)

    strict = str(args.mechanism_schema).lower() != 'none'
    if strict:
        schema_path = Path(args.mechanism_schema).resolve()
        if not schema_path.is_file():
            raise SystemExit(f'missing frozen mechanism contract: {schema_path}')
        os.environ['P10_MECHANISM_SCHEMA'] = str(schema_path)
    else:
        schema_path = None
        os.environ['P10_MECHANISM_SCHEMA'] = 'none'

    harness = args.harness.resolve()
    snapshot = snapshot_path()
    params = dict(purpose='mechanism readiness gate smoke, no PPO training',
                  mechanismSchema=str(schema_path) if schema_path else None,
                  harness=str(harness), snapshot=str(snapshot), runtimeHash=runtime_hash(harness),
                  stages=list(args.stages), seed=args.seed, policy=args.policy,
                  launchCommand='python -B Research/Level/Script/Verify/smoke_mechanism_gate.py')
    with Experiment('mechanism_gate_smoke', params) as exp:
        print(f'EXPERIMENT {exp.path}', flush=True)
        rows = []
        for stage in args.stages:
            case = read_json(OUT / f'stage66/config/{stage}.json')
            case['seed'] = case['waveSeed'] = args.seed
            raw = exp.path / f'raw/{stage}'
            with BattleBridge(harness, snapshot, exp.path / f'logs/{stage}', snapshot_schema=3) as bridge:
                episode = run_episode(bridge, case, raw, str(stage), policy=args.policy)
            statuses, blockers, occupancy = Counter(), Counter(), []
            for line in (raw / 'protocol.ndjson').read_text(encoding='utf-8-sig').splitlines():
                message = json.loads(line)
                if message.get('type') != 'decision':
                    continue
                graph = message['data']['mechanisms']
                status = graph['status']
                if status not in ('Complete', 'Incomplete'):
                    raise SystemExit(f'unexpected mechanism status {status!r}')
                if status == 'Complete' and (not strict or graph['unsupported']):
                    raise SystemExit('Complete graph without a contract, or with diagnostics')
                if status == 'Incomplete' and not graph['unsupported']:
                    raise SystemExit('Incomplete graph that does not name its blockers')
                if status == 'Incomplete' and not strict and not any(
                        x.startswith('RegistryNotFrozen') for x in graph['unsupported']):
                    raise SystemExit('unfrozen mode must report RegistryNotFrozen')
                statuses[status] += 1
                blockers.update(x.split(':', 1)[0] for x in graph['unsupported'])
                occupancy.append(graph['audit']['conversion']['occupancy'])
            peak = {key: max((row[key] for row in occupancy), default=0) for key in ('nodes', 'edges', 'groups')}
            rows.append(dict(stageId=stage, outcome=episode['outcome'], decisions=len(occupancy),
                             statuses=dict(statuses), blockers=dict(blockers), peakOccupancy=peak))
            print(f'STAGE {stage}: decisions={len(occupancy)} statuses={dict(statuses)} peak={peak}', flush=True)
            write_json(exp.path / 'analysis/result.json',
                       dict(mechanismSchema=str(schema_path) if schema_path else None,
                            stages=rows, complete=sum(r['statuses'].get('Complete', 0) for r in rows),
                            incomplete=sum(r['statuses'].get('Incomplete', 0) for r in rows)))
        total = Counter()
        for row in rows:
            total.update(row['statuses'])
        exp.append(f'- {now()}：门禁冒烟完成，状态汇总{dict(total)}；冻结契约'
                   f'{"已加载" if strict else "未加载（none）"}。\n')
        print(f'SUMMARY statuses={dict(total)} contract={"frozen" if strict else "none"}', flush=True)
        print(exp.path, flush=True)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
