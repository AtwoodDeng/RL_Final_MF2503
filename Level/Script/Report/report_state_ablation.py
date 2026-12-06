"""Compare the T0/T1 arms against the fixed-position and untrained baselines.

All comparisons are paired on identical (teamId, seed) cases, so a difference is
reported per case rather than as two independent totals. The 20-team evaluation
design inflates the standard error, so the paired delta and its own stderr are
the primary evidence; absolute rates are reported only for context.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
from pathlib import Path

import numpy as np

from level_challenge.config import OUT, read_json, write_json

ARMS = ('base', 'skill', 'state', 'state_ref')
LABELS = {'fixed0': '固定位置 0', 'fixed1': '固定位置 1', 'fixed2': '固定位置 2',
          'random': '均匀随机(旧口径)', 'base': '原版 V4',
          'skill': '技能价值(单开关)',
          'state': '原版+T0/T1', 'state_ref': 'T0/T1+技能价值(旧22张库)'}


def rate(rows):
    return sum(r['winFlag'] for r in rows) / len(rows) if rows else float('nan')


def paired(rows_a, rows_b):
    a = {r['caseId']: int(r['winFlag']) for r in rows_a}
    b = {r['caseId']: int(r['winFlag']) for r in rows_b}
    keys = sorted(set(a) & set(b))
    if not keys:
        return None
    diff = np.array([a[k] - b[k] for k in keys], dtype=float)
    sd = float(diff.std(ddof=1)) if len(keys) > 1 else 0.0
    return dict(cases=len(keys), delta=float(diff.mean()),
                stderr=sd / np.sqrt(len(keys)) if len(keys) > 1 else 0.0,
                aOnly=int(sum(1 for k in keys if a[k] and not b[k])),
                bOnly=int(sum(1 for k in keys if b[k] and not a[k])))


def pp(value):
    return f'{value * 100:+.2f}pp'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--summary', default=str(OUT / 'state_ablation_latest.json'))
    parser.add_argument('--fixed-run', help='Fixed-position campaign directory holding fixed*_result.json')
    parser.add_argument('--extra-summary', action='append', default=[],
                        help='Additional summary files whose trained arms join the comparison')
    args = parser.parse_args()
    summary = read_json(args.summary)
    for path in args.extra_summary or []:
        extra = read_json(path)
        for arm, payload in (extra.get('trained') or {}).items():
            summary.setdefault('trained', {}).setdefault(arm, payload)

    rows_by = {}
    fixed = {}
    for entry in summary.get('fixed', []):
        fixed[(int(entry['stageId']), entry['arm'])] = entry
    for stage in summary['stages']:
        for position in (0, 1, 2):
            entry = fixed.get((stage, f'fixed{position}'))
            if entry:
                rows_by[(stage, f'fixed{position}')] = read_json(
                    OUT / 'state_ablation_fixed.json') and None or None
    trained = summary.get('trained', {})
    per_case = {}
    for arm, payload in trained.items():
        for stage_text, record in payload['records'].items():
            stage = int(stage_text)
            per_case[(stage, arm)] = record.get('final') or []
    if args.fixed_run:
        fixed_dir = Path(args.fixed_run)
        for stage in summary['stages']:
            for position in (0, 1, 2):
                path = fixed_dir / 'analysis' / f'fixed{position}_{stage}_result.json'
                if path.exists():
                    per_case[(stage, f'fixed{position}')] = read_json(path)
    for stage in summary['stages']:
        for arm in list(trained):
            key = (stage, arm)
            if key in per_case and not per_case[key]:
                path = Path(trained[arm]['records'][str(stage)]['runPath'])
                per_case[key] = read_json(path / f'analysis/eval_{summary["stepsPerStage"]:05d}_episodes.json')

    report = {'steps': summary['stepsPerStage'], 'stages': {}, 'paired': {}, 'fixed': {}}
    for stage in summary['stages']:
        table = {}
        for arm in ARMS:
            rows = per_case.get((stage, arm))
            if rows:
                table[arm] = dict(episodes=len(rows), wins=sum(r['winFlag'] for r in rows),
                                  rate=rate(rows))
        for position in (0, 1, 2):
            entry = fixed.get((stage, f'fixed{position}'))
            if entry:
                table[f'fixed{position}'] = dict(episodes=entry['episodes'], wins=entry['wins'],
                                                 rate=entry['winRate'])
                report['fixed'].setdefault(f'fixed{position}', {})[stage] = entry['winRate']
        report['stages'][stage] = table

        # Paired contrasts that isolate one change at a time.
        contrasts = [('skill', 'base'), ('skill', 'state'), ('state', 'base'),
                     ('state_ref', 'state'), ('base', 'fixed0'), ('skill', 'fixed2'),
                     ('base', 'fixed2'), ('state', 'fixed2')]
        stage_pairs = {}
        for left, right in contrasts:
            if (stage, left) in per_case and (stage, right) in per_case:
                result = paired(per_case[(stage, left)], per_case[(stage, right)])
                if result:
                    stage_pairs[f'{left}_vs_{right}'] = result
        report['paired'][stage] = stage_pairs

        # Zero-step baselines from the recorded evaluation history.
        for arm, payload in trained.items():
            history = payload['records'][str(stage)]['history']
            report['stages'][stage].setdefault(arm, {})
            report['stages'][stage][arm]['curve'] = {h['step']: h['winRate'] for h in history}

    write_json(OUT / 'state_ablation_report.json', report)

    print(f'\n=== T0/T1 消融 · {summary["stepsPerStage"]} 决策步 · 400 案例/次 ===\n')
    for stage, table in report['stages'].items():
        print(f'--- 关卡 {stage} ---')
        for key in ('fixed0', 'fixed1', 'fixed2', 'base', 'state', 'state_ref'):
            if key in table and 'rate' in table[key]:
                print(f'  {LABELS[key]:<18} {table[key]["rate"] * 100:6.2f}%  '
                      f'({table[key]["wins"]}/{table[key]["episodes"]})')
        for arm in ARMS:
            if 'curve' in table.get(arm, {}):
                curve = '  '.join(f'{step}:{value * 100:.1f}%'
                                  for step, value in sorted(table[arm]['curve'].items()))
                print(f'  {LABELS[arm]:<18} 曲线 {curve}')
        print()
        for name, result in report['paired'][stage].items():
            print(f'  配对 {name:<22} {pp(result["delta"])}  '
                  f'±{result["stderr"] * 100:.2f}pp  '
                  f'(仅左赢 {result["aOnly"]} / 仅右赢 {result["bOnly"]} / n={result["cases"]})')
        print()

    # The 20-team design inflates the standard error; record the floor explicitly.
    print('[口径] 配对差值以同一 caseId 逐局相减，SE 按案例数计算；'
          '绝对值受 20 队 × 20 种子设计影响，不可直接横比。')


if __name__ == '__main__':
    main()