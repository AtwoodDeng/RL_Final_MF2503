"""S19 section 9 standalone paired reward runner; never changes the PPO entry.

Manifest: stage/modelSeed/teams/teamSplits/trainSchedule/validationCases/testCases.
Cases require caseId/teamId/seed/waveSeed/actionSeed. Resume skips complete arms
and resumes final-checkpoint evaluations; interrupted training fails closed.
Truncations never become losses or bootstrap from an empty observation.
"""
from __future__ import annotations
import argparse
import copy
import hashlib
import json
import random
import sys
from pathlib import Path
SCRIPT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPT))
import numpy as np
import torch
from stable_baselines3.common.callbacks import BaseCallback
from level_challenge.config import read_json, write_json, file_hash
from level_challenge.contracts import encoder_for
from level_challenge.env import LevelEnv
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.policy import CandidatePolicy
from level_challenge.reward_progress import ProgressReward
from level_challenge.rewards import terminal_reward
from level_challenge.run_budget import RunBudget
from level_challenge.value_model import FrozenValue
from Train.train_reference_comparison import BoundedBridge, RecordedPPO, EXCLUDED, allowed_timeout

ARMS = ('r0', 'r3', 'r4_05', 'r4_10')
SEED = 73403


def append(path, row):
    with path.open('a', encoding='utf-8') as stream:
        stream.write(json.dumps(row, ensure_ascii=False, allow_nan=False) + '\n')
        stream.flush()


def outcome(message):
    if message.get('type') != 'terminal':
        raise ValueError('Expected terminal protocol message')
    if allowed_timeout(message):
        return 'truncated', None
    try:
        return 'completed', int(terminal_reward(message))
    except RuntimeError:
        return 'technical_failure', None


def tracker_for(arm, frozen):
    if arm.startswith('r4'):
        return frozen.reward_tracker({'r4_05': .5, 'r4_10': 1., 'r4_zero': 0.}[arm])
    return ProgressReward(dict(mode=arm, alpha=1., gamma=1., valueWeight=0.))


def validate_return(tracker, score, win):
    expected = win - tracker.initial_potential
    if not np.isfinite(score) or abs(score - expected) > 1e-5:
        raise ValueError(f'Potential return mismatch: {score} != {expected}')


def policy_hash(model):
    h = hashlib.sha256()
    for key, tensor in sorted(model.policy.state_dict().items()):
        h.update(key.encode())
        h.update(tensor.detach().cpu().contiguous().numpy().tobytes())
    return h.hexdigest()


def summarize(rows):
    valid = [r for r in rows if r['status'] == 'completed']
    return dict(cases=len(rows), valid=len(valid), wins=sum(r['win'] for r in valid),
                winRate=sum(r['win'] for r in valid) / len(valid) if valid else None,
                truncated=sum(r['status'] == 'truncated' for r in rows),
                truncationRate=sum(r['status'] == 'truncated' for r in rows) / max(1, len(rows)),
                technicalFailures=sum(r['status'] == 'technical_failure' for r in rows),
                technicalFailureRate=sum(r['status'] == 'technical_failure' for r in rows) / max(1, len(rows)))


def paired(a, b):
    left, right = {r['caseId']: r for r in a}, {r['caseId']: r for r in b}
    valid, excluded = [], []
    for cid in sorted(left.keys() | right.keys()):
        x, y = left.get(cid), right.get(cid)
        if not x or not y or x['status'] != 'completed' or y['status'] != 'completed':
            excluded.append(dict(caseId=cid, a=x and x['status'], b=y and y['status']))
        else:
            if any(x[k] != y[k] for k in ('teamId', 'seed', 'waveSeed', 'actionSeed')):
                raise ValueError('Unpaired evaluation identities')
            valid.append((x['teamId'], x['win'] - y['win']))
    groups = {}
    for team, delta in valid:
        groups.setdefault(team, []).append(delta)
    ci = None
    if len(groups) >= 2:
        rng = np.random.default_rng(SEED)
        values = list(groups.values())
        samples = [100 * np.mean([d for i in rng.integers(len(values), size=len(values))
                                  for d in values[i]]) for _ in range(10000)]
        ci = np.percentile(samples, [2.5, 97.5]).tolist()
    return dict(validPairs=len(valid), coverage=len(valid) / max(1, len(left.keys() | right.keys())),
                deltaPercentagePoints=float(100 * np.mean([d for _, d in valid])) if valid else None,
                aOnly=sum(d == 1 for _, d in valid), bOnly=sum(d == -1 for _, d in valid),
                teamBootstrap95=ci, conclusion='undetermined' if ci is None or ci[0] <= 0 <= ci[1] else 'interval_excludes_zero',
                excluded=excluded)


