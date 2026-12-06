import torch
from torch import nn
from p10_pvp_v2.networks import HeroEncoder, DraftContextEncoder
from p10_pvp_dqn.network import tensors, masked_argmax, choose_actions, DqnPolicy, double_dqn_targets


class CandidateQNetwork(nn.Module):
    def __init__(self, heroes, equipment, config):
        super().__init__()
        u, c = config['unit_hidden_dim'], config['context_hidden_dim']
        self.encoder = HeroEncoder(heroes, 0, config)
        self.context = DraftContextEncoder(u, c)
        self.head = nn.Sequential(nn.Linear(u+c, u), nn.Tanh(), nn.Linear(u, 1))

    def forward(self, obs):
        def encode(prefix):
            return self.encoder(obs[prefix+'_hero_ids'], obs[prefix+'_numeric'])
        candidates = encode('candidate')
        context = self.context(candidates, obs['selected_slots'], encode('opponent'), obs['draft_step'])
        return self.head(torch.cat((candidates, context[:, None].expand(-1, 12, -1)), -1)).squeeze(-1)
