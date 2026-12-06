"""Read-only coverage probe for the full skill database against real level streams.

Answers three separate questions and never mutates the database:

1. Would any candidate match if the certification gates were satisfied?
2. Which gate is actually binding right now?
3. For the tiny published benchmark library, what is the real hit rate?

The probe replays the exact matching rules of `observation_database.DatabaseEncoder`
but treats `referenceEligible`/`status`/`published` as observable rather than fatal.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy
import json
from collections import Counter
from pathlib import Path

import numpy as np

from level_challenge.bridge import BattleBridge
from level_challenge.config import REPO, read_json
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.reward_progress import load_reward_config
from Train.train_reference_comparison import HISTORIES

REWARD = load_reward_config(REPO / 'Research/Level/Script/configs/reward_original.json')
RELEASE = REPO / 'Analysis/Data/Latest/releases/20261204_131902_20261204_121000_skill_database'
RUNTIME = REPO / 'out/BattleLab/level_harness_historical_core/P10Battle.Harness.dll'
PROBE = 20
ROOT = REPO / 'out/BattleLab/level_challenge/tmp_db_probe'


def main():
    library = read_json(RELEASE / 'skill_references.json')
    records = {}
    for row in library['records']:
        records.setdefault(row['card'], []).append(row)
    print('library version', library.get('version'), 'published', library.get('published'),
          'fingerprint', library.get('fingerprint'), 'defaultProfiles', library.get('defaultProfiles'))
    print('records', len(library['records']), 'distinct cards', len(records))
    print('profile values', Counter(r.get('profile') for r in library['records']).most_common(6))
    print('ownerKind', Counter(r.get('ownerKind') for r in library['records']))
    print()

    for stage in (664111, 664210):
        source = HISTORIES[stage]
        config = read_json(source / 'config/experiment.json')
        schema = read_json(source / 'config/schema.json')
        teams = {p.stem: read_json(p) for p in sorted((source / 'config/teams').glob('*.json'))}
        cases = read_json(source / 'config/evaluation_cases.json')[:PROBE]
        encoder, _, _ = encoder_for(
            dict(obsVersion=schema['version'], representation=config['representation'], reward=REWARD,
                 stateInput=dict(enabled=True), skillDamageInput=dict(enabled=False)), schema)

        stats = Counter()
        card_hits = Counter()
        with BattleBridge(RUNTIME, source / 'frozen/data', ROOT / str(stage), snapshot_schema=4) as bridge:
            encoder.validate_bridge(bridge)
            router = DecisionRouter(encoder)
            for case in cases:
                team = copy.deepcopy(teams[case['teamId']])
                team.update(seed=case['seed'], waveSeed=case['waveSeed'])
                message = bridge.reset(team, ROOT / str(stage) / case['caseId'], case['caseId'],
                                       artifacts='summary')
                router.records.clear()
                message, obs = router.advance(message, bridge)
                while message['type'] == 'decision':
                    data = bridge.pending['data'] if bridge.pending else None
                    stats['decisions'] += 1
                    selected = set(data.get('selectedSkills', []))
                    for raw in data.get('candidates', []):
                        index = raw['candidateIndex']
                        if not obs['mask'][index]:
                            continue
                        stats['candidates'] += 1
                        key = raw.get('rawCardKey')
                        rows = records.get(key, [])
                        if not rows:
                            continue
                        stats['card_known'] += 1
                        card_hits[key] += 1
                        semantic = data['semantic']['candidates'][index]
                        for row in rows:
                            stats[f'owner_{row["ownerKind"]}'] += 1
                            if row['ownerKind'] == 'camp':
                                if semantic['category'] != 'CampSkill':
                                    stats['reject_camp_category'] += 1
                                    continue
                            else:
                                if str(raw.get('target')) != str(row['subject']['unitId']):
                                    stats['reject_target'] += 1
                                    continue
                                if not any(str(u['unitId']) == str(row['subject']['unitId']) and u.get('alive')
                                           for u in data['team']):
                                    stats['reject_dead'] += 1
                                    continue
                            if not set(row['prerequisites']).issubset(selected):
                                stats['reject_prerequisite'] += 1
                                continue
                            stats['data_level_match'] += 1
                            if row.get('referenceEligible') is True:
                                stats['eligible_match'] += 1
                            if row.get('status') == 'verified':
                                stats['verified_match'] += 1
                            if row['pairedN'] >= 30 and row['pairedN'] == row['plannedN']:
                                stats['complete_pair_match'] += 1
                    message = bridge.step(0)
                    message, obs = router.advance(message, bridge)
        print(f'--- stage {stage} ({PROBE} episodes) ---')
        for key in ('decisions', 'candidates', 'card_known', 'data_level_match',
                    'complete_pair_match', 'eligible_match', 'verified_match',
                    'reject_camp_category', 'reject_target', 'reject_dead', 'reject_prerequisite'):
            print(f'  {key:<24} {stats[key]}')
        print(f'  distinct cards seen        {len(card_hits)}')
        print()


if __name__ == '__main__':
    main()