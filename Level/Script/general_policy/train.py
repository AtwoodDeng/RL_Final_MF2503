"""Train the S25 baselines and G7 from one frozen initialization."""
import argparse
import math
import random

import numpy as np
import torch
from sb3_contrib import MaskablePPO

from level_challenge.config import file_hash, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.run_budget import RunBudget

from .config import STAGES, existing_run, load_manifest, new_run, prepare
from .env_adapter import TrainingEnv


class CheckpointPPO(MaskablePPO):
    def train(self):
        super().train()
        metrics = {}
        for key, value in self.logger.name_to_value.items():
            if key.startswith('train/'):
                value = float(value)
                metrics[key] = value if math.isfinite(value) else None
        with (self.output / 'updates.ndjson').open('a', encoding='utf-8') as stream:
            import json
            stream.write(json.dumps(dict(step=self.num_timesteps, metrics=metrics)) + '\n')
        if self.num_timesteps in self.checkpoints:
            self.save(self.output / f'model_{self.num_timesteps:05d}.zip',
                      exclude=['output', 'checkpoints'])


def train_arm(root, manifest, stages, quota, block, initial, mixed):
    name = 'G7' if mixed else str(stages[0])
    path = root / name
    if (path / 'training_summary.json').exists():
        summary = read_json(path / 'training_summary.json')
        if summary['checkpointHash'] != file_hash(path / f'model_{quota * len(stages):05d}.zip'):
            raise ValueError(f'Completed checkpoint changed: {name}')
        return
    path.mkdir(exist_ok=False)
    encoder, _, contract = encoder_for(manifest['options'], manifest['schema'])
    if contract != manifest['contract']:
        raise ValueError('Observation contract changed')
    limits = {f'{stage}.train': quota for stage in stages}
    budget = RunBudget(path / 'budget.sqlite', dict(limits, total=sum(limits.values())))
    env = TrainingEnv(path, encoder, manifest['teams'], stages, quota, block,
                      manifest['dataSeed'], budget, manifest['reward'])
    try:
        model = CheckpointPPO(CandidatePolicy, env, seed=manifest['initSeed'], device='cpu',
                              policy_kwargs=dict(network_version=contract['networkVersion'],
                                                 representation=contract['representation']),
                              **manifest['ppo'])
        if not initial.exists():
            model.save(initial)
        model.set_parameters(initial, exact_match=True, device='cpu')
        saved = MaskablePPO.load(initial, device='cpu')
        if not all(torch.equal(param, saved.policy.state_dict()[key])
                   for key, param in model.policy.state_dict().items()):
            raise ValueError('Common initial weight drift')
        del saved
        total = quota * len(stages)
        model.output = path
        model.checkpoints = {total}
        if mixed and total % 200 == 0:
            model.checkpoints.add(total // 2)
        model.learn(total_timesteps=total)
        if model.num_timesteps != total or env.counts != {stage: quota for stage in stages}:
            raise ValueError(f'Training quota mismatch: {dict(env.counts)}')
        if not all(torch.isfinite(param).all() for param in model.policy.parameters()):
            raise ValueError('Non-finite policy parameters')
        write_json(path / 'training_summary.json', dict(steps=total, stepsByStage=dict(env.counts),
                   episodeStarts=dict(env.starts), completedEpisodes=dict(env.finished),
                   quotaCuts=dict(env.cuts), budget=budget.counts(), initialHash=file_hash(initial),
                   checkpointHash=file_hash(path / f'model_{total:05d}.zip')))
        print(f'{name} completed: {dict(env.counts)}', flush=True)
    finally:
        env.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--init-seed', type=int, default=2026120601)
    parser.add_argument('--data-seed', type=int, default=2026120602)
    parser.add_argument('--run-id', help='Continue at an unstarted arm in an existing campaign')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--check-only', action='store_true')
    mode.add_argument('--smoke', action='store_true')
    args = parser.parse_args()
    torch.set_num_threads(1)
    if args.run_id:
        root = existing_run(args.run_id)
        manifest = load_manifest(root)
        status = read_json(root / 'status.json')
        if status['mode'] != 'formal' or args.smoke or args.check_only:
            parser.error('--run-id applies only to formal campaigns')
    else:
        root = new_run()
        print(f'S25 run: {root.name}', flush=True)
        manifest = prepare(root, args.init_seed, args.data_seed)
    if args.check_only:
        print('Frozen inputs and model contract checked')
        return
    quota = 100 if args.smoke else 10000
    block = 100 if args.smoke else 1000
    write_json(root / 'status.json', dict(mode='smoke' if args.smoke else 'formal', status='running',
                                         stageQuota=quota, rotationBlock=block))
    initial = root / 'initial.zip'
    baselines = STAGES[:1] if args.smoke else STAGES
    arms = [((stage,), False) for stage in baselines] + [(STAGES, True)]
    try:
        for stages, mixed in arms:
            random.seed(manifest['initSeed'])
            np.random.seed(manifest['initSeed'])
            torch.manual_seed(manifest['initSeed'])
            train_arm(root, manifest, stages, quota, block, initial, mixed)
    except BaseException as error:
        write_json(root / 'status.json', dict(mode='smoke' if args.smoke else 'formal', status='failed',
                                             error=f'{type(error).__name__}: {error}'))
        raise
    write_json(root / 'status.json', dict(mode='smoke' if args.smoke else 'formal', status='complete',
                                         stageQuota=quota, rotationBlock=block))


if __name__ == '__main__':
    main()
