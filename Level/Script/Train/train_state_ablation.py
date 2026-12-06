"""Four-arm bounded comparison of the T0/T1 state input on 664111 and 664210.

Arms (all share one frozen runtime, data snapshot, case list and 20 teams):

  fixed0/1/2  constant candidate position, no training
  base        V4 minimal-events network, 5,000 decision steps
  state       V4 + T0/T1 state input (zero-initialised residual)
  state_ref   state + skill-value reference (benchmark mode, zero-initialised logit residual)

Every PPO arm starts from a bit-identical initial policy, so a difference between
arms cannot come from an initialisation lottery. Engineering only: these runs do
not grant formal training eligibility.

Usage:
  python -B Research/Level/Script/Train/train_state_ablation.py --dry-run
  python -B Research/Level/Script/Train/train_state_ablation.py
"""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
from pathlib import Path

import numpy as np
import torch

from level_challenge.config import REPO, OUT, read_json, write_json, digest
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.records import Experiment, now
from level_challenge.reward_progress import load_reward_config, reward_contract
from level_challenge.run_budget import RunBudget
from Train.train_reference_comparison import (HISTORIES, BoundedBridge, ComparisonReward,
                                        allowed_timeout, run_stage, win_flag)

STAGES = (664111, 664210)
STEPS = 5000
EVAL_INTERVAL = 2500
TRAIN_LIMIT = 2000
FIXED_POSITIONS = (0, 1, 2)
REFERENCE = REPO / 'Docs/Analysis/Skill/Latest/skill_benchmark_reference_v1.json'
HISTORICAL_RUNTIME = REPO / 'out/BattleLab/level_harness_historical_core'
REWARD = load_reward_config(REPO / 'Research/Level/Script/configs/reward_original.json')
EXCLUDED = ['recorder', 'update_rows', 'update_path', 'hook']

ARMS = {
    'base': dict(stateInput=dict(enabled=False), skillDamageInput=dict(enabled=False)),
    'skill': dict(stateInput=dict(enabled=False), skillDamageInput=dict(enabled=True)),
    'state': dict(stateInput=dict(enabled=True), skillDamageInput=dict(enabled=False)),
    'state_ref': dict(stateInput=dict(enabled=True),
                      skillDamageInput=dict(enabled=True, mode='benchmark', reference=str(REFERENCE))),
}


def arm_options(arm):
    options = copy.deepcopy(ARMS[arm])
    options['reward'] = REWARD
    return options


def budget_limits(fixed=False):
    limits = {}
    for stage in STAGES:
        if fixed:
            limits[f'{stage}.fixed'] = 400 * len(FIXED_POSITIONS)
        else:
            limits.update({f'{stage}.train': 900, f'{stage}.eval': 1300, f'{stage}.replay': 5})
    limits['total'] = sum(limits.values())
    return limits


