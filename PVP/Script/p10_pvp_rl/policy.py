from dataclasses import asdict
from sb3_contrib.common.maskable.policies import MaskableActorCriticPolicy
from .config import ModelConfig
from .networks import CandidateActorCritic

class CandidateMaskablePolicy(MaskableActorCriticPolicy):
    def __init__(self,*args,model_config=None,**kwargs):
        self.model_config=model_config or asdict(ModelConfig())
        super().__init__(*args,**kwargs)
    def _build(self,lr_schedule):
        space=self.observation_space.spaces
        self.network=CandidateActorCritic(int(space['candidate_hero_ids'].high.max())+1,
                                         int(space['candidate_equipment_ids'].high.max())+1,self.model_config)
        self.optimizer=self.optimizer_class(self.parameters(),lr=lr_schedule(1),**self.optimizer_kwargs)
    def _distribution(self,logits,mask):
        distribution=self.action_dist.proba_distribution(action_logits=logits)
        if mask is not None: distribution.apply_masking(mask)
        return distribution
    def forward(self,obs,deterministic=False,action_masks=None):
        logits,values=self.network(obs); dist=self._distribution(logits,action_masks)
        actions=dist.get_actions(deterministic=deterministic)
        return actions,values,dist.log_prob(actions)
    def evaluate_actions(self,obs,actions,action_masks=None):
        logits,values=self.network(obs); dist=self._distribution(logits,action_masks)
        return values,dist.log_prob(actions),dist.entropy()
    def get_distribution(self,obs,action_masks=None): return self._distribution(self.network(obs)[0],action_masks)
    def predict_values(self,obs): return self.network(obs)[1]
    def _get_constructor_parameters(self):
        d=super()._get_constructor_parameters(); d['model_config']=self.model_config; return d
