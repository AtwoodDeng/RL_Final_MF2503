"""Train Level Double DQN or QR-DQN at complete episode boundaries."""
import argparse
import json
from pathlib import Path
import sys
from time import perf_counter

if not __package__:
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch

from level_challenge.bridge import BattleBridge, ProtocolError
from level_challenge.config import digest, write_json
from offpolicy import ALGO_VERSIONS
from offpolicy.agents import create_agent
from offpolicy.checkpoint import load_checkpoint, save_checkpoint
from offpolicy.config import OffpolicyConfig
from offpolicy.env_adapter import EpisodeAborted, run_episode
from offpolicy.inputs import (DEFAULT_REPRESENTATION, HARNESS, VERSION, build_encoder,
                              input_identity, int_list, load_cases, obs_size, offpolicy_reward_contract,
                              resolve_schema, resolve_snapshot, schedule)
from offpolicy.networks import network_version
from offpolicy.recording import RunRecorder
from offpolicy.replay import ReplayBuffer


def build_parser():
    parser = argparse.ArgumentParser(description='Level masked Double DQN / QR-DQN')
    parser.add_argument('--algo', choices=list(ALGO_VERSIONS), default='double_dqn')
    parser.add_argument('--steps', type=int, default=20000)
    parser.add_argument('--max-starts', type=int, default=10000)
    parser.add_argument('--save-every', type=int, default=5000, help='checkpoint interval in decision steps')
    parser.add_argument('--warmup', type=int, default=5000)
    parser.add_argument('--replay-bytes', type=int, default=1 << 30)
    parser.add_argument('--batch-size', type=int, default=256)
    parser.add_argument('--seed', type=int, default=20261205)
    parser.add_argument('--snapshot')
    parser.add_argument('--config', help='prepared stage JSON or list of case configs')
    parser.add_argument('--schema')
    parser.add_argument('--stages', default='664111,664210')
    parser.add_argument('--seeds', default=','.join(str(seed) for seed in range(12000, 12200)))
    parser.add_argument('--validation-seeds', default='87654')
    parser.add_argument('--test-seeds', default='98765')
    parser.add_argument('--representation', default=DEFAULT_REPRESENTATION)
    parser.add_argument('--obs-version', default=VERSION)
    parser.add_argument('--state-tier')
    parser.add_argument('--progress-input', action='store_true')
    parser.add_argument('--reward-mode', choices=('r0', 'r3'), default='r0')
    parser.add_argument('--quantiles', type=int, default=32, choices=[32])
    parser.add_argument('--resume', type=Path)
    parser.add_argument('--dry-run', action='store_true')
    return parser


def prepare(args):
    if min(args.steps, args.max_starts, args.save_every, args.warmup) < 1:
        raise ValueError('steps, max-starts, save-every and warmup must be positive')
    observation = dict(obsVersion=args.obs_version, representation=args.representation)
    if args.reward_mode == 'r3' and not args.progress_input:
        raise ValueError('R3 requires --progress-input')
    if args.progress_input:
        observation['progressInput'] = {'enabled': True}
    if args.state_tier is not None:
        observation['stateInput'] = {'enabled': True, 'tier': args.state_tier}
    schema = resolve_schema(args.representation, args.schema)
    encoder, snapshot_schema, contract = build_encoder(observation, schema)
    snapshot = resolve_snapshot(schema, args.snapshot)
    config = OffpolicyConfig(algo=args.algo, warmup=args.warmup, batch_size=args.batch_size,
                             replay_bytes=args.replay_bytes, seed=args.seed)
    size = obs_size(encoder)
    memory = config.replay_memory(size)
    cases = load_cases(args.config, int_list(args.stages))
    splits = {key: int_list(value) for key, value in
              (('train', args.seeds), ('validation', args.validation_seeds), ('test', args.test_seeds))}
    if len(set().union(*map(set, splits.values()))) != sum(map(len, splits.values())):
        raise ValueError('Training, validation and test seeds must be disjoint')
    rows = schedule(cases, splits['train'], schema)
    reward = offpolicy_reward_contract(args.reward_mode, progress_input=args.progress_input)
    identity = dict(task='level_challenge', algo=args.algo, algoVersion=ALGO_VERSIONS[args.algo],
                    networkVersion=network_version(encoder.space), quantiles=config.quantiles,
                    hyperparams=config.to_dict(), observation=observation, contract=contract,
                    rewardFingerprint=reward['rewardFingerprint'], rewardConfig=reward['rewardConfig'],
                    schema=schema, cases=cases, seedSplits=splits,
                    casesFingerprint=digest(rows), replayCapacity=memory['capacity'],
                    replayBytes=config.replay_bytes, bytesPerTransition=memory['bytes_per_transition'],
                    **input_identity(HARNESS, snapshot))
    parameters = dict(identity=identity, snapshot=str(snapshot), reward=reward['rewardConfig'],
                      schema=schema, cases=cases, snapshotSchema=snapshot_schema,
                      requestedSteps=args.steps, maxStarts=args.max_starts, saveEvery=args.save_every,
                      replay=memory)
    return parameters, encoder, config, rows