class StrictEnv(LevelEnv):
    def __init__(self, encoder, manifest, root, connect, arm, frozen):
        self.manifest, self.root = manifest, root
        super().__init__(connect(), encoder, list(manifest['teams'].values()), [1], root / 'raw/train')
        self.reward_tracker = tracker_for(arm, frozen)
        self.score = 0.

    def reset(self, *, seed=None, options=None):
        if self.serial >= len(self.manifest['trainSchedule']):
            raise ValueError('Frozen training schedule exhausted')
        row = self.manifest['trainSchedule'][self.serial]
        self.serial += 1
        cfg = copy.deepcopy(self.manifest['teams'][row['teamId']])
        cfg.update(seed=row['seed'], waveSeed=row['waveSeed'])
        name = f'train_{self.serial:06d}'
        message = self.bridge.reset(cfg, self.output / name, name, action_timeout=300)
        self.router.records.clear()
        message, obs = self.router.advance(message, self.bridge)
        if message['type'] != 'decision' or self.router.records:
            append(self.root / 'training_outcomes.ndjson', dict(episode=self.serial, status='technical_failure', reason='no controlled initial decision'))
            raise ValueError('Training reset lacks controlled-only decision')
        self.reward_tracker.reset(message)
        self.score = 0.
        self.current = obs
        return obs, {'teamId': row['teamId']}

    def step(self, action):
        if not self.action_masks()[int(action)]:
            raise ValueError('Illegal training action')
        message = self.bridge.step(int(action))
        message, observation = self.router.advance(message, self.bridge)
        if self.router.records:
            raise ValueError('Unexpected fallback decision')
        done = message['type'] == 'terminal'
        if done:
            status, win = outcome(message)
            append(self.root / 'training_outcomes.ndjson', dict(episode=self.serial, status=status,
                   win=win, summary=message['data']['summary']))
            if status != 'completed':
                raise RuntimeError(f'Training {status}: no fake loss or terminal bootstrap is permitted')
        reward = self.reward_tracker.step(message)
        self.score += reward
        if done:
            validate_return(self.reward_tracker, self.score, win)
        self.current = self.encoder.empty() if done else observation
        return self.current, reward, done, False, ({'winFlag': win, 'summary': message['data']['summary']} if done else {})


class StepLog(BaseCallback):
    def __init__(self, root):
        super().__init__()
        self.root = root

    def _on_step(self):
        append(self.root / 'training_steps.ndjson', dict(step=self.num_timesteps,
               action=int(self.locals['actions'][0]), reward=float(self.locals['rewards'][0]),
               terminal=bool(self.locals['dones'][0])))
        return True


