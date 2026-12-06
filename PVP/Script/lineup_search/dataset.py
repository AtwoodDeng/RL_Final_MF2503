"""Import only training-context trajectories, with grouped holdout and request deduplication."""
import hashlib
import json
from pathlib import Path
import numpy as np
from p10_pvp_v2.schemas import DraftCase, DraftState, digest
from p10_pvp_v2.catalog import BattleCatalog, FeatureVocabulary
from p10_pvp_v2.attributes import AttributeCalculator
from p10_pvp_v2.observation import SlimObservationEncoder
from p10_pvp_v2.rules import DraftRules
from .network import lineup_observations
from model_common.records import write_json


def grouped_split(case):
    # Exclude seed, id and display metadata: repeated base contexts stay together.
    candidates = sorted(case['candidates'], key=lambda hero: json.dumps(hero, sort_keys=True))
    context = {'candidates': candidates, 'opponent_slots': case['opponent_slots']}
    key = digest(context)
    return key, 'validation' if int(key[:8], 16) % 10 == 0 else 'train'


def build_dataset(source_runs, output, policy_ranges=None):
    output = Path(output)
    arrays = {k: [] for k in ('own_hero_ids', 'own_numeric', 'opponent_hero_ids', 'opponent_numeric')}
    labels, groups, splits, requests = [], [], [], []
    seen, provenance = {}, {}
    signature = None
    reference = None
    ignored = 0
    for run in map(Path, source_runs):
        def read(name):
            path = run / name
            provenance[str(path.resolve())] = hashlib.sha256(path.read_bytes()).hexdigest()
            return json.loads(path.read_text('utf-8'))
        manifest = read('manifest.json')
        if manifest.get('obs') != 'harness_entry_stats_pca8_v2':
            raise ValueError('Dataset importer expects a v2 raw training directory')
        cfg = read('resolved_config.json')
        projection, vocabulary, data = read('projection.json'), read('vocabulary.json'), read('catalog.json')
        current = {k: manifest[k] for k in ('data', 'binaries', 'layout', 'fps', 'arena_time', 'wave_seed_mode')}
        current.update(projection=projection, vocabulary=vocabulary, catalog=digest(data))
        if signature is not None and digest(current) != signature:
            raise ValueError('Source runs have incompatible resources, vocabulary or PCA')
        signature, reference = digest(current), current
        catalog = BattleCatalog(data)
        catalog.calculator = AttributeCalculator(cfg['battle']['snapshot'])
        if catalog.calculator.sources != projection['source_hashes']:
            raise ValueError('Attribute tables changed since the saved PCA was fitted')
        catalog.projection = projection
        encoder = SlimObservationEncoder(FeatureVocabulary(**vocabulary), catalog)
        rules = DraftRules(catalog)
        for trajectory in sorted((run / 'trajectories').glob('*.jsonl')):
            case_path = run / 'trajectory_cases' / trajectory.name
            for path in (trajectory, case_path):
                provenance[str(path.resolve())] = hashlib.sha256(path.read_bytes()).hexdigest()
            cases = {}
            with case_path.open(encoding='utf-8') as f:
                for line in f:
                    row = json.loads(line); cases[row['case_key']] = row['case']
            with trajectory.open(encoding='utf-8') as f:
                for line in f:
                    row = json.loads(line)
                    if policy_ranges is not None:
                        low, high = policy_ranges[str(run.resolve())]
                        if not low <= row['policy_version'] < high:
                            ignored += 1
                            continue
                    case = cases[row['case_key']]
                    if case['split'] != 'train':
                        ignored += 1
                        continue
                    battle = row['battle_result']
                    if (battle.get('completed') is not True or battle.get('errors') or battle.get('timedOut')
                            or battle.get('winTeam') not in (1, 2)):
                        raise ValueError('Invalid battle found in training trajectories')
                    reward = float(battle['winTeam'] == 1)
                    if row['reward'] != reward:
                        raise ValueError('Reward disagrees with battle result')
                    key = row['cache_key']
                    if key in seen:
                        if seen[key] != reward:
                            raise ValueError('Conflicting outcomes for identical battle request')
                        continue
                    seen[key] = reward
                    state = DraftState(DraftCase.from_dict(case))
                    rules.validate_case(state.case)
                    if len(row['selected_slots']) != 6:
                        raise ValueError('Incomplete lineup')
                    for action in row['selected_slots']:
                        rules.apply(state, action)
                    features = lineup_observations(encoder.encode(state), [state.selected_slots])
                    for name in arrays:
                        arrays[name].append(features[name][0])
                    group, split = grouped_split(case)
                    labels.append(reward); groups.append(group); splits.append(split); requests.append(key)
    if not labels or not {'train', 'validation'}.issubset(set(splits)):
        raise ValueError('Need nonempty training and grouped validation partitions')
    output.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(output / 'dataset.npz', **{k: np.asarray(v) for k,v in arrays.items()},
                        labels=np.asarray(labels, dtype=np.float32), groups=np.asarray(groups),
                        splits=np.asarray(splits), requests=np.asarray(requests))
    metadata = dict(schema='full_lineup_v2_v1', signature=signature, reference=reference,
                    source_hashes=provenance, examples=len(labels), ignored_nontraining=ignored,
                    training=splits.count('train'), validation=splits.count('validation'))
    write_json(output / 'dataset.json', metadata)
    return metadata
