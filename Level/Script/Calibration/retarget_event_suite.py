"""Create a fresh 15% survival-curve experiment from installed 66-stage data."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import math
import shutil
from datetime import datetime
from pathlib import Path
import Calibration.calibrate_event_suite as c


def prepare():
    source = Path(c.read(c.SUITE / 'current_calibration.json')['path'])
    out = c.BASE / 'results/_local' / (datetime.now().strftime('%Y%m%d_%H%M%S') + '_event_suite_target15')
    for name in ['config', 'raw', 'logs', 'analysis']:
        (out / name).mkdir(parents=True, exist_ok=False)
    c.note(out, '状态：准备中；目标整体10%–20%，优化区间13%–17%，中心15%；11关各20队，逐波普通/精英权重1:3；真实随机策略；训练等待新标定。')
    for name in ['teams.json', 'stages.json', 'boss_changes.json']:
        shutil.copy2(source / 'config' / name, out / 'config' / name)
    for name in ['harness_source', 'lib']:
        shutil.copytree(source / 'config' / name, out / 'config' / name)
    shutil.copytree(source / 'harness', out / 'harness')
    shutil.copytree(source / 'deployment/snapshot', out / 'snapshot')
    stages = c.read(out / 'config/stages.json')
    for key, stage in stages.items():
        stage['initialCoefs'] = c.read(source / 'analysis' / f'{key}_final.json')['coefs']
        total = sum(1 if w['kind'] == 'normal' else 3 for w in stage['fights'])
        acc = 0
        for wave in stage['fights']:
            weight = 1 if wave['kind'] == 'normal' else 3
            acc += weight
            wave['target'] = math.exp(math.log(.15) * acc / total)
            wave['conditionalTarget'] = math.exp(math.log(.15) * weight / total)
    c.dump(out / 'config/stages.json', stages)
    params = c.read(source / 'config/parameters.json')
    for key in ['runsPerTeamByStage', 'validationBaseByStage', 'freezePrefix']:
        params.pop(key, None)
    params.update(sourceRun=str(source), parentRun=None, targetOverall=.15, overallBand=[.10, .20],
                  optimizationBand=[.13, .17], initialRunsPerTeam=20, validationRunsPerTeam=20,
                  tuneSeedStart=1510000, validationBaseByStage={k:1810000 for k in stages},
                  maxRounds=80, runPrefix='target15_', snapshot=str(out / 'snapshot'),
                  snapshotSha256=c.read(out / 'snapshot/manifest.json')['sha256'],
                  curveScope='All configured fights retargeted exponentially to 15%; normal:elite weight 1:3',
                  sourceTableHashes={n:c.migration.sha(c.migration.DT / (n+'.xlsx')) for n in ['P10BattleEventFight','LevelMonster']})
    c.dump(out / 'config/parameters.json', params)
    for path in [Path(__file__), Path(c.__file__)]:
        shutil.copy2(path, out / 'config' / path.name)
    c.dump(c.SUITE / 'pending_target15.json', {'path':str(out), 'source':str(source)})
    c.note(out, '配置已冻结；每批400局，独立验证400局；新种子与旧标定分离；每轮系数变化上限15%；原始请求及逐局结果全部保留。')
    print(out, flush=True)
    return out


if __name__ == '__main__':
    out = prepare()
    c.run(out, c.read(out / 'config/parameters.json')['stages'])
