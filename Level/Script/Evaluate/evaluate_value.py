"""Evaluate an S19 checkpoint on its original team split without simulation."""
import argparse
import sys
from collections import defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch

from level_challenge.config import digest, file_hash, write_json
from level_challenge.value_data import encode_episodes, load_episodes
from level_challenge.value_model import FrozenValue


def auc(labels, probabilities):
    """Mann–Whitney AUC with half credit for tied scores."""
    labels = np.asarray(labels, dtype=bool)
    scores = np.asarray(probabilities)
    positive = int(labels.sum())
    negative = len(labels) - positive
    if not positive or not negative:
        return None
    order = np.argsort(scores, kind='stable')
    scores, labels = scores[order], labels[order]
    bounds = np.r_[0, np.flatnonzero(scores[1:] != scores[:-1]) + 1, len(scores)]
    wins = 0.0
    prior_negatives = 0
    for start, end in zip(bounds[:-1], bounds[1:]):
        positives = int(labels[start:end].sum())
        negatives = end - start - positives
        wins += positives * (prior_negatives + .5 * negatives)
        prior_negatives += negatives
    return float(wins / (positive * negative))


def scores(labels, probabilities, baseline_rate):
    labels = np.asarray(labels, dtype=np.float64)
    probabilities = np.asarray(probabilities, dtype=np.float64)
    if not len(labels) or labels.shape != probabilities.shape:
        raise ValueError('Expected non-empty paired labels and predictions')
    clipped = np.clip(probabilities, 1e-12, 1 - 1e-12)
    baseline = float(np.mean((labels - baseline_rate) ** 2))
    brier = float(np.mean((labels - probabilities) ** 2))
    return dict(count=len(labels), auc=auc(labels, probabilities), brier=brier,
                logloss=float(-np.mean(labels * np.log(clipped) + (1 - labels) * np.log1p(-clipped))),
                positiveRate=float(labels.mean()), baselineRate=baseline_rate,
                baselineBrier=baseline, brierBetterThanBaseline=brier < baseline)


def summarize(rows, probabilities, episodes, baseline_rates):
    labels = np.asarray([row['y'] for row in rows])
    probabilities = np.asarray(probabilities)
    by_team, by_stage = defaultdict(list), defaultdict(list)
    for idx, row in enumerate(rows):
        by_team[row['teamId']].append(idx)
        by_stage[str(row['stageId'])].append(idx)
    teams = {team: dict(decisions=len(ids), auc=auc(labels[ids], probabilities[ids]))
             for team, ids in sorted(by_team.items())}
    valid = [item['auc'] for item in teams.values() if item['auc'] is not None]
    bins = []
    for index in range(10):
        lo, hi = index / 10, (index + 1) / 10
        mask = (probabilities >= lo) & ((probabilities < hi) if index < 9 else (probabilities <= hi))
        if mask.any():
            bins.append(dict(low=lo, high=hi, count=int(mask.sum()),
                             predicted=float(probabilities[mask].mean()), observed=float(labels[mask].mean())))
    seed_labels = defaultdict(lambda: defaultdict(list))
    for episode in episodes:
        if episode.seed is not None:
            seed_labels[(episode.team_id, episode.stage_id)][episode.seed].append(episode.y)
    seed_spread = []
    for (team, stage), cases in sorted(seed_labels.items()):
        if len(cases) >= 2:
            rates = [np.mean(labels) for labels in cases.values()]
            seed_spread.append(dict(teamId=team, stageId=stage, seeds=len(rates),
                                    seedWinRateStd=float(np.std(rates)),
                                    seedWinRateRange=float(max(rates) - min(rates))))
    return dict(overall=scores(labels, probabilities, baseline_rates['overall']),
                stages={stage: scores(labels[ids], probabilities[ids],
                                      baseline_rates['stages'].get(stage, baseline_rates['overall']))
                        for stage, ids in sorted(by_stage.items())},
                teams=teams, teamAuc=dict(defined=len(valid), total=len(teams),
                                         min=min(valid) if valid else None,
                                         median=float(np.median(valid)) if valid else None,
                                         max=max(valid) if valid else None),
                withinTeamSeedVariation=seed_spread, calibration=bins)


def dataset_fingerprint(episodes):
    paths = {str(Path(e.source).resolve()) for e in episodes}
    return digest(sorted(file_hash(path) for path in paths))


def batches(rows, batch_size, order=None):
    order = range(len(rows)) if order is None else order
    for start in range(0, len(order), batch_size):
        batch = [rows[int(i)] for i in order[start:start + batch_size]]
        obs = {key: torch.from_numpy(np.stack([r['obs'][key] for r in batch]))
               for key in batch[0]['obs']}
        labels = torch.tensor([r['y'] for r in batch], dtype=torch.float32)
        yield obs, labels


@torch.inference_mode()
def predict(model, rows, batch_size=256):
    model.eval()
    return np.concatenate([model(obs).sigmoid().numpy() for obs, _ in batches(rows, batch_size)])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('checkpoint', type=Path)
    parser.add_argument('sources', nargs='+', type=Path)
    parser.add_argument('--split', choices=('validation', 'test'), default='test')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    torch.set_num_threads(1)
    frozen = FrozenValue(args.checkpoint)
    episodes, diagnostics = load_episodes(args.sources)
    if dataset_fingerprint(episodes) != frozen.checkpoint['datasetFingerprint']:
        parser.error('Trajectory dataset does not match the frozen training manifest')
    teams = set(frozen.checkpoint['splitTeams'][args.split])
    episodes = [episode for episode in episodes if episode.team_id in teams]
    rows = encode_episodes(episodes, frozen.encoder)
    result = summarize(rows, predict(frozen.model, rows), episodes, frozen.checkpoint['baselineRates'])
    result.update(checkpointFingerprint=frozen.fingerprint, datasetFingerprint=frozen.checkpoint['datasetFingerprint'],
                  split=args.split, teamsInSplit=sorted(teams), arm=frozen.checkpoint['arm'],
                  loss=frozen.checkpoint['loss'], diagnostics=diagnostics)
    write_json(args.output, result)
    print(result['overall'], result['teamAuc'])


if __name__ == '__main__':
    main()
