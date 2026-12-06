"""S21 rotation and rollout-size ablation with frozen selection/report pools."""
import argparse
import copy
import json
import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch

from level_challenge.config import digest, file_hash, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget
from level_challenge.sampling import audit_rounds, build_schedule, schedule_fingerprint
from Train.train_mixed30_multiseed import ResearchBridge
from Train.train_reference_comparison import EXCLUDED, RecordedPPO
from Train.train_s19_reward_comparison import (StepLog, StrictEnv, evaluate, outcome,
                                                policy_hash, summarize)

ARMS = ('C0', 'C1', 'C2', 'C3')
STAGES = (667301, 668301)


def evaluation_steps(steps, interval, rollout):
    if steps <= 0 or (interval is not None and interval <= 0):
        raise ValueError('Steps and evaluation interval must be positive')
    points = [0, steps // 2, steps] if interval is None else list(range(0, steps, interval)) + [steps]
    if any(p % rollout for p in points):
        raise ValueError('Evaluation points must align with rollout boundaries')
    return points


def roster_identity(team):
    return tuple(sorted(str(unit['unitId']) for unit in team['playerUnits'] if unit.get('isEnabled', True)))


def cases_for(stage, pool, teams, seeds, action_seed):
    cases = []
    for team in teams:
        for i, seed in enumerate(seeds):
            case_id = f'{stage}-{pool}-{team}-{i:04d}'
            action = int(digest([action_seed, case_id])[:8], 16)
            cases.append(dict(stageId=stage, caseId=case_id, teamId=team, seed=seed,
                              waveSeed=seed, actionSeed=action))
    return cases


def frozen_case_plan(package, suite, stage, args):
    train = read_json(package / f'config/teams_{stage}.json')
    layout = (package / 'config/layout.json').resolve()
    for config in train.values():
        config['layoutFile'] = str(layout)
    used = {roster_identity(config) for config in train.values()}
    report = {}
    template = next(iter(train.values()))
    # Mixed30 has only training teams. Use the existing same-region held-out
    # playerUnits with the frozen Mixed30 stage rules, coefficients, and layout.
    for path in sorted((suite / f'config/stages/{stage + 300}/test').glob('*.json')):
        row = copy.deepcopy(template)
        row.update(name=f's21_{stage}_{path.stem}', playerUnits=read_json(path)['playerUnits'])
        identity = roster_identity(row)
        if identity not in used:
            report[path.stem] = row
            used.add(identity)
        if len(report) == args.report_teams:
            break
    if len(report) != args.report_teams:
        raise ValueError(f'{stage}: insufficient distinct held-out mixed30 rosters')
    train_seeds = list(range(4100000, 4100000 + args.train_seeds))
    select_start = getattr(args, 'select_seed_start', 5100000)
    report_start = getattr(args, 'report_seed_start', 6100000)
    select_seeds = list(range(select_start, select_start + args.eval_seeds))
    report_seeds = list(range(report_start, report_start + args.eval_seeds))
    pool_size = len(train) * len(train_seeds)
    rounds = math.ceil(1.2 * (args.steps + 1) / pool_size)
    rotated = build_schedule(train, train_seeds, rounds, args.dataSeed)
    historical = [dict(episode=i + 1, teamId=list(train)[i % len(train)],
                       seed=train_seeds[(i // len(train)) % len(train_seeds)],
                       waveSeed=train_seeds[(i // len(train)) % len(train_seeds)])
                  for i in range(len(rotated))]
    select = cases_for(stage, 'select', list(train)[:args.select_teams], select_seeds, args.actionSeed)
    report_cases = cases_for(stage, 'report', list(report), report_seeds, args.actionSeed)
    manifest = dict(stageId=stage, teams={**train, **report}, train=rotated, select=select, report=report_cases)
    return manifest, historical, audit_rounds(rotated, train)


def baseline_rows(cases, teams, encoder, bridge, output, position):
    rows = []
    for case in cases:
        config = copy.deepcopy(teams[case['teamId']])
        config.update(seed=case['seed'], waveSeed=case['waveSeed'])
        rng = random.Random(case['actionSeed'])
        message = bridge.reset(config, output / case['caseId'], case['caseId'], action_timeout=300)
        actions = []
        while message['type'] == 'decision':
            obs = encoder.encode(message['data'])
            legal = np.flatnonzero(obs['mask']).tolist()
            if not legal:
                raise ValueError('Baseline has no legal action')
            action = rng.choice(legal) if position is None else position if position in legal else legal[0]
            actions.append(action)
            message = bridge.step(action)
        status, win = outcome(message)
        rows.append(dict(**case, status=status, win=win, actions=actions))
    return rows


class TrainingFrameLimit(RuntimeError):
    pass


class RotationEnv(StrictEnv):
    def __init__(self, encoder, manifest, root, connect, arm, frozen):
        self.reconnect = connect
        self.replay_serial = 0
        self.actions = []
        super().__init__(encoder, manifest, root, connect, arm, frozen)

    def reset(self, **kwargs):
        self.actions = []
        return super().reset(**kwargs)

    def pause_for_evaluation(self):
        state = dict(serial=self.serial, actions=list(self.actions),
                     observation=copy.deepcopy(self.current), score=self.score)
        self.bridge.close()
        return state

    def restore_after_evaluation(self, state):
        self.bridge = self.reconnect()
        if not state['serial']:
            return
        self.replay_serial += 1
        self.output = self.root / 'raw' / f'train_replay_{self.replay_serial:03d}'
        self.serial = state['serial'] - 1
        self.reset()
        for action in state['actions']:
            _, _, done, truncated, _ = self.step(action)
            if done or truncated:
                raise RuntimeError('Active episode replay ended unexpectedly')
        if (self.serial != state['serial'] or self.score != state['score'] or
                set(self.current) != set(state['observation']) or
                any(not np.array_equal(self.current[k], v) for k, v in state['observation'].items())):
            raise RuntimeError('Active episode replay differs from paused state')
        print(f'RESTORED episode={self.serial} decisions={len(self.actions)}', flush=True)

    def step(self, action):
        try:
            result = super().step(action)
            self.actions.append(int(action))
            return result
        except RuntimeError as exc:
            if str(exc) == 'Training truncated: no fake loss or terminal bootstrap is permitted':
                raise TrainingFrameLimit from exc
            raise


class RotationStepLog(StepLog):
    def _on_rollout_start(self):
        self.pending = []

    def _on_step(self):
        self.pending.append(dict(step=self.num_timesteps,
                                 action=int(self.locals['actions'][0]),
                                 reward=float(self.locals['rewards'][0]),
                                 terminal=bool(self.locals['dones'][0])))
        return True

    def _on_rollout_end(self):
        with (self.root / 'training_steps.ndjson').open('a', encoding='utf-8') as stream:
            for row in self.pending:
                stream.write(json.dumps(row, allow_nan=False) + '\n')


class RotationPPO(RecordedPPO):
    def collect_rollouts(self, env, callback, rollout_buffer, n_rollout_steps, use_masking=True):
        while True:
            start = self.num_timesteps
            try:
                return super().collect_rollouts(env, callback, rollout_buffer, n_rollout_steps, use_masking)
            except TrainingFrameLimit:
                # The next collection clears this buffer before any optimizer update.
                self.rotation_discarded.append(dict(updateStartStep=start,
                    discardedDecisions=self.num_timesteps - start + 1, reason='simulation_limit'))
                write_json(callback.root / 'discarded_rollouts.json', self.rotation_discarded)
                self.num_timesteps = start
                self._last_obs = env.reset()
                self._last_episode_starts = np.ones(env.num_envs, dtype=bool)


def select_checkpoint(checkpoints):
    valid = set.intersection(*({row['caseId'] for row in rows if row['status'] == 'completed'}
                               for _, rows in checkpoints.values()))
    if not valid:
        raise ValueError('No common valid selection cases')
    step = max(checkpoints, key=lambda step: (
        sum(row['win'] for row in checkpoints[step][1] if row['caseId'] in valid), -step))
    return step, valid


def restore_result(output, directory, arm, seed, manifest, points, ppo, budget):
    step_paths = {step: directory / f'checkpoint_{step:05d}.zip' for step in points}
    checkpoints = {step: (path, read_json(directory / f'select_{step:05d}.json'))
                   for step, path in step_paths.items()}
    selected_step, valid = select_checkpoint(checkpoints)
    checkpoint = step_paths[selected_step]
    receipt = read_json(output / 'report_receipts' / (digest(dict(stageId=manifest['stageId'],
                        arm=arm, initSeed=seed)) + '.json'))
    rows = read_json(directory / 'report.json')
    if (receipt['status'] != 'completed' or receipt['manifestSha256'] != digest(manifest)
            or receipt['checkpoint']['sha256'] != file_hash(checkpoint)
            or receipt['rowsSha256'] != digest(rows) or receipt['rows'] != rows):
        raise ValueError(f'{arm}: saved report receipt does not match the frozen run')
    with (directory / 'training_steps.ndjson').open(encoding='utf-8') as stream:
        records = [json.loads(line) for line in stream]
    if [row['step'] for row in records] != list(range(1, points[-1] + 1)):
        raise ValueError(f'{arm}: incomplete training sequence')
    terminal = [row['step'] for row in records if row['terminal']]
    signature = policy_hash(RecordedPPO.load(step_paths[0], device='cpu'))
    discarded = directory / 'discarded_rollouts.json'
    mean_steps = terminal[-1] / len(terminal)
    result = dict(arm=arm, initSeed=seed, initialPolicySha256=signature,
                  selectedStep=selected_step, report=summarize(rows), budget=budget.counts(),
                  trainingSteps=points[-1], trainingCompletedEpisodes=len(terminal),
                  discardedRollouts=read_json(discarded) if discarded.exists() else [],
                  selectionCommonValid=len(valid), finalPartialEpisodeDecisions=points[-1]-terminal[-1],
                  meanDecisionsPerCompletedEpisode=mean_steps, measuredEpisodesPerUpdate=ppo['n_steps']/mean_steps,
                  select={str(step): summarize(batch) for step, (_, batch) in checkpoints.items()})
    write_json(directory / 'result.json', result)
    return signature, [(r['status'], r['actions'], r['masks']) for r in checkpoints[0][1]]


def run(args):
    package, suite = args.package.resolve(), args.suite.resolve()
    shared = read_json(package / 'config/shared.json')
    schema = read_json(package / 'config/schema.json')
    options = copy.deepcopy(shared['options'])
    if options.get('skillDamageInput', {}).get('enabled'):
        options['skillDamageInput']['reference'] = str(package / 'config/skill_references.json')
    # A shared R3/progress observation contract isolates both S21 factors.
    options['progressInput'] = dict(enabled=True)
    encoder, _, contract = encoder_for(options, schema)
    manifest, historical, audit = frozen_case_plan(package, suite, args.stage, args)
    from Evaluate.evaluate_three_pools import validate_pool_manifest, evaluate_report_once
    validate_pool_manifest(manifest)
    legacy_manifest = dict(manifest, train=historical)
    validate_pool_manifest(legacy_manifest)
    for name, expected in read_json(package / 'config/frozen_hashes.json').items():
        if file_hash(package / name) != expected:
            raise ValueError(f'Frozen input changed: {name}')
    old_ppo = dict(shared['ppo'])
    new_ppo = dict(old_ppo, n_steps=400, batch_size=200, n_epochs=4, ent_coef=.01)
    configs = {'C0': old_ppo, 'C1': old_ppo, 'C2': new_ppo, 'C3': new_ppo}
    for arm in args.arm:
        ppo = configs[arm]
        points = evaluation_steps(args.steps, getattr(args, 'eval_every', None), ppo['n_steps'])
        if ppo['gamma'] != 1:
            raise ValueError(f'{arm}: gamma must be one')
    if args.check_only:
        print(json.dumps(dict(stageId=args.stage, train=len(manifest['train']),
                              select=len(manifest['select']), report=len(manifest['report']),
                              scheduleSha256=schedule_fingerprint(manifest['train'])), ensure_ascii=False))
        return
    output = args.output.resolve()
    resuming = getattr(args, 'resume', False)
    output.mkdir(parents=True, exist_ok=resuming)
    if resuming and read_json(output / 'pools.json') != manifest:
        raise ValueError('Resume case pools differ')
    write_json(output / 'pools.json', manifest)
    write_json(output / 'legacy_schedule.json', historical)
    write_json(output / 'schedule_audit.json', audit)
    runtime = package / 'config/runtime/P10Battle.Harness.dll'
    data = package / 'config/data'
    fingerprint_paths = ('config/schema.json', 'config/skill_references.json', 'config/layout.json')
    parameters = dict(stageId=args.stage, reward='r3', initSeeds=args.initSeed,
               dataSeed=args.dataSeed, actionSeedRoot=args.actionSeed, steps=args.steps, arms=args.arm,
               evaluationSteps=points, skipBaselines=getattr(args, 'skip_baselines', False),
               ppo=configs, contract=contract, scheduleSha256=schedule_fingerprint(manifest['train']),
               legacyScheduleSha256=digest(historical), baseFiles={name:file_hash(package / name) for name in fingerprint_paths},
               poolSize=len({(row['teamId'],row['seed']) for row in manifest['train']}),
               rounds=max(row['round'] for row in manifest['train']),
               scope='engineering' if len(args.initSeed) < 5 else 'matrix')
    if resuming and digest(read_json(output / 'parameters.json')) != digest(parameters):
        raise ValueError('Resume parameters differ')
    write_json(output / 'parameters.json', parameters)
    recovery = getattr(args, 'recover_from', None)
    if recovery:
        recovery = recovery.resolve()
        if read_json(recovery / 'pools.json') != manifest or read_json(recovery / 'parameters.json') != parameters:
            raise ValueError('Recovery requires identical frozen pools and parameters')
        write_json(output / 'recovery.json', dict(source=str(recovery),
            method='deterministic_prefix_reconstruction_with_checkpoint_identity'))
    select_count, report_count = len(manifest['select']), len(manifest['report'])
    baseline_budget = RunBudget(output / 'baseline_budget.sqlite', {'report': 4 * report_count,
                                                                   'total': 4 * report_count})
    baselines = () if getattr(args, 'skip_baselines', False) else (('random', None), ('fixed0', 0), ('fixed1', 1), ('fixed2', 2))
    baseline_source = getattr(args, 'baseline_source', None)
    if baseline_source is not None:
        source = baseline_source.resolve()
        if read_json(source / 'pools.json') != manifest:
            raise ValueError('Baseline source pools differ')
        before, after = (read_json(root / 'parameters.json') for root in (source, output))
        if any(before[k] != after[k] for k in ('baseFiles', 'contract')):
            raise ValueError('Baseline source observation or inputs differ')
        write_json(output / 'baseline_source.json', dict(path=str(source), hashes={
            name: file_hash(source / 'baselines' / f'{name}.json') for name, _ in baselines}))
    for name, position in baselines:
        if resuming and (output / 'baselines' / f'{name}.json').is_file():
            continue
        if baseline_source is not None:
            rows = read_json(source / 'baselines' / f'{name}.json')
            if len(rows) != report_count or any(any(row[k] != v for k, v in case.items())
                                                for row, case in zip(rows, manifest['report'])):
                raise ValueError(f'Baseline source case mismatch: {name}')
        else:
            with IsolatedBridge(ResearchBridge, runtime, data, output / 'baselines' / name / 'logs',
                                snapshot_schema=4, budget=baseline_budget, bucket='report') as bridge:
                encoder.validate_bridge(bridge)
                rows = baseline_rows(manifest['report'], manifest['teams'], encoder, bridge,
                                     output / 'baselines' / name / 'raw', position)
        write_json(output / 'baselines' / f'{name}.json', rows)
    for init_seed in args.initSeed:
        seed_root = output / str(init_seed)
        seed_root.mkdir(exist_ok=resuming)
        initial = None
        for arm in args.arm:
            directory = seed_root / arm
            existing_arm = directory.exists()
            directory.mkdir(exist_ok=resuming)
            budget = RunBudget(directory / 'budget.sqlite', {'train': args.steps + 1,
                               'select': len(points) * select_count, 'report': report_count,
                               'total': args.steps + 1 + len(points) * select_count + report_count})
            if resuming and existing_arm:
                recovered_initial = restore_result(output, directory, arm, init_seed, manifest, points, configs[arm], budget)
                if initial is not None and recovered_initial != initial:
                    raise ValueError('Recovered initial policy or trajectory differs')
                initial = recovered_initial
                print(f'{args.stage} {arm}: recovered completed report', flush=True)
                continue
            connections = {}
            def connect(bucket, label):
                serial = connections.get(label, 0)
                connections[label] = serial + 1
                return IsolatedBridge(ResearchBridge, runtime, data, directory / 'logs' / f'{label}_{serial:03d}',
                                      snapshot_schema=4, budget=budget, bucket=bucket)
            schedule = manifest['train'] if arm in ('C1', 'C3') else historical
            env = RotationEnv(encoder, dict(teams=manifest['teams'], trainSchedule=schedule), directory,
                            lambda: connect('train', 'train'), 'r3', None)
            try:
                model = RotationPPO(CandidatePolicy, env, seed=init_seed, device='cpu', **configs[arm],
                                    policy_kwargs=dict(network_version=contract['networkVersion'],
                                                       representation=options['representation']))
                model.update_rows, model.update_path = [], directory / 'updates.json'
                model.rotation_discarded = []
                signature = policy_hash(model)
                checkpoints = {}
                def check(current):
                    step = current.num_timesteps
                    label = f'select_{step:05d}'
                    path = directory / f'checkpoint_{step:05d}.zip'
                    current.save(path, exclude=EXCLUDED)
                    prior = recovery / str(init_seed) / arm if recovery else None
                    if prior and (prior / path.name).exists() and (prior / f'{label}.json').exists():
                        rng = random.getstate(), np.random.get_state(), torch.get_rng_state()
                        try:
                            old = RecordedPPO.load(prior / path.name, device='cpu')
                            matches = policy_hash(current) == policy_hash(old)
                        finally:
                            random.setstate(rng[0])
                            np.random.set_state(rng[1])
                            torch.set_rng_state(rng[2])
                        if not matches:
                            raise RuntimeError(f'Reconstructed policy differs at step {step}')
                        rows = read_json(prior / f'{label}.json')
                        if len(rows) != len(manifest['select']) or any(
                                any(row[k] != v for k, v in case.items())
                                for row, case in zip(rows, manifest['select'])):
                            raise ValueError('Recovery evaluation identities differ')
                        write_json(directory / f'{label}.json', rows)
                        write_json(directory / f'recovery_{step:05d}.json', dict(
                            sourceCheckpoint=str(prior / path.name), sourceSha256=file_hash(prior / path.name),
                            policySha256=policy_hash(current), verified=True))
                        print(f'RECOVERED verified step={step}', flush=True)
                    else:
                        paused = env.pause_for_evaluation()
                        rows = evaluate(current, encoder, manifest, manifest['select'], directory, label,
                                        lambda: connect('select', label), None, 'r0')
                        if step < args.steps:
                            env.restore_after_evaluation(paused)
                    checkpoints[step] = (path, rows)
                    summary = summarize(rows)
                    write_json(directory / 'progress.json', dict(step=step, select=summary))
                    print(f'{args.stage} {arm} step={step}: {summary}', flush=True)
                    if summary['technicalFailures'] or not summary['valid']:
                        raise RuntimeError('Incomplete selection batch; cannot select a checkpoint')
                check(model)
                initial_trace = [(r['status'], r['actions'], r['masks']) for r in checkpoints[0][1]]
                if initial is None:
                    initial = (signature, initial_trace)
                if initial != (signature, initial_trace):
                    raise ValueError('Initial policy or initial actions/masks differ between S21 arms')
                def hook(current):
                    if current.num_timesteps in points:
                        check(current)
                model.hook = hook
                model.learn(args.steps, callback=RotationStepLog(directory))
                if model.num_timesteps != args.steps:
                    raise ValueError('Training exceeded the decision budget')
                with (directory / 'training_steps.ndjson').open(encoding='utf-8') as f:
                    records = [json.loads(line) for line in f]
                terminal_steps = [row['step'] for row in records if row['terminal']]
                completed = len(terminal_steps)
                if not completed:
                    raise ValueError('Completed training count mismatch or no full episode observed')
                steps_per_episode = terminal_steps[-1] / completed
                selected_step, shared_valid = select_checkpoint(checkpoints)
                checkpoint = checkpoints[selected_step][0]
                selected_negative = -selected_step
                selected = RecordedPPO.load(checkpoint, device='cpu')
                report_rows = evaluate_report_once(output / 'report_receipts', manifest, arm, init_seed, checkpoint,
                    lambda: evaluate(selected, encoder, manifest, manifest['report'], directory, 'report',
                                     lambda: connect('report', 'report'), None, 'r0'))
                if summarize(report_rows)['technicalFailures'] or not summarize(report_rows)['valid']:
                    raise RuntimeError('Incomplete report batch; no final result accepted')
                write_json(directory / 'result.json', dict(arm=arm, initSeed=init_seed, initialPolicySha256=signature,
                    selectedStep=-selected_negative, report=summarize(report_rows), budget=budget.counts(),
                    trainingSteps=model.num_timesteps, trainingCompletedEpisodes=completed,
                     discardedRollouts=model.rotation_discarded, selectionCommonValid=len(shared_valid),
                    finalPartialEpisodeDecisions=model.num_timesteps - terminal_steps[-1],
                    meanDecisionsPerCompletedEpisode=steps_per_episode,
                    measuredEpisodesPerUpdate=configs[arm]['n_steps'] / steps_per_episode,
                    select={str(step): summarize(rows) for step, (_, rows) in checkpoints.items()}))
                print(f'{args.stage} {arm} seed {init_seed}: selected {-selected_negative}, report {summarize(report_rows)}', flush=True)
            finally:
                env.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package', type=Path, required=True)
    parser.add_argument('--suite', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--stage', type=int, choices=STAGES, required=True)
    parser.add_argument('--arm', choices=ARMS, nargs='+', default=ARMS)
    parser.add_argument('--initSeed', type=int, nargs='+', default=[73403])
    parser.add_argument('--dataSeed', type=int, default=390271)
    parser.add_argument('--actionSeed', type=int, default=918217)
    parser.add_argument('--steps', type=int, default=800)
    parser.add_argument('--eval-every', type=int, help='Evaluation interval in decision steps; default midpoint/end')
    parser.add_argument('--select-seed-start', type=int, default=5100000)
    parser.add_argument('--report-seed-start', type=int, default=6100000)
    parser.add_argument('--skip-baselines', action='store_true', help='Learning-curve run only; no baseline comparison claim')
    parser.add_argument('--baseline-source', type=Path, help='Reuse baselines from an identical frozen pool')
    parser.add_argument('--train-seeds', type=int, default=20)
    parser.add_argument('--select-teams', type=int, default=4)
    parser.add_argument('--report-teams', type=int, default=8)
    parser.add_argument('--eval-seeds', type=int, default=2)
    parser.add_argument('--resume', action='store_true', help='Reuse completed arms and their report receipts')
    parser.add_argument('--recover-from', type=Path, help='Reconstruct prefix and verify old checkpoints before reusing evaluations')
    parser.add_argument('--check-only', action='store_true')
    args = parser.parse_args()
    if args.eval_every is not None and args.eval_every <= 0:
        parser.error('--eval-every must be positive')
    if (len(set(args.initSeed)) != len(args.initSeed) or min(*args.initSeed, args.dataSeed, args.actionSeed) < 0
            or len(set(args.initSeed) | {args.dataSeed, args.actionSeed}) != len(args.initSeed) + 2
            or len(set(args.arm)) != len(args.arm) or min(args.steps, args.train_seeds, args.eval_seeds) <= 0
            or not 2 <= args.select_teams <= 20 or not 2 <= args.report_teams <= 50):
        parser.error('Expected unique arms and independent seeds, positive budgets, and at least two teams per evaluation pool')
    torch.set_num_threads(1)
    run(args)


if __name__ == '__main__':
    main()
