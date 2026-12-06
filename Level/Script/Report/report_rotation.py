"""S21 paired report for the frozen report pool, grouped by model seed."""
import argparse
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from level_challenge.config import read_json, write_json
from Train.train_s19_reward_comparison import paired

CONTRASTS = (('C1', 'C0'), ('C2', 'C0'), ('C3', 'C1'), ('C3', 'C0'))


def distribution(values):
    if not values:
        return None
    lo, q1, median, q3, hi = np.percentile(values, [0, 25, 50, 75, 100])
    return dict(min=float(lo), q1=float(q1), median=float(median), q3=float(q3), max=float(hi))


def build_report(root):
    parameters = read_json(root / 'parameters.json')
    results = {}
    for seed in parameters['initSeeds']:
        folders = {arm: root / str(seed) / arm for arm in parameters['arms']}
        arms = {arm: read_json(folder / 'result.json') for arm, folder in folders.items()}
        rows = {arm: read_json(folder / 'report.json') for arm, folder in folders.items()}
        comparisons = {}
        for left, right in CONTRASTS:
            if left not in rows or right not in rows:
                continue
            comparison = paired(rows[left], rows[right])
            other = {row['caseId']: row for row in rows[right]}
            comparison['caseDiffs'] = [dict(caseId=row['caseId'], teamId=row['teamId'],
                                            delta=row['win'] - other[row['caseId']]['win'])
                                       for row in rows[left]
                                       if row['caseId'] in other and row['status'] == 'completed'
                                       and other[row['caseId']]['status'] == 'completed']
            comparisons[f'{left}_minus_{right}'] = comparison
        results[str(seed)] = dict(arms=arms, comparisons=comparisons)
    distributions = {}
    for arm in parameters['arms']:
        arm_results = [result['arms'][arm] for result in results.values()]
        initial = [arm_result['select']['0']['winRate'] for arm_result in arm_results]
        final = [arm_result['report']['winRate'] for arm_result in arm_results]
        select_final = [arm_result['select'][str(parameters['steps'])]['winRate'] for arm_result in arm_results]
        distributions[arm] = dict(initialSelect=distribution([x for x in initial if x is not None]),
                                  finalReport=distribution([x for x in final if x is not None]),
                                  deltaSelectFinalMinusInitial=distribution([b - a for a, b in zip(initial, select_final)
                                                                            if a is not None and b is not None]))
    baselines = {}
    for path in sorted((root / 'baselines').glob('*.json')):
        rows = read_json(path)
        valid = [row for row in rows if row['status'] == 'completed']
        wins = sum(row['win'] for row in valid)
        baselines[path.stem] = dict(cases=len(rows), valid=len(valid), wins=wins,
                                    winRate=wins / len(valid) if valid else None)
    return dict(parameters=parameters, perSeed=results, distributions=distributions, baselines=baselines)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run', type=Path)
    args = parser.parse_args()
    write_json(args.run / 'report_rotation.json', build_report(args.run))


if __name__ == '__main__':
    main()
