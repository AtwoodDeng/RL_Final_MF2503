"""Level Q-network: a candidate scorer whose head width selects the algorithm.

Structure mirrors the PPO network layer for layer so that an algorithm
comparison is not silently a capacity comparison. It is re-implemented here
rather than imported: this package must not depend on the PPO network module.

``K = 1``  -> scalar Q per candidate (Double DQN)
``K = N``  -> N quantile values per candidate (QR-DQN)
"""
import torch
from torch import nn

from .config import MAX_CANDIDATES

BASE_VERSION = 'level_q_v4_base_v1'
PROGRESS_VERSION = 'level_q_v4_progress_v1'


def network_version(space):
    blocks = getattr(space, 'spaces', space)
    if 'progress_extra' not in blocks:
        return BASE_VERSION
    if blocks['progress_extra'].shape != (2,):
        raise ValueError('progress_extra must have shape (2,)')
    return PROGRESS_VERSION


class LevelQNetwork(nn.Module):
    def __init__(self, space, representation, quantiles=1, hidden=128):
        super().__init__()
        if quantiles < 1:
            raise ValueError('quantiles must be >= 1')
        self.quantiles = quantiles
        self.embedding = representation.endswith('embedding')
        self.candidate_count = MAX_CANDIDATES

        if self.embedding:
            self.hero = nn.Embedding(13, 8, padding_idx=0)
            team_width = 6 * 8 + 6                       # hero tokens + attribute levels
        else:
            self.hero = None
            team_width = 6 * 13                          # one-hot + level

        effect_width = int(space['effects'].shape[-1])
        candidate_width = int(space['candidates'].shape[-1])
        context_width = int(space['context'].shape[-1])
        # Pooled effect rows produce `64 + 1` values; the +1 is the presence count.
        self.pool_width = 65

        self.team = nn.Sequential(nn.Linear(team_width, hidden), nn.Tanh())
        self.effect = nn.Sequential(nn.Linear(effect_width, 64), nn.Tanh())
        self.card = nn.Sequential(
            nn.Linear(candidate_width + self.pool_width, hidden), nn.Tanh())
        self.context = nn.Sequential(
            nn.Linear(hidden + context_width + self.pool_width, hidden), nn.Tanh())
        # score head: chooses/values a candidate. Width is the only algo difference.
        self.score = nn.Sequential(nn.Linear(2 * hidden, hidden), nn.Tanh(),
                                   nn.Linear(hidden, quantiles))
        self.progress = None
        if network_version(space) == PROGRESS_VERSION:
            # Append after the original layers to preserve same-seed weights.
            self.progress = nn.Sequential(nn.Linear(2, 16), nn.Tanh(), nn.Linear(16, hidden))
            nn.init.zeros_(self.progress[-1].weight)
            nn.init.zeros_(self.progress[-1].bias)

    # ------------------------------------------------------------------ shapes
    def _team_vector(self, obs):
        if self.embedding:
            return torch.cat([self.hero(obs['hero_tokens'].long()),
                              obs['attribute_levels'].float()], dim=-1)
        return obs['team'].float()

    def _pool(self, effects):
        mask = effects[..., :1]
        pooled = (self.effect(effects) * mask).sum(dim=-2)
        return torch.cat([pooled, mask.sum(dim=-2)], dim=-1)

    def forward(self, obs):
        """Return ``(B, 3, K)`` candidate values. No masking is applied here."""
        banked = self._pool(obs['banked'])
        state = self.context(torch.cat(
            [self.team(self._team_vector(obs).flatten(1)), obs['context'], banked], dim=-1))
        if self.progress is not None:
            state = state + self.progress(obs['progress_extra'].float())
        parts = [obs['candidates'].float(), self._pool(obs['effects'])]
        cards = self.card(torch.cat(parts, dim=-1))
        expanded = state.unsqueeze(1).expand(-1, cards.shape[1], -1)
        return self.score(torch.cat([expanded, cards], dim=-1))

    # ------------------------------------------------------------- convenience
    def scalar_values(self, obs):
        """``(B, 3)`` value estimate: Q for DQN, mean quantile for QR-DQN."""
        return self.forward(obs).mean(dim=-1)


def build(space, representation, algo, quantiles=32, hidden=128):
    if algo == 'double_dqn':
        return LevelQNetwork(space, representation, quantiles=1, hidden=hidden)
    if algo == 'qr_dqn':
        return LevelQNetwork(space, representation, quantiles=quantiles, hidden=hidden)
    raise ValueError(f'Unknown algo: {algo}')
