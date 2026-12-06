import hashlib
import importlib.metadata
import json
import random
import time
from dataclasses import asdict
from datetime import datetime
from pathlib import Path
import numpy as np
import torch
from sb3_contrib import MaskablePPO
from stable_baselines3.common.logger import configure
from .config import REPO,OUT,resolve
from .schemas import digest,BattleExecutionError
from .catalog import BattleCatalog,FeatureVocabulary
from .cases import CaseDataset
from .rules import DraftRules
from .policy import CandidateMaskablePolicy
from .vector_env import PvpVecEnvFactory,make_env
from .callbacks import WallClockBudget,TrainingLifecycleCallback
from .checkpoint import CheckpointManager
from .metrics import MetricsWriter
from .evaluation import PairedEvaluator,BestModelSelector
from .baselines import RandomLegalPolicy,FixedTemplatePolicy,LearnedPolicyAdapter
from .plotting import TrainingPlotter
from model_common.baselines import MainRosterPolicy

def prepare(cfg):
    cfg.validate(); catalog=BattleCatalog.export(cfg); vocab=FeatureVocabulary.fit(catalog)
    from model_common.historical import dataset_for, historical_hash
    dataset=dataset_for(cfg,catalog)
    rules=DraftRules(catalog)
    for c in dataset.cases: rules.validate_case(c)
    def hashes(paths): return {p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(paths)}
    from model_common.records import source_hashes
    manifest={'architecture':cfg.model.architecture+'_v1', 'source':source_hashes(OUT), 'obs':'harness_entry_stats_pca8_v2','action':'fixed_slots_v1','reward':'binary_win_v1','sort':'front_mid_index_v1',
              'catalog':digest(catalog.data),'vocabulary':digest(vocab.to_dict()),
              'data':hashes(Path(cfg.battle.snapshot).glob('*.bytes')),
              'binaries':hashes(resolve(cfg.battle.harness).parent.glob('*.dll')),
              'layout':hashlib.sha256(resolve(cfg.battle.layout).read_bytes()).hexdigest(),
              'fps':cfg.battle.fps,'arena_time':catalog.arena_seconds,'wave_seed_mode':cfg.battle.wave_seed_mode,
              'dataset':digest([c.to_dict() for c in dataset.cases]),'historical_contexts':historical_hash(cfg),'model':asdict(cfg.model),
              'sampling_mode':cfg.sampling_mode,'account':asdict(cfg.account) if cfg.sampling_mode=='food_account' else None,
              'account_sampler':'account_cases_v1' if cfg.sampling_mode=='food_account' else None,
              'normalization':catalog.projection,
              'dependencies':{x:importlib.metadata.version(x) for x in ['torch','gymnasium','stable-baselines3','sb3-contrib','numpy']}}
    # Dataclass defaults contain tuples; checkpoint JSON contains lists.
    manifest=json.loads(json.dumps(manifest))
    return catalog,vocab,dataset,manifest

