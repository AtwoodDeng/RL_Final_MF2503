"""Combine S19 training curves, calibration and optional paired checkpoint rankings."""
import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np

from level_challenge.config import read_json, write_json


def ranking_stability(checkpoints, replicates=2000, seed=0):
    """Resample teams with replacement and use the same draws for every checkpoint."""
    if len(checkpoints) < 2 or replicates < 2:
        raise ValueError('At least two paired checkpoints and two replicates required')
    names = sorted(checkpoints)
    cases = {}
    for name in names:
        cases[name] = {}
        for row in checkpoints[name]:
            key = row['caseId']
            if key in cases[name]:
                raise ValueError(f'Duplicate case: {name}/{key}')
            if row['winFlag'] not in (0, 1) or not 0 <= row['predictedWin'] <= 1:
                raise ValueError(f'Invalid paired score: {name}/{key}')
            cases[name][key] = row
    keys = sorted(cases[names[0]])
    if not keys or any(set(cases[name]) != set(keys) for name in names):
        raise ValueError('Checkpoints must use identical fixed cases')
    groups = {}
    for index, key in enumerate(keys):
        team = cases[names[0]][key]['teamId']
        if any(cases[name][key]['teamId'] != team for name in names):
            raise ValueError(f'Case team mismatch: {key}')
        groups.setdefault(team, []).append(index)
    if len(groups) < 2:
        raise ValueError('Paired bootstrap requires at least two teams')
    cluster_ids = list(groups.values())
    rng = np.random.default_rng(seed)
    draws = rng.integers(len(groups), size=(replicates, len(groups)))
    cluster_counts = np.asarray([len(group) for group in cluster_ids])
    draw_sizes = cluster_counts[draws].sum(axis=1)
    result = {}
    for metric in ('winFlag', 'predictedWin'):
        matrix = np.asarray([[cases[name][key][metric] for key in keys] for name in names])
        cluster_sums = np.stack([matrix[:, ids].sum(axis=1) for ids in cluster_ids], axis=1)
        estimates = cluster_sums[:, draws].sum(axis=2) / draw_sizes
        means = matrix.mean(axis=1)
        ranks = (1 + (estimates[:, None] < estimates[None, :]).sum(axis=1)
                 + .5 * ((estimates[:, None] == estimates[None, :]).sum(axis=1) - 1))
        best = np.flatnonzero(means == means.max()).tolist()
        result[metric] = dict(best=[names[i] for i in best],
                              checkpoints={name: dict(mean=float(means[i]), rankVariance=float(ranks[i].var()),
                                                      probabilityTopTieInclusive=float((estimates[i] == estimates.max(axis=0)).mean()))
                                           for i, name in enumerate(names)})
    result.update(caseCount=len(keys), teamCount=len(groups), replicates=replicates,
                  bestAgreement=bool(set(result['winFlag']['best']) & set(result['predictedWin']['best'])))
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--training', type=Path, nargs='+', required=True)
    parser.add_argument('--evaluation', type=Path, nargs='+', required=True)
    parser.add_argument('--paired', type=Path, help='Optional JSON with rule and checkpoints (caseId, teamId, winFlag, predictedWin)')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    training = [read_json(path) for path in args.training]
    evaluation = [read_json(path) for path in args.evaluation]
    identity = {(row['datasetFingerprint'], row['split'], tuple(row['teamsInSplit'])) for row in evaluation}
    if len(identity) != 1:
        parser.error('Evaluation inputs must share the same dataset, split and teams')
    report = dict(trainingCurves=[dict(arm=row['arm'], loss=row['loss'], seed=row['modelSeed'],
                                      bestEpoch=row['bestEpoch'], curve=row['history']) for row in training],
                  evaluation=evaluation)
    if args.paired:
        paired = read_json(args.paired)
        if not isinstance(paired.get('rule'), str) or not paired['rule'].strip():
            parser.error('Paired data must document its per-case value aggregation rule')
        report['ranking'] = dict(rule=paired['rule'], **ranking_stability(paired['checkpoints']))
    write_json(args.output, report)


if __name__ == '__main__':
    main()
