import argparse
import json
import sys
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
import numpy as np
import torch
from model_common.records import RunRecord, write_json
from lineup_search.network import MatchupPredictor


def metrics(model, data, indices):
    values = []
    model.eval()
    with torch.no_grad():
        for block in range(0, len(indices), 256):
            ids = indices[block:block+256]
            logits = model({k: torch.as_tensor(data[k][ids]) for k in
                            ('own_hero_ids', 'own_numeric', 'opponent_hero_ids', 'opponent_numeric')})
            values.extend(logits.sigmoid().tolist())
    p = np.clip(np.asarray(values), 1e-7, 1-1e-7)
    y = data['labels'][indices]
    bins = []
    for low in np.arange(0, 1, .1):
        selected = (p >= low) & (p < low+.1)
        if selected.any():
            bins.append(dict(lower=float(low), count=int(selected.sum()), predicted=float(p[selected].mean()),
                             observed=float(y[selected].mean())))
    return dict(log_loss=float(-(y*np.log(p)+(1-y)*np.log(1-p)).mean()),
                brier=float(((p-y)**2).mean()), calibration=bins), p


def fit(dataset, output, epochs=30, seed=2026120401, batch_size=128):
    if epochs <= 0 or batch_size <= 0:
        raise ValueError('epochs and batch_size must be positive')
    torch.set_num_threads(1); torch.manual_seed(seed)
    rng = np.random.default_rng(seed)
    dataset, output = Path(dataset), Path(output)
    metadata = json.loads((dataset / 'dataset.json').read_text('utf-8'))
    with np.load(dataset / 'dataset.npz', allow_pickle=False) as archive:
        data = {k: archive[k] for k in archive.files}
    train = np.flatnonzero(data['splits'] == 'train'); validation = np.flatnonzero(data['splits'] == 'validation')
    if not len(train) or not len(validation):
        raise ValueError('Training and validation partitions are required')
    if set(data['groups'][train]) & set(data['groups'][validation]):
        raise ValueError('Context leakage between partitions')
    if not np.isin(data['labels'], [0., 1.]).all():
        raise ValueError('Expected binary labels')
    config = dict(hero_embedding_dim=16, equipment_embedding_dim=8, unit_hidden_dim=128, context_hidden_dim=256)
    heroes = max(map(int, metadata['reference']['vocabulary']['heroes'].values()))+1
    model = MatchupPredictor(heroes, config)
    optimizer = torch.optim.Adam(model.parameters(), lr=3e-4)
    best = float('inf')
    output.mkdir(parents=True, exist_ok=True)
    for epoch in range(epochs):
        model.train()
        order = rng.permutation(train)
        for start in range(0, len(order), batch_size):
            indices = order[start:start+batch_size]
            logits = model({k: torch.as_tensor(data[k][indices]) for k in
                            ('own_hero_ids', 'own_numeric', 'opponent_hero_ids', 'opponent_numeric')})
            loss = torch.nn.functional.binary_cross_entropy_with_logits(logits, torch.as_tensor(data['labels'][indices]))
            if not torch.isfinite(loss):
                raise FloatingPointError('Nonfinite prediction loss')
            optimizer.zero_grad(); loss.backward()
            torch.nn.utils.clip_grad_norm_(model.parameters(), 1.)
            optimizer.step()
        result, probabilities = metrics(model, data, validation)
        with (output / 'metrics.jsonl').open('a', encoding='utf-8') as f:
            f.write(json.dumps(dict(epoch=epoch+1, **result))+'\n')
        if result['log_loss'] < best:
            best = result['log_loss']
            torch.save(dict(schema='full_lineup_v2_v1', weights=model.state_dict(), config=config,
                            heroes=heroes, metadata=metadata, epoch=epoch+1), output / 'best.pt')
            np.savez_compressed(output / 'validation_predictions.npz', probabilities=probabilities,
                                labels=data['labels'][validation], requests=data['requests'][validation])
    return dict(status='complete', epochs=epochs, validation_log_loss=best,
                training_examples=len(train), validation_examples=len(validation), test_evaluated=False)


def main(argv=None):
    p = argparse.ArgumentParser(description='Build grouped data or train full-lineup predictor')
    p.add_argument('command', choices=['prepare', 'train'])
    p.add_argument('--source-runs', nargs='+', help='v2 raw/training directories')
    p.add_argument('--dataset', help='Directory containing dataset.npz and dataset.json')
    p.add_argument('--epochs', type=int, default=30)
    p.add_argument('--seed', type=int, default=2026120401)
    args = p.parse_args(argv)
    if args.command == 'prepare' and not args.source_runs:
        p.error('--source-runs is required')
    if args.command == 'train' and not args.dataset:
        p.error('--dataset is required')
    record = RunRecord(Path(__file__).parent, args.command, vars(args))
    try:
        record.log('运行中', vars(args))
        if args.command == 'prepare':
            from lineup_search.dataset import build_dataset
            result = dict(status='complete', **build_dataset(args.source_runs, record.path / 'raw'))
        else:
            # Archive exact inputs once; prediction-only experiments never call BattleLab.
            import shutil
            for name in ('dataset.npz', 'dataset.json'):
                shutil.copy2(Path(args.dataset) / name, record.path / 'raw' / name)
            result = fit(record.path / 'raw', record.path / 'analysis', args.epochs, args.seed)
        record.finish(result)
        print(f'RUN_DIR={record.path}')
    except BaseException as exc:
        (record.path / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='failed', error=str(exc)))
        raise


if __name__ == '__main__':
    main()
