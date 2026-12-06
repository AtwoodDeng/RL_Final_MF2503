from pathlib import Path
from dataclasses import dataclass, field
import json
from p10_pvp_v2.config import ModelConfig as BaseModel, PPOConfig, BattleRuntimeConfig, REPO, resolve
from model_common.historical import TrainingConfig as BaseConfig
from p10_pvp_v2.account_simulator import AccountConfig
OUT = Path(__file__).resolve().parent


@dataclass
class ModelConfig(BaseModel):
    architecture: str = 'attention'


@dataclass
class TrainingConfig(BaseConfig):
    model: ModelConfig = field(default_factory=ModelConfig)

    @classmethod
    def load(cls, path):
        data = json.loads(Path(path).read_text('utf-8'))
        for key, typ in [('ppo',PPOConfig),('model',ModelConfig),('battle',BattleRuntimeConfig),('account',AccountConfig)]:
            data[key] = typ(**data.get(key, {}))
        config = cls(**data)
        config.validate()
        if config.model.architecture not in ('attention', 'mlp'):
            raise ValueError('architecture must be attention or mlp')
        return config
