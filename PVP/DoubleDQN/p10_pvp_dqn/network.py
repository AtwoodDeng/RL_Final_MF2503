import numpy as np
import torch
from torch import nn
from p10_pvp_rl.networks import HeroEncoder, DraftContextEncoder


def tensors(observations, device):
    return {key: torch.as_tensor(value, device=device) for key, value in observations.items()}


class CandidateQNetwork(nn.Module):
    def __init__(self, heroes, equipment, config):
        super().__init__()
        unit, context = config['unit_hidden_dim'], config['context_hidden_dim']
        self.encoder = HeroEncoder(heroes, equipment, config)
        self.context = DraftContextEncoder(unit, context)
        self.head = nn.Sequential(nn.Linear(unit + context, unit), nn.Tanh(), nn.Linear(unit, 1))

    def forward(self, obs):
        def encode(prefix):
            return self.encoder(obs[prefix + '_hero_ids'], obs[prefix + '_equipment_ids'], obs[prefix + '_numeric'])
        candidates = encode('candidate')
        context = self.context(candidates, obs['selected_slots'], encode('opponent'), obs['draft_step'])
        return self.head(torch.cat([candidates, context[:, None].expand(-1, candidates.shape[1], -1)], -1)).squeeze(-1)


def masked_argmax(q, mask):
    mask = mask.bool()
    if mask.shape != q.shape or not mask.any(dim=1).all():
        raise ValueError('Every nonterminal state needs legal actions')
    if not torch.isfinite(q).all():
        raise FloatingPointError('Nonfinite Q values')
    return q.masked_fill(~mask, -torch.inf).argmax(dim=1)


@torch.no_grad()
def choose_actions(network, obs, masks, epsilon, rng, device):
    q = network(tensors(obs, device))
    actions = masked_argmax(q, torch.as_tensor(masks, device=device)).cpu().numpy()
    for i, mask in enumerate(masks):
        if rng.random() < epsilon:
            actions[i] = rng.choice(np.flatnonzero(mask))
    return actions


class DqnPolicy:
    def __init__(self, network, device):
        self.network, self.device = network, device

    @torch.no_grad()
    def select_action(self, obs, mask, case=None, state=None):
        batch = {k: np.expand_dims(v, 0) for k, v in obs.items()}
        q = self.network(tensors(batch, self.device))
        return int(masked_argmax(q, torch.as_tensor(mask[None], device=self.device)).item())


@torch.no_grad()
def double_dqn_targets(online, target, batch, gamma, device):
    rewards = torch.as_tensor(batch['reward'], dtype=torch.float32, device=device)
    done = torch.as_tensor(batch['done'], dtype=torch.bool, device=device)
    result = rewards.clone()
    live = ~done
    # Do not evaluate terminal observations or their all-false masks.
    if live.any():
        obs = {k: v[live] for k, v in tensors(batch['next_obs'], device).items()}
        masks = torch.as_tensor(batch['next_mask'], device=device)[live]
        actions = masked_argmax(online(obs), masks)
        next_q = target(obs).gather(1, actions[:, None]).squeeze(1)
        n = torch.as_tensor(batch['n'], device=device)[live]
        result[live] += gamma ** n * next_q
    return result

