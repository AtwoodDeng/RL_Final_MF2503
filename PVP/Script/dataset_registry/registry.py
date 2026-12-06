"""Read-only integrity-checked access to published PVP datasets."""
import hashlib
import json
from pathlib import Path


def sha(path):
    h = hashlib.sha256()
    with Path(path).open('rb') as f:
        for block in iter(lambda: f.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def read(path):
    return json.loads(Path(path).read_text(encoding='utf-8'))


def load(path):
    root = Path(path).resolve()
    if (root / 'READY').read_text().strip() != sha(root / 'manifest.json'):
        raise ValueError('Manifest hash mismatch')
    manifest = read(root / 'manifest.json')
    if manifest['schema'] != 'pvp_dataset_v1':
        raise ValueError('Unsupported dataset schema')
    for relative, expected in manifest['files'].items():
        target = (root / relative).resolve()
        if not target.is_relative_to(root) or sha(target) != expected:
            raise ValueError(f'File integrity failure: {relative}')
    return manifest


def transition_shards(path, split):
    if split not in ('train', 'validation'):
        raise ValueError('Only train/validation transitions are available; test is context-only')
    manifest = load(path)
    return [Path(path) / p for p in manifest['files']
            if p.startswith(f'trajectories/{split}/') and p.endswith('.npz')]
