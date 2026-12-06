"""Evaluate an offpolicy checkpoint on its frozen validation or test seeds."""
import argparse
import json
from pathlib import Path
import sys

if not __package__:
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import torch

from level_challenge.bridge import BattleBridge, ProtocolError
from level_challenge.config import digest, write_json
from offpolicy import ALGO_VERSIONS
from offpolicy.agents import create_agent
from offpolicy.checkpoint import load_agent, read_manifest
from offpolicy.config import OffpolicyConfig
from offpolicy.env_adapter import EpisodeAborted, run_episode
from offpolicy.inputs import (HARNESS, build_encoder, input_identity, int_list, load_cases,
                              resolve_schema, resolve_snapshot, schedule, offpolicy_reward_contract)
from offpolicy.networks import network_version
from offpolicy.recording import RunRecorder


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description='Evaluate an offpolicy checkpoint')
    parser.add_argument('--checkpoint', required=True, type=Path)
    parser.add_argument('--split', choices=['validation', 'test'], default='validation')
    parser.add_argument('--seeds', help='subset of the frozen evaluation seeds')
    parser.add_argument('--stages', help='subset of the frozen evaluation stages')
    parser.add_argument('--snapshot')
    parser.add_argument('--config', help='explicit copy of the frozen case configuration')
    parser.add_argument('--schema')
    parser.add_argument('--representation')
    parser.add_argument('--dry-run', action='store_true')
    return parser.parse_args(argv)


def evaluate(args):
    identity = read_manifest(args.checkpoint)['identity']
    algo = identity['algo']
    if identity['algoVersion'] != ALGO_VERSIONS.get(algo):
        raise ValueError('Unsupported checkpoint algorithm or network version')
    observation = identity['observation']
    representation = observation['representation']
    if args.representation and args.representation != representation:
        raise ValueError('Checkpoint representation mismatch')
    schema = resolve_schema(representation, args.schema) if args.schema else identity['schema']
    encoder, snapshot_schema, contract = build_encoder(observation, schema)
    if contract != identity['contract'] or network_version(encoder.space) != identity['networkVersion']:
        raise ValueError('Checkpoint observation or network contract mismatch')
    reward = identity['rewardConfig']
    reward_contract = offpolicy_reward_contract(reward, progress_input='progress_extra' in encoder.space.spaces)
    if reward_contract['rewardFingerprint'] != identity['rewardFingerprint']:
        raise ValueError('Checkpoint reward contract mismatch')
    snapshot = resolve_snapshot(schema, args.snapshot, identity['snapshotManifestHash'])
    for key, value in input_identity(HARNESS, snapshot).items():
        if identity[key] != value:
            raise ValueError(f'Checkpoint {key} mismatch')
    cases = load_cases(args.config) if args.config else identity['cases']
    if digest(schedule(cases, identity['seedSplits']['train'], schema)) != identity['casesFingerprint']:
        raise ValueError('Checkpoint frozen cases mismatch')
    if args.stages:
        stages = set(int_list(args.stages))
        if not stages <= {case['stageId'] for case in cases}:
            raise ValueError('Requested stages must belong to the frozen case list')
        cases = [case for case in cases if case['stageId'] in stages]
    frozen_seeds = identity['seedSplits'][args.split]
    seeds = int_list(args.seeds) if args.seeds else frozen_seeds
    if not set(seeds) <= set(frozen_seeds):
        raise ValueError(f'Requested seeds must belong to the frozen {args.split} split')
    rows = schedule(cases, seeds, schema)
    config = OffpolicyConfig(**identity['hyperparams'])
    if config.algo != algo or config.quantiles != identity['quantiles']:
        raise ValueError('Checkpoint algorithm and quantile metadata mismatch')
    agent = create_agent(encoder.space.spaces, representation, config)
    load_agent(args.checkpoint, agent)
    agent.online.eval()
    if args.dry_run:
        print(json.dumps(dict(algo=algo, split=args.split, episodes=len(rows), contract=contract)))
        return None
    run = RunRecorder.create_unique('evaluate')
    run.write_json('config/parameters.json', dict(checkpoint=str(args.checkpoint.resolve()),
                   split=args.split, snapshot=str(snapshot), identity=identity))
    run.archive_source(Path(__file__).resolve().parent)
    output = run.new_evaluation(args.split)
    results = []
    for index, row in enumerate(rows, 1):
        episode = f'episode_{index:07d}'
        key = row['stageId'], row['teamId'], row['seed']
        result = {field: row[field] for field in ('stageId', 'teamId', 'seed')}
        try:
            with BattleBridge(HARNESS, snapshot, output / 'logs' / episode,
                              snapshot_schema=snapshot_schema) as bridge:
                encoder.validate_bridge(bridge)
                trajectory = run_episode(bridge, encoder, row['config'], output / 'raw' / episode,
                                         episode, lambda obs, _: agent.select_action(obs, None, 0, epsilon=0)[0],
                                         reward, instance=key, artifacts='summary')
            episode_return = sum(trajectory['rewards']) if trajectory['decisions'] else trajectory['win']
            result.update(status='completed', winFlag=int(trajectory['win']),
                          decisions=trajectory['decisions'], reward=episode_return)
        except EpisodeAborted as exc:
            result.update(status=exc.status, reason=str(exc), decisions=exc.decisions, winFlag=None)
        except ProtocolError as exc:
            result.update(status='timeout' if str(exc) == 'Harness response timeout' else 'technical_failure',
                          reason=str(exc), decisions=0, winFlag=None)
        results.append(result)
    completed = [row for row in results if row['status'] == 'completed']
    counts = {status: sum(row['status'] == status for row in results)
              for status in ('timeout', 'technical_failure', 'truncated')}
    summary = dict(algo=algo, split=args.split, episodes=len(results), completed=len(completed),
                   winRate=sum(row['winFlag'] for row in completed) / len(completed) if completed else None,
                   failures=counts, rows=results, path=str(output))
    write_json(output / 'result.json', summary)
    print(json.dumps({key: value for key, value in summary.items() if key != 'rows'}, ensure_ascii=False))
    return output


def main(argv=None):
    torch.set_num_threads(1)
    try:
        evaluate(parse_args(argv))
    except (ValueError, OSError) as exc:
        raise SystemExit(str(exc)) from exc
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
