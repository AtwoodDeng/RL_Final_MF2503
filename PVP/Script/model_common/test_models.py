"""Pure unit tests: synthetic tensors, no research runs and no BattleLab calls."""
import sys
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
import unittest
import tempfile
import json
import numpy as np
import torch
import gymnasium as gym
from gymnasium import spaces
from sb3_contrib import MaskablePPO
from ppo_attention.networks import CandidateActorCritic
from ppo_attention.policy import CandidateMaskablePolicy
from double_dqn_v2.network import CandidateQNetwork, double_dqn_targets, choose_actions
from lineup_search.search import search_lineup
from lineup_search.network import MatchupPredictor, NeuralScorer, lineup_observations
from lineup_search.dataset import grouped_split

CONFIG = dict(hero_embedding_dim=16, equipment_embedding_dim=8, unit_hidden_dim=128, context_hidden_dim=256)


def observation(batch=2):
    return dict(candidate_hero_ids=torch.arange(1,13).expand(batch,-1),
                candidate_numeric=torch.randn(batch,12,9), opponent_hero_ids=torch.arange(1,7).expand(batch,-1),
                opponent_numeric=torch.randn(batch,6,9), selected_slots=torch.tensor([[4,1,-1,-1,-1,-1]]).expand(batch,-1),
                draft_step=torch.full((batch,1),2))


def obs_space():
    return spaces.Dict(dict(candidate_hero_ids=spaces.Box(0,12,(12,),dtype=np.int64),
                            candidate_numeric=spaces.Box(-np.inf,np.inf,(12,9),dtype=np.float32),
                            opponent_hero_ids=spaces.Box(0,12,(6,),dtype=np.int64),
                            opponent_numeric=spaces.Box(-np.inf,np.inf,(6,9),dtype=np.float32),
                            selected_slots=spaces.Box(-1,11,(6,),dtype=np.int64),
                            draft_step=spaces.Box(0,6,(1,),dtype=np.int64)))


class ModelsTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        torch.set_num_threads(1)

    def test_attention_candidate_permutation(self):
        torch.manual_seed(7)
        model = CandidateActorCritic(13,0,CONFIG).eval()
        obs = observation()
        perm = torch.tensor([5,2,8,0,11,4,1,7,6,3,10,9]); inverse = torch.argsort(perm)
        changed = {k:v.clone() for k,v in obs.items()}
        for key in ('candidate_hero_ids','candidate_numeric'):
            changed[key] = changed[key][:,perm]
        slots = changed['selected_slots']
        changed['selected_slots'] = torch.where(slots>=0,inverse[slots.clamp(min=0)],slots)
        logits,value = model(obs); reordered,new_value = model(changed)
        torch.testing.assert_close(logits[:,perm],reordered,atol=2e-6,rtol=2e-5)
        torch.testing.assert_close(value,new_value,atol=2e-6,rtol=2e-5)
        (logits.square().mean()+value.square().mean()).backward()
        self.assertTrue(all(torch.isfinite(p.grad).all() for p in model.parameters() if p.grad is not None))

    def test_masks_and_policy_roundtrip(self):
        policy = CandidateMaskablePolicy(obs_space(), spaces.Discrete(12), lambda _:3e-4, model_config=CONFIG)
        obs = observation(); mask = np.zeros((2,12),bool); mask[:,3]=True
        actions,values,logp = policy(obs,action_masks=mask)
        self.assertEqual(actions.tolist(),[3,3]); self.assertEqual(tuple(values.shape),(2,1))
        self.assertTrue(torch.isfinite(logp).all())
        with tempfile.TemporaryDirectory() as tmp:
            path=Path(tmp)/'policy.pt';policy.save(path)
            loaded=CandidateMaskablePolicy.load(path)
            torch.testing.assert_close(policy.network(obs)[0],loaded.network(obs)[0])

    def test_sb3_rollout_update_and_save_load(self):
        class TinyDraft(gym.Env):
            observation_space=obs_space()
            action_space=spaces.Discrete(12)
            def reset(self, *, seed=None, options=None):
                super().reset(seed=seed);self.step_index=0
                self.obs={k:v[0].numpy().copy() for k,v in observation(1).items()}
                self.obs['selected_slots'][:]=-1;self.obs['draft_step'][:]=0
                return self.obs,{}
            def action_masks(self):
                mask=np.zeros(12,bool);mask[self.step_index]=True
                return mask
            def step(self,action):
                if action!=self.step_index:raise AssertionError('Illegal sampled action')
                self.obs['selected_slots'][self.step_index]=int(action)
                self.step_index+=1;self.obs['draft_step'][:]=self.step_index
                return self.obs,float(self.step_index==6),self.step_index==6,False,{}
        for architecture in ('attention','mlp'):
            model=MaskablePPO(CandidateMaskablePolicy,TinyDraft(),n_steps=12,batch_size=6,n_epochs=1,
                              policy_kwargs={'model_config':dict(CONFIG,architecture=architecture)},seed=1)
            before=[p.detach().clone() for p in model.policy.network.parameters()]
            model.learn(12)
            self.assertTrue(any(not torch.equal(a,b) for a,b in zip(before,model.policy.network.parameters())))
            with tempfile.TemporaryDirectory() as tmp:
                path=Path(tmp)/'model.zip';model.save(path)
                loaded=MaskablePPO.load(path)
                obs=observation()
                torch.testing.assert_close(model.policy.network(obs)[0],loaded.policy.network(obs)[0])
            model.env.close()

    def test_empty_and_terminal_slots(self):
        model = CandidateActorCritic(13,0,CONFIG)
        obs=observation()
        for step in (0,6):
            obs['selected_slots']=torch.full((2,6),-1) if step==0 else torch.arange(6).expand(2,-1)
            obs['draft_step']=torch.full((2,1),step)
            self.assertTrue(torch.isfinite(model(obs)[0]).all())

    def test_dqn_legal_exploration_and_terminal_targets(self):
        network=CandidateQNetwork(13,0,CONFIG)
        obs={k:v.numpy() for k,v in observation().items()}
        mask=np.zeros((2,12),bool);mask[:,7]=True
        actions=choose_actions(network,obs,mask,1.,np.random.default_rng(1),'cpu')
        self.assertEqual(actions.tolist(),[7,7])
        class Fail(torch.nn.Module):
            def forward(self,obs):
                raise AssertionError('Terminal observations must not be evaluated')
        batch=dict(reward=np.array([0.,1.]),done=np.array([True,True]),next_obs=obs,
                   next_mask=np.zeros((2,12),bool),n=np.array([3,1]))
        torch.testing.assert_close(double_dqn_targets(Fail(),Fail(),batch,1.,'cpu'),torch.tensor([0.,1.]))

    def test_double_dqn_uses_online_choice_target_value(self):
        class Fixed(torch.nn.Module):
            def __init__(self, values):super().__init__();self.values=torch.tensor(values,dtype=torch.float32)
            def forward(self,obs):return self.values.expand(len(obs['draft_step']),-1)
        obs={k:v.numpy() for k,v in observation().items()}
        mask=np.zeros((2,12),bool);mask[:,:2]=True
        batch=dict(reward=np.array([0.,1.]),done=np.array([False,True]),next_obs=obs,next_mask=mask,n=np.array([2,1]))
        result=double_dqn_targets(Fixed([1,2]+[99]*10),Fixed([8,3]+[100]*10),batch,.5,'cpu')
        torch.testing.assert_close(result,torch.tensor([.75,1.]))

    def test_search_legality_budget_and_determinism(self):
        rows=[1]*6+[2]*6
        seen=[]
        def scorer(lineups):
            for lineup in lineups:
                self.assertEqual(len(set(lineup)),6)
                self.assertTrue(all(rows[x]==(1 if i<3 else 2) for i,x in enumerate(lineup)))
            seen.extend(lineups)
            return [sum(x)/60 for x in lineups]
        first=search_lineup(rows,scorer,seed=8,max_evaluations=47)
        self.assertLessEqual(first.evaluations,47);self.assertEqual(len(seen),len(set(seen)))
        self.assertEqual(first,search_lineup(rows,scorer,seed=8,max_evaluations=47))
        with self.assertRaises(ValueError):search_lineup([1]*12,scorer)
        with self.assertRaises(ValueError):search_lineup(rows,lambda xs:[float('nan')]*len(xs))

    def test_predictor_full_lineups_and_grouping(self):
        obs={k:v[0].numpy() for k,v in observation().items()}
        model=MatchupPredictor(13,CONFIG)
        probabilities=NeuralScorer(model,obs)([(0,1,2,6,7,8),(2,1,0,8,7,6)])
        self.assertEqual(len(probabilities),2);self.assertTrue(all(0<=p<=1 for p in probabilities))
        with self.assertRaises(ValueError):lineup_observations(obs,[(0,0,1,6,7,8)])
        case=dict(candidates=[1,2],opponent_slots=[3],battle_seed=1,case_id='a')
        other=dict(case,battle_seed=99,case_id='b')
        self.assertEqual(grouped_split(case),grouped_split(other))
        self.assertEqual(grouped_split(case),grouped_split(dict(other,candidates=[2,1])))

    def test_predictor_fit_and_checkpoint_on_synthetic_data(self):
        from lineup_search.train import fit
        obs={k:v[0].numpy() for k,v in observation().items()}
        rows=[(0,1,2,6,7,8),(2,1,0,8,7,6),(3,4,5,9,10,11),(5,4,3,11,10,9)]
        data=lineup_observations(obs,rows)
        with tempfile.TemporaryDirectory() as tmp:
            folder=Path(tmp)
            np.savez_compressed(folder/'dataset.npz',**data,labels=np.array([0,1,1,0],np.float32),
                                groups=np.array(['a','b','c','d']),splits=np.array(['train','train','validation','validation']),
                                requests=np.array(['r1','r2','r3','r4']))
            metadata={'reference':{'vocabulary':{'heroes':{str(i):i for i in range(1,13)}}}}
            (folder/'dataset.json').write_text(json.dumps(metadata),encoding='utf-8')
            result=fit(folder,folder/'output',epochs=1,batch_size=2)
            self.assertTrue(np.isfinite(result['validation_log_loss']))
            saved=torch.load(folder/'output/best.pt',weights_only=False)
            loaded=MatchupPredictor(saved['heroes'],saved['config'])
            loaded.load_state_dict(saved['weights'])
            self.assertEqual(len(NeuralScorer(loaded,obs)(rows)),4)
            # An altered group assignment must be rejected before any optimization.
            np.savez_compressed(folder/'dataset.npz',**data,labels=np.array([0,1,1,0],np.float32),
                                groups=np.array(['a','b','a','d']),splits=np.array(['train','train','validation','validation']),
                                requests=np.array(['r1','r2','r3','r4']))
            with self.assertRaisesRegex(ValueError,'leakage'):
                fit(folder,folder/'invalid',epochs=1)

    def test_checkpoint_retention_preserves_best_latest_milestones(self):
        from ppo_attention.checkpoint import CheckpointManager
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)/'checkpoints';manager=CheckpointManager(root)
            folders={i:root/f'update_{i:06}_123' for i in (0,1,2,3,10)}
            for folder in folders.values():folder.mkdir()
            manager._pointer('best',folders[1]);manager._pointer('latest',folders[3])
            manager.prune()
            self.assertFalse(folders[2].exists())
            self.assertTrue(all(folders[i].exists() for i in (0,1,3,10)))

    def test_historical_context_cursor_and_exhaustion(self):
        from model_common.historical import HistoricalSampler
        from p10_pvp_v2.schemas import DraftCase,HeroSpec
        case=DraftCase('train_a',[HeroSpec(i,1,0) for i in range(1,13)],
                       [HeroSpec(i,1,0) for i in range(1,7)],1,'train')
        with tempfile.TemporaryDirectory() as tmp:
            path=Path(tmp)/'contexts.jsonl'
            path.write_text(json.dumps(dict(worker=0,case=case.to_dict()))+'\n',encoding='utf-8')
            sampler=HistoricalSampler(path,0)
            self.assertEqual(sampler.sample().case_id,'train_a')
            state=sampler.get_state();sampler.sample()
            with self.assertRaisesRegex(ValueError,'exhausted'):sampler.sample()
            sampler.set_state(state)
            self.assertEqual(sampler.get_state()['position'],1)
            with self.assertRaises(ValueError):sampler.set_state(dict(state,fingerprint='changed'))


if __name__=='__main__':
    unittest.main()
