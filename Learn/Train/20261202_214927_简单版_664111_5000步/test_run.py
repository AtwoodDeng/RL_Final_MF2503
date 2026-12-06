import copy
from types import SimpleNamespace
import numpy as np
import pytest
import run

def test_only_authorized_simulation_timeouts_become_losses():
    for reason in ['MaxFramesExceeded','MaxTicksExceeded']:
        m={'data':{'summary':dict(timedOut=True,completed=False,exitReason=reason,winTeam=0,errors=['limit'])}}
        assert run.terminal_reward(m)==0.
        assert m['data']['summary']['completed'] is False
    for reason in ['ActionTimeout','EpisodeError','BlockDeadlock']:
        with pytest.raises(Exception):
            run.terminal_reward({'data':{'summary':dict(timedOut=True,completed=False,exitReason=reason)}})


@pytest.mark.parametrize('corrupt',[False,True])
def test_suspend_replay_checks_full_snapshot_and_does_not_count_steps(tmp_path,corrupt):
    snapshot={'counter':2,'hiddenFromEncoder':'original'}
    class Bridge:
        pending={'data':snapshot}
        def close(self):self.closed=True
        def reset(self,config,out,name,action_timeout):
            assert config['seed']==123
            self.actions=[]
            return {'type':'decision','data':{'counter':0}}
        def step(self,action):
            self.actions.append(action)
            data=copy.deepcopy(snapshot)
            if corrupt:data['hiddenFromEncoder']='changed'
            return {'type':'decision','data':data}
    env=run.ScheduledEnv.__new__(run.ScheduledEnv)
    original=Bridge();replayed=Bridge()
    env.bridge=original;env.connect=lambda:replayed
    env.exp=SimpleNamespace(path=tmp_path)
    env.active_config={'seed':123};env.actions=[1,0];env.serial=7
    env.current={'counter':np.array([2])};env.replays=[];env.suspended=None
    env.encoder=SimpleNamespace(validate_bridge=lambda b:None,encode=lambda d:{'counter':np.array([d['counter']])})
    env.suspend(500)
    assert original.closed
    if corrupt:
        with pytest.raises(ValueError,match='snapshot mismatch'):env.resume()
    else:
        env.resume()
        assert replayed.actions==[1,0]
        assert env.serial==7 and env.actions==[1,0]
        assert env.replays[0]['exactSnapshot']
