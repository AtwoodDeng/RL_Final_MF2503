from pathlib import Path
from functools import partial
from p10_pvp_v2.vector_env import SafePvpSubprocVecEnv

def make_env(cfg,catalog,vocab,cases,manifest,run_dir,worker,deadline):
    from p10_pvp_v2.env import PvpDraftEnv
    from .cases import FixedCaseSampler, AccountCaseSampler
    from .observation import SlimObservationEncoder
    from .rules import DraftRules
    from .battle_config import ArenaBattleConfigBuilder
    from p10_pvp_v2.battle_client import BattleLabProcess
    from p10_pvp_v2.battle_service import BattleService
    from .cache import BattleCache
    from .config import OUT, REPO
    client=BattleLabProcess(cfg.battle,Path(run_dir)/'errors'/f'worker_{worker}.log')
    output_root=OUT
    service=BattleService(client,BattleCache(Path(run_dir)/'cache/battles.sqlite3'),manifest,deadline)
    from model_common.historical import sampler_for
    sampler = sampler_for(cfg,catalog,cases,worker)
    class RecyclableDraftEnv(PvpDraftEnv):
        def release_battle(self):
            # Keep the sampler/cache/state, but release the owned simulator between rollouts.
            self.service.client.close()

    return RecyclableDraftEnv(sampler,SlimObservationEncoder(vocab,catalog),DraftRules(catalog),
                       ArenaBattleConfigBuilder(cfg.battle,catalog),service,
                       Path(run_dir)/'trajectories'/f'worker_{worker}.jsonl')

class PvpVecEnvFactory:
    @staticmethod
    def create(cfg,catalog,vocab,cases,manifest,run_dir,deadline):
        return SafePvpSubprocVecEnv([partial(make_env,cfg,catalog,vocab,cases,manifest,run_dir,i,deadline)
                                   for i in range(cfg.workers)],timeout=max(40,cfg.battle.timeout_s*(cfg.battle.retries+1)+10))
