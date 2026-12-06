from dataclasses import dataclass, field, asdict
import hashlib
import json

def digest(value):
    return hashlib.sha256(json.dumps(value,sort_keys=True,separators=(',',':'),allow_nan=False).encode()).hexdigest()

@dataclass(frozen=True)
class EquipmentSpec:
    equipment_id: int = 0
    enhance_level: int = 0

@dataclass(frozen=True)
class HeroSpec:
    hero_id: int
    level: int
    star: int
    equipment: tuple = field(default_factory=lambda: (EquipmentSpec(),)*4)

@dataclass
class DraftCase:
    case_id: str
    candidates: list
    opponent_slots: list
    battle_seed: int
    split: str
    metadata: dict = field(default_factory=dict)

    def to_dict(self): return asdict(self)

    @classmethod
    def from_dict(cls,d):
        d = dict(d)
        for key in ['candidates','opponent_slots']:
            d[key] = [HeroSpec(h['hero_id'],h['level'],h['star'],tuple(EquipmentSpec(**e) for e in h['equipment'])) for h in d[key]]
        return cls(**d)

@dataclass
class DraftState:
    case: DraftCase
    selected_slots: list = field(default_factory=lambda: [-1]*6)
    draft_step: int = 0

@dataclass
class BattleRequest:
    config: dict
    request_id: str = ''

@dataclass
class BattleResult:
    raw: dict
    cached: bool = False
    cache_key: str = ''

    @property
    def valid(self):
        return self.raw.get('completed') is True and not self.raw.get('errors') and not self.raw.get('timedOut') and self.raw.get('winTeam') in (1,2)

@dataclass
class VersionManifest:
    facts: dict
    @property
    def fingerprint(self): return digest(self.facts)

@dataclass
class EpisodeRecord:
    case_id: str
    selected_slots: list
    reward: float
    cache_key: str
    cached: bool

@dataclass
class EvaluationResult:
    rows: list
    complete: bool
    summary: dict

class BattleExecutionError(RuntimeError): pass
class InvalidDraftAction(ValueError): pass