class PpoTrainingRunner:
    def __init__(self): self.vec=None
    def close(self):
        if self.vec: self.vec.close(); self.vec=None

    def train(self,cfg,resume=None,run_dir=None):
        budget=WallClockBudget(cfg.budget_seconds,cfg.finalization_seconds)
        torch.set_num_threads(1)
        catalog,vocab,dataset,manifest=prepare(cfg)
        from model_common.output import output_root as resolve_output
        output_root=resolve_output(OUT)
        run=Path(run_dir).resolve() if run_dir else output_root/'runs'/datetime.now().strftime('%Y%m%d_%H%M%S_%f')
        if not run.is_relative_to(output_root.resolve()): raise ValueError(f'Training output must stay under {output_root}')
        run.mkdir(parents=True,exist_ok=False)
        for name,data in [('manifest',manifest),('resolved_config',cfg.to_dict())]:
            (run/(name+'.json')).write_text(json.dumps(data,indent=2),encoding='utf-8')
        dataset.save(run/'cases.jsonl'); vocab.save(run/'vocabulary.json')
        (run/'projection.json').write_text(json.dumps(catalog.projection,indent=2),encoding='utf-8')
        with (run/'attribute_cases.jsonl').open('w',encoding='utf-8') as f:
            for case in dataset.cases:
                f.write(json.dumps(dict(case_id=case.case_id,split=case.split,candidates=[catalog.calculator.calculate(h) for h in case.candidates],opponent=[catalog.calculator.calculate(h) for h in case.opponent_slots]))+'\n')
        (run/'catalog.json').write_text(json.dumps(catalog.data,indent=2),encoding='utf-8')
        checkpoints=CheckpointManager(run/'checkpoints'); metrics=MetricsWriter(run/'metrics')
        self.vec=PvpVecEnvFactory.create(cfg,catalog,vocab,dataset.split('train'),manifest,run,budget.training_deadline)
        update=0; saved=None; last_result=None; previous_best=None; status='complete'
        try:
            if resume:
                folder=checkpoints.resolve(resume); checkpoints.validate_manifest(folder,manifest)
                model=MaskablePPO.load(folder/'model.zip',env=self.vec,device=cfg.device,force_reset=False)
                state=checkpoints.load_state(folder); update=state['update']
                if len(state['workers'])!=cfg.workers: raise ValueError('Resume requires same worker count')
                observations=[self.vec.env_method('set_state',s,indices=i)[0] for i,s in enumerate(state['workers'])]
                model._last_obs={k:np.stack([o[k] for o in observations]) for k in observations[0]}
                model._last_episode_starts=np.ones(cfg.workers,dtype=bool)
                best_pointer=folder.parent/'best.json'
                previous_best=checkpoints.resolve(best_pointer) if best_pointer.exists() else folder
            else:
                model=MaskablePPO(CandidateMaskablePolicy,self.vec,policy_kwargs={'model_config':asdict(cfg.model)},
                                  seed=cfg.seed,device=cfg.device,verbose=0,**asdict(cfg.ppo))
                model._last_obs=self.vec.reset(); model._last_episode_starts=np.ones(cfg.workers,dtype=bool)
            model.set_logger(configure(str(run/'sb3'),[]))
            (run/'model_summary.json').write_text(json.dumps({
                'architecture':cfg.model.architecture,
                'parameters':sum(p.numel() for p in model.policy.network.parameters()),
                'trainable_parameters':sum(p.numel() for p in model.policy.network.parameters() if p.requires_grad)
            },indent=2),encoding='utf-8')
            saved=checkpoints.save_latest(model,manifest,cfg,vocab,self.vec.env_method('get_state'),update)
            if previous_best: checkpoints.promote_best(previous_best)

            def evaluate():
                nonlocal previous_best,last_result
                if budget.remaining_s()<10: return
                self.vec.env_method('release_battle')
                env=make_env(cfg,catalog,vocab,dataset.split('validation'),manifest,run,999,budget.deadline-5)
                # Loading a baseline must not change the training RNG stream.
                rng=(random.getstate(),np.random.get_state(),torch.get_rng_state(),
                     torch.cuda.get_rng_state_all() if torch.cuda.is_available() else None)
                try:
                    policies={'current':LearnedPolicyAdapter(model),'random':RandomLegalPolicy(cfg.seed if cfg.dataset_seed is None else cfg.dataset_seed),
                              'fixed_template':FixedTemplatePolicy(), 'account_main':MainRosterPolicy()}
                    if previous_best:
                        policies['previous_best']=LearnedPolicyAdapter(MaskablePPO.load(previous_best/'model.zip',device=cfg.device))
                    last_result=PairedEvaluator().evaluate(policies,dataset.split('validation'),env,budget.deadline-5)
                finally:
                    env.close(); random.setstate(rng[0]); np.random.set_state(rng[1]); torch.set_rng_state(rng[2])
                    if rng[3] is not None: torch.cuda.set_rng_state_all(rng[3])
                metrics.write_evaluation(update,time.monotonic()-budget.started,last_result)
                if BestModelSelector.compare(last_result):
                    previous_best=saved; checkpoints.promote_best(saved)

            evaluate()
            estimate=5.; failures=0
            for _ in range(cfg.max_updates):
                if not budget.can_start_rollout(max(estimate*1.5,5)):
                    status='budget_reached'; break
                self.vec.set_attr('policy_version',update)
                before=model._n_updates; start=time.monotonic()
                try:
                    model.learn(total_timesteps=cfg.ppo.n_steps*cfg.workers,reset_num_timesteps=False,
                                callback=TrainingLifecycleCallback(budget),progress_bar=False)
                except BattleExecutionError as ex:
                    metrics.write_error(ex); failures+=1
                    status='sampling_failed'; break
                if model._n_updates==before: status='budget_partial_rollout_discarded'; break
                estimate=time.monotonic()-start; update+=1
                buffer=model.rollout_buffer
                archive=run/'rollouts'; archive.mkdir(exist_ok=True)
                np.savez_compressed(archive/f'update_{update:06}.npz',
                    **{'obs_'+k:v for k,v in buffer.observations.items()},
                    actions=buffer.actions,old_log_prob=buffer.log_probs,old_value=buffer.values,
                    rewards=buffer.rewards,episode_starts=buffer.episode_starts,action_masks=buffer.action_masks,
                    advantages=buffer.advantages,returns=buffer.returns)
                workers=self.vec.env_method('get_state')
                saved=checkpoints.save_latest(model,manifest,cfg,vocab,workers,update)
                self.vec.env_method('release_battle')
                vals=model.logger.name_to_value
                rewards=[x['r'] for x in model.ep_info_buffer]
                metrics.write_train(dict(update=update,elapsed_seconds=time.monotonic()-budget.started,
                    timesteps=model.num_timesteps,battle_calls=sum(w['calls'] for w in workers),cache_hits=sum(w['hits'] for w in workers),
                    errors=sum(w['errors'] for w in workers),mean_reward=float(np.mean(rewards)) if rewards else '',
                    policy_loss=vals.get('train/policy_gradient_loss',''),value_loss=vals.get('train/value_loss',''),
                    entropy=-float(vals.get('train/entropy_loss',0)),approx_kl=vals.get('train/approx_kl',''),
                    clip_fraction=vals.get('train/clip_fraction','')))
                if update==1 or update%5==0:
                    print(f'update={update} steps={model.num_timesteps} remaining={budget.remaining_s():.1f}s',flush=True)
                if update%10==0: evaluate()
                checkpoints.prune()
            # No partial rollout is promoted or evaluated as a newly updated checkpoint.
            evaluate()
            checkpoints.prune()
            TrainingPlotter().render(run)
            self.close()
            summary={'status':status,'updates':update,'seconds':time.monotonic()-budget.started,
                     'latest':str(saved),'best':str(previous_best) if previous_best else None,
                     'evaluation':last_result.summary if last_result else None,
                     'evaluation_complete':last_result.complete if last_result else False}
            (run/'result.json').write_text(json.dumps(summary,indent=2),encoding='utf-8')
            report_root=output_root/'reports' if cfg.sampling_mode=='food_account' else REPO/'out/BattleLab/report'
            report=report_root/f'{datetime.now():%Y-%m-%d_%H%M}_pvp_rl_{run.name}.md'
            report.parent.mkdir(parents=True,exist_ok=True)
            report.write_text(f'# PVP RL 训练结果\n\n> 生成时间：{datetime.now():%Y-%m-%d %H:%M}\n\n运行目录：{run}\n\n```json\n'+json.dumps(summary,ensure_ascii=False,indent=2)+'\n```\n\n本次使用独立对手阵容划分；尚未完成 Unity 保真对拍。微小胜率变化不视为显著提升。\n',encoding='utf-8')
            print(f'RUN_DIR={run}',flush=True)
            return run
        finally: self.close()

    def resume(self,checkpoint,cfg=None):
        from .config import TrainingConfig
        folder=CheckpointManager.resolve(checkpoint)
        return self.train(cfg or TrainingConfig.load(folder/'config.json'),resume=folder)
