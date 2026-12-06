"""Prepare an isolated, prefix-frozen recalibration of the region-1 boss layout."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
from datetime import datetime
from pathlib import Path
import shutil

import Calibration.calibrate_event_suite as c


def prepare(source):
    out = c.BASE / 'results/_local' / (datetime.now().strftime('%Y%m%d_%H%M%S') + '_event_suite_boss_front_fix')
    for folder in ['config', 'raw', 'logs', 'analysis', 'snapshot']:
        (out / folder).mkdir(parents=True, exist_ok=False)
    with (c.BASE / '实验记录.md').open('a', encoding='utf-8') as f:
        f.write(f'\n## {out.name} — 地区1近战BOSS站位修正及关底复核\n\n'
                f'- 状态：准备中；时间：{c.now()}\n'
                f'- 数据：[本次运行](results/_local/{out.name}/)\n'
                f'- 来源：{source.name}；该次落表后的ChaseType校验发现782102003为近战，应在Front。\n'
                '- 范围：8个地区1测试关只重调末战，全部非BOSS系数冻结；地区2的3个结果保留并记录来源。\n'
                '- 玩法、220支队伍、随机策略、普通/精英1:3指数权重不变；每关沿用原样本数和首次独立验证种子，未使用新BOSS结果挑选队伍。\n')
    for name in ['teams.json', 'stages.json', 'boss_changes.json']:
        shutil.copy2(source / 'config' / name, out / 'config' / name)
    for name in ['harness_source', 'lib']:
        shutil.copytree(source / 'config' / name, out / 'config' / name)
    shutil.copytree(source / 'harness', out / 'harness')
    snapshot_source = c.datatable.current()
    for path in snapshot_source.glob('*.bytes'):
        shutil.copy2(path, out / 'snapshot' / path.name)
    stages = c.read(out / 'config/stages.json')
    boss_changes = c.read(out / 'config/boss_changes.json')
    monsters, fights, units = c.table('LevelMonster'), c.table('P10BattleEventFight'), c.table('P10BattleUnit')
    chase = {r['Key']: int(r['ChaseType']) for r in units.values()}
    fixed_monsters, counts, bases, references = {}, {}, {}, {}
    for key, stage in stages.items():
        final = c.read(source / 'analysis' / f'{key}_final.json')
        assert final['converged']
        stage['originalCoefs'] = {eid: {k: round(v / 12, 6) for k, v in coeff.items()}
                                  for eid, coeff in stage['initialCoefs'].items()}
        stage['initialCoefs'] = copy.deepcopy(final['coefs'])
        counts[key] = final['result']['scheduled'] // 20
        validation = source / 'raw' / key / final['result']['label']
        bases[key] = c.read(validation / 'parameters.json')['seeds'][0] - 100
        references[key] = dict(source=str(validation / 'result.json'), waves=final['result']['waves'][:-1])
        last = stage['fights'][-1]['eventId']
        group = int(fights[last]['MonsterGroupId'])
        row = dict(monsters[group])
        if stage['region'] == 1:
            # Boss is melee: Front #1. Replace the old rear boss slot with a ranged unit.
            row['Monster'] = '782102003#1|782101018#2|782101001#3|782101013#4|782101017#5|782101017#6'
            fixed_monsters[group] = row
        else:
            copied = dict(final, sourceValidation=str(validation / 'result.json'), inheritedFrom=str(source))
            c.dump(out / 'analysis' / f'{key}_final.json', copied)
        slots = []
        for entry in row['Monster'].split('|'):
            unit, slot = entry.split('#'); slots.append(int(slot))
            assert chase[unit] == (1 if int(slot) <= 3 else 2), (key, unit, slot)
        assert sorted(slots) == list(range(1, 7))
        boss_changes['LevelMonster'][str(group)] = row
        boss_changes['P10BattleEventFight'][str(last)] = fights[last]
    c.patch_bytes(out / 'snapshot/LevelMonster.bytes', 'LevelMonster', fixed_monsters)
    files = c.datatable._hash_dir(out / 'snapshot')
    manifest = dict(c.read(snapshot_source / 'manifest.json'), version=out.name, kind='battlelab-dt-mirror',
                    source=str(snapshot_source), files=files, sha256=c.datatable._aggregate(files),
                    totalBytes=sum(f['size'] for f in files.values()))
    c.dump(out / 'snapshot/manifest.json', manifest)
    c.dump(out / 'config/stages.json', stages)
    c.dump(out / 'config/boss_changes.json', boss_changes)
    c.dump(out / 'config/prefix_references.json', references)
    params = c.read(source / 'config/parameters.json')
    params.update(parentRun=str(source), freezePrefix=True, runsPerTeamByStage=counts,
                  validationBaseByStage=bases, runPrefix='bossfix_', maxRounds=60,
                  snapshot=str(out / 'snapshot'), snapshotSha256=manifest['sha256'], sourceSnapshot=str(snapshot_source),
                  sourceTableHashes={n: c.migration.sha(c.migration.DT / (n + '.xlsx'))
                                     for n in ['P10BattleEventFight', 'LevelMonster']})
    c.dump(out / 'config/parameters.json', params)
    shutil.copy2(Path(c.__file__), out / 'config/calibrate_event_suite.py')
    shutil.copy2(__file__, out / 'config/repair_event_suite_boss_formation.py')
    c.dump(out / 'analysis/formation_audit.json', dict(status='PASS', groups=11, uniqueSlots=True, chaseTypes=True,
        correctedRegion1Groups=list(fixed_monsters), unchangedPrefixCoefficients=123 - 8))
    c.note(source, f'落表后ChaseType校验失败：地区1近战BOSS误放后排。该版暂不作为最终交付；已启动独立修正运行 {out.name}，保留全部原始证据。')
    c.note(out, '准备完成：11个末战阵型逐单位校验通过；8个地区1BOSS已在冻结镜像移至前排；其余115场系数及所有事件组保持原值。尚未写回本次修正。')
    c.dump(c.SUITE / 'pending_boss_repair.json', dict(path=str(out), source=str(source)))
    print(out)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--source', type=Path, required=True)
    prepare(parser.parse_args().source.resolve())
