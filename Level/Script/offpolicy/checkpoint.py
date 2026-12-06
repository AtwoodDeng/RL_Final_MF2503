"""Versioned checkpoints published at completed episode boundaries."""

import copy
import json
import os
from pathlib import Path
import pickle
import shutil
from uuid import uuid4
from zipfile import BadZipFile

import numpy as np
import torch

FORMAT_VERSION = 1
_MANIFEST = 'manifest.json'
_AGENT = 'agent.pt'
_REPLAY = 'replay.npz'
_REPLAY_META = 'replay.json'


def _json_default(value):
    if isinstance(value, np.generic):
        return value.item()
    if isinstance(value, np.ndarray) and not value.dtype.hasobject:
        return value.tolist()
    raise TypeError(f'{type(value).__name__} cannot be stored in checkpoint JSON')


def _json_text(value):
    return json.dumps(value, default=_json_default, ensure_ascii=False, allow_nan=False,
                      indent=2) + '\n'


def _read_json(path):
    try:
        value = json.loads(path.read_text(encoding='utf-8'))
    except (OSError, UnicodeError, ValueError) as exc:
        raise ValueError(f'Invalid checkpoint metadata {path}: {exc}') from exc
    if not isinstance(value, dict):
        raise ValueError(f'Invalid checkpoint metadata {path}: expected a JSON object')
    return value


def _first_difference(expected, actual, field):
    if type(expected) is not type(actual):
        return field
    if isinstance(expected, dict):
        for key in expected.keys() | actual.keys():
            child = f'{field}.{key}'
            if key not in expected or key not in actual:
                return child
            difference = _first_difference(expected[key], actual[key], child)
            if difference:
                return difference
    elif isinstance(expected, list):
        if len(expected) != len(actual):
            return field
        for i, (left, right) in enumerate(zip(expected, actual)):
            difference = _first_difference(left, right, f'{field}[{i}]')
            if difference:
                return difference
    elif expected != actual:
        return field
    return None


def _verify_equal(expected, actual, field):
    difference = _first_difference(json.loads(_json_text(expected)), actual, field)
    if difference:
        raise ValueError(f'Checkpoint mismatch at {difference}')


def read_manifest(path):
    """Read a current manifest and check the promised artifacts exist."""
    path = Path(path)
    if path.suffix.lower() == '.zip' and not path.is_dir():
        raise ValueError('SB3 zip is incompatible with the offpolicy checkpoint format')
    if not (path / _MANIFEST).is_file():
        if path.exists():
            raise ValueError('Legacy or incomplete offpolicy checkpoint: missing versioned '
                             'manifest and exact resume state (replay, RNGs, schedule)')
        raise ValueError(f'Offpolicy checkpoint does not exist: {path}')
    manifest = _read_json(path / _MANIFEST)
    version = manifest.get('formatVersion')
    if type(version) is not int or version != FORMAT_VERSION:
        raise ValueError(f'Unsupported offpolicy checkpoint formatVersion={version!r}; '
                         'exact resume requires replay, RNGs and schedule state')
    fields = {'identity': dict, 'agentConfig': dict, 'trainingState': dict,
              'rngs': dict, 'hasReplay': bool, 'representation': str}
    for field, expected_type in fields.items():
        if not isinstance(manifest.get(field), expected_type):
            raise ValueError(f'Invalid checkpoint manifest field {field}')
    files = [_AGENT]
    if manifest['hasReplay']:
        files.extend((_REPLAY, _REPLAY_META))
    for filename in files:
        if not (path / filename).is_file():
            raise ValueError(f'Offpolicy checkpoint is missing required file {filename}')
    return manifest


def save_checkpoint(path, identity, agent, replay, state, rngs):
    """Publish to a fresh path, using replay=None for a weights-only export.

    Identity contains the caller's frozen training contracts. State contains
    counters, position in the training schedule and other mutable run state.
    The named NumPy Generators in rngs must be supplied again when resuming.
    """
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.exists() or path.is_symlink():
        raise FileExistsError(f'Checkpoint path already exists: {path}')
    if not isinstance(identity, dict) or not isinstance(state, dict):
        raise TypeError('Checkpoint identity and state must be dictionaries')
    if replay is None:
        model = {'online': agent.online.state_dict()}
        rng_state = {}
    else:
        model = dict(agent.state_dict())
        model['lastLoss'] = agent.last_loss
        model['torchCpuRng'] = torch.get_rng_state()
        model['torchCudaRng'] = (torch.cuda.get_rng_state_all()
                                 if agent.device.type == 'cuda' else [])
        rng_state = {name: rng.bit_generator.state for name, rng in rngs.items()}
    manifest = dict(formatVersion=FORMAT_VERSION, identity=identity,
                    agentConfig=agent.config.to_dict(), representation=agent.representation,
                    hasReplay=replay is not None, trainingState=state, rngs=rng_state)
    staging = path.parent / f'.checkpoint-{uuid4().hex}'
    # On Windows, inherit the parent's DACL, including any workspace grants.
    staging.mkdir(mode=0o777 if os.name == 'nt' else 0o700)
    try:
        torch.save(model, staging / _AGENT)
        if replay is not None:
            replay.save(staging / _REPLAY, staging / _REPLAY_META)
        (staging / _MANIFEST).write_text(_json_text(manifest), encoding='utf-8')
        # Existing checkpoints are nonempty directories. rename publishes the
        # complete directory in one operation and cannot replace those runs.
        os.rename(staging, path)
    except BaseException:
        shutil.rmtree(staging)
        raise
    return path


def _read_model(path):
    try:
        model = torch.load(Path(path) / _AGENT, map_location='cpu', weights_only=True)
    except (OSError, RuntimeError, EOFError, pickle.UnpicklingError, ValueError) as exc:
        raise ValueError(f'Invalid offpolicy checkpoint model: {exc}') from exc
    if not isinstance(model, dict) or not isinstance(model.get('online'), dict):
        raise ValueError('Invalid offpolicy checkpoint model: missing online weights')
    return model


def load_agent(path, agent):
    """Load online weights for evaluation and return the manifest."""
    manifest = read_manifest(path)
    for key in ('algo', 'quantiles'):
        _verify_equal(getattr(agent.config, key), manifest['agentConfig'].get(key),
                      f'agentConfig.{key}')
    _verify_equal(agent.representation, manifest['representation'], 'representation')
    model = _read_model(path)
    agent.online.load_state_dict(model['online'])
    return manifest


def load_checkpoint(path, identity, agent, replay, rngs):
    """Restore a training checkpoint and return its completed-boundary state."""
    manifest = read_manifest(path)
    if not manifest['hasReplay']:
        raise ValueError('Cannot resume a weights-only checkpoint: missing replay and training RNG state')
    if replay is None:
        raise ValueError('Resume requires a replay buffer')
    _verify_equal(identity, manifest['identity'], 'identity')
    _verify_equal(agent.config.to_dict(), manifest['agentConfig'], 'agentConfig')
    _verify_equal(agent.representation, manifest['representation'], 'representation')
    saved_rngs = manifest['rngs']
    if saved_rngs.keys() != rngs.keys():
        raise ValueError('Checkpoint RNG names mismatch')
    for name, rng in rngs.items():
        try:
            copy.deepcopy(rng.bit_generator).state = saved_rngs[name]
        except (TypeError, ValueError, KeyError, IndexError, OverflowError) as exc:
            raise ValueError(f'Invalid checkpoint RNG state for {name}: {exc}') from exc

    model = _read_model(path)
    required = ('algo', 'quantiles', 'target', 'optimizer', 'updates', 'config',
                'lastLoss', 'torchCpuRng', 'torchCudaRng')
    for key in required:
        if key not in model:
            raise ValueError(f'Offpolicy checkpoint is missing training model field {key}')
    _verify_equal(manifest['agentConfig'], model['config'], 'model.config')
    _verify_equal(agent.config.algo, model['algo'], 'model.algo')
    _verify_equal(agent.config.quantiles, model['quantiles'], 'model.quantiles')
    try:
        torch.Generator().set_state(model['torchCpuRng'])
    except (TypeError, RuntimeError) as exc:
        raise ValueError(f'Invalid checkpoint Torch CPU RNG: {exc}') from exc
    cuda_rng = model['torchCudaRng']
    active_devices = torch.cuda.device_count() if agent.device.type == 'cuda' else 0
    if not isinstance(cuda_rng, list) or len(cuda_rng) != active_devices:
        raise ValueError('Checkpoint Torch CUDA RNG device count mismatch')
    for index, state in enumerate(cuda_rng):
        try:
            torch.Generator(device=f'cuda:{index}').set_state(state)
        except (TypeError, RuntimeError) as exc:
            raise ValueError(f'Invalid checkpoint Torch CUDA RNG on device {index}: {exc}') from exc

    path = Path(path)
    try:
        replay.load(path / _REPLAY, path / _REPLAY_META)
    except (OSError, EOFError, BadZipFile, KeyError, TypeError, ValueError) as exc:
        raise ValueError(f'Invalid offpolicy checkpoint replay: {exc}') from exc
    agent.load_state_dict(model)
    agent.last_loss = model['lastLoss']
    for name, rng in rngs.items():
        rng.bit_generator.state = saved_rngs[name]
    torch.set_rng_state(model['torchCpuRng'])
    if cuda_rng:
        torch.cuda.set_rng_state_all(cuda_rng)
    return manifest['trainingState']
