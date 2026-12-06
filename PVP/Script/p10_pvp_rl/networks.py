import torch
from torch import nn

class HeroEncoder(nn.Module):
    def __init__(self,n_heroes,n_equipment,config):
        super().__init__(); h=config['hero_embedding_dim']; e=config['equipment_embedding_dim']; u=config['unit_hidden_dim']
        self.hero=nn.Embedding(n_heroes,h,padding_idx=0); self.equipment=nn.Embedding(n_equipment,e,padding_idx=0)
        self.mlp=nn.Sequential(nn.Linear(h+4*e+6,u),nn.Tanh(),nn.Linear(u,u),nn.Tanh())
    def forward(self,ids,equipment,numeric):
        return self.mlp(torch.cat([self.hero(ids.long()),self.equipment(equipment.long()).flatten(-2),numeric.float()],dim=-1))

class DraftContextEncoder(nn.Module):
    def __init__(self,u,c):
        super().__init__(); self.step=nn.Embedding(7,8)
        self.mlp=nn.Sequential(nn.Linear(13*u+8,c),nn.Tanh(),nn.Linear(c,c),nn.Tanh())
    def forward(self,candidates,slots,opponent,step):
        indices=slots.long(); selected=candidates.gather(1,indices.clamp(min=0).unsqueeze(-1).expand(-1,-1,candidates.shape[-1]))
        selected=selected*(indices>=0).unsqueeze(-1)
        return self.mlp(torch.cat([candidates.mean(1),selected.flatten(1),opponent.flatten(1),self.step(step.long().flatten())],dim=-1))

class CandidateActorCritic(nn.Module):
    def __init__(self,n_heroes,n_equipment,config):
        super().__init__(); u=config['unit_hidden_dim']; c=config['context_hidden_dim']
        self.encoder=HeroEncoder(n_heroes,n_equipment,config); self.context=DraftContextEncoder(u,c)
        self.actor=nn.Sequential(nn.Linear(u+c,u),nn.Tanh(),nn.Linear(u,1))
        self.critic=nn.Linear(c,1)
    def forward(self,obs):
        def encode(prefix): return self.encoder(obs[prefix+'_hero_ids'],obs[prefix+'_equipment_ids'],obs[prefix+'_numeric'])
        candidate=encode('candidate'); opponent=encode('opponent')
        context=self.context(candidate,obs['selected_slots'],opponent,obs['draft_step'])
        logits=self.actor(torch.cat([candidate,context.unsqueeze(1).expand(-1,12,-1)],dim=-1)).squeeze(-1)
        return logits,self.critic(context)
