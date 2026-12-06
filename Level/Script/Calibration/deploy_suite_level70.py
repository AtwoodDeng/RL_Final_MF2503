"""Install the explicitly accepted archived 70–80 level parameters, without tuning."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import re
import shutil
import zipfile
from datetime import datetime
from pathlib import Path
from xml.etree import ElementTree as ET
import Calibration.calibrate_event_suite as c

NAME = 'P10BattleEventFight'
SOURCE = c.BASE / 'results/_local/20261204_135537_suite_level70_80'
STAGES = {661301, 662301, 663301, 664301, 665301, 667401, 667501, 667601, 668401, 668501, 668601}


def read_rows(directory):
    previous = c.migration.table.TABLE_DIR
    try:
        c.migration.table.TABLE_DIR = str(directory)
        return c.table(NAME)
    finally:
        c.migration.table.TABLE_DIR = previous


def verify(out, live=False):
    manifest = c.read(out / 'manifest.json')['tables'][NAME]
    changes = c.read(out / 'changes.json')
    xdir = c.migration.DT if live else out / 'xlsx'
    bdir = c.ROOT / 'Assets/GameRes/DataTables' if live else out / 'bytes'
    rows = read_rows(xdir)
    before = read_rows(out / 'backup')
    records = c.migration.records((bdir / (NAME + '.bytes')).read_bytes())
    old = c.migration.records((out / 'backup' / (NAME + '.bytes')).read_bytes())
    fields = c.migration.fields_for(NAME)
    assert rows.keys() == before.keys() == records.keys() == old.keys()
    for key, row in rows.items():
        expected = dict(before[key], **changes.get(str(key), {}))
        assert row == expected, ('xlsx changed unexpectedly', key)
        assert records[key] == (c.migration.encode(expected, fields) if str(key) in changes else old[key]), ('bytes mismatch', key)
    for folder, directory, ext in [('xlsx', xdir, '.xlsx'), ('bytes', bdir, '.bytes')]:
        assert c.migration.sha(directory / (NAME + ext)) == manifest[folder + '_prepared_sha256']
    result = dict(passed=True, changedRows=len(changes), stages=sorted(STAGES), fields=['MonsterLevel', 'LifeCoef', 'AttackCoef'], nonTargetRowsUnchanged=True, live=live, verifiedAt=c.now(), battleReplay='not_run')
    c.dump(out / ('live_verification.json' if live else 'prepared_verification.json'), result)
    return result


def prepare():
    coefs = c.read(SOURCE / 'analysis/all_coefficients.json')
    assert len(coefs) == 123 and len({r['eventId'] for r in coefs}) == 123
    assert {r['stage'] for r in coefs} == STAGES
    changes = {r['eventId']: dict(MonsterLevel=str(r['monsterLevel']), LifeCoef=str(r['lifeCoef']), AttackCoef=str(r['attackCoef'])) for r in coefs}
    assert all(70 <= int(r['MonsterLevel']) <= 80 for r in changes.values())
    out = SOURCE / ('deployment_' + datetime.now().strftime('%Y%m%d_%H%M%S'))
    for folder in ['backup', 'xlsx', 'bytes']:
        (out / folder).mkdir(parents=True, exist_ok=False)
    xlsx = c.migration.DT / (NAME + '.xlsx')
    binary = c.ROOT / 'Assets/GameRes/DataTables' / (NAME + '.bytes')
    for path in [xlsx, binary]:
        shutil.copy2(path, out / 'backup' / path.name)
    rows = read_rows(out / 'backup')
    fields = c.migration.fields_for(NAME)
    records = c.migration.records(binary.read_bytes())
    # Ensure current table and runtime agree on all affected rows before editing.
    assert all(records[k] == c.migration.encode(rows[k], fields) for k in changes)
    previous = c.migration.table.TABLE_DIR
    try:
        c.migration.table.TABLE_DIR = str(out / 'backup')
        _, raw = c.migration.table._load(NAME + '.xlsx')
    finally:
        c.migration.table.TABLE_DIR = previous
    def letters(n):
        result = ''
        while n:
            n, rem = divmod(n - 1, 26)
            result = chr(65 + rem) + result
        return result
    columns = {name: letters(i + 1) for i, name in enumerate(raw[1])}
    ns = {'m': 'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
    with zipfile.ZipFile(xlsx) as zin:
        xml = zin.read('xl/worksheets/sheet1.xml')
        matched = set()
        for row in ET.fromstring(xml).find('m:sheetData', ns):
            rn = row.attrib['r']
            cell = row.find(f"m:c[@r='{columns['Id']}{rn}']/m:v", ns)
            if cell is None or not (cell.text or '').isdigit():
                continue
            key = int(cell.text)
            if key not in changes:
                continue
            matched.add(key)
            for name, value in changes[key].items():
                address = (columns[name] + rn).encode()
                pattern = rb'(<c\b[^>]*\br="' + address + rb'"[^>]*>.*?<v>)[^<]*(</v>.*?</c>)'
                xml, count = re.subn(pattern, lambda m: m[1] + value.encode() + m[2], xml, flags=re.S)
                assert count == 1, (key, name, count)
        assert matched == changes.keys()
        with zipfile.ZipFile(out / 'xlsx' / xlsx.name, 'w') as zout:
            for entry in zin.infolist():
                zout.writestr(entry, xml if entry.filename == 'xl/worksheets/sheet1.xml' else zin.read(entry.filename))
    for key, values in changes.items():
        records[key] = c.migration.encode(dict(rows[key], **values), fields)
    (out / 'bytes' / binary.name).write_bytes(b''.join(records.values()))
    info = dict(changed=123, ids=sorted(changes))
    for folder, path in [('xlsx', xlsx), ('bytes', binary)]:
        info[folder + '_original_sha256'] = c.migration.sha(out / 'backup' / path.name)
        info[folder + '_prepared_sha256'] = c.migration.sha(out / folder / path.name)
        assert c.migration.sha(path) == info[folder + '_original_sha256']
    c.dump(out / 'manifest.json', dict(source=str(SOURCE), tables={NAME: info}, retainedStage=667601, authorization='User requested deployment of archived candidate including retained 667601.'))
    c.dump(out / 'changes.json', changes)
    verify(out)
    print(out)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('mode', choices=['prepare', 'apply', 'verify'])
    parser.add_argument('--out', type=Path)
    args = parser.parse_args()
    if args.mode == 'prepare':
        prepare()
    elif args.mode == 'apply':
        verify(args.out)
        c.migration.apply(args.out)
        print(verify(args.out, live=True))
    else:
        print(verify(args.out, live=True))
