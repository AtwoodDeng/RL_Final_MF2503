"""A and B1 score identical public semantic candidates; only three categorical representations differ."""
import numpy as np
import torch
from torch import nn

class StructuredNetwork(nn.Module):
    def __init__(self, spaces, hidden=128):
        super().__init__()
        self.embedding = "hero_tokens" in spaces
        self.kmax = spaces["mask"].shape[0]
        hero_extra, effect_extra = 0,0
        if self.embedding:
            self.hero = nn.Embedding(int(spaces["hero_tokens"].high.max())+1,8,padding_idx=0)
            self.property = nn.Embedding(int(spaces["effect_property"].high.max())+1,8,padding_idx=0)
            self.operation = nn.Embedding(int(spaces["effect_operation"].high.max())+1,4,padding_idx=0)
            hero_extra,effect_extra = 8,12
        team_size = spaces["team"].shape[0]*(spaces["team"].shape[1]+hero_extra)
        effect_size = spaces["effects"].shape[-1]+effect_extra
        state_size = team_size+spaces["context"].shape[0]+spaces["history"].shape[0]+sum(spaces[k].shape[0]*effect_size for k in ("banked","persistent"))
        card_size = spaces["candidates"].shape[-1]+spaces["effects"].shape[1]*effect_size
        self.context = nn.Sequential(nn.Linear(state_size,hidden),nn.Tanh())
        self.card = nn.Sequential(nn.Linear(card_size,hidden),nn.Tanh())
        self.score = nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))
        self.value = nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))

    def effects(self,obs,key,prefix):
        x=obs[key].float()
        if self.embedding:
            x=torch.cat([x,self.property(obs[prefix+"_property"].long()),self.operation(obs[prefix+"_operation"].long())],dim=-1)
        return x*obs[key][...,0:1]

    def forward(self,obs):
        team=obs["team"].float()
        if self.embedding: team=torch.cat([team,self.hero(obs["hero_tokens"].long())],dim=-1)
        team=team*obs["team"][...,0:1]
        state=self.context(torch.cat([team.flatten(1),obs["context"],obs["history"],self.effects(obs,"banked","banked").flatten(1),
                                      self.effects(obs,"persistent","persistent").flatten(1)],dim=-1))
        cards=self.card(torch.cat([obs["candidates"],self.effects(obs,"effects","effect").flatten(2)],dim=-1))
        logits=self.score(torch.cat([state[:,None].expand(-1,self.kmax,-1),cards],dim=-1)).squeeze(-1)
        mask=obs["mask"][...,None]
        pooled=(cards*mask).sum(1)/mask.sum(1).clamp(min=1)
        return logits,self.value(torch.cat([state,pooled],dim=-1))