def initial_state():
    return dict(steps=0, starts=0, episodes=0, wins=0, failedDecisions=0,
                failures={}, order=[], cursor=0)


def update_count(old, new, threshold):
    return max(0, min(new, old + new - threshold + 1))


def run_training(rows, play, agent, replay, rngs, state, *, steps, max_starts,
                 threshold, on_episode, on_update=None):
    """The same loop serves real entry points and fake-bridge regression tests."""
    while state['steps'] < steps and state['starts'] < max_starts:
        if state['cursor'] == len(state['order']):
            state['order'] = rngs['schedule'].permutation(len(rows)).tolist()
            state['cursor'] = 0
        row = rows[state['order'][state['cursor']]]
        state['cursor'] += 1
        state['starts'] += 1
        episode_started = perf_counter()
        entropy_sum = 0.0

        def policy(obs, index):
            nonlocal entropy_sum
            action, epsilon = agent.select_action(obs, rngs['exploration'], state['steps'] + index)
            legal_count = int(np.count_nonzero(obs['mask']))
            other = epsilon / legal_count
            best = 1.0 - epsilon + other
            entropy_sum -= best * np.log2(best)
            if other > 0:
                entropy_sum -= (legal_count - 1) * other * np.log2(other)
            return action

        try:
            trajectory = play(row, state['starts'], policy)
        except EpisodeAborted as exc:
            state['failures'][exc.status] = state['failures'].get(exc.status, 0) + 1
            state['failedDecisions'] += exc.decisions
            on_episode(row, state, dict(status=exc.status, reason=str(exc), decisions=exc.decisions,
                                        samplingSeconds=perf_counter() - episode_started))
            continue
        sampling_seconds = perf_counter() - episode_started
        state['episodes'] += 1
        state['wins'] += int(trajectory['win'])
        state['steps'] += trajectory['decisions']
        updates = 0
        if trajectory['decisions']:
            if not replay.commit(trajectory):
                raise ValueError('Complete trajectory does not fit in the configured replay buffer')
            new = replay.last_commit_count
            updates = update_count(len(replay) - new, new, threshold)
        update_started = perf_counter()
        for _ in range(updates):
            batch = replay.sample(agent.config.batch_size, rngs['replay'])
            loss = agent.update(batch)
            if on_update:
                on_update(batch, loss)
        rewards = np.asarray(trajectory.get('rewards', ()))
        metrics = {key: trajectory[key] for key in ('episodeReturn', 'initialPotential', 'terminalReward',
                                                       'nonterminalReward', 'nonterminalPositiveFraction')
                   if key in trajectory}
        on_episode(row, state, dict(status='completed', win=int(trajectory['win']),
                                    decisions=trajectory['decisions'], updates=updates,
                                    rewardNonzeroSteps=int(np.count_nonzero(rewards)),
                                    nonterminalPositiveSteps=int(np.count_nonzero(rewards[:-1] > 0)),
                                    meanBehaviorEntropyBits=entropy_sum / trajectory['decisions'] if trajectory['decisions'] else None,
                                    samplingSeconds=sampling_seconds,
                                    updateSeconds=perf_counter() - update_started, **metrics))
    return state


