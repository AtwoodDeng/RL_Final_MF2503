import pytest
from p10_pvp_rl.vector_env import BoundedConnection,SafePvpSubprocVecEnv
from p10_pvp_rl.schemas import BattleExecutionError

def test_bounded_pipe():
    import multiprocessing as mp
    a,b=mp.Pipe(); wrapped=BoundedConnection(a,.02)
    with pytest.raises(BattleExecutionError): wrapped.recv()
    b.send({'__worker_error__':'expected failure'})
    with pytest.raises(BattleExecutionError,match='expected failure'): wrapped.recv()
    b.close(); a.close()

def test_worker_initialization_failure():
    def broken(): raise ValueError('fixture-init-failure')
    with pytest.raises(BattleExecutionError,match='fixture-init-failure'):
        SafePvpSubprocVecEnv([broken],timeout=15)
