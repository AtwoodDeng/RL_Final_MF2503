"""Score saved checkpoints offline on the frozen cases. No training, no re-run.

The 5,000-step smoke run trained both arms to completion but its budget allowed
only one 500-episode batch. This script re-opens the saved checkpoints and scores
them on exactly the same case list, charging a fresh, explicitly declared budget.
"""
import argparse, copy, json, random, sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
SCRIPT = REPO / 'Research/Level/Script'
sys.path.insert(0, str(SCRIPT))

from level_challenge import config as routing
from level_challenge.config import read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.run_budget import RunBudget
from level_challenge.isolated_bridge import IsolatedBridge
from Train.train_reference_comparison import (BoundedBridge, ComparisonReward, RecordedPPO,
                                              win_flag, allowed_timeout, validate_episode_return,
                                              EXCLUDED)
import numpy as np
import torch

parser = argparse.ArgumentParser()
parser.add_argument('--package', type=Path, required=True)
parser.add_argument('--run', type=Path, required=True)
parser.add_argument('--stage', type=int, required=True)
parser.add_argument('--steps', type=int, required=True)
parser.add_argument('--arm', required=True)
args = parser.parse_args()

PACKAGE, RUN = args.package.resolve(), args.run.resolve()
STAGE, STEPS = args.stage, args.steps
HARNESS, DATA = PACKAGE / 'frozen/runtime/P10Battle.Harness.dll', PACKAGE / 'frozen/data'
routing.REPO, routing.OUT = REPO, REPO / 'out/BattleLab/level_challenge'

cfg = read_json(RUN / 'config/training.json')
teams = {k: v for k, v in read_json(RUN / 'config/teams.json').items()}
cases = read_json(RUN / 'config/cases.json')
reward = read_json(RUN / 'config/reward.json')
schema = read_json(RUN / 'config/schema.json')
options = dict(obsVersion=cfg['obsVersion'], representation=cfg['representation'],
               skillDamageInput=dict(enabled=False), stateInput=dict(enabled=False),
               progressInput=dict(enabled=False), reward=reward)
enc, _, contract = encoder_for(options, schema)

checkpoint = RUN / args.arm / 'analysis' / f'final_{STEPS:05d}.zip'
assert checkpoint.is_file(), checkpoint

# Explicit budget: one 500-episode batch for this alone.
budget = RunBudget(RUN / args.arm / 'config/budget_rescore.sqlite',
                   {'evaluation_rescore': 500, 'total': 500})
label = f'rescore_final_{STEPS}'
exp = type('E', (), {'path': RUN / args.arm})()
torch.set_num_threads(1)
model = RecordedPPO.load(checkpoint, env=None, device='cpu',
                         custom_objects=dict(network_version=contract['networkVersion'],
                                             representation=cfg['representation']))
model.policy.set_training_mode(False)

rows = []
with IsolatedBridge(BoundedBridge, HARNESS, DATA, exp.path / f'logs/{label}',
                    snapshot_schema=4, budget=budget, bucket='evaluation_rescore') as bridge:
    enc.validate_bridge(bridge)
    for case in cases:
        config = copy.deepcopy(teams[case['teamId']])
        config.update(seed=case['seed'], waveSeed=case['waveSeed'])
        msg = bridge.reset(config, exp.path / f'raw/{label}/{case["caseId"]}',
                           case['caseId'], action_timeout=300)
        tracker = ComparisonReward(reward)
        tracker.reset(msg)
        score, actions = 0., []
        while msg['type'] == 'decision':
            obs = enc.encode(msg['data'])
            legal = np.flatnonzero(obs['mask']).tolist()
            action = int(model.predict(obs, deterministic=True,
                                       action_masks=obs['mask'].astype(bool))[0])
            assert action in legal
            actions.append(action)
            msg = bridge.step(action)
            score += tracker.step(msg)
        validate_episode_return(tracker, score, msg)
        rows.append(dict(**case, win=win_flag(msg), reward=score, actions=actions,
                         timeout=allowed_timeout(msg), summary=msg['data']['summary']))

write_json(exp.path / f'analysis/{label}.json', rows)
n = len(rows)
wins = sum(r['win'] for r in rows)
summary = dict(arm=args.arm, checkpoint=str(checkpoint), episodes=n, wins=wins,
               winRate=wins / n, rewardMean=float(np.mean([r['reward'] for r in rows])),
               timeouts=sum(r['timeout'] for r in rows), counts=budget.counts())
write_json(exp.path / f'analysis/{label}_summary.json', summary)
print(json.dumps(summary, ensure_ascii=False), flush=True)