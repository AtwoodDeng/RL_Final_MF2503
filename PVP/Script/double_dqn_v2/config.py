from dataclasses import dataclass, field, asdict
from pathlib import Path
import json
from p10_pvp_v2.config import ModelConfig, BattleRuntimeConfig
from model_common.historical import TrainingConfig
from p10_pvp_v2.account_simulator import AccountConfig


@dataclass
class DqnConfig:
    capacity: int = 100000
    warmup_episodes: int = 128
    batch_size: int = 128
    learning_rate: float = 3e-4
    gamma: float = 1.0
    n_step: int = 3
    transitions_per_update: int = 24
    target_interval: int = 100
    epsilon_start: float = 1.0
    epsilon_end: float = 0.1
    epsilon_episodes: int = 2000
    max_grad_norm: float = 10.0
    max_episodes: int = 100000
    eval_every_episodes: int = 256
    checkpoint_every_episodes: int = 256
    checkpoint_every_steps: int = 512

    def validate(self):
        for name in ('capacity', 'warmup_episodes', 'batch_size', 'n_step',
                     'transitions_per_update', 'target_interval', 'epsilon_episodes',
                     'max_episodes', 'eval_every_episodes', 'checkpoint_every_episodes', 'checkpoint_every_steps'):
            value = getattr(self, name)
            if type(value) is not int or value <= 0:
                raise ValueError(f'{name} must be a positive integer')
        if not 1 <= self.n_step <= 6 or self.capacity < self.batch_size:
            raise ValueError('Invalid n_step or replay capacity')
        if not 0 <= self.epsilon_end <= self.epsilon_start <= 1:
            raise ValueError('Invalid epsilon range')
        if not 0 < self.gamma <= 1 or not 0 < self.learning_rate < 1 or self.max_grad_norm <= 0:
            raise ValueError('Invalid optimization parameters')

    def epsilon(self, episodes):
        fraction = min(1., episodes / self.epsilon_episodes)
        return self.epsilon_start + fraction * (self.epsilon_end - self.epsilon_start)


@dataclass
class Config:
    environment: TrainingConfig = field(default_factory=TrainingConfig)
    dqn: DqnConfig = field(default_factory=DqnConfig)

    @classmethod
    def load(cls, path):
        data = json.loads(Path(path).read_text(encoding='utf-8'))
        if data.get('algorithm') != 'masked_double_dqn_v2':
            raise ValueError('Expected masked_double_dqn_v2 config')
        env = dict(data['environment'])
        if 'ppo' in env:
            raise ValueError('DQN config must not contain PPO parameters')
        for key, typ in [('model', ModelConfig), ('battle', BattleRuntimeConfig), ('account', AccountConfig)]:
            env[key] = typ(**env.get(key, {}))
        result = cls(TrainingConfig(**env), DqnConfig(**data.get('dqn', {})))
        result.validate()
        return result

    def validate(self):
        cfg = self.environment
        # Validate game settings without inheriting PPO rollout/batch divisibility constraints.
        if cfg.sampling_mode != 'food_account':
            raise ValueError('Unknown account sampling mode')
        if cfg.sampling_mode == 'food_account':
            cfg.account.validate()
            if list(cfg.account.hero_ids) != list(cfg.hero_ids):
                raise ValueError('Account and draft hero pools must match')
        if len(cfg.hero_ids) != 12 or len(set(cfg.hero_ids)) != 12:
            raise ValueError('Exactly 12 distinct candidates required')
        if type(cfg.workers) is not int or cfg.workers <= 0:
            raise ValueError('workers must be a positive integer')
        if not cfg.budget_seconds > cfg.finalization_seconds > 0:
            raise ValueError('Budget must exceed positive finalization reserve')
        if min(cfg.train_cases, cfg.validation_cases, cfg.test_cases) <= 0:
            raise ValueError('Nonempty train/validation/test cases required')
        if cfg.battle.timeout_s <= 0 or cfg.battle.retries < 0:
            raise ValueError('Invalid battle timeout/retries')
        if cfg.battle.wave_seed_mode not in ('fixed', 'battle_seed'):
            raise ValueError('Unknown wave seed mode')
        if any(type(v) is not int or v <= 0 for v in asdict(cfg.model).values()):
            raise ValueError('Model dimensions must be positive integers')
        self.dqn.validate()
        if self.dqn.max_episodes < self.environment.workers:
            raise ValueError('max_episodes must allow one complete worker batch')

    def to_dict(self):
        env = asdict(self.environment)
        env.pop('ppo'); env.pop('max_updates')
        return json.loads(json.dumps({'algorithm': 'masked_double_dqn_v2', 'environment': env, 'dqn': asdict(self.dqn)}))
