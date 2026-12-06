"""Check published hashes, split isolation and serialized transition continuity."""
import json
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import numpy as np
from dataset_registry.registry import load, read


def verify(root):
    root = Path(root)
    manifest = load(root)
    members = {s: read(root / f'splits/{s}.json') for s in ('train', 'validation', 'test')}
    groups = {s: {x['group_id'] for x in rows} for s, rows in members.items()}
    for a, b in [('train', 'validation'), ('train', 'test'), ('validation', 'test')]:
        if groups[a] & groups[b]:
            raise ValueError('Split leakage')
    total = 0
    for split in ('train', 'validation'):
        expected = {x['sample_id'] for x in members[split] if x['role'] == 'labeled_episode'}
        seen = set()
        for path in sorted((root / 'trajectories' / split).glob('*.npz')):
            with np.load(path, allow_pickle=False) as z:
                data = {k: z[k] for k in z.files}
            n = len(data['action'])
            if n % 6 or any(len(v) != n for v in data.values()):
                raise ValueError('Incomplete serialized episode')
            if not np.array_equal(data['step'], np.tile(np.arange(6), n // 6)):
                raise ValueError('Step order mismatch')
            if not np.array_equal(data['done'], data['step'] == 5):
                raise ValueError('Terminal flags mismatch')
            if not data['mask'][np.arange(n), data['action']].all():
                raise ValueError('Illegal serialized actions')
            if data['next_mask'][data['done']].any() or not data['next_mask'][~data['done']].any(axis=1).all():
                raise ValueError('Next mask mismatch')
            if np.any(data['reward'][~data['done']] != 0) or not np.isin(data['reward'], [0, 1]).all():
                raise ValueError('Reward mismatch')
            for key in [k for k in data if k.startswith('obs__')]:
                nxt = 'next_' + key
                if not np.isfinite(data[key]).all() or not np.isfinite(data[nxt]).all():
                    raise ValueError('Nonfinite values')
                ids = np.flatnonzero(~data['done'])
                if not np.array_equal(data[nxt][ids], data[key][ids + 1]):
                    raise ValueError('Observation continuity mismatch')
            ids = data['episode_id'].reshape(-1, 6)
            if not (ids == ids[:, :1]).all() or len(set(ids[:, 0])) != len(ids):
                raise ValueError('Episode identity mismatch')
            if seen & set(ids[:, 0]):
                raise ValueError('Duplicate episode between shards')
            seen.update(ids[:, 0])
            total += n
        if seen != expected:
            raise ValueError('Split membership mismatch')
    if total != manifest['counts']['transitions']:
        raise ValueError('Transition total mismatch')
    with np.load(root / 'features/dataset.npz', allow_pickle=False) as z:
        for split in ('train', 'validation'):
            actual = set(z['requests'][z['splits'] == split])
            expected = {x['sample_id'] for x in members[split] if x['role'] == 'labeled_episode'}
            if actual != expected:
                raise ValueError('Prediction and replay splits differ')
        if len(z['labels']) != manifest['counts']['retained_episodes']:
            raise ValueError('Prediction sample count mismatch')
    return dict(status='passed', checked_files=len(manifest['files']), transitions=total,
                checks=['sha256', 'split_isolation', 'episode_continuity', 'legal_actions',
                        'terminal_rewards', 'prediction_replay_membership'])


if __name__ == '__main__':
    print(json.dumps(verify(sys.argv[1]), ensure_ascii=False))
