import pytest
from p10_pvp_rl.cache import BattleCache
from p10_pvp_rl.schemas import BattleResult,digest
from p10_pvp_rl.rewards import TerminalReward

def test_cache_and_reward(tmp_path):
    cache=BattleCache(tmp_path/'cache.db'); good=BattleResult({'completed':True,'winTeam':2,'errors':[],'timedOut':False,'exitReason':'ArenaTimeLimit'})
    cache.put_success('key',{'seed':1},good)
    assert cache.get('key').cached; assert TerminalReward.compute(good)==0
    bad=BattleResult({'completed':False,'winTeam':2,'timedOut':True})
    with pytest.raises(ValueError): cache.put_success('bad',{},bad)
    with pytest.raises(RuntimeError): TerminalReward.compute(bad)
    assert cache.get('bad') is None
    assert digest({'seed':1,'version':'a'})!=digest({'seed':1,'version':'b'})
    cache.close()