def train(args):
    parameters, encoder, config, rows = prepare(args)
    identity = parameters['identity']
    threshold = max(config.warmup, config.batch_size)
    seeds = np.random.SeedSequence(config.seed).spawn(3)
    rngs = {name: np.random.default_rng(seed) for name, seed in
            zip(('schedule', 'exploration', 'replay'), seeds)}
    torch.manual_seed(config.seed)
    agent = create_agent(encoder.space.spaces, encoder.representation, config)
    card = dict(parameters=sum(p.numel() for p in agent.online.parameters()),
                instanceCount=len(rows), warmup=threshold,
                warmupRowsAtTypicalEpisodeLength=[len(rows) * config.max_trajectories_per_instance * length
                                                  for length in (14, 36)],
                replay=parameters['replay'], identity={key: value for key, value in identity.items()
                                                       if key not in ('schema', 'cases')})
    if args.dry_run and not args.resume:
        print(json.dumps(card, ensure_ascii=False, indent=2))
        return None
    replay = ReplayBuffer(identity['replayCapacity'], obs_size(encoder), config.max_trajectories_per_instance)
    state = load_checkpoint(args.resume, identity, agent, replay, rngs) if args.resume else initial_state()
    if args.dry_run:
        print(json.dumps({**card, 'resumeSteps': state['steps']}, ensure_ascii=False, indent=2))
        return None
    if state['steps'] >= args.steps or state['starts'] >= args.max_starts:
        raise ValueError('Training end budget must exceed the checkpoint counters')
    parameters['resume'] = str(args.resume.resolve()) if args.resume else None
    run = RunRecorder.create_unique('train')
    run.write_json('config/parameters.json', parameters)
    run.write_json('config/source_hashes.json', run.archive_source(Path(__file__).resolve().parents[1]))
    snapshot = parameters['snapshot']
    write_json(run.root / 'config' / 'schema.json', encoder.schema)
    write_json(run.root / 'config' / 'training_card.json', card)
    last_saved = state['steps']
    timing = dict(decisions=0, updates=0, samplingSeconds=0.0, updateSeconds=0.0,
                  completedEpisodes=0)
    longest_episode = 0
    final_path = None

    def play(row, start, policy):
        episode = f'episode_{start:07d}'
        key = row['stageId'], row['teamId'], row['seed']
        try:
            with BattleBridge(HARNESS, snapshot, run.root / 'logs' / episode,
                              snapshot_schema=parameters['snapshotSchema']) as bridge:
                encoder.validate_bridge(bridge)
                return run_episode(bridge, encoder, row['config'], run.root / 'raw' / episode,
                                   episode, policy, parameters['reward'], instance=key,
                                   artifacts='summary')
        except ProtocolError as exc:
            raise EpisodeAborted(str(exc), status='timeout' if str(exc) == 'Harness response timeout'
                                 else 'technical_failure') from exc

    def save(current):
        target = run.root / 'checkpoints' / f"step_{current['steps']}_start_{current['starts']}"
        save_checkpoint(target, identity, agent, replay, current, rngs)
        return target

    with ((run.root / 'analysis' / 'episodes.ndjson').open('x', encoding='utf-8') as stream,
          (run.root / 'analysis' / 'updates.ndjson').open('x', encoding='utf-8') as update_stream):
        def on_update(batch, loss):
            record = dict(steps=state['steps'], update=agent.updates, loss=loss,
                          targetSync=agent.updates % config.target_sync == 0,
                          selectedQMean=agent.last_selected_q_mean)
            update_stream.write(json.dumps(record, allow_nan=False) + '\n')
        def on_episode(row, current, result):
            nonlocal last_saved, final_path, longest_episode
            if result['status'] == 'completed':
                longest_episode = max(longest_episode, result['decisions'])
            stream.write(json.dumps({**{key: row[key] for key in ('stageId', 'teamId', 'seed')},
                                     'start': current['starts'], **result}) + '\n')
            stream.flush()
            if timing['decisions'] < 100:
                timing['samplingSeconds'] += result['samplingSeconds']
                if result['status'] == 'completed':
                    timing['completedEpisodes'] += 1
                    for key in ('decisions', 'updates', 'updateSeconds'):
                        timing[key] += result[key]
            if current['steps'] - last_saved >= args.save_every:
                final_path = save(current)
                last_saved = current['steps']

        run_training(rows, play, agent, replay, rngs, state, steps=args.steps,
                     max_starts=args.max_starts, threshold=threshold, on_episode=on_episode, on_update=on_update)
    end_name = f"step_{state['steps']}_start_{state['starts']}"
    if final_path is None or final_path.name != end_name:
        final_path = save(state)
    timing['bytesPerTransition'] = identity['bytesPerTransition']
    timing['allocatedReplayBytes'] = replay.bytes_used()
    timing['replayMemory'] = replay.memory_report(config.batch_size, longest_episode)
    write_json(run.root / 'analysis' / 'cost_probe.json', timing)
    result = {key: value for key, value in state.items() if key != 'order'}
    result.update(requestedSteps=args.steps, overshoot=max(0, state['steps'] - args.steps),
                  reachedBudget=state['steps'] >= args.steps, updates=agent.updates,
                  replay=len(replay), checkpoint=str(final_path), path=str(run.root))
    write_json(run.root / 'analysis' / 'result.json', result)
    print(json.dumps(result, ensure_ascii=False))
    return run.root


def main(argv=None):
    args = build_parser().parse_args(argv)
    torch.set_num_threads(1)
    try:
        train(args)
    except (ValueError, OSError) as exc:
        raise SystemExit(str(exc)) from exc
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
