"""Bounded SB3 subprocess transport: worker errors must not become transitions."""
import multiprocessing as mp
import time
import traceback
from pathlib import Path
from functools import partial
import numpy as np
from stable_baselines3.common.vec_env import SubprocVecEnv
from stable_baselines3.common.vec_env.base_vec_env import VecEnv,CloudpickleWrapper
from .schemas import BattleExecutionError

def safe_env_worker(remote,parent,wrapped):
    parent.close(); env=None
    try:
        env=wrapped.var(); reset_info={}
        while True:
            cmd,data=remote.recv()
            try:
                if cmd=='step':
                    obs,reward,terminated,truncated,info=env.step(data); done=terminated or truncated
                    info['TimeLimit.truncated']=truncated and not terminated
                    if done:
                        info['terminal_observation']=obs; obs,reset_info=env.reset()
                    result=(obs,reward,done,info,reset_info)
                elif cmd=='reset': result=env.reset(seed=data[0],options=data[1])
                elif cmd=='get_spaces': result=(env.observation_space,env.action_space)
                elif cmd=='get_attr': result=env.get_wrapper_attr(data)
                elif cmd=='has_attr': result=hasattr(env,data)
                elif cmd=='set_attr': setattr(env,data[0],data[1]); result=None
                elif cmd=='env_method': result=getattr(env,data[0])(*data[1],**data[2])
                elif cmd=='is_wrapped': result=False
                elif cmd=='render': result=None
                elif cmd=='close': break
                else: raise NotImplementedError(cmd)
                remote.send(result)
            except Exception:
                remote.send({'__worker_error__':traceback.format_exc()})
    except (EOFError,BrokenPipeError): pass
    except Exception:
        try: remote.send({'__worker_error__':traceback.format_exc()})
        except (OSError,EOFError): pass
    finally:
        if env is not None: env.close()
        remote.close()

class BoundedConnection:
    def __init__(self,conn,timeout): self.conn=conn; self.timeout=timeout
    def send(self,x):
        try: self.conn.send(x)
        except (OSError,EOFError) as e: raise BattleExecutionError(str(e)) from e
    def recv(self):
        if not self.conn.poll(self.timeout): raise BattleExecutionError('Environment worker response timeout')
        try: value=self.conn.recv()
        except (OSError,EOFError) as e: raise BattleExecutionError(str(e)) from e
        if isinstance(value,dict) and '__worker_error__' in value: raise BattleExecutionError(value['__worker_error__'])
        return value
    def close(self): self.conn.close()

class SafePvpSubprocVecEnv(SubprocVecEnv):
    def __init__(self,env_fns,timeout=40):
        self.waiting=False; self.closed=False; self.processes=[]; self.remotes=[]
        ctx=mp.get_context('spawn')
        try:
            for fn in env_fns:
                parent,child=ctx.Pipe()
                proc=ctx.Process(target=safe_env_worker,args=(child,parent,CloudpickleWrapper(fn)),daemon=True)
                proc.start(); child.close(); self.processes.append(proc)
                self.remotes.append(BoundedConnection(parent,timeout))
            self.remotes[0].send(('get_spaces',None))
            observation_space,action_space=self.remotes[0].recv()
            VecEnv.__init__(self,len(env_fns),observation_space,action_space)
        except Exception:
            self.close(); raise
    def close(self):
        if self.closed: return
        for remote in self.remotes:
            try: remote.send(('close',None))
            except (OSError,BattleExecutionError): pass
        until=time.monotonic()+5
        for proc in self.processes:
            proc.join(timeout=max(0,until-time.monotonic()))
            if proc.is_alive():
                # On Windows terminate the process tree, including its dotnet child.
                import os,subprocess
                if os.name=='nt':
                    subprocess.run(['taskkill','/PID',str(proc.pid),'/T','/F'],capture_output=True,timeout=5,
                                   creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
                else: proc.terminate()
                proc.join(timeout=1)
        for remote in self.remotes: remote.close()
        self.closed=True

def make_env(cfg,catalog,vocab,cases,manifest,run_dir,worker,deadline):
    from .env import PvpDraftEnv
    from .cases import FixedCaseSampler, AccountCaseSampler
    from .observation import SlimObservationEncoder
    from .rules import DraftRules
    from .battle_config import ArenaBattleConfigBuilder
    from .battle_client import BattleLabProcess
    from .battle_service import BattleService
    from .cache import BattleCache
    from .config import OUT, REPO
    client=BattleLabProcess(cfg.battle,Path(run_dir)/'errors'/f'worker_{worker}.log')
    output_root=REPO/'Research/PVP/v2' if cfg.sampling_mode=='food_account' else OUT
    service=BattleService(client,BattleCache(output_root/'cache/battles.sqlite3'),manifest,deadline)
    sampler = (AccountCaseSampler(catalog,cfg.account,cfg.seed+worker,'train')
               if cfg.sampling_mode == 'food_account' and cases and all(c.split=='train' for c in cases)
               else FixedCaseSampler(cases,cfg.seed+worker))
    return PvpDraftEnv(sampler,SlimObservationEncoder(vocab,catalog),DraftRules(catalog),
                       ArenaBattleConfigBuilder(cfg.battle,catalog),service,
                       Path(run_dir)/'trajectories'/f'worker_{worker}.jsonl')

class PvpVecEnvFactory:
    @staticmethod
    def create(cfg,catalog,vocab,cases,manifest,run_dir,deadline):
        return SafePvpSubprocVecEnv([partial(make_env,cfg,catalog,vocab,cases,manifest,run_dir,i,deadline)
                                   for i in range(cfg.workers)],timeout=max(40,cfg.battle.timeout_s*(cfg.battle.retries+1)+10))
