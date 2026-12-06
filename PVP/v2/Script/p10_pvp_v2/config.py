from dataclasses import dataclass, field, asdict
from pathlib import Path
import json
from .account_simulator import AccountConfig

REPO = Path(__file__).resolve().parents[5]
OUT = REPO / 'Research/PVP/v2'

@dataclass
class PPOConfig:
    n_steps: int = 192
    batch_size: int = 128
    n_epochs: int = 4
    gamma: float = 1.0
    gae_lambda: float = .95
    clip_range: float = .2
    learning_rate: float = .0003
    ent_coef: float = .01
    target_kl: float = .02

@dataclass
class ModelConfig:
    hero_embedding_dim: int = 16
    equipment_embedding_dim: int = 8
    unit_hidden_dim: int = 128
    context_hidden_dim: int = 256

@dataclass
class BattleRuntimeConfig:
    harness: str = 'out/BattleLab/harness/P10Battle.Harness.dll'
    snapshot: str = ''
    layout: str = 'out/BattleLab/Data/layout_battlejd.json'
    fps: int = 30
    timeout_s: float = 15
    retries: int = 1
    wave_seed_mode: str = 'fixed'

@dataclass
class TrainingConfig:
    seed: int = 20261127
    dataset_seed: int | None = None
    workers: int = 4
    budget_seconds: float = 1800
    finalization_seconds: float = 300
    device: str = 'cpu'
    train_cases: int = 32
    validation_cases: int = 12
    test_cases: int = 12
    max_updates: int = 10000
    level: int = 30
    star: int = 0
    equipment_id: int = 260004
    enhance_level: int = 10
    sampling_mode: str = 'fixed'
    account: AccountConfig = field(default_factory=AccountConfig)
    hero_ids: list = field(default_factory=lambda: [1011001,1011002,1011003,1011004,1011005,1011006,1011007,1012001,1012002,1012003,1013001,1013002])
    ppo: PPOConfig = field(default_factory=PPOConfig)
    model: ModelConfig = field(default_factory=ModelConfig)
    battle: BattleRuntimeConfig = field(default_factory=BattleRuntimeConfig)

    @classmethod
    def load(cls, path):
        d = json.loads(Path(path).read_text(encoding='utf-8'))
        for key, typ in [('ppo',PPOConfig),('model',ModelConfig),('battle',BattleRuntimeConfig),('account',AccountConfig)]:
            d[key] = typ(**d.get(key, {}))
        obj = cls(**d); obj.validate(); return obj

    def validate(self):
        assert self.sampling_mode == 'food_account', 'v2 requires randomized accounts'
        if self.sampling_mode == 'food_account':
            self.account.validate()
            assert list(self.account.hero_ids) == list(self.hero_ids), 'Account and draft hero pools must match'
        assert len(self.hero_ids) == len(set(self.hero_ids)) == 12, 'Exactly 12 distinct candidates required'
        assert self.workers > 0 and self.ppo.n_steps > 0 and self.ppo.n_steps % 6 == 0
        assert self.ppo.batch_size > 1 and self.ppo.n_steps*self.workers % self.ppo.batch_size == 0
        assert self.budget_seconds > self.finalization_seconds > 0
        assert self.battle.timeout_s > 0 and self.battle.retries >= 0
        assert self.battle.wave_seed_mode in ('fixed', 'battle_seed')
        assert min(self.train_cases,self.validation_cases,self.test_cases) > 0

    def to_dict(self): return asdict(self)

def resolve(path):
    p = Path(path)
    return p if p.is_absolute() else REPO / p
