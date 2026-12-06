"""List installed per-fight coefficients alongside existing pass-rate plots."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
def read(p): return json.loads(p.read_text(encoding='utf-8-sig'))
run = Path(read(ROOT / 'out/BattleLab/stage66_event_suite/20261203_v1/current_calibration.json')['path'])
stages = read(run / 'config/stages.json')
ids = read(run / 'config/parameters.json')['stages']
installed = read(run / 'deployment/changes.json')['P10BattleEventFight']
names = {'normal':'普通', 'elite':'精英', 'boss':'BOSS'}
intro = ['数值为本轮已落表的绝对系数，不是相对上一版的增幅。', '',
         '`LifeCoef` 乘怪物最大生命；`AttackCoef` 乘物理/魔法攻击；两者还会叠乘怪物等级成长。', '',
         '每关按配置战斗波列出；事件波不单独配置怪物系数。长关事件触发的风险插战仍使用复用事件的原配置，不在下列123场私有战斗清单内。', '']
tables = {}
count = 0
for stage in ids:
    final = read(run / 'analysis' / f'{stage}_final.json')
    table = ['| 波次 | 类型 | Fight ID | 生命系数 LifeCoef | 攻击系数 AttackCoef | 累计通过率 |',
             '|---:|---|---:|---:|---:|---:|']
    for wave in final['result']['waves']:
        key = str(wave['eventId']); coef = final['coefs'][key]
        assert coef['lifeCoef'] == installed[key]['LifeCoef']
        assert coef['attackCoef'] == installed[key]['AttackCoef']
        table.append(f'| {wave["wave"]} | {names[wave["kind"]]} | {key} | {coef["lifeCoef"]:.6f} | {coef["attackCoef"]:.6f} | {wave["cumulative"]:.2%} |')
        count += 1
    tables[stage] = table
assert count == 123
lines = ['# 11关生命与攻击系数', '', *intro]
combined = ['# 关卡通过率曲线与生命／攻击系数', '', '每关最终独立验证400局；全部系数与落表清单核对一致。', '',
            '![总览](overview.png)', '', '[全部曲线 PDF](all_stages.pdf) · [纯系数表](../coefficients.md)', '', *intro]
for stage in ids:
    heading = f'## {stage} · {stages[str(stage)]["name"]}'
    lines += [heading, '', *tables[stage], '']
    combined += [heading, '', f'![{stage}]({stage}.png)', '', *tables[stage], '', f'[矢量曲线]({stage}.svg)', '']
(run / 'analysis/coefficients.md').write_text('\n'.join(lines), encoding='utf-8')
(run / 'analysis/pass_rate_curves/README.md').write_text('\n'.join(combined), encoding='utf-8')
print(f'PASS: {len(ids)} stages, {count} fight coefficients match deployment')
print(run / 'analysis/coefficients.md')
