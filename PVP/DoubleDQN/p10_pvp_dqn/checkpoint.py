import json
import os
import random
import time
from pathlib import Path
import numpy as np
import torch
from .adapter import write_json


def resolve_checkpoint(path):
    path = Path(path).resolve()
    if path.is_dir() and not (path / 'training.pt').exists():
        path = path / 'latest.json'
    if path.suffix == '.json':
        path = Path(json.loads(path.read_text(encoding='utf-8'))['path'])
    if not (path / 'training.pt').exists():
        raise ValueError('Expected a Double DQN checkpoint containing training.pt')
    return path


def pointer(root, name, folder):
    temp = root / f'{name}.tmp'
    write_json(temp, {'path': str(folder.resolve())})
    os.replace(temp, root / f'{name}.json')


def rng_state():
    return dict(python=random.getstate(), numpy=np.random.get_state(), torch=torch.get_rng_state(),
                cuda=torch.cuda.get_rng_state_all() if torch.cuda.is_available() else None)


def restore_rng(state):
    random.setstate(state['python']); np.random.set_state(state['numpy']); torch.set_rng_state(state['torch'])
    if state['cuda'] is not None and torch.cuda.is_available():
        torch.cuda.set_rng_state_all(state['cuda'])


def save_checkpoint(root, config, manifest, online, target, optimizer, replay, rng, workers, counters, best):
    folder = root / f"episode_{counters['episodes']:08}_{time.time_ns()}"
    folder.mkdir()
    write_json(folder / 'config.json', config.to_dict())
    write_json(folder / 'manifest.json', manifest)
    torch.save(online.state_dict(), folder / 'policy.pt')
    if best is not None:
        torch.save(best['weights'], folder / 'best_policy.pt')
    torch.save(dict(online=online.state_dict(), target=target.state_dict(), optimizer=optimizer.state_dict(),
                    replay=replay.state_dict(), exploration_rng=rng.bit_generator.state, rng=rng_state(),
                    workers=workers, counters=counters, best=best), folder / 'training.pt')
    pointer(root, 'latest', folder)
    return folder


def load_checkpoint(folder, manifest):
    saved = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    if saved != manifest:
        raise ValueError('DQN environment/source/config manifest mismatch; start a new run')
    # Local trusted checkpoint only: contains NumPy and Python RNG/replay objects.
    return torch.load(folder / 'training.pt', map_location='cpu', weights_only=False)
