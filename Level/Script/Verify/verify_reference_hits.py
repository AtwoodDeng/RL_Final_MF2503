"""Throwaway probe: does the published skill-value library hit anything on 664111/664210?"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy

import numpy as np

from level_challenge.bridge import BattleBridge
from level_challenge.config import REPO, read_json
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.reward_progress import load_reward_config
from Train.train_reference_comparison import HISTORIES

REWARD = load_reward_config(REPO / 'Research/Level/Script/configs/reward_original.json')
PUBLISHED = REPO / 'Docs/Analysis/Skill/Latest/skill_benchmark_reference_v1.json'
PROBE = 20
runtime = REPO / 'out/BattleLab/level_harness_historical_core/P10Battle.Harness.dll'
root = REPO / 'out/BattleLab/level_challenge/tmp_reference_probe'

for stage in (664111, 664210):
    src = HISTORIES[stage]
    cfg = read_json(src / 'config/experiment.json')
    schema = read_json(src / 'config/schema.json')
    teams = {p.stem: read_json(p) for p in sorted((src / 'config/teams').glob('*.json'))}
    cases = read_json(src / 'config/evaluation_cases.json')[:PROBE]
    encoder, _, _ = encoder_for(
        dict(obsVersion=schema['version'], representation=cfg['representation'], reward=REWARD,
             stateInput=dict(enabled=True),
             skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(PUBLISHED))), schema)
    hits = decisions = 0
    with BattleBridge(runtime, src / 'frozen/data', root / str(stage), snapshot_schema=4) as bridge:
        encoder.validate_bridge(bridge)
        router = DecisionRouter(encoder)
        for case in cases:
            config = copy.deepcopy(teams[case['teamId']])
            config.update(seed=case['seed'], waveSeed=case['waveSeed'])
            message = bridge.reset(config, root / str(stage) / case['caseId'], case['caseId'],
                                   artifacts='summary')
            router.records.clear()
            message, obs = router.advance(message, bridge)
            while message['type'] == 'decision':
                decisions += 1
                hits += int(np.count_nonzero(np.any(obs['skill_reference'] != 0, axis=1)))
                message = bridge.step(0)
                message, obs = router.advance(message, bridge)
    print('stage', stage, 'episodes', len(cases), 'decisions', decisions,
          'candidateReferenceHits', hits, 'hitRate', round(hits / max(decisions, 1), 4),
          'coverage', encoder.coverage)
