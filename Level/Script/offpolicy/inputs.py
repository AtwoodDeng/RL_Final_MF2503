"""Frozen inputs shared by training and evaluation."""
from itertools import product
from pathlib import Path

import numpy as np

from level_challenge.config import OUT, REPO, digest, file_hash, read_json, runtime_hash, validate_config
from level_challenge.contracts import encoder_for
from level_challenge.reward_progress import reward_contract
from level_challenge.schema_minimal_events import REPRESENTATIONS, VERSION, create_schema

HARNESS = REPO / 'out/BattleLab/level_harness/P10Battle.Harness.dll'
DEFAULT_REPRESENTATION = 'minimal_events_embedding'
EMBEDDING_BLOCKS = {'hero_tokens', 'attribute_levels'}
BASE_BLOCKS = {'context', 'candidates', 'effects', 'banked', 'mask'}


def build_encoder(config, schema):
    if config.get('obsVersion') != VERSION or config.get('representation') not in REPRESENTATIONS:
        raise ValueError('offpolicy requires a V4 base obsVersion and representation')
    extras = set(config) - {'obsVersion', 'representation', 'progressInput'}
    if extras:
        raise ValueError(f'Unsupported offpolicy observation fields: {sorted(extras)}')
    progress = config.get('progressInput', {})
    if not isinstance(progress, dict):
        raise ValueError('progressInput must be an object')
    encoder, snapshot_schema, contract = encoder_for(config, schema)
    expected = BASE_BLOCKS | (EMBEDDING_BLOCKS if encoder.representation.endswith('embedding') else {'team'})
    if progress.get('enabled'):
        expected.add('progress_extra')
    if set(encoder.space.spaces) != expected:
        raise ValueError(f'Unexpected offpolicy observation blocks: {sorted(set(encoder.space.spaces) ^ expected)}')
    return encoder, snapshot_schema, contract


def q_network_version(encoder):
    from .networks import network_version

    return network_version(getattr(encoder, 'space', encoder))


def obs_size(encoder):
    return sum(int(np.prod(spec.shape)) for name, spec in encoder.space.spaces.items() if name != 'mask')


def resolve_schema(representation, path):
    return read_json(path) if path else create_schema(representation)


def resolve_snapshot(schema, path=None, manifest_hash=None):
    want = schema['registry']['dataFingerprint']
    candidates = [Path(path).resolve()] if path else sorted(
        OUT.glob('results/_local/*/config/data_*'), reverse=True)
    for folder in candidates:
        manifest = folder / 'manifest.json'
        if manifest.is_file() and read_json(manifest).get('sha256') == want:
            if manifest_hash is None or file_hash(manifest) == manifest_hash:
                return folder.resolve()
    suffix = f' and checkpoint manifest {manifest_hash}' if manifest_hash else ''
    raise ValueError(f'No frozen snapshot matches registry fingerprint {want}{suffix}; check --snapshot')


def input_identity(harness, snapshot):
    return dict(runtimeHash=runtime_hash(harness), snapshotManifestHash=file_hash(snapshot / 'manifest.json'))


def int_list(text):
    values = [int(value) for value in text.split(',')]
    if len(set(values)) != len(values):
        raise ValueError('Duplicate IDs or seeds in input list')
    return values


def load_cases(path, stages=None):
    if path:
        data = read_json(path)
        candidates = data if isinstance(data, list) else data.get('cases', [data])
    else:
        candidates = []
        for stage in stages or []:
            for name in ('stage66', 'stage66_v4'):
                case_path = OUT / name / 'config' / f'{stage}.json'
                if case_path.is_file():
                    candidates.append(read_json(case_path))
                    break
            else:
                raise ValueError(f'No prepared stage config for {stage}')
    if not isinstance(candidates, list) or not candidates:
        raise ValueError('Expected at least one prepared case')
    cases = []
    for config in candidates:
        item = dict(validate_config(config))
        layout = Path(item['layoutFile'])
        if not layout.is_absolute():
            layout = REPO / layout
        item['layoutFile'] = str(layout.resolve())
        cases.append(item)
    return cases


def schedule(cases, seeds, schema):
    rows = []
    seen = set()
    for config, seed in product(cases, seeds):
        stage = config['stageId']
        if stage not in schema['registry']['stageIds']:
            raise ValueError(f'Stage {stage} is outside the frozen V4 scope')
        team = str(config['teamId']) if config.get('teamId') is not None else digest(config['playerUnits'])
        key = (stage, team, seed)
        if key in seen:
            raise ValueError(f'Duplicate case identity {key}')
        seen.add(key)
        rows.append(dict(stageId=stage, teamId=team, seed=seed,
                         config={**config, 'seed': seed, 'waveSeed': seed},
                         layoutHash=file_hash(config['layoutFile'])))
    if not rows:
        raise ValueError('Empty case schedule')
    return rows


def offpolicy_reward_contract(mode='r0', *, progress_input=False, alpha=1.0):
    """Resolve an S26 mode or revalidate a recorded reward configuration."""
    if isinstance(mode, dict):
        config = mode
    else:
        config = dict(enabled=True, mode=mode, gamma=1.0)
        if mode == 'r3':
            config.update(alpha=alpha, valueWeight=0.0, terminalBonus=0.0)
    if config.get('mode') not in ('r0', 'r3') or config.get('enabled', True) is not True:
        raise ValueError('Offpolicy requires an enabled r0 or r3 reward')
    if config['mode'] == 'r3' and not progress_input:
        raise ValueError('R3 requires progress input (--progress-input)')
    contract = reward_contract(config)
    resolved = contract['rewardConfig']
    if resolved.get('valueWeight', 0.0) != 0.0:
        raise ValueError('Offpolicy requires valueWeight=0')
    if resolved['mode'] == 'r3' and resolved['alpha'] not in (0.0, 1.0):
        raise ValueError('S26 R3 requires alpha=1 or alpha=0 for the control test')
    return contract


def r0_contract():
    return offpolicy_reward_contract()