def fixed_position(stage, position, campaign, budget):
    """Constant candidate position; falls back to the first legal index."""
    source = HISTORIES[stage]
    cfg = read_json(source / 'config/experiment.json')
    schema = read_json(source / 'config/schema.json')
    cases = read_json(source / 'config/evaluation_cases.json')
    teams = {p.stem: read_json(p) for p in sorted((source / 'config/teams').glob('*.json'))}
    encoder, _, _ = encoder_for(dict(obsVersion=schema['version'], representation=cfg['representation'],
                                     reward=REWARD, **ARMS['base']), schema)
    runtime = campaign.path / 'config/runtime/P10Battle.Harness.dll'
    snapshot = source / 'frozen/data'
    rows = []
    with BoundedBridge(runtime, snapshot, campaign.path / f'logs/fixed{position}_{stage}',
                       snapshot_schema=4, budget=budget, bucket=f'{stage}.fixed',
                       record_transport=False) as bridge:
        encoder.validate_bridge(bridge)
        router = DecisionRouter(encoder)
        for case in cases:
            config = copy.deepcopy(teams[case['teamId']])
            config.update(seed=case['seed'], waveSeed=case['waveSeed'])
            message = bridge.reset(config, campaign.path / f'raw/fixed{position}_{stage}/{case["caseId"]}',
                                   case['caseId'], artifacts='summary')
            router.records.clear()
            message, obs = router.advance(message, bridge)
            if message['type'] != 'decision':
                raise ValueError('Fixed-position case without a controlled decision')
            tracker = ComparisonReward(REWARD)
            tracker.reset(message)
            score, actions = 0., []
            while message['type'] == 'decision':
                legal = [i for i, flag in enumerate(obs['mask']) if flag]
                action = position if position in legal else legal[0]
                actions.append(action)
                message, obs = router.advance(bridge.step(action), bridge)
                score += tracker.step(message)
            if router.records:
                raise ValueError('Unexpected fixed-position host fallback')
            rows.append(dict(**case, actions=actions, winFlag=win_flag(message),
                             timeoutCountedAsFailure=allowed_timeout(message)))
            if len(rows) % 50 == 0:
                write_json(campaign.path / f'analysis/fixed{position}_{stage}.json', rows)
                print(f'FIXED{position} stage={stage} {len(rows)}/400 '
                      f'wins={sum(r["winFlag"] for r in rows)}', flush=True)
    result = dict(arm=f'fixed{position}', stageId=stage, episodes=len(rows),
                  wins=sum(r['winFlag'] for r in rows), winRate=sum(r['winFlag'] for r in rows) / len(rows),
                  timeoutFailures=sum(r['timeoutCountedAsFailure'] for r in rows),
                  meanActions=float(np.mean([len(r['actions']) for r in rows])))
    write_json(campaign.path / f'analysis/fixed{position}_{stage}_result.json', rows)
    write_json(campaign.path / f'analysis/fixed{position}_{stage}_summary.json', result)
    campaign.append(f'- {now()}: fixed position {position}, stage {stage}, '
                    f'{result["wins"]}/400 = {result["winRate"]:.2%}\n')
    return result


def collect_arm(run_path, stage):
    """Per-case results for every evaluated checkpoint of one PPO arm."""
    path = run_path / f'analysis/eval_{STEPS:05d}_episodes.json'
    final = read_json(path) if path.exists() else []
    history = read_json(run_path / 'analysis/evaluations.json')
    per_step = {}
    for row in history:
        step = row['step']
        file = run_path / f'analysis/eval_{step:05d}_episodes.json'
        per_step[step] = read_json(file) if file.exists() else []
    return history, per_step, final


def paired(rows_a, rows_b):
    """Cluster-free paired difference over identical caseId cases."""
    a = {r['caseId']: r['winFlag'] for r in rows_a}
    b = {r['caseId']: r['winFlag'] for r in rows_b}
    keys = sorted(set(a) & set(b))
    if not keys:
        return None
    diff = np.array([a[k] - b[k] for k in keys], dtype=float)
    return dict(cases=len(keys), delta=float(diff.mean()), sd=float(diff.std(ddof=1)) if len(keys) > 1 else 0.,
                stderr=float(diff.std(ddof=1) / np.sqrt(len(keys))) if len(keys) > 1 else 0.,
                aOnly=int(sum(1 for k in keys if a[k] and not b[k])),
                bOnly=int(sum(1 for k in keys if b[k] and not a[k])))


