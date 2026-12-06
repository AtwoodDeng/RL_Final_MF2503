import torch
from torch import nn
from sb3_contrib.common.maskable.policies import MaskableActorCriticPolicy

class CandidateNetwork(nn.Module):
    def __init__(self, space, hidden=128):
        super().__init__()
        context_dim = space["team"].shape[0]*space["team"].shape[1] + space["context"].shape[0]
        self.context = nn.Sequential(nn.Linear(context_dim, hidden), nn.Tanh())
        self.candidate = nn.Sequential(nn.Linear(space["candidates"].shape[1], hidden), nn.Tanh())
        self.score = nn.Sequential(nn.Linear(hidden*2, hidden), nn.Tanh(), nn.Linear(hidden, 1))
        self.value = nn.Sequential(nn.Linear(hidden*2, hidden), nn.Tanh(), nn.Linear(hidden, 1))

    def forward(self, obs):
        context = self.context(torch.cat([obs["team"].flatten(1), obs["context"]], dim=1))
        candidates = self.candidate(obs["candidates"])
        repeated = context.unsqueeze(1).expand(-1, candidates.shape[1], -1)
        logits = self.score(torch.cat([repeated, candidates], dim=-1)).squeeze(-1)
        mask = obs["mask"].unsqueeze(-1)
        pooled = (candidates*mask).sum(1)/mask.sum(1).clamp(min=1)
        return logits, self.value(torch.cat([context, pooled], dim=1))

class CandidatePolicy(MaskableActorCriticPolicy):
    def __init__(self, *args, network_version=None, representation=None, graph_config=None, **kwargs):
        self.network_version=network_version
        self.representation=representation
        self.graph_config=graph_config
        super().__init__(*args,**kwargs)

    def _get_constructor_parameters(self):
        data=super()._get_constructor_parameters()
        data.update(network_version=self.network_version,representation=self.representation,graph_config=self.graph_config)
        return data

    def _build(self, lr_schedule):
        if self.network_version in ('minimal_events_state_candidate_v8', 'minimal_events_state_candidate_v9', 'minimal_events_extra_candidate_v10', 'minimal_events_extra_candidate_v11', 'minimal_events_progress_candidate_v12'):
            from .networks_minimal_events import MinimalEventsNetwork
            from .schema_minimal_events import REPRESENTATIONS
            if self.representation not in REPRESENTATIONS: raise ValueError('Invalid V4 representation')
            if ('state_extra' not in self.observation_space.spaces
                    and 'skill_reference' not in self.observation_space.spaces
                    and 'progress_extra' not in self.observation_space.spaces):
                raise ValueError('Explicit extra-input network requires a public input block')
            self.network=MinimalEventsNetwork(self.observation_space.spaces,self.representation,state=True)
        elif self.network_version in ('minimal_events_candidate_v4', 'minimal_events_reference_candidate_v5', 'minimal_events_reference_candidate_v6', 'minimal_events_database_candidate_v7', 'minimal_events_gain_candidate_v9'):
            from .networks_minimal_events import MinimalEventsNetwork
            from .schema_minimal_events import REPRESENTATIONS
            if self.representation not in REPRESENTATIONS: raise ValueError('Invalid V4 representation')
            if self.network_version != 'minimal_events_candidate_v4':
                width = 82 if self.network_version == 'minimal_events_gain_candidate_v9' else 154 if self.network_version == 'minimal_events_database_candidate_v7' else 80
                if self.observation_space.spaces['skill_reference'].shape != (3,width):
                    raise ValueError('Reference network version/width mismatch')
            self.network=MinimalEventsNetwork(self.observation_space.spaces,self.representation,
                reference=self.network_version in ('minimal_events_reference_candidate_v5', 'minimal_events_reference_candidate_v6', 'minimal_events_database_candidate_v7', 'minimal_events_gain_candidate_v9'))
        elif self.network_version == 'minimal_candidate_v3':
            from .networks_minimal import MinimalCandidateNetwork
            if self.representation not in ('minimal_onehot','minimal_embedding'): raise ValueError('Invalid minimal network representation')
            self.network=MinimalCandidateNetwork(self.representation)
        elif self.network_version in ('mechanism_candidate_v3', 'mechanism_candidate_v3_instances'):
            from .networks_v3 import MechanismCandidateNetwork
            if self.representation != 'wide_mechanism': raise ValueError('Invalid mechanism representation')
            instances='rootInstanceCount' in self.graph_config['groupFields']
            if instances != (self.network_version == 'mechanism_candidate_v3_instances'):
                raise ValueError('Mechanism network version/group fields mismatch')
            self.network=MechanismCandidateNetwork(self.graph_config)
        elif self.network_version is not None:
            raise ValueError('Unknown explicit network version')
        elif 'attribute_levels' in self.observation_space.spaces or 'node_kind' in self.observation_space.spaces or 'context' not in self.observation_space.spaces or ('effects' in self.observation_space.spaces and 'history' not in self.observation_space.spaces):
            raise ValueError('V3 requires explicit network selection')
        elif "effects" in self.observation_space.spaces:
            from .networks_v2 import StructuredNetwork
            self.network = StructuredNetwork(self.observation_space.spaces)
        else:
            self.network = CandidateNetwork(self.observation_space.spaces)
        self.optimizer = self.optimizer_class(self.parameters(), lr=lr_schedule(1), **self.optimizer_kwargs)
    def _masks(self, obs, masks):
        if self.network_version is None: return masks
        intrinsic=obs['mask'].bool()
        if not intrinsic.any(-1).all(): raise ValueError('No legal action in nonterminal state')
        if masks is not None:
            external=torch.as_tensor(masks,device=intrinsic.device,dtype=torch.bool).reshape(intrinsic.shape)
            if not torch.equal(external,intrinsic): raise ValueError('External action mask mismatch')
        return intrinsic
    def _distribution(self, logits, masks):
        distribution = self.action_dist.proba_distribution(action_logits=logits)
        if masks is not None:
            distribution.apply_masking(masks)
        return distribution
    def forward(self, obs, deterministic=False, action_masks=None):
        logits, values = self.network(obs)
        distribution = self._distribution(logits, self._masks(obs, action_masks))
        actions = distribution.get_actions(deterministic=deterministic)
        return actions, values, distribution.log_prob(actions)
    def evaluate_actions(self, obs, actions, action_masks=None):
        logits, values = self.network(obs)
        distribution = self._distribution(logits, self._masks(obs, action_masks))
        return values, distribution.log_prob(actions), distribution.entropy()
    def get_distribution(self, obs, action_masks=None):
        return self._distribution(self.network(obs)[0], self._masks(obs, action_masks))
    def predict_values(self, obs):
        return self.network(obs)[1]
