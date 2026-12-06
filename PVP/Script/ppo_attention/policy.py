from p10_pvp_v2.policy import CandidateMaskablePolicy as BasePolicy
from .networks import CandidateActorCritic


class CandidateMaskablePolicy(BasePolicy):
    def _build(self, lr_schedule):
        space = self.observation_space.spaces
        network_type = CandidateActorCritic
        if self.model_config.get('architecture', 'attention') == 'mlp':
            from p10_pvp_v2.networks import CandidateActorCritic as network_type
        self.network = network_type(int(space['candidate_hero_ids'].high.max())+1, 0, self.model_config)
        self.optimizer = self.optimizer_class(self.parameters(), lr=lr_schedule(1), **self.optimizer_kwargs)
