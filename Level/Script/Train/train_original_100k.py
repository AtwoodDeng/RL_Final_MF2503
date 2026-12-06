"""Bounded original-policy training with a uniform-legal-action random baseline."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
import random
import shutil
from pathlib import Path
import torch
from Train.train_reference_comparison import (
    HISTORIES, BoundedBridge, ComparisonReward, DecisionRouter, RunBudget,
    Experiment, encoder_for, win_flag, allowed_timeout, validate_episode_return,
    run_stage, REPO, OUT, read_json, write_json, file_hash, now,
)

from level_challenge.reward_progress import load_reward_config

TOTAL_STEPS = 100000
EVAL_INTERVAL = 5000
TRAIN_LIMIT = 20000
RANDOM_SEED = 202612040
OPTIONS = dict(skillDamageInput=dict(enabled=False, mode='strict'),
               reward=load_reward_config(REPO/'Research/Level/Script/configs/reward_original.json'))


def campaign_parameters():
    limits = {}
    for stage in HISTORIES:
        limits.update({f'{stage}.train':TRAIN_LIMIT, f'{stage}.eval':8400,
                       f'{stage}.random':400, f'{stage}.replay':19})
    limits['total'] = sum(limits.values())
    return dict(stages=list(HISTORIES), stepsPerStage=TOTAL_STEPS,
                evaluationSteps=list(range(0, TOTAL_STEPS + 1, EVAL_INTERVAL)),
                evaluationEpisodes=16800, randomBaselineEpisodes=800,
                randomActionSeedBase=RANDOM_SEED, limits=limits, options=OPTIONS,
                workers=1, retries=0, engineeringOnly=True, trainingEligible=False,
                schedulePolicy='Repeat frozen 2000-episode training schedule up to 20000 starts; no evaluation seeds',
                randomPolicy='Uniform over visible legal action indices; independent action RNG per case',
                launchCommand='out/BattleLab/rl/.venv/Scripts/python.exe -B Research/Level/Script/Train/train_original_100k.py')


def random_baseline(campaign, stage, budget):
    source = HISTORIES[stage]
    cfg = read_json(source/'config/experiment.json')
    schema = read_json(source/'config/schema.json')
    cases = read_json(source/'config/evaluation_cases.json')
    teams = {p.stem:read_json(p) for p in sorted((source/'config/teams').glob('*.json'))}
    train_seeds = {r['seed'] for r in read_json(source/'config/training_schedule.json')['episodes']}
    assert not train_seeds.intersection(r['seed'] for r in cases)
    encoder, _, contract = encoder_for(dict(obsVersion=schema['version'], representation=cfg['representation'], **OPTIONS), schema)
    assert 'skill_reference' not in encoder.space.spaces
    runtime = campaign.path/'config/runtime/P10Battle.Harness.dll'
    snapshot = campaign.path/f'config/data_{stage}'
    shutil.copytree(source/'frozen/data', snapshot)
    shutil.copytree(source/'config', campaign.path/f'config/historical_{stage}')
    write_json(campaign.path/f'config/random_{stage}.json', dict(contract=contract,
        cases=cases, teams=teams, actionSeedBase=RANDOM_SEED, options=OPTIONS))
    rows = []
    with BoundedBridge(runtime, snapshot, campaign.path/f'logs/random_{stage}', snapshot_schema=4,
                       budget=budget, bucket=f'{stage}.random', record_transport=True) as bridge:
        encoder.validate_bridge(bridge)
        router = DecisionRouter(encoder)
        for index, case in enumerate(cases):
            rng = random.Random(RANDOM_SEED + index)
            team = dict(teams[case['teamId']], seed=case['seed'], waveSeed=case['waveSeed'])
            message = bridge.reset(team, campaign.path/f'raw/random_{stage}/{case["caseId"]}',
                                   case['caseId'], artifacts='summary')
            router.records.clear()
            message, obs = router.advance(message, bridge)
            if message['type'] != 'decision':
                raise ValueError('Random baseline without controlled decision')
            tracker = ComparisonReward(OPTIONS['reward'])
            tracker.reset(message)
            score = 0.
            actions = []
            while message['type'] == 'decision':
                valid = [i for i,v in enumerate(obs['mask']) if v]
                action = rng.choice(valid)
                actions.append(action)
                message, obs = router.advance(bridge.step(action), bridge)
                score += tracker.step(message)
            if router.records:
                raise ValueError('Unexpected random baseline host fallback')
            validate_episode_return(tracker, score, message)
            rows.append(dict(**case, actionSeed=RANDOM_SEED + index, actions=actions,
                             winFlag=win_flag(message), reward=score,
                             timeoutCountedAsFailure=allowed_timeout(message), summary=message['data']['summary']))
            if len(rows) % 20 == 0:
                write_json(campaign.path/f'analysis/random_{stage}_episodes.json', rows)
                print(f'RANDOM stage={stage} completed={len(rows)}/400 wins={sum(r["winFlag"] for r in rows)}', flush=True)
    result = dict(stageId=stage, episodes=len(rows), wins=sum(r['winFlag'] for r in rows),
                  winRate=sum(r['winFlag'] for r in rows)/len(rows),
                  timeoutFailures=sum(r['timeoutCountedAsFailure'] for r in rows))
    assert len(rows) == 400
    write_json(campaign.path/f'analysis/random_{stage}.json', result)
    campaign.append(f'- {now()}：随机基准 {stage}：{result["wins"]}/400，{result["winRate"]:.2%}。\n')
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--dry-run', action='store_true')
    args = parser.parse_args()
    parameters = campaign_parameters()
    if args.dry_run:
        print(json.dumps(parameters, ensure_ascii=False, indent=2))
        return
    torch.set_num_threads(1)
    runtime = REPO/'out/BattleLab/level_harness_historical_core'
    for source in HISTORIES.values():
        for name in ('P10Battle.Core.dll', 'P10Framework.dll'):
            if file_hash(runtime/name) != file_hash(source/'frozen/runtime'/name):
                raise ValueError('Historical engine identity changed')
    with Experiment('original_r0_100k_random_baseline', parameters) as campaign:
        print(f'CAMPAIGN path={campaign.path}', flush=True)
        write_json(OUT/'original_100k_latest.json', dict(campaignPath=str(campaign.path), startedAt=now()))
        shutil.copytree(runtime, campaign.path/'config/runtime')
        write_json(campaign.path/'config/effective_options.json', OPTIONS)
        budget = RunBudget(campaign.path/'config/budget.sqlite', parameters['limits'])
        try:
            baselines = [random_baseline(campaign, stage, budget) for stage in HISTORIES]
            stages = [run_stage(campaign, stage, budget, OPTIONS, total_steps=TOTAL_STEPS,
                                eval_interval=EVAL_INTERVAL, train_limit=TRAIN_LIMIT) for stage in HISTORIES]
            write_json(campaign.path/'analysis/result.json', dict(status='completed', baselines=baselines,
                stages=stages, counts=budget.counts(), limits=parameters['limits']))
        finally:
            write_json(campaign.path/'analysis/budget_counts.json', budget.counts())


if __name__ == '__main__':
    main()