def evaluate(model, encoder, manifest, cases, root, label, connect, frozen, arm, baseline=False):
    path = root / (label + '.json')
    rows = read_json(path) if path.exists() else []
    if [r['caseId'] for r in rows] != [c['caseId'] for c in cases[:len(rows)]]:
        raise ValueError('Evaluation resume case mismatch')
    state = random.getstate(), np.random.get_state(), torch.get_rng_state()
    mode = model.policy.training
    try:
        if len(rows) == len(cases):
            return rows
        with connect() as bridge:
            encoder.validate_bridge(bridge)
            for case in cases[len(rows):]:
                cfg = copy.deepcopy(manifest['teams'][case['teamId']])
                cfg.update(seed=case['seed'], waveSeed=case['waveSeed'])
                trackers = {a: tracker_for(a, frozen) for a in ((*ARMS, 'r4_zero') if baseline else (arm,))}
                scores = {a: 0. for a in trackers}
                actions, masks = [], []
                try:
                    msg = bridge.reset(cfg, root / 'raw' / label / case['caseId'], case['caseId'], action_timeout=300)
                    if msg['type'] != 'decision':
                        raise ValueError('No initial controlled decision')
                    for tracker in trackers.values():
                        tracker.reset(msg)
                    while msg['type'] == 'decision':
                        obs = encoder.encode(msg['data'])
                        mask = obs['mask'].astype(bool)
                        action = int(model.predict(obs, deterministic=True, action_masks=mask)[0])
                        if not mask[action]:
                            raise ValueError('Illegal evaluation action')
                        actions.append(action)
                        masks.append(mask.tolist())
                        msg = bridge.step(action)
                        if msg['type'] == 'terminal' and outcome(msg)[0] != 'completed':
                            break
                        increments = {a: t.step(msg) for a, t in trackers.items()}
                        if baseline and increments['r0'] != increments['r4_zero']:
                            raise ValueError('R4 alpha=0 differs from R0')
                        for a, value in increments.items():
                            scores[a] += value
                    status, win = outcome(msg)
                    if status == 'completed':
                        for a, tracker in trackers.items():
                            validate_return(tracker, scores[a], win)
                    row = dict(**case, status=status, win=win, actions=actions, masks=masks,
                               rewards=scores, summary=msg['data']['summary'], returnValidated=status == 'completed')
                except Exception as exc:
                    row = dict(**case, status='technical_failure', win=None, actions=actions,
                               masks=masks, reason=f'{type(exc).__name__}: {exc}')
                    rows.append(row)
                    write_json(path, rows)
                    raise  # Broken transport/contract is unsafe to reuse.
                rows.append(row)
                write_json(path, rows)
    finally:
        random.setstate(state[0])
        np.random.set_state(state[1])
        torch.set_rng_state(state[2])
        model.policy.set_training_mode(mode)
    return rows


