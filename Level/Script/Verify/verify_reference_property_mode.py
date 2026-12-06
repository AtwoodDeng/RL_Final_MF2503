"""Isolate the property-masking side effect at fixed coverage and fixed weights.

Loads the trained `state_ref` checkpoint and re-evaluates the identical 400 cases
twice: once with the property row masked (the mode it was trained under) and once
with the row kept and the prior added on top. Same weights, same cases, same
library, so the difference is attributable to masking alone.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy

import numpy as np

from level_challenge.bridge import BattleBridge
from level_challenge.config import REPO, OUT, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.reward_progress import load_reward_config
from Train.train_reference_comparison import HISTORIES, allowed_timeout, win_flag
from sb3_contrib import MaskablePPO

REWARD = load_reward_config(REPO / 'Research/Level/Script/configs/reward_original.json')
REFERENCE = REPO / 'Docs/Analysis/Skill/Latest/skill_benchmark_reference_v1.json'
RUNTIME = REPO / 'out/BattleLab/level_harness_historical_core/P10Battle.Harness.dll'
MODES = ('mask_when_reference_present_v1', 'additive_v1')


def evaluate(model, encoder, teams, cases, stage, tag):
    rows, hits, decisions = [], 0, 0
    with BattleBridge(RUNTIME, HISTORIES[stage] / 'frozen/data', OUT / 'tmp_property_mode' / tag,
                      snapshot_schema=4) as bridge:
        encoder.validate_bridge(bridge)
        router = DecisionRouter(encoder)
        for case in cases:
            config = copy.deepcopy(teams[case['teamId']])
            config.update(seed=case['seed'], waveSeed=case['waveSeed'])
            message = bridge.reset(config, OUT / 'tmp_property_mode' / tag / case['caseId'],
                                   case['caseId'], artifacts='summary')
            router.records.clear()
            message, obs = router.advance(message, bridge)
            while message['type'] == 'decision':
                decisions += 1
                hits += int(np.count_nonzero(np.any(obs['skill_reference'] != 0, axis=1)))
                action, _ = model.predict(obs, deterministic=True, action_masks=obs['mask'].astype(bool))
                message = bridge.step(int(action))
                message, obs = router.advance(message, bridge)
            rows.append(dict(caseId=case['caseId'], winFlag=win_flag(message),
                             timeoutCountedAsFailure=allowed_timeout(message)))
    return rows, hits, decisions


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--checkpoint', required=True)
    parser.add_argument('--stage', type=int, required=True)
    parser.add_argument('--cases', type=int, default=400)
    args = parser.parse_args()

    source = HISTORIES[args.stage]
    config = read_json(source / 'config/experiment.json')
    schema = read_json(source / 'config/schema.json')
    teams = {p.stem: read_json(p) for p in sorted((source / 'config/teams').glob('*.json'))}
    cases = read_json(source / 'config/evaluation_cases.json')[:args.cases]

    model = MaskablePPO.load(args.checkpoint, device='cpu')
    loaded_params = sum(p.numel() for p in model.policy.parameters())
    print('checkpoint', args.checkpoint, 'parameters', loaded_params, flush=True)

    results = {}
    for mode in MODES:
        encoder, _, _ = encoder_for(
            dict(obsVersion=schema['version'], representation=config['representation'], reward=REWARD,
                 stateInput=dict(enabled=True),
                 skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(REFERENCE),
                                       propertyEffects=mode)), schema)
        trained_on = read_json(args.checkpoint.replace('.zip', '.manifest.json')) \
            if False else None
        rows, hits, decisions = evaluate(model, encoder, teams, cases, args.stage, f'{args.stage}_{mode}')
        rate = sum(r['winFlag'] for r in rows) / len(rows)
        results[mode] = dict(rows=rows, rate=rate, wins=sum(r['winFlag'] for r in rows),
                             hits=hits, decisions=decisions)
        print(f'{mode}: {rate:.4%} ({results[mode]["wins"]}/{len(rows)}) '
              f'referenceHits={hits}/{decisions}', flush=True)

    a = {r['caseId']: r['winFlag'] for r in results[MODES[0]]['rows']}
    b = {r['caseId']: r['winFlag'] for r in results[MODES[1]]['rows']}
    keys = sorted(a)
    diff = np.array([a[k] - b[k] for k in keys], dtype=float)
    sd = float(diff.std(ddof=1)) if len(keys) > 1 else 0.
    payload = dict(stage=args.stage, checkpoint=args.checkpoint, cases=len(keys),
                   maskRate=results[MODES[0]]['rate'], additiveRate=results[MODES[1]]['rate'],
                   pairedDelta=float(diff.mean()), pairedSE=sd / np.sqrt(len(keys)),
                   maskOnlyWins=int(sum(1 for k in keys if a[k] and not b[k])),
                   additiveOnlyWins=int(sum(1 for k in keys if b[k] and not a[k])),
                   referenceHits=dict(mask=results[MODES[0]]['hits'],
                                      additive=results[MODES[1]]['hits']))
    write_json(OUT / f'reference_property_mode_{args.stage}.json', payload)
    print('paired mask-additive', f'{payload["pairedDelta"]:+.4f}',
          f'±{payload["pairedSE"]:.4f}',
          f'(mask only {payload["maskOnlyWins"]} / additive only {payload["additiveOnlyWins"]})')


if __name__ == '__main__':
    main()