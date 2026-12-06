import numpy as np
import torch
from torch import nn
from p10_pvp_v2.networks import HeroEncoder


class MatchupPredictor(nn.Module):
    def __init__(self, heroes, config):
        super().__init__()
        u = config['unit_hidden_dim']
        self.encoder = HeroEncoder(heroes, 0, config)
        self.head = nn.Sequential(nn.Linear(12*u, 256), nn.Tanh(), nn.Linear(256, 1))

    def forward(self, obs):
        own = self.encoder(obs['own_hero_ids'], obs['own_numeric'])
        opponent = self.encoder(obs['opponent_hero_ids'], obs['opponent_numeric'])
        return self.head(torch.cat((own.flatten(1), opponent.flatten(1)), -1)).squeeze(-1)


def lineup_observations(obs, lineups):
    slots = np.asarray(lineups, dtype=np.int64)
    if slots.ndim != 2 or slots.shape[1] != 6 or np.any((slots < 0) | (slots >= 12)):
        raise ValueError('Expected full six-slot lineups with candidate indices 0..11')
    if any(len(set(row)) != 6 for row in slots.tolist()):
        raise ValueError('Repeated heroes are not allowed')
    return {'own_hero_ids': np.asarray(obs['candidate_hero_ids'])[slots],
            'own_numeric': np.asarray(obs['candidate_numeric'])[slots],
            'opponent_hero_ids': np.repeat(np.asarray(obs['opponent_hero_ids'])[None], len(slots), axis=0),
            'opponent_numeric': np.repeat(np.asarray(obs['opponent_numeric'])[None], len(slots), axis=0)}


class NeuralScorer:
    def __init__(self, model, obs, device='cpu', batch_size=256):
        self.model, self.obs, self.device, self.batch_size = model, obs, device, batch_size

    @torch.no_grad()
    def __call__(self, lineups):
        self.model.eval()
        scores = []
        for start in range(0, len(lineups), self.batch_size):
            obs = lineup_observations(self.obs, lineups[start:start+self.batch_size])
            scores.extend(self.model({k: torch.as_tensor(v, device=self.device) for k,v in obs.items()}).sigmoid().cpu().tolist())
        return scores
