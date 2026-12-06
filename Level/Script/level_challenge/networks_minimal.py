import torch
from torch import nn

class MinimalCandidateNetwork(nn.Module):
    def __init__(self, representation, hidden=128):
        super().__init__()
        self.embedding = representation == 'minimal_embedding'
        if self.embedding: self.hero=nn.Embedding(13,8,padding_idx=0)
        self.context=nn.Sequential(nn.Linear(54 if self.embedding else 78,hidden),nn.Tanh())
        self.card=nn.Sequential(nn.Linear(36,hidden),nn.Tanh())
        self.score=nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))
        self.value=nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))

    def forward(self, obs):
        team=torch.cat([self.hero(obs['hero_tokens'].long()),obs['attribute_levels'].float()],-1) if self.embedding else obs['team'].float()
        state=self.context(team.flatten(1))
        cards=self.card(obs['candidates'].float())
        logits=self.score(torch.cat([state[:,None].expand(-1,3,-1),cards],-1)).squeeze(-1)
        mask=obs['mask'][...,None]
        pooled=(cards*mask).sum(1)/mask.sum(1).clamp(min=1)
        return logits,self.value(torch.cat([state,pooled],-1))
