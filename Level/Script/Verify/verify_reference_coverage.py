"""Read-only coverage probe: what the model actually sees from a reference library.

Uses the real encoder path (not a reimplementation), so the number reported is the
hit rate that reaches the network: candidates whose `skill_reference` row is
non-zero after every encoder gate has been applied.

Usage:
  python -B Research/Level/Script/Verify/verify_reference_coverage.py --library <skill_references.json>
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
from collections import Counter

import numpy as np

from level_challenge.bridge import BattleBridge
from level_challenge.config import REPO, OUT, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.reward_progress import load_reward_config
from Train.train_reference_comparison import HISTORIES

REWARD = load_reward_config(REPO / 'Research/Level/Script/configs/reward_original.json')
RUNTIME = REPO / 'out/BattleLab/level_harness_historical_core/P10Battle.Harness.dll'
ROOT = OUT / 'tmp_coverage'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--library', help='Explicit library; omit to use the single switch')
    parser.add_argument('--stages', default='664111,664210')
    parser.add_argument('--episodes', type=int, default=40)
    parser.add_argument('--state-input', action='store_true')
    args = parser.parse_args()
    stages = [int(s) for s in args.stages.split(',') if s]

    payload = dict(library=args.library or 'single-switch (published pointer)',
                   episodes=args.episodes, stages={})
    for stage in stages:
        source = HISTORIES[stage]
        config = read_json(source / 'config/experiment.json')
        schema = read_json(source / 'config/schema.json')
        teams = {p.stem: read_json(p) for p in sorted((source / 'config/teams').glob('*.json'))}
        cases = read_json(source / 'config/evaluation_cases.json')[:args.episodes]
        options = dict(obsVersion=schema['version'], representation=config['representation'],
                       reward=REWARD,
                       skillDamageInput=(dict(enabled=True, mode='benchmark', reference=args.library)
                                         if args.library else dict(enabled=True)))
        if args.state_input:
            options['stateInput'] = dict(enabled=True)
        encoder, _, contract = encoder_for(options, schema)

        stats = Counter()
        width = encoder.space.spaces['skill_reference'].shape[-1]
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
                    stats['decisions'] += 1
                    stats['legalCandidates'] += int(np.count_nonzero(obs['mask']))
                    referenced = int(np.count_nonzero(np.any(obs['skill_reference'] != 0, axis=1)))
                    stats['referencedCandidates'] += referenced
                    stats['decisionsWithReference'] += int(referenced > 0)
                    message = bridge.step(0)
                    message, obs = router.advance(message, bridge)

        result = dict(decisions=stats['decisions'], legalCandidates=stats['legalCandidates'],
                      referencedCandidates=stats['referencedCandidates'],
                      decisionsWithReference=stats['decisionsWithReference'],
                      candidateHitRate=stats['referencedCandidates'] / max(stats['legalCandidates'], 1),
                      decisionHitRate=stats['decisionsWithReference'] / max(stats['decisions'], 1),
                      referenceWidth=width,
                      networkVersion=contract.get('networkVersion'),
                      libraryVersion=(encoder.schema.get('skillDamageInput') or {}).get('libraryVersion'),
                      coverage=getattr(encoder, 'coverage', None))
        payload['stages'][stage] = result
        print(f'stage {stage}: decisions={result["decisions"]} candidates={result["legalCandidates"]} '
              f'referenced={result["referencedCandidates"]} '
              f'candidateHit={result["candidateHitRate"]:.4f} '
              f'decisionHit={result["decisionHitRate"]:.4f} width={width} '
              f'network={result["networkVersion"]}', flush=True)

    write_json(OUT / 'reference_coverage_latest.json', payload)


if __name__ == '__main__':
    main()