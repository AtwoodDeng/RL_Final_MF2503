"""Train the S19 offline AWR control and its unweighted behavior-cloning baseline."""
import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch
from torch.nn import functional as F

from Evaluate.evaluate_value import batches, dataset_fingerprint, predict
from level_challenge.config import write_json
from level_challenge.networks_minimal_events import MinimalEventsNetwork
from level_challenge.value_data import encode_episodes, load_episodes
from level_challenge.value_model import FrozenValue


def transitions(episodes, frozen, batch_size):
    rows = []
    dropped = 0
    for episode in episodes:
        if any(action is None for action in episode.actions):
            dropped += 1
            continue
        rows.extend(encode_episodes([episode], frozen.encoder))
    if not rows:
        raise ValueError('No episodes with complete recorded actions')
    probabilities = predict(frozen.model, rows, batch_size)
    for i, row in enumerate(rows):
        if row['decisionId'] == 1 and i:
            rows[i - 1]['advantage'] = rows[i - 1]['y'] - probabilities[i - 1]
        if row['decisionId'] != 1:
            rows[i - 1]['advantage'] = probabilities[i] - probabilities[i - 1]
    rows[-1]['advantage'] = rows[-1]['y'] - probabilities[-1]
    return rows, dropped


def run_epoch(model, rows, batch_size, order, optimizer=None, beta=None):
    model.train(optimizer is not None)
    weights = np.ones(len(rows), dtype=np.float32)
    if beta is not None:
        weights = np.exp(np.clip(np.array([row['advantage'] for row in rows]) / beta, -10., 10.))
    count = correct = 0
    total_loss = 0.
    for offset, (obs, _) in zip(range(0, len(rows), batch_size), batches(rows, batch_size, order)):
        indices = order[offset:offset + batch_size]
        actions = torch.tensor([rows[i]['action'] for i in indices])
        if not obs['mask'].gather(1, actions[:, None]).bool().all():
            raise ValueError('Recorded action is invalid for training encoder mask')
        with torch.set_grad_enabled(optimizer is not None):
            logits = model(obs)[0].masked_fill(~obs['mask'].bool(), -torch.inf)
            loss = F.cross_entropy(logits, actions, reduction='none')
            if optimizer is not None:
                weight = torch.tensor(weights[indices], dtype=loss.dtype)
                optimizer.zero_grad(set_to_none=True)
                (loss * weight).mean().backward()
                optimizer.step()
        total_loss += float(loss.detach().sum())
        correct += int((logits.argmax(1) == actions).sum())
        count += len(actions)
    return dict(actionLogloss=total_loss / count, actionAccuracy=correct / count, decisions=count)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('checkpoint', type=Path)
    parser.add_argument('sources', nargs='+', type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--epochs', type=int, default=20)
    parser.add_argument('--seed', type=int, default=0)
    parser.add_argument('--beta-start', type=float, default=1.)
    parser.add_argument('--beta-end', type=float, default=.25)
    parser.add_argument('--batch-size', type=int, default=256)
    args = parser.parse_args()
    if not (args.epochs > 0 and args.seed >= 0 and args.batch_size > 0 and
            np.isfinite(args.beta_start) and 0 < args.beta_end <= args.beta_start):
        parser.error('Invalid epoch, beta, seed, or batch configuration')
    torch.set_num_threads(1)
    frozen = FrozenValue(args.checkpoint)
    episodes, diagnostics = load_episodes(args.sources)
    if dataset_fingerprint(episodes) != frozen.checkpoint['datasetFingerprint']:
        parser.error('Expected the value checkpoint’s frozen dataset')
    split = frozen.checkpoint['splitTeams']
    train, dropped_train = transitions([e for e in episodes if e.team_id in set(split['train'])], frozen, args.batch_size)
    validation, dropped_validation = transitions([e for e in episodes if e.team_id in set(split['validation'])],
                                                  frozen, args.batch_size)
    result = dict(valueCheckpointFingerprint=frozen.fingerprint, modelSeed=args.seed,
                  splitTeams=split, diagnostics=diagnostics, droppedMissingActions=dict(train=dropped_train,
                                                                                        validation=dropped_validation),
                  arms={})
    args.output.mkdir(parents=True, exist_ok=True)
    for arm in ('bc', 'awr'):
        torch.manual_seed(args.seed)
        rng = np.random.default_rng(args.seed)
        blocks = frozen.encoder.space.spaces
        model = MinimalEventsNetwork(blocks, frozen.encoder.representation,
                                     state='state_extra' in blocks,
                                     hidden=frozen.checkpoint['hidden'])
        optimizer = torch.optim.Adam(model.parameters(), lr=3e-4)
        history = []
        for epoch, beta in enumerate(np.geomspace(args.beta_start, args.beta_end, args.epochs), 1):
            used_beta = float(beta) if arm == 'awr' else None
            train_metrics = run_epoch(model, train, args.batch_size, rng.permutation(len(train)), optimizer, used_beta)
            validation_metrics = run_epoch(model, validation, args.batch_size, np.arange(len(validation)))
            history.append(dict(epoch=epoch, beta=used_beta, train=train_metrics, validation=validation_metrics))
        torch.save(dict(weights=model.state_dict(), arm=arm, contract=frozen.checkpoint['contract'],
                        encoderConfig=frozen.checkpoint['encoderConfig'], schema=frozen.checkpoint['schema'],
                        valueCheckpointFingerprint=frozen.fingerprint, hidden=frozen.checkpoint['hidden']),
                   args.output / f'{arm}.pt')
        result['arms'][arm] = history
    write_json(args.output / 'distillation.json', result)


if __name__ == '__main__':
    main()