def main():
    global REFERENCE
    parser = argparse.ArgumentParser()
    parser.add_argument('--dry-run', action='store_true')
    parser.add_argument('--arms', default=','.join(ARMS))
    parser.add_argument('--stages', default=','.join(str(s) for s in STAGES))
    parser.add_argument('--skip-fixed', action='store_true',
                        help='Reuse fixed-position summaries already written by an earlier attempt')
    parser.add_argument('--reference', help='Override the skill-value reference library')
    parser.add_argument('--tag', default='', help='Campaign name suffix for a separate comparison')
    args = parser.parse_args()
    arms = [a for a in args.arms.split(',') if a]
    stages = [int(s) for s in args.stages.split(',') if s]
    if args.reference:
        REFERENCE = Path(args.reference).resolve()
        if not REFERENCE.is_file():
            raise ValueError('Reference library not found')
        ARMS['state_ref']['skillDamageInput']['reference'] = str(REFERENCE)
        ARMS['state_ref']['skillDamageInput']['mode'] = 'benchmark'
    suffix = args.tag
    output = OUT / (f'state_ablation{suffix}_latest.json' if suffix else 'state_ablation_latest.json')

    if args.dry_run:
        print(json_dump(dict(stages=stages, arms=arms, stepsPerStage=STEPS,
                             evaluationSteps=list(range(0, STEPS + 1, EVAL_INTERVAL)),
                             evaluationCases=400, trainLimit=TRAIN_LIMIT,
                             fixedPositions=list(FIXED_POSITIONS),
                             reference=str(REFERENCE), referenceExists=REFERENCE.exists(),
                             runtime=str(HISTORICAL_RUNTIME),
                             ppoBudget=budget_limits(), fixedBudget=budget_limits(True))))
        return

    torch.set_num_threads(1)
    summary = dict(startedAt=now(), stages=stages, arms=arms, stepsPerStage=STEPS,
                   evaluationInterval=EVAL_INTERVAL, reward=reward_contract(REWARD)['rewardConfig'],
                   reference=str(REFERENCE), runtime=str(HISTORICAL_RUNTIME), fixed=[], trained={})

    # Fixed-position baselines need no optimiser and no shared campaign state.
    if args.skip_fixed:
        reuse = OUT / 'state_ablation_fixed.json'
        if not reuse.exists():
            raise ValueError('--skip-fixed requires a previous fixed-position summary')
        summary['fixed'] = read_json(reuse)
        summary['fixedReused'] = str(reuse)
        print(f'FIXED reused {len(summary["fixed"])} arms from {reuse}', flush=True)
    else:
        with Experiment('state_ablation_fixed', dict(stages=stages, positions=list(FIXED_POSITIONS),
                                                    cases=400, reward=reward_contract(REWARD))) as campaign:
            (campaign.path / 'config/runtime').parent.mkdir(parents=True, exist_ok=True)
            import shutil
            shutil.copytree(HISTORICAL_RUNTIME, campaign.path / 'config/runtime', dirs_exist_ok=True)
            budget = RunBudget(campaign.path / 'config/budget.sqlite', budget_limits(fixed=True))
            for stage in stages:
                for position in FIXED_POSITIONS:
                    summary['fixed'].append(fixed_position(stage, position, campaign, budget))
            summary['fixedCounts'] = budget.counts()
            write_json(OUT / 'state_ablation_fixed.json', summary['fixed'])

    for arm in arms:
        options = arm_options(arm)
        name = f'state_ablation{suffix}_{arm}'
        with Experiment(name, dict(stages=stages, arm=arm, options=options, steps=STEPS,
                                   evaluationInterval=EVAL_INTERVAL, cases=400, trainLimit=TRAIN_LIMIT,
                                   rewardContract=reward_contract(options['reward']),
                                   engineeringOnly=True, trainingEligible=False,
                                   launchCommand='out/BattleLab/rl/.venv/Scripts/python.exe -B '
                                                 'Research/Level/Script/Train/train_state_ablation.py')) as campaign:
            import shutil
            shutil.copytree(HISTORICAL_RUNTIME, campaign.path / 'config/runtime', dirs_exist_ok=True)
            write_json(campaign.path / 'config/effective_options.json', options)
            budget = RunBudget(campaign.path / 'config/budget.sqlite', budget_limits())
            records = {}
            for stage in stages:
                result = run_stage(campaign, stage, budget, options, total_steps=STEPS,
                                   eval_interval=EVAL_INTERVAL, train_limit=TRAIN_LIMIT)
                history, per_step, final = collect_arm(Path(result['runPath']), stage)
                records[str(stage)] = dict(result=result, history=history,
                                           final=final, runPath=result['runPath'])
                print(f'ARM {arm} stage={stage} initial={result["initialWinRate"]:.4f} '
                      f'final={result["finalWinRate"]:.4f} max={result["maxWinRate"]:.4f}', flush=True)
            summary['trained'][arm] = dict(records=records, counts=budget.counts(),
                                           path=str(campaign.path))
            write_json(output, summary)

    write_json(output, summary)
    print('DONE', output)


def json_dump(value):
    import json
    return json.dumps(value, ensure_ascii=False, indent=2, default=str)


if __name__ == '__main__':
    main()
