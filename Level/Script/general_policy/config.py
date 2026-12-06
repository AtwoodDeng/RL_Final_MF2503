"""Frozen input preparation and run paths for S25."""
from datetime import datetime
from pathlib import Path
from uuid import uuid4

from Audit.audit_minimal_events import audit
from level_challenge.config import OUT, REPO, file_hash, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.observation_skill_value import resolve_library_path
from level_challenge.schema_minimal_events import create_schema

ROOT = OUT / 'general_policy'
TARGETS = (667301, 668301)
STAGES = (*range(661301, 665302, 1000), *TARGETS)
PREP = OUT / 'results/_local/20261205_171800_mixed30_multiseed_prepare_9403ec/config'
HISTORY = {
    667301: (87.0, 86.8, 81.8),
    668301: (81.0, 80.8, 80.2),
}
PPO = dict(n_steps=100, batch_size=100, n_epochs=2, learning_rate=0.0003,
           gamma=1.0, gae_lambda=0.95, clip_range=0.2, ent_coef=0.0,
           vf_coef=0.5, max_grad_norm=0.5)
REWARD = dict(mode='r3', alpha=1, valueWeight=0, gamma=1, terminalBonus=0)


def new_run():
    path = ROOT / f'{datetime.now():%Y%m%d_%H%M%S}_{uuid4().hex[:8]}'
    path.mkdir(parents=True, exist_ok=False)
    return path


def existing_run(run_id):
    path = (ROOT / run_id).resolve()
    if path.parent != ROOT.resolve() or not (path / 'config.json').is_file():
        raise ValueError('Expected an existing S25 run identifier')
    return path


def prepare(path, init_seed, data_seed):
    hashes = read_json(PREP / 'frozen_hashes.json')
    for name, expected in hashes.items():
        if file_hash(PREP.parent / name) != expected:
            raise ValueError(f'Frozen input changed: {name}')
    schema = create_schema('minimal_events_embedding', audit(read_json(PREP / 'catalog.json'), STAGES))
    reference = resolve_library_path()
    options = dict(obsVersion='level_minimal_events_v4', representation='minimal_events_embedding',
                   stateInput=dict(enabled=True, tier='v9-RH'), progressInput=dict(enabled=True),
                   skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(reference)))
    encoder, _, contract = encoder_for(options, schema)
    if (contract['networkVersion'] != 'minimal_events_progress_candidate_v12'
            or encoder.space['state_extra'].shape != (118,)):
        raise ValueError('Unexpected S25 observation contract')
    teams = {}
    cases = {}
    for stage in STAGES:
        if stage in TARGETS:
            team_file = PREP / f'teams_{stage}.json'
            case_file = PREP / f'cases_{stage}.json'
            teams[str(stage)] = read_json(team_file)
            cases[str(stage)] = read_json(case_file)
            if len(cases[str(stage)]) != 500:
                raise ValueError(f'Unexpected historical case count: {stage}')
            for source in (team_file, case_file):
                hashes[str(source.relative_to(PREP.parent))] = file_hash(source)
        else:
            directory = REPO / f'Research/Level/Script/configs/event_suite/teams/{stage}'
            teams[str(stage)] = {f.stem: read_json(f) for f in sorted(directory.glob('T*.json'))}
        if len(teams[str(stage)]) != 20:
            raise ValueError(f'Expected 20 rosters: {stage}')
        for config in teams[str(stage)].values():
            if config['stageId'] != stage:
                raise ValueError(f'Roster stage mismatch: {stage}')
            config['layoutFile'] = str(PREP / 'layout.json')
    manifest = dict(options=options, contract=contract, schema=schema, teams=teams, cases=cases,
                    initSeed=init_seed, dataSeed=data_seed, ppo=PPO, reward=REWARD,
                    referenceHash=file_hash(reference), frozenHashes=hashes)
    write_json(path / 'config.json', manifest)
    return manifest


def load_manifest(path):
    manifest = read_json(path / 'config.json')
    for name, expected in manifest['frozenHashes'].items():
        if file_hash(PREP.parent / name) != expected:
            raise ValueError(f'Frozen input changed: {name}')
    if file_hash(manifest['options']['skillDamageInput']['reference']) != manifest['referenceHash']:
        raise ValueError('Skill reference changed')
    return manifest