def validate_manifest(m, steps, validation_n, test_n):
    if m['stage'] != 664111 or m['modelSeed'] != SEED:
        raise ValueError('S19 stage/model seed must be 664111/73403')
    pools = {k: set(m['teamSplits'][k]) for k in ('train', 'validation', 'test')}
    if any(not p for p in pools.values()) or any(pools[a] & pools[b] for a, b in
            (('train', 'validation'), ('train', 'test'), ('validation', 'test'))):
        raise ValueError('Nonempty, team-disjoint pools required')
    for key, split, count in (('trainSchedule', 'train', steps + 1),
                              ('validationCases', 'validation', validation_n), ('testCases', 'test', test_n)):
        if len(m[key]) < count:
            raise ValueError(f'Insufficient frozen {key}: need {count}')
        seen = set()
        for row in m[key]:
            if row['teamId'] not in pools[split] or row['teamId'] not in m['teams']:
                raise ValueError(f'Wrong team pool: {key}')
            if m['teams'][row['teamId']]['stageId'] != 664111:
                raise ValueError('Reset configuration stage mismatch')
            for k in ('seed', 'waveSeed'):
                if type(row[k]) is not int:
                    raise ValueError('Integer seeds required')
            if key != 'trainSchedule':
                if row['caseId'] in seen or type(row['actionSeed']) is not int:
                    raise ValueError('Unique cases and integer action seeds required')
                seen.add(row['caseId'])


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--package', required=True, type=Path)
    p.add_argument('--manifest', required=True, type=Path)
    p.add_argument('--value-checkpoint', required=True, type=Path)
    p.add_argument('--output', required=True, type=Path)
    p.add_argument('--steps', type=int, default=5000)
    p.add_argument('--eval-every', type=int, default=2500)
    p.add_argument('--validation-cases', type=int, default=200)
    p.add_argument('--test-cases', type=int, default=400)
    p.add_argument('--arms', nargs='+', choices=ARMS, default=list(ARMS))
    p.add_argument('--smoke', action='store_true', help='Permit explicitly reduced budgets; does not change them implicitly')
    p.add_argument('--resume', action='store_true')
    p.add_argument('--dry-run', action='store_true', help='Validate inputs without opening Core or writing output')
    args = p.parse_args(argv)
    if not args.smoke and (args.steps, args.eval_every, args.validation_cases, args.test_cases, args.arms) != (5000, 2500, 200, 400, list(ARMS)):
        p.error('Nonstandard budgets/arms require --smoke')
    if min(args.steps, args.eval_every, args.validation_cases, args.test_cases) <= 0 or args.steps % args.eval_every:
        p.error('Positive counts and steps divisible by eval-every required')
    if len(set(args.arms)) != len(args.arms):
        p.error('Duplicate arms')
    torch.set_num_threads(1)
    package, root = args.package.resolve(), args.output.resolve()
    m = read_json(args.manifest)
    validate_manifest(m, args.steps, args.validation_cases, args.test_cases)
    frozen = FrozenValue(args.value_checkpoint)
    exposed = {str(team) for pool in frozen.checkpoint['splitTeams'].values() for team in pool}
    if exposed & {str(team) for team in m['teamSplits']['test']}:
        raise ValueError('PPO test teams leaked into value checkpoint')
    cfg = read_json(package / 'config/stages/664111/training.json')
    schema = read_json(package / 'config/schema.json')
    options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
                   skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False), progressInput=dict(enabled=False))
    encoder, _, contract = encoder_for(options, schema)
    ppo = dict(cfg['ppo'])
    if args.eval_every % ppo['n_steps'] or ppo.get('gamma') != 1:
        raise ValueError('Evaluation must align with unchanged PPO rollout and gamma=1')
    runtime, data = package / 'frozen/runtime/P10Battle.Harness.dll', package / 'frozen/data'
    if not runtime.is_file() or not data.is_dir():
        raise ValueError('Frozen runtime/data missing')
    identity = dict(manifest=file_hash(args.manifest), valueCheckpoint=frozen.fingerprint,
                    runtime={str(f.relative_to(runtime.parent)): file_hash(f) for f in sorted(runtime.parent.rglob('*')) if f.is_file()},
                    pythonSources={str(f.relative_to(SCRIPT)): file_hash(f) for folder in ('level_challenge', 'Train') for f in sorted((SCRIPT / folder).glob('*.py'))},
                    valueContract=frozen.checkpoint['contract'], valueSplit=frozen.checkpoint['splitTeams'],
                    rewardConfigs={a: tracker_for(a, frozen).config for a in ARMS},
                    training=file_hash(package / 'config/stages/664111/training.json'),
                    schema=file_hash(package / 'config/schema.json'),
                    data={str(f.relative_to(data)): file_hash(f) for f in sorted(data.rglob('*')) if f.is_file()},
                    steps=args.steps, evalEvery=args.eval_every, validationCases=args.validation_cases,
                    testCases=args.test_cases, arms=args.arms, modelSeed=SEED, smoke=args.smoke,
                    contract=contract, ppo=ppo)
    if args.dry_run:
        print(json.dumps(identity, ensure_ascii=False))
        return
    if root.exists() and any(root.iterdir()) and not args.resume:
        raise ValueError('Nonempty output requires --resume')
    root.mkdir(parents=True, exist_ok=True)
    identity_path = root / 'identity.json'
    if identity_path.exists() and read_json(identity_path) != identity:
        raise ValueError('Resume inputs/configuration changed')
    write_json(identity_path, identity)
    write_json(root / 'manifest.json', m)
    limits = {'baseline': args.validation_cases}
    for arm in args.arms:
        limits[arm + '.train'] = args.steps + 1
        limits[arm + '.eval'] = args.steps // args.eval_every * args.validation_cases + args.test_cases
    limits['total'] = sum(limits.values())
    budget = RunBudget(root / 'budget.sqlite', limits)
    results = {}
    for arm in args.arms:
        ar = root / arm
        ar.mkdir(exist_ok=True)
        if (ar / 'result.json').exists():
            results[arm] = read_json(ar / 'result.json')
            continue
        serial = len(list((ar / 'logs').glob('*'))) if (ar / 'logs').exists() else 0
        def connect(bucket=arm + '.train'):
            nonlocal serial
            serial += 1
            return IsolatedBridge(BoundedBridge, runtime, data, ar / 'logs' / f'{bucket}_{serial:05d}',
                                  snapshot_schema=4, budget=budget, bucket=bucket)
        final_path = ar / f'checkpoint_{args.steps:05d}.zip'
        if (ar / 'training_steps.ndjson').exists() and not final_path.exists():
            raise ValueError(f'{arm}: interrupted training cannot resume exactly; use fresh output, no silent restart')
        env = None
        try:
            if final_path.exists():
                model = RecordedPPO.load(final_path, device='cpu')
            else:
                env = StrictEnv(encoder, m, ar, connect, arm, frozen)
                model = RecordedPPO(CandidatePolicy, env, seed=SEED, device='cpu', **ppo,
                                    policy_kwargs=dict(network_version=contract['networkVersion'], representation=cfg['representation']))
                initial = policy_hash(model)
                initial_path = root / 'initial_policy.json'
                if initial_path.exists() and read_json(initial_path)['sha256'] != initial:
                    raise ValueError('Initial policy differs across arms')
                write_json(initial_path, dict(sha256=initial, modelSeed=SEED))
                baseline = evaluate(model, encoder, m, m['validationCases'][:args.validation_cases], root,
                                    'validation_00000', lambda: connect('baseline'), frozen, arm, baseline=True)
                if any(r['status'] == 'technical_failure' for r in baseline) or not any(r['status'] == 'completed' for r in baseline):
                    raise ValueError('Shared baseline technical/return gate did not pass')
                write_json(ar / 'initial.json', dict(policyHash=initial, sharedValidation=str(root / 'validation_00000.json'),
                           summary=summarize(baseline), identicalPolicyAndEncoder=True))
                model.update_rows, model.update_path = [], ar / 'updates.json'
                def hook(current):
                    step = current.num_timesteps
                    if step % args.eval_every == 0:
                        current.save(ar / f'checkpoint_{step:05d}.zip', exclude=EXCLUDED)
                        evaluate(current, encoder, m, m['validationCases'][:args.validation_cases], ar,
                                 f'validation_{step:05d}', lambda: connect(arm + '.eval'), frozen, arm)
                model.hook = hook
                model.learn(args.steps, callback=StepLog(ar))
                if model.num_timesteps != args.steps:
                    raise ValueError('PPO exceeded decision-step budget')
                append(ar / 'training_outcomes.ndjson', dict(episode=env.serial, status='budget_cut',
                       win=None, partialReward=env.score, reason='Fixed decision budget; not a game terminal'))
            evaluate(model, encoder, m, m['validationCases'][:args.validation_cases], ar,
                     f'validation_{args.steps:05d}', lambda: connect(arm + '.eval'), frozen, arm)
            rows = evaluate(model, encoder, m, m['testCases'][:args.test_cases], ar,
                            f'test_{args.steps:05d}', lambda: connect(arm + '.eval'), frozen, arm)
            result = dict(arm=arm, steps=args.steps, modelSeed=SEED, test=summarize(rows),
                          validation={str(step): summarize(read_json(ar / f'validation_{step:05d}.json'))
                                      for step in range(args.eval_every, args.steps + 1, args.eval_every)},
                          trainingIncompletePolicy='fail_closed_no_fake_loss', checkpoint=str(final_path))
            write_json(ar / 'result.json', result)
            results[arm] = result
        except Exception as exc:
            write_json(ar / 'failure.json', dict(reason=f'{type(exc).__name__}: {exc}', counts=budget.counts()))
            raise
        finally:
            if env is not None:
                env.close()
    comparisons = {}
    for a, b in (('r4_05', 'r0'), ('r4_05', 'r3'), ('r4_10', 'r4_05')):
        if a in results and b in results:
            comparisons[a + '_minus_' + b] = paired(read_json(root / a / f'test_{args.steps:05d}.json'),
                                                    read_json(root / b / f'test_{args.steps:05d}.json'))
    write_json(root / 'report.json', dict(arms=results, comparisons=comparisons, counts=budget.counts(),
               scope='Single model seed; team bootstrap measures frozen-case-pool variation only', smoke=args.smoke))
    print('COMPLETE ' + str(root / 'report.json'))


if __name__ == '__main__':
    main()
