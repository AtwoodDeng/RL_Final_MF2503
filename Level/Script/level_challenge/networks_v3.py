"""Differentiable relation graph encoder. Node/edge indices are never identity features."""
import torch
from torch import nn

class MechanismCandidateNetwork(nn.Module):
    def __init__(self,graph,hidden=128):
        super().__init__()
        from .normalization_v3 import validate_graph_schema
        validate_graph_schema(graph)
        self.hero=nn.Embedding(13,8,padding_idx=0)
        self.kind=nn.Embedding(len(graph['nodeKinds'])+1,16,padding_idx=0)
        self.categories=nn.ModuleList([nn.Embedding(len(s['values'])+1,8,padding_idx=0) for _,s in sorted(graph['categories'].items())])
        C,F,P,G=(len(graph[k]) for k in ('categories','numericFields','edgeFields','groupFields'))
        self.node=nn.Sequential(nn.Linear(16+8*C+C+2*F,128),nn.Tanh())
        self.edge=nn.Embedding(len(graph['edgeKinds'])+1,16,padding_idx=0)
        self.messages=nn.ModuleList([nn.Sequential(nn.Linear(128+16+P,128),nn.Tanh()) for _ in range(graph['layers'])])
        self.updates=nn.ModuleList([nn.Sequential(nn.Linear(256,128),nn.Tanh()) for _ in range(graph['layers'])])
        self.member=nn.Sequential(nn.Linear(128+G,128),nn.Tanh())
        self.attention=nn.Linear(128,1)
        fields=sorted(graph['groupFields'])
        self.root_count_index=fields.index('rootInstanceCount') if 'rootInstanceCount' in fields else None
        self.pool=nn.Sequential(nn.Linear(130 if self.root_count_index is not None else 129,128),nn.Tanh())
        self.context=nn.Sequential(nn.Linear(1455,hidden),nn.Tanh())
        self.card=nn.Sequential(nn.Linear(172,hidden),nn.Tanh())
        self.score=nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))
        self.value=nn.Sequential(nn.Linear(hidden*2,hidden),nn.Tanh(),nn.Linear(hidden,1))

    @staticmethod
    def gather(x,indices):return torch.gather(x,1,indices.long()[...,None].expand(-1,-1,x.shape[-1]))

    def groups(self,obs):
        cats=[emb(obs['node_categories'][...,i].long()) for i,emb in enumerate(self.categories)]
        mask=obs['node_mask'][...,None]
        h=self.node(torch.cat([self.kind(obs['node_kind'].long()),*cats,obs['node_values'],obs['node_field_mask']],-1))*mask
        src,dst=obs['edge_index'][...,0].long(),obs['edge_index'][...,1].long()
        e=self.edge(obs['edge_kind'].long())
        for message,update in zip(self.messages,self.updates):
            m=message(torch.cat([self.gather(h,src),e,obs['edge_values']],-1))*obs['edge_mask'][...,None]
            aggregated=torch.zeros_like(h).scatter_add(1,dst[...,None].expand_as(m),m)
            h=update(torch.cat([h,aggregated],-1))*mask
        members=self.member(torch.cat([self.gather(h,obs['group_nodes']),obs['group_values']],-1))
        scores=self.attention(members).squeeze(-1)
        rows=[]
        for group in range(12):
            valid=obs['group_mask'].bool() & (obs['group_ids'].long()==group)
            count=valid.sum(1,keepdim=True).float()
            weights=torch.softmax(scores.masked_fill(~valid,-1e9),dim=1)*valid.float()
            pooled=(members*weights[...,None]).sum(1)
            statistics=[torch.log1p(count)]
            if self.root_count_index is not None:
                roots=(obs['group_values'][...,self.root_count_index]*valid.float()).sum(1,keepdim=True)
                statistics.append(torch.log1p(roots))
            rows.append(self.pool(torch.cat([pooled,*statistics],-1))*(count>0))
        return torch.stack(rows,1)

    def encoded(self,obs):
        groups=self.groups(obs)
        team=torch.cat([obs['team_base'],self.hero(obs['hero_tokens'].long()),groups[:,:6]],-1)*obs['team_base'][...,:1]
        candidates=torch.cat([obs['candidate_base'],groups[:,7:10]],-1)*obs['candidate_base'][...,:1]
        return dict(team=team,context=obs['context'],build=groups[:,6],candidates=candidates,
                    banked=groups[:,10],persistent=groups[:,11],mask=obs['mask'])

    def forward(self,obs):
        e=self.encoded(obs)
        state=self.context(torch.cat([e['team'].flatten(1),e['context'],e['build'],e['banked'],e['persistent']],-1))
        cards=self.card(e['candidates'])
        logits=self.score(torch.cat([state[:,None].expand(-1,3,-1),cards],-1)).squeeze(-1)
        mask=e['mask'][...,None]
        pooled=(cards*mask).sum(1)/mask.sum(1).clamp(min=1)
        return logits,self.value(torch.cat([state,pooled],-1))
