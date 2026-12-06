"""Optional exact-context replay for controlled historical model comparisons."""
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
from p10_pvp_v2.config import TrainingConfig as BaseConfig
from p10_pvp_v2.cases import CaseDataset, AccountCaseSampler, FixedCaseSampler
from p10_pvp_v2.schemas import DraftCase


@dataclass
class TrainingConfig(BaseConfig):
    historical_contexts: str = ''
    fixed_cases_path: str = ''
    projection_path: str = ''
    catalog_path: str = ''


def dataset_for(cfg, catalog):
    if getattr(cfg, 'fixed_cases_path', ''):
        return CaseDataset.load(cfg.fixed_cases_path)
    return CaseDataset.generate(cfg, catalog)


class HistoricalSampler:
    def __init__(self, path, worker):
        data = Path(path).read_bytes()
        self.fingerprint = hashlib.sha256(data).hexdigest()
        self.worker = worker
        self.cases = [DraftCase.from_dict(row['case']) for row in
                      (json.loads(line) for line in data.splitlines()) if row['worker'] == worker]
        if not self.cases:
            raise ValueError('Historical context sequence has no cases for worker')
        self.position = 0

    def sample(self):
        # VecEnv eagerly resets after the last terminal step. One sentinel reset is harmless;
        # a second attempt signals that the requested training budget exceeded the corpus.
        if self.position > len(self.cases):
            raise ValueError('Historical training context budget exhausted')
        case = self.cases[min(self.position, len(self.cases)-1)]
        self.position += 1
        return case

    def get_state(self):
        return dict(version='historical_contexts_v1', fingerprint=self.fingerprint,
                    worker=self.worker, position=self.position)

    def set_state(self, state):
        if (state['version'] != 'historical_contexts_v1' or state['fingerprint'] != self.fingerprint
                or state['worker'] != self.worker or not 0 <= state['position'] <= len(self.cases)+1):
            raise ValueError('Historical sampler checkpoint mismatch')
        self.position = state['position']


def sampler_for(cfg, catalog, cases, worker):
    training = cases and all(case.split == 'train' for case in cases)
    if training and getattr(cfg, 'historical_contexts', ''):
        return HistoricalSampler(cfg.historical_contexts, worker)
    if training and cfg.sampling_mode == 'food_account':
        return AccountCaseSampler(catalog, cfg.account, cfg.seed+worker, 'train')
    return FixedCaseSampler(cases, cfg.seed+worker)


def historical_hash(cfg):
    path = getattr(cfg, 'historical_contexts', '')
    return hashlib.sha256(Path(path).read_bytes()).hexdigest() if path else None
