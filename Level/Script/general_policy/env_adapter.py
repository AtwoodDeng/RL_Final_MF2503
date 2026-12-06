"""Single Core session with deterministic stage rotation and exact action quotas."""
from collections import Counter
from copy import deepcopy
import math
import re

import gymnasium as gym
from gymnasium.spaces import Discrete
import numpy as np

from level_challenge.bridge import BattleBridge
from level_challenge.decision_router import DecisionRouter
from level_challenge.isolated_bridge import IsolatedBridge
from level_challenge.reward_progress import ProgressReward
from level_challenge.rewards import terminal_reward

from .config import PREP, TARGETS


class ResearchBridge(BattleBridge):
    def __init__(self, *args, budget, bucket, **kwargs):
        self.budget, self.bucket = budget, bucket
        super().__init__(*args, **kwargs)

    def reset(self, config, out_dir, episode_id, **kwargs):
        config = deepcopy(config)
        self.overrides = config.pop('waveCoefOverrides', [])
        stage = config['stageId']
        expected = 10 if stage in TARGETS else 0
        if len(self.overrides) != expected or len({r['eventId'] for r in self.overrides}) != expected:
            raise ValueError(f'Wrong override count for {stage}')
        for row in self.overrides:
            if set(row) != {'eventId', 'lifeCoef', 'attackCoef'} or any(
                    not math.isfinite(row[key]) or row[key] <= 0 for key in ('lifeCoef', 'attackCoef')):
                raise ValueError(f'Invalid override for {stage}')
        self.budget.reserve(self.bucket, dict(stageId=stage, episode=episode_id, seed=config['seed']))
        return super().reset(config, out_dir, episode_id, **kwargs)

    def send(self, message):
        if message['type'] == 'reset' and self.overrides:
            message['config']['waveCoefOverrides'] = self.overrides
        return super().send(message)


def open_bridge(path, budget, bucket):
    return IsolatedBridge(ResearchBridge, PREP / 'runtime/P10Battle.Harness.dll', PREP / 'data', path,
                          snapshot_schema=4, budget=budget, bucket=bucket, record_transport=False)


def limit_timeout(summary):
    return (summary.get('timedOut') is True
            and summary.get('exitReason') in ('MaxFramesExceeded', 'MaxTicksExceeded')
            and all(re.fullmatch(r'超过 max(?:Frames|Ticks)=\d+', e) for e in summary.get('errors', [])))


def check_progress(message, observation):
    progress = message['data']['progress']
    from level_challenge.progress_potential import wave_process
    expected, _ = wave_process(progress)
    if expected is None or not np.allclose(observation['progress_extra'], (expected, 1), atol=1e-7, rtol=0):
        raise ValueError('R3 progress and encoded observation disagree')


class TrainingEnv(gym.Env):
    def __init__(self, path, encoder, teams, stages, quota, block, data_seed, budget, reward):
        super().__init__()
        self.path, self.encoder, self.teams, self.budget = path, encoder, teams, budget
        self.action_space = Discrete(encoder.kmax)
        self.observation_space = encoder.space
        self.router = DecisionRouter(encoder)
        self.tracker = ProgressReward(reward)
        self.counts, self.starts, self.cuts, self.finished = Counter(), Counter(), Counter(), Counter()
        self.rng = {stage: np.random.default_rng([data_seed, stage]) for stage in stages}
        self.orders = {stage: [] for stage in stages}
        self.blocks = [stage for _ in range(quota // block) for stage in stages]
        self.block, self.steps = block, 0
        self.bridge = None
        self.contract_checked = False

    def reset(self, *, seed=None, options=None):
        super().reset(seed=seed)
        index = self.steps // self.block
        if index == len(self.blocks):
            # SB3 auto-resets after the final transition. No new battle is needed.
            self.current = self.encoder.empty()
            self.current['mask'][0] = 1
            return self.current, {}
        self.stage = self.blocks[index]
        pool = self.teams[str(self.stage)]
        ordinal = self.starts[self.stage]
        if ordinal % len(pool) == 0:
            self.orders[self.stage] = self.rng[self.stage].permutation(sorted(pool)).tolist()
        team = self.orders[self.stage][ordinal % len(pool)]
        wave_seed = 4120000 + ordinal // len(pool)
        self.starts[self.stage] += 1
        config = dict(deepcopy(pool[team]), seed=wave_seed, waveSeed=wave_seed)
        episode_id = f'{self.stage}_{ordinal:05d}'
        bucket = f'{self.stage}.train'
        if self.bridge is None:
            self.bridge = open_bridge(self.path / 'logs' / episode_id, self.budget, bucket)
        else:
            self.bridge.bucket = bucket
        if not self.contract_checked:
            self.encoder.validate_bridge(self.bridge)
            self.contract_checked = True
        message = self.bridge.reset(config, self.path / 'raw' / episode_id, episode_id,
                                    action_timeout=300, artifacts='summary')
        message, self.current = self.router.advance(message, self.bridge)
        if self.current is None:
            raise ValueError(f'Stage {self.stage} has no controlled decision')
        check_progress(message, self.current)
        self.tracker.reset(message)
        self.episode_reward = 0.0
        return self.current, {'stageId': self.stage}

    def action_masks(self):
        return self.current['mask'].astype(bool)

    def step(self, action):
        message, observation = self.router.advance(self.bridge.step(int(action)), self.bridge)
        done = message['type'] == 'terminal'
        reward = self.tracker.step(message)
        self.episode_reward += reward
        self.counts[self.stage] += 1
        self.steps += 1
        cut = not done and self.steps % self.block == 0
        if done:
            expected = terminal_reward(message) - self.tracker.initial_potential
            if not math.isclose(self.episode_reward, expected, abs_tol=1e-9, rel_tol=0):
                raise ValueError('R3 episode return mismatch')
            self.finished[self.stage] += 1
            observation = self.encoder.empty()
        else:
            check_progress(message, observation)
        if cut:
            self.cuts[self.stage] += 1
            self.close()
        self.current = observation
        return observation, reward, done, cut, {'stageId': self.stage, 'quotaCut': cut}

    def close(self):
        if self.bridge is not None:
            self.bridge.close()
            self.bridge = None
