"""Evaluate only the shared initial policy and G7 on the frozen mixed30 cases."""
import argparse
from statistics import mean

import numpy as np
import torch
from sb3_contrib import MaskablePPO

from level_challenge.config import file_hash, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.rewards import terminal_reward
from level_challenge.run_budget import RunBudget

from .config import HISTORY, TARGETS, existing_run, load_manifest
from .env_adapter import check_progress, limit_timeout, open_bridge


def evaluate_stage(root, model, encoder, teams, cases, stage, budget):
    router = DecisionRouter(encoder)
    rows = []
    with open_bridge(root / 'logs' / str(stage), budget, f'{stage}.eval') as bridge:
        encoder.validate_bridge(bridge)
        for case in cases:
            case_id = case['caseId']
            config = dict(teams[case['teamId']], seed=case['seed'],
                          waveSeed=case.get('waveSeed', case['seed']))
            message = bridge.reset(config, root / 'raw' / str(stage) / case_id, case_id, artifacts='summary')
            message, observation = router.advance(message, bridge)
            actions = []
            while observation is not None:
                check_progress(message, observation)
                action, _ = model.predict(observation, deterministic=True, action_masks=observation['mask'].astype(bool))
                semantic = message['data']['semantic']
                actions.append(dict(phase=semantic['eventPhase'], action=int(action),
                                    wave=message['data']['progress']['waveIndex']))
                message, observation = router.advance(bridge.step(int(action)), bridge)
            summary = message['data']['summary']
            timeout = limit_timeout(summary)
            win = None if timeout else int(terminal_reward(message))
            rows.append(dict(case, win=win, timeout=timeout, actions=actions, summary=summary))
    return rows


def paired_delta(initial, final):
    teams = {}
    for first, last in zip(initial, final, strict=True):
        if first['caseId'] != last['caseId'] or first['teamId'] != last['teamId']:
            raise ValueError('Mismatched evaluation cases')
        if first['win'] is not None and last['win'] is not None:
            teams.setdefault(first['teamId'], []).append(last['win'] - first['win'])
    if not teams:
        return dict(pairs=0, deltaPP=None, ci95PP=None)
    clusters = list(teams.values())
    totals = np.asarray([sum(cluster) for cluster in clusters])
    counts = np.asarray([len(cluster) for cluster in clusters])
    draws = np.random.default_rng(2026120603).integers(len(clusters), size=(10000, len(clusters)))
    intervals = np.percentile(totals[draws].sum(axis=1) / counts[draws].sum(axis=1), [2.5, 97.5])
    return dict(pairs=int(counts.sum()), deltaPP=float(100 * totals.sum() / counts.sum()),
                ci95PP=(intervals * 100).tolist())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run_id')
    parser.add_argument('--smoke', action='store_true')
    args = parser.parse_args()
    torch.set_num_threads(1)
    path = existing_run(args.run_id)
    manifest = load_manifest(path)
    status = read_json(path / 'status.json')
    if status['status'] != 'complete' or status['mode'] != ('smoke' if args.smoke else 'formal'):
        parser.error('Evaluation requires a completed campaign of the corresponding mode')
    encoder, _, contract = encoder_for(manifest['options'], manifest['schema'])
    if contract != manifest['contract']:
        raise ValueError('Observation contract changed')
    total = status['stageQuota'] * 7
    checkpoints = {0: path / 'initial.zip', total: path / 'G7' / f'model_{total:05d}.zip'}
    if not args.smoke:
        checkpoints[total // 2] = path / 'G7' / f'model_{total // 2:05d}.zip'
    summary = read_json(path / 'G7/training_summary.json')
    if file_hash(checkpoints[0]) != summary['initialHash'] or file_hash(checkpoints[total]) != summary['checkpointHash']:
        raise ValueError('G7 checkpoint provenance mismatch')
    output = path / 'evaluation'
    output.mkdir(exist_ok=False)
    count = 1 if args.smoke else 500
    limits = {f'{stage}.eval': count * len(checkpoints) for stage in TARGETS}
    budget = RunBudget(output / 'budget.sqlite', dict(limits, total=sum(limits.values())))
    results = {str(stage): {} for stage in TARGETS}
    try:
        for step, checkpoint in sorted(checkpoints.items()):
            model = MaskablePPO.load(checkpoint, device='cpu')
            if model.policy.observation_space != encoder.space:
                raise ValueError('Checkpoint and evaluation observation spaces differ')
            for stage in TARGETS:
                key = str(stage)
                rows = evaluate_stage(output / f'step_{step:05d}', model, encoder, manifest['teams'][key],
                                      manifest['cases'][key][:count], stage, budget)
                write_json(output / f'{stage}_{step:05d}.json', rows)
                results[key][str(step)] = rows
    except BaseException as error:
        write_json(output / 'error.json', dict(error=f'{type(error).__name__}: {error}', budget=budget.counts()))
        raise
    report = {}
    for stage, points in results.items():
        curve = {}
        for step, rows in points.items():
            wins = sum(row['win'] == 1 for row in rows)
            timeouts = sum(row['timeout'] for row in rows)
            valid = len(rows) - timeouts
            curve[step] = dict(wins=wins, timeouts=timeouts, valid=valid, cases=len(rows),
                               ratePP=100 * wins / valid if valid else None,
                               historicalDenominatorRatePP=100 * wins / len(rows))
        report[stage] = dict(curve=curve, pairedLearning=paired_delta(points['0'], points[str(total)]),
                             historicalMeanPP=mean(HISTORY[int(stage)]), historicalSeedsPP=HISTORY[int(stage)])
    write_json(output / 'result.json', dict(stages=report, budget=budget.counts(), smoke=args.smoke))
    if not args.smoke:
        text = ['# S25 通用策略评测', '', '| 关卡 | G7 最终通过率 | 胜局 / 有效局 | 超时 | 历史均值 |',
                '|---|---:|---:|---:|---:|']
        for stage, result in report.items():
            final = result['curve'][str(total)]
            rate = f"{final['ratePP']:.2f}%" if final['ratePP'] is not None else '—'
            text.append(f"| {stage} | {rate} | {final['wins']} / {final['valid']} | {final['timeouts']} | {result['historicalMeanPP']:.2f}% |")
        text += ['', '历史均值来自旧栈的三个初始化种子。逐局胜负、各检查点结果和按阵容重采样的训练前后差值见 `result.json`。']
        (output / 'GeneralPolicy_Report.md').write_text('\n'.join(text) + '\n', encoding='utf-8')
    print(output / 'result.json')


if __name__ == '__main__':
    main()
