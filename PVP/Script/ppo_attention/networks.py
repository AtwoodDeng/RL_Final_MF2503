import torch
from torch import nn
from p10_pvp_v2.networks import HeroEncoder


class CandidateActorCritic(nn.Module):
    """Candidate permutation equivariant, while preserving battlefield slots."""
    def __init__(self, n_heroes, n_equipment, config):
        super().__init__()
        u = config['unit_hidden_dim']
        if u % 4:
            raise ValueError('unit_hidden_dim must be divisible by four attention heads')
        self.encoder = HeroEncoder(n_heroes, 0, config)
        self.side = nn.Embedding(2, u)
        self.slot = nn.Embedding(7, u)
        self.step = nn.Embedding(7, u)
        layer = nn.TransformerEncoderLayer(u, 4, 2*u, dropout=0., activation='gelu',
                                            batch_first=True, norm_first=True)
        self.attention = nn.TransformerEncoder(layer, 2, norm=nn.LayerNorm(u), enable_nested_tensor=False)
        self.actor = nn.Sequential(nn.Linear(3*u, u), nn.Tanh(), nn.Linear(u, 1))
        self.critic = nn.Linear(2*u, 1)

    def forward(self, obs):
        def encode(prefix):
            return self.encoder(obs[prefix+'_hero_ids'], obs[prefix+'_numeric'])
        candidates, opponents = encode('candidate'), encode('opponent')
        batch, count, _ = candidates.shape
        if count != 12 or opponents.shape[1] != 6:
            raise ValueError('Expected 12 candidates and 6 opponents')
        selected = obs['selected_slots'].long()
        # Compare indices rather than scatter: empty (-1) slots never overwrite candidate zero.
        matches = selected[:, :, None] == torch.arange(12, device=candidates.device)[None, None, :]
        roles = (matches.long() * torch.arange(1, 7, device=candidates.device)[None, :, None]).sum(1)
        candidates = candidates + self.side.weight[0] + self.slot(roles)
        opponents = opponents + self.side.weight[1] + self.slot(torch.arange(1, 7, device=candidates.device))
        tokens = torch.cat((candidates, opponents), dim=1)
        tokens = self.attention(tokens + self.step(obs['draft_step'].long().reshape(batch))[:, None])
        context = torch.cat((tokens[:, :12].mean(1), tokens[:, 12:].mean(1)), -1)
        logits = self.actor(torch.cat((tokens[:, :12], context[:, None].expand(-1, 12, -1)), -1)).squeeze(-1)
        return logits, self.critic(context)
