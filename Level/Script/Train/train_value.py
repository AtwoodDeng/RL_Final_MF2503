"""Train S19 on existing V4 protocol traces. Never launches the battle runtime."""
import argparse
import copy
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch
from torch.nn import functional as F

from Evaluate.evaluate_value import batches, dataset_fingerprint, predict, summarize
from level_challenge.config import write_json
from level_challenge.value_data import encode_episodes, load_episodes, split_teams
from level_challenge.value_model import CHECKPOINT_VERSION, ValueNetwork, build_encoder


def train(model, rows, validation, loss_kind, seed, epochs, patience, batch_size):
    optimizer = torch.optim.Adam(model.parameters(), lr=3e-4)
    rng = np.random.default_rng(seed)
    validation_labels = np.asarray([row['y'] for row in validation], dtype=np.float64)
    history, best_state = [], None
    best_loss, stale, best_epoch = float('inf'), 0, None
    for epoch in range(1, epochs + 1):
        model.train()
        total_loss = 0.0
        for obs, labels in batches(rows, batch_size, rng.permutation(len(rows))):
            logits = model(obs)
            loss = (F.binary_cross_entropy_with_logits(logits, labels) if loss_kind == 'bce'
                    else F.mse_loss(logits.sigmoid(), labels))
            optimizer.zero_grad(set_to_none=True)
            loss.backward()
            optimizer.step()
            total_loss += float(loss.detach()) * len(labels)
        probabilities = np.clip(predict(model, validation, batch_size).astype(np.float64), 1e-12, 1 - 1e-12)
        logloss = float(-np.mean(validation_labels * np.log(probabilities) +
                                 (1 - validation_labels) * np.log1p(-probabilities)))
        if not np.isfinite(logloss):
            raise ValueError('Validation loss is not finite')
        history.append(dict(epoch=epoch, trainLoss=total_loss / len(rows), validationLogloss=logloss))
        if logloss < best_loss:
            best_state, best_loss, best_epoch = copy.deepcopy(model.state_dict()), logloss, epoch
            stale = 0
        else:
            stale += 1
            if stale >= patience:
                break
    model.load_state_dict(best_state)
    return history, best_epoch


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('sources', nargs='+', type=Path, help='protocol files or source directories')
    parser.add_argument('--output', type=Path)
    parser.add_argument('--schema', type=Path, help='frozen V4 schema, defaults to current registry')
    parser.add_argument('--representation', choices=('minimal_events_embedding', 'minimal_events_onehot'))
    parser.add_argument('--arm', choices=('v4', 'v9-fix', 'v9-R', 'v9-RH', 'v9-RHC'), default='v4')
    parser.add_argument('--loss', choices=('bce', 'mse'), default='bce')
    parser.add_argument('--seed', type=int, default=0)
    parser.add_argument('--split-seed', type=int, default=0)
    parser.add_argument('--epochs', type=int, default=200)
    parser.add_argument('--patience', type=int, default=20)
    parser.add_argument('--batch-size', type=int, default=256)
    parser.add_argument('--dry-run', action='store_true')
    args = parser.parse_args()
    if not args.dry_run and args.output is None:
        parser.error('--output is required for training')
    if not (1 <= args.epochs <= 200 and args.patience > 0 and args.batch_size > 0 and min(args.seed, args.split_seed) >= 0):
        parser.error('Expected epochs in [1,200], positive patience and batch size, and nonnegative seeds')
    torch.set_num_threads(1)
    torch.manual_seed(args.seed)
    episodes, diagnostics = load_episodes(args.sources)
    print(f'Ingestion: {diagnostics.get("accepted", 0)} accepted, {diagnostics.get("rejected", 0)} rejected, '
          f'{diagnostics.get("duplicates", 0)} duplicates, {diagnostics.get("decisions", 0)} decisions')
    split = split_teams(episodes, args.split_seed)
    if any(not items for items in split.values()):
        parser.error('Expected at least one team in each of train, validation and test')
    fingerprint = dataset_fingerprint(episodes)
    encoder, config, schema, contract = build_encoder(args.arm, args.schema, args.representation)
    split_teams_manifest = {name: sorted({item.team_id for item in items}) for name, items in split.items()}
    split_stats = {}
    for name, items in split.items():
        split_stats[name] = dict(teams=split_teams_manifest[name], episodes=len(items),
                                 decisions=sum(len(e.decisions) for e in items), wins=sum(e.y for e in items))
        print(f'{name}: {split_stats[name]}')
    manifest = dict(arm=args.arm, datasetFingerprint=fingerprint, splitSeed=args.split_seed,
                    split=split_stats, diagnostics=diagnostics, contract=contract)
    if args.dry_run:
        for items in split.values():
            for episode in items:
                encode_episodes([episode], encoder)
        if args.output:
            write_json(args.output, manifest)
        return
    rows = encode_episodes(split['train'], encoder)
    validation = encode_episodes(split['validation'], encoder)
    if len({row['y'] for row in rows}) != 2:
        parser.error('Training split needs both win and loss labels')
    stage_labels = {}
    for row in rows:
        stage_labels.setdefault(str(row['stageId']), []).append(row['y'])
    baseline = dict(overall=float(np.mean([row['y'] for row in rows])),
                    stages={stage: float(np.mean(labels)) for stage, labels in stage_labels.items()})
    hidden = 128
    model = ValueNetwork(encoder.space, encoder.representation, hidden=hidden)
    history, best_epoch = train(model, rows, validation, args.loss, args.seed, args.epochs,
                                args.patience, args.batch_size)
    args.output.mkdir(parents=True, exist_ok=True)
    torch.save(dict(version=CHECKPOINT_VERSION, weights=model.state_dict(), hidden=hidden,
                    encoderConfig=config, schema=schema, contract=contract, arm=args.arm, loss=args.loss,
                    datasetFingerprint=fingerprint, splitTeams=split_teams_manifest,
                    baselineRates=baseline, bestEpoch=best_epoch, modelSeed=args.seed), args.output / 'value.pt')
    manifest.update(loss=args.loss, history=history, bestEpoch=best_epoch, modelSeed=args.seed,
                    validation=summarize(validation, predict(model, validation), split['validation'], baseline))
    write_json(args.output / 'training.json', manifest)
    print(f'Best epoch {best_epoch}: {manifest["validation"]["overall"]}')


if __name__ == '__main__':
    main()
