import torch
from torch import nn


class MinimalEventsNetwork(nn.Module):
    def __init__(self,space,representation,hidden=128,reference=False,state=False):
        super().__init__()
        self.embedding=representation.endswith('embedding')
        if self.embedding:self.hero=nn.Embedding(13,8,padding_idx=0)
        self.team=nn.Sequential(nn.Linear(54 if self.embedding else 78,hidden),nn.Tanh())
        self.effect=nn.Sequential(nn.Linear(space['effects'].shape[-1],64),nn.Tanh())
        # V8 routes the reference through a zero-initialised logit residual, so adding
        # the extra inputs cannot move the initial policy. Older versions keep the
        # original candidate-concatenation path byte for byte.
        self.state_input = state
        self.has_reference = reference and not state
        if self.has_reference:
            if space['skill_reference'].shape not in ((3,80),(3,154),(3,82)): raise ValueError('Reference observation width mismatch')
            self.reference = nn.Sequential(nn.Linear(space['skill_reference'].shape[-1],32),nn.Tanh())
        elif 'skill_reference' in space and not state: raise ValueError('Reference input requires explicit network version')
        self.card=nn.Sequential(nn.Linear(space['candidates'].shape[-1]+65+(32 if self.has_reference else 0),hidden),nn.Tanh())
        self.context=nn.Sequential(nn.Linear(hidden+space['context'].shape[-1]+65,hidden),nn.Tanh())
        self.score=nn.Sequential(nn.Linear(2*hidden,hidden),nn.Tanh(),nn.Linear(hidden,1))
        self.value=nn.Sequential(nn.Linear(2*hidden,hidden),nn.Tanh(),nn.Linear(hidden,1))
        # Created last so the shared layers keep their original random draws.
        self.state_branch = None
        self.reference_branch = None
        self.progress_branch = None
        if state:
            # `state=True` builds zero-initialised residual branches for whichever
            # public blocks the encoder actually supplies. At least one is required.
            if 'state_extra' not in space and 'skill_reference' not in space and 'progress_extra' not in space:
                raise ValueError('Extra-input network requires state_extra, skill_reference or progress_extra')
            if 'state_extra' in space:
                width = space['state_extra'].shape[-1] + (65 if 'persistent_effects' in space else 0)
                self.state_branch = nn.Sequential(nn.Linear(width,48),nn.Tanh(),nn.Linear(48,hidden))
                nn.init.zeros_(self.state_branch[-1].weight); nn.init.zeros_(self.state_branch[-1].bias)
            if 'skill_reference' in space:
                if space['skill_reference'].shape not in ((3,80),(3,154),(3,82)): raise ValueError('Reference observation width mismatch')
                self.reference_branch = nn.Sequential(nn.Linear(space['skill_reference'].shape[-1],32),nn.Tanh(),nn.Linear(32,1))
                nn.init.zeros_(self.reference_branch[-1].weight); nn.init.zeros_(self.reference_branch[-1].bias)
            if 'progress_extra' in space:
                # R3 potential input. Zero-initialised for the same reason as the
                # other residuals: adding it must not move the initial policy.
                self.progress_branch = nn.Sequential(
                    nn.Linear(space['progress_extra'].shape[-1], 16), nn.Tanh(), nn.Linear(16, hidden))
                nn.init.zeros_(self.progress_branch[-1].weight); nn.init.zeros_(self.progress_branch[-1].bias)

    def pool(self,effects):
        mask=effects[...,:1]
        return torch.cat([(self.effect(effects)*mask).sum(-2),mask.sum(-2)],-1)

    @staticmethod
    def present(prior):
        """All-missing references must not contribute the learned branch bias."""
        if prior.shape[-1]==82:
            valid=prior[...,:72].reshape(*prior.shape[:-1],18,4)[...,2:]
            return valid.flatten(-2).amax(-1,keepdim=True)
        metric_end=144 if prior.shape[-1]==154 else 72
        return prior[...,3:metric_end:6].amax(-1,keepdim=True)

    def forward(self,obs):
        team=torch.cat([self.hero(obs['hero_tokens'].long()),obs['attribute_levels'].float()],-1) if self.embedding else obs['team'].float()
        state=self.context(torch.cat([self.team(team.flatten(1)),obs['context'],self.pool(obs['banked'])],-1))
        if self.state_branch is not None:
            blocks=[obs['state_extra']]
            if 'persistent_effects' in obs: blocks.append(self.pool(obs['persistent_effects']))
            state=state+self.state_branch(torch.cat(blocks,-1))
        if self.progress_branch is not None:
            # Contributes exactly 0.0 until training moves it, so the 0-step
            # policy is bit-identical to the base network.
            state=state+self.progress_branch(obs['progress_extra'].float())
        parts=[obs['candidates'],self.pool(obs['effects'])]
        if self.has_reference:
            prior=obs['skill_reference']
            # All-missing references must not contribute the learned branch bias.
            parts.append(self.reference(prior)*self.present(prior))
        cards=self.card(torch.cat(parts,-1))
        logits=self.score(torch.cat([state[:,None].expand(-1,3,-1),cards],-1)).squeeze(-1)
        if self.reference_branch is not None:
            prior=obs['skill_reference']
            logits=logits+self.reference_branch(prior).squeeze(-1)*self.present(prior).squeeze(-1)
        mask=obs['mask'][...,None];pooled=(cards*mask).sum(1)/mask.sum(1).clamp(min=1)
        return logits,self.value(torch.cat([state,pooled],-1))
