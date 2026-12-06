"""Real frozen-data conversion audit. Partial graphs never become training data."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path
from collections import Counter

from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS, OUT, file_hash, read_json, runtime_hash, snapshot_path, write_json
from level_challenge.evaluation import run_episode, compare_replay_summaries
from level_challenge.inspection import inspect_protocol
from level_challenge.records import Experiment, now
from level_challenge.schema_v3 import create_schema, encoder_for, FALLBACK_REASONS

SCRIPT_ROOT = Path(__file__).resolve().parents[1]
DEFAULT_MECHANISM_SCHEMA = SCRIPT_ROOT / 'configs/mechanism_fields.json'


def audit_mechanism_graph(graph, strict):
    """Readiness is asserted by the frozen contract, so the audit must not assume a status.

    strict (frozen contract loaded): Complete is allowed, but then the graph must carry no
    diagnostics and must fit declared capacities. Incomplete must name its blockers.
    unfrozen: every graph must be Incomplete and must say RegistryNotFrozen, which is exactly
    the behaviour the gate falls back to when no contract is available.
    """
    if graph['status'] not in ('Complete', 'Incomplete'):
        raise ValueError(f"unexpected mechanism status {graph['status']!r}")
    if graph['status'] == 'Complete':
        if not strict:
            raise ValueError('Complete graph without a frozen contract loaded')
        if graph['unsupported']:
            raise ValueError('Complete graph still carries unsupported diagnostics')
        return 'Complete'
    if not graph['unsupported']:
        raise ValueError('Incomplete graph must name its blockers in unsupported')
    if not strict and not any(row.startswith('RegistryNotFrozen') for row in graph['unsupported']):
        raise ValueError('Unfrozen mode must report RegistryNotFrozen')
    return 'Incomplete'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--catalog-only', action='store_true')
    parser.add_argument('--harness', type=Path, default=HARNESS,
                        help='Compiled Script harness; use an isolated build when another run holds the default DLL')
    parser.add_argument('--mechanism-schema', type=Path, default=DEFAULT_MECHANISM_SCHEMA,
                        help="Frozen mechanism contract passed to the harness; 'none' audits the unfrozen fallback")
    args = parser.parse_args()
    configured = str(args.mechanism_schema)
    strict_mechanisms = configured.lower() != 'none'
    if strict_mechanisms:
        if not Path(configured).is_file():
            raise SystemExit(f'missing frozen mechanism contract: {configured}')
        os.environ['P10_MECHANISM_SCHEMA'] = str(Path(configured).resolve())
        pending = Path(os.environ.get('P10_MECHANISM_PENDING') or
                       Path(configured).with_name('mechanism_pending.json')).resolve()
        if not pending.is_file():
            raise SystemExit(f'missing mechanism pending checks: {pending}')
        os.environ['P10_MECHANISM_PENDING'] = str(pending)
    else:
        os.environ['P10_MECHANISM_SCHEMA'] = 'none'
        pending = None
    harness = args.harness.resolve()
    snapshot = snapshot_path()
    stages = [662111, 663111, 664111, 662210, 663210, 664210]
    params = dict(purpose='real configuration conversion audit, no PPO training',
                  catalogOnly=args.catalog_only, stages=stages, seed=20261202,
                  runtimeHash=runtime_hash(harness), harness=str(harness), snapshot=str(snapshot),
                  snapshotManifestHash=file_hash(snapshot/'manifest.json'),
                  mechanismSchema=configured if strict_mechanisms else None,
                  mechanismSchemaFingerprint=file_hash(Path(configured)) if strict_mechanisms else None,
                  mechanismPending=str(pending) if pending else None,
                  mechanismPendingFingerprint=file_hash(pending) if pending else None,
                  policy='first', fallback='first_legal_v1', workers=1, retries=0,
                  observationNeutralityControl='snapshotSchema=2; same seed and actions; conversion disabled',
                  source='all loaded definitions (inventory superset), plus six real stages when enabled',
                  launchCommand=subprocess.list2cmdline([sys.executable, '-B', str(Path(__file__).resolve()), *sys.argv[1:]]))
    with Experiment('mechanism_conversion_audit', params) as exp:
        print(f'EXPERIMENT {exp.path}', flush=True)
        if strict_mechanisms:
            shutil.copy2(Path(configured), exp.path/'config/mechanism_fields.frozen.json')
            shutil.copy2(pending, exp.path/'config/mechanism_pending.frozen.json')
        with BattleBridge(harness, snapshot, exp.path/'logs/catalog', snapshot_schema=3) as bridge:
            bridge.send(dict(type='mechanism_catalog'))
            reply = bridge.receive()
            if reply['type'] != 'mechanism_catalog':
                raise ValueError('Unexpected audit response')
        inventory = reply['data']
        write_json(exp.path/'raw/catalog.json', inventory)
        write_json(exp.path/'config/mechanisms/mechanism_fields.observed.json', inventory['registry'])
        write_json(exp.path/'analysis/source_map.json', inventory['sourceMap'])
        diagnostics = Counter(row['code'] for row in inventory['diagnostics'])
        result = dict(status='partial_conversion_not_training_ready', trainingEligible=False,
                      inventoryRoots=len(inventory['roots']), nodes=len(inventory['nodes']),
                      edges=len(inventory['edges']), diagnostics=dict(diagnostics),
                      mechanismSchema=params['mechanismSchema'],
                      mechanismSchemaFingerprint=params['mechanismSchemaFingerprint'],
                      inventoryScope=inventory['scope'], pending=inventory['pending'], stages=[])
        write_json(exp.path/'analysis/result.json', result)
        print(f'INVENTORY roots={result["inventoryRoots"]} nodes={result["nodes"]} issues={dict(diagnostics)}', flush=True)
        if args.catalog_only:
            exp.append(f'- {now()}：静态目录审计完成；{result["inventoryRoots"]}个根，仍有缺口；未运行关卡/训练。\n')
            return
        schema = create_schema('minimal_onehot', 'mixed', FALLBACK_REASONS)
        encoder, _, _ = encoder_for(dict(obsVersion=schema['version'], representation=schema['representation']), schema)
        write_json(exp.path/'config/minimal.schema.json', schema)
        for stage in stages:
            case = read_json(OUT/f'stage66/config/{stage}.json')
            case['seed'] = case['waveSeed'] = params['seed']
            write_json(exp.path/f'config/stage_{stage}.json', case)
            before = exp.path/f'raw/{stage}_first'
            with BattleBridge(harness, snapshot, exp.path/f'logs/{stage}_first', snapshot_schema=3) as bridge:
                bridge.observation_encoder = encoder
                episode = run_episode(bridge, case, before, f'{stage}_first')
            inspection = inspect_protocol(before/'protocol.ndjson', schema, 'minimal_onehot')
            if not inspection['passed']:
                raise ValueError(inspection)
            occupancy = []
            issues = Counter()
            phases = Counter()
            statuses = Counter()
            gates = Counter()
            for line in (before/'protocol.ndjson').read_text(encoding='utf-8-sig').splitlines():
                msg = json.loads(line)
                if msg.get('type') != 'decision':
                    continue
                graph = msg['data']['mechanisms']
                statuses[audit_mechanism_graph(graph, strict_mechanisms)] += 1
                conversion = graph['audit']['conversion']
                gates[str(conversion.get('gate', 'unfrozen'))] += 1
                occupancy.append(conversion['occupancy'])
                phases[msg['data']['semantic']['eventPhase']] += 1
                issues.update(row['code'] for row in conversion['diagnostics'])
                for edge in graph['edges']:
                    assert 0 <= edge['source'] < len(graph['nodes']) and 0 <= edge['target'] < len(graph['nodes'])
            replay = exp.path/f'raw/{stage}_replay'
            with BattleBridge(harness, snapshot, exp.path/f'logs/{stage}_replay', snapshot_schema=3) as bridge:
                bridge.observation_encoder = encoder
                run_episode(bridge, case, replay, f'{stage}_replay', actions=episode['actions'])
            comparison = compare_replay_summaries(read_json(before/'summary.json'), read_json(replay/'summary.json'))
            # Schema 2 uses the same gameplay/session but skips the V3 mechanism
            # builder. Identical actions, candidate hashes and final summaries
            # check that observation does not consume RNG or advance counters.
            control = exp.path/f'raw/{stage}_without_mechanisms'
            with BattleBridge(harness, snapshot, exp.path/f'logs/{stage}_without_mechanisms', snapshot_schema=2) as bridge:
                run_episode(bridge, case, control, f'{stage}_without_mechanisms', actions=episode['actions'])
            neutrality = compare_replay_summaries(read_json(before/'summary.json'), read_json(control/'summary.json'))
            row = dict(stageId=stage, outcome=episode['outcome'], decisions=len(occupancy),
                       phases=dict(phases), diagnostics=dict(issues), statuses=dict(statuses),
                       gates=dict(gates), replay=comparison,
                       observationNeutrality=neutrality, occupancy=occupancy, minimalProjectionPass=True)
            result['stages'].append(row)
            write_json(exp.path/'analysis/result.json', result)
            exp.append(f'- {now()}：{stage} 转换快照{len(occupancy)}个，状态{dict(statuses)}；极简投影和独立回放PASS。\n')
            print(f'STAGE {stage}: snapshots={len(occupancy)}, statuses={dict(statuses)}, replay=PASS, issues={dict(issues)}', flush=True)
        print(exp.path, flush=True)


if __name__ == '__main__':
    main()
