import json
from dataclasses import asdict
from pathlib import Path
import gymnasium as gym
from .schemas import DraftCase,DraftState,BattleRequest,EpisodeRecord,digest
from .rewards import TerminalReward

class PvpDraftEnv(gym.Env):
    metadata={}; render_mode=None
    def __init__(self,sampler,encoder,rules,builder,service,trajectory_path=None):
        self.sampler=sampler; self.encoder=encoder; self.rules=rules; self.builder=builder; self.service=service
        self.observation_space=encoder.observation_space(); self.action_space=gym.spaces.Discrete(12)
        self.state=None; self.trajectory_path=trajectory_path; self.policy_version=0
        self._recorded_cases=set()
        for c in sampler.cases: rules.validate_case(c)
    def reset(self,*,seed=None,options=None):
        super().reset(seed=seed)
        if seed is not None: self.sampler.rng=self.np_random
        case=options['case'] if options and 'case' in options else self.sampler.sample()
        self.rules.validate_case(case); self.state=DraftState(case)
        return self.encoder.encode(self.state), {'case_id':case.case_id}
    def step(self,action):
        self.rules.apply(self.state,action)
        info={}; reward=0.; done=self.state.draft_step==6
        if done:
            result=self.service.simulate(BattleRequest(self.builder.build(self.state.case,self.state.selected_slots)))
            reward=TerminalReward.compute(result)
            info={'case_id':self.state.case.case_id,'battle_key':result.cache_key,'cached':result.cached,
                  'episode':{'r':reward,'l':6},'battle':result.raw}
            if self.trajectory_path:
                p=Path(self.trajectory_path); p.parent.mkdir(parents=True,exist_ok=True)
                record=asdict(EpisodeRecord(self.state.case.case_id,list(self.state.selected_slots),reward,result.cache_key,result.cached))
                # Store repeated inputs once; keep final outcomes in the episode stream.
                # A content key also distinguishes dynamic accounts sharing a case_id.
                case=self.state.case.to_dict(); case_key=digest(case)
                if case_key not in self._recorded_cases:
                    case_path=p.parent.parent/'trajectory_cases'/p.name
                    case_path.parent.mkdir(parents=True,exist_ok=True)
                    with case_path.open('a',encoding='utf-8') as f:
                        f.write(json.dumps({'case_key':case_key,'case':case},separators=(',',':'))+'\n')
                    self._recorded_cases.add(case_key)
                record.update(policy_version=self.policy_version,case_key=case_key,battle_result=result.raw)
                with p.open('a',encoding='utf-8') as f:f.write(json.dumps(record,separators=(',',':'))+'\n')
        return self.encoder.encode(self.state),reward,done,False,info
    def action_masks(self): return self.rules.action_mask(self.state)
    def get_state(self):
        return {'sampler':self.sampler.get_state(),'case_id':self.state.case.case_id,'case':self.state.case.to_dict(),'selected_slots':list(self.state.selected_slots),
                'draft_step':self.state.draft_step,'policy_version':self.policy_version,
                'calls':self.service.calls,'hits':self.service.hits,'errors':self.service.errors}
    def set_state(self,d):
        self.sampler.set_state(d['sampler'])
        case=DraftCase.from_dict(d['case']) if 'case' in d else next(c for c in self.sampler.cases if c.case_id==d['case_id'])
        self.rules.validate_case(case)
        self.state=DraftState(case,list(d['selected_slots']),d['draft_step']); self.policy_version=d.get('policy_version',0)
        self.service.calls=d.get('calls',0); self.service.hits=d.get('hits',0); self.service.errors=d.get('errors',0)
        return self.encoder.encode(self.state)
    def close(self): self.service.close()
