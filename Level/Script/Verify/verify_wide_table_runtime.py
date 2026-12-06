"""W01: reconcile prepared source expectations with loaded runtime rows and Core DTOs."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import shutil
import subprocess
import sys
from pathlib import Path

from level_challenge.bridge import BattleBridge
from level_challenge.config import HARNESS, read_json, write_json, file_hash, runtime_hash, snapshot_path
from level_challenge.records import Experiment, now


def compare(plan, probe):
    if probe.get('version') != 'wide_table_runtime_probe_v1':
        raise ValueError('Unsupported runtime probe version')
    probe_names = {'T01': 'baseball', 'T02': 'wither', 'T03': 'blue'}
    items = plan['items']
    if len(items) != len(probe_names) or {item['id'] for item in items} != set(probe_names):
        raise ValueError('Table plan must contain exactly one each of T01, T02 and T03')
    rows = []
    for item in items:
        name = probe_names[item['id']]
        loaded = probe[name]
        expected = item['expectedValue']
        passed = (loaded['rowCount'] == 1 and loaded['key'] == item['key']
                  and loaded['id'] == item['rowId'] and loaded['tableValue'] == expected
                  and loaded['coreValue'] == expected)
        if name == 'wither':
            passed = passed and loaded['isBad']
        if name == 'blue':
            passed = passed and probe['parameter1024'] == 'TargetBadEffectKindCountGE2'
        rows.append(dict(id=item['id'], table=item['workbook'], sheet=item['sheet'], key=item['key'],
                         rowId=item['rowId'], field=item['field'], sourceValue=item['observedSourceValue'],
                         expectedValue=expected, runtimeValue=loaded['tableValue'], coreValue=loaded['coreValue'],
                         status='PASS' if passed else 'MISMATCH', evidencePath='raw/runtime_probe.json'))
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--harness', type=Path, default=HARNESS)
    parser.add_argument('--snapshot', type=Path)
    parser.add_argument('--plan', type=Path, default=Path(__file__).parents[1]/'configs/wide_664111_preparation/table_plan.json')
    args = parser.parse_args()
    plan_path = args.plan.resolve()
    plan = read_json(plan_path)
    manifest_path = plan_path.parent/plan['sourceManifest']
    source_manifest = read_json(manifest_path)
    harness, snapshot = args.harness.resolve(), snapshot_path(args.snapshot)
    parameters = dict(purpose='loaded-table reconciliation, no battles or PPO', harness=str(harness),
                      runtimeHash=runtime_hash(harness), snapshot=str(snapshot),
                      snapshotManifestHash=file_hash(snapshot/'manifest.json'), plan=str(plan_path),
                      planSha256=file_hash(plan_path), sourceManifestSha256=file_hash(manifest_path),
                      workers=1, retries=0,
                      launchCommand=subprocess.list2cmdline([sys.executable, '-B', str(Path(__file__).resolve()), *sys.argv[1:]]))
    with Experiment('wide_table_reconciliation', parameters) as exp:
        print(exp.path, flush=True)
        shutil.copy2(plan_path, exp.path/'config/table_plan.json')
        shutil.copy2(manifest_path, exp.path/'config/source_manifest.json')
        for row in source_manifest['workbooks']:
            if file_hash(Path(row['path'])) != row['sha256']:
                raise ValueError('Source workbook changed since preparation: '+row['path'])
        for row in source_manifest['evidence']:
            source = manifest_path.parent/row['path']
            if file_hash(source) != row['sha256']:
                raise ValueError('Source inspection evidence changed: '+str(source))
            shutil.copy2(source, exp.path/'config'/source.name)
        with BattleBridge(harness, snapshot, exp.path/'logs/probe', snapshot_schema=3) as bridge:
            bridge.send(dict(type='wide_table_probe'))
            response = bridge.receive()
            write_json(exp.path/'raw/runtime_probe.json', response)
            if response['type'] != 'wide_table_probe':
                raise ValueError('Unexpected runtime probe response')
            if response['data']['dataFingerprint'] != bridge.hello['data']['dataFingerprint']:
                raise ValueError('Runtime snapshot fingerprint mismatch')
        rows = compare(plan, response['data'])
        checked = now()
        for row in rows:
            row.update(checkedAt=checked, snapshotManifestHash=parameters['snapshotManifestHash'])
            row['sourceHash'] = next(x['sha256'] for x in source_manifest['workbooks'] if Path(x['path']).name == row['table'])
            table_path = snapshot/(Path(row['table']).stem+'.bytes')
            if not table_path.is_file():
                raise ValueError('Missing frozen bytes for runtime table: '+str(table_path))
            row['runtimeFileHash'] = file_hash(table_path)
        result = dict(status='PASS' if all(x['status']=='PASS' for x in rows) else 'BLOCKED', rows=rows,
                      trainingEligible=False, effectSettlementVerified=False, sourceTablesEdited=False)
        write_json(exp.path/'analysis/table_reconciliation.json', result)
        write_json(exp.path/'analysis/result.json', result)
        exp.append(f'- {checked}：运行数据核验 {result["status"]}；没有战斗、导表或训练。\n')
        for row in rows:
            print(row['id'], row['status'], 'runtime=', row['runtimeValue'], 'expected=', row['expectedValue'])
    return 0 if result['status']=='PASS' else 2


if __name__ == '__main__':
    raise SystemExit(main())
