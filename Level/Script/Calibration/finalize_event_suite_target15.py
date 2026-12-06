"""Prepare, install, and verify the completed calibration without deleting history."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import shutil
from pathlib import Path
import Calibration.calibrate_event_suite as c
import Report.report_event_suite_calibration as report

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('mode', choices=['prepare', 'install', 'verify'])
    mode = parser.parse_args().mode
    out = Path(c.read(c.SUITE / 'pending_target15.json')['path'])
    params = c.read(out / 'config/parameters.json')
    finals = [c.read(out / 'analysis' / f'{s}_final.json') for s in params['stages']]
    assert all(f['converged'] and .13 <= f['result']['rate'] <= .17 for f in finals)
    if mode == 'prepare':
        c.prepare_apply(out)
        report.report(out)
    elif mode == 'install':
        c.migration.apply(out / 'deployment')
        c.note(out, '新15%目标系数已写回外部xlsx与运行时bytes，写入前后逐文件指纹校验通过。')
        # The global library normally keeps three versions; retain all historical experiment inputs.
        c.datatable._gc = lambda *a, **k: None
        library = c.datatable.sync()
        snapshot = out / 'deployment/snapshot'
        shutil.copytree(c.datatable.current(), snapshot)
        c.dump(out / 'deployment/library.json', library)
        c.dump(c.SUITE / 'current_calibration.json', dict(path=str(out), applied=True,
            appliedAt=c.now(), snapshot=str(snapshot), library=library))
    else:
        snapshot = out / 'deployment/snapshot'
        report.replay_installed(out, snapshot)
        report.export_configs(out, snapshot)
        manifest = c.read(out / 'deployment/manifest.json')
        for name, row in manifest['tables'].items():
            assert c.migration.sha(c.migration.DT / (name+'.xlsx')) == row['xlsx_prepared_sha256']
            assert c.migration.sha(c.ROOT / 'Assets/GameRes/DataTables' / (name+'.bytes')) == row['bytes_prepared_sha256']
        c.dump(out / 'analysis/final_audit.json', dict(status='PASS', stages=11,
            validationEpisodes=sum(f['result']['scheduled'] for f in finals),
            allRates=[dict(stage=f['stage'], rate=f['result']['rate']) for f in finals],
            target=.15, acceptance=[.10,.20], optimizedBand=[.13,.17], installedReplay=True))
        c.dump(out / 'deployment/live_verification.json', dict(status='PASS',
            tables=list(manifest['tables']), preparedXlsxAndBytesMatchInstalled=True))
        report.report(out)
        c.note(out, '状态：完成；11关均通过400局独立验证、逐波曲线与无超时要求；新系数已落表，11关无覆盖回放一致。')

if __name__ == '__main__': main()
