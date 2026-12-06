from dataclasses import replace
from p10_pvp_rl.battle_config import ArenaBattleConfigBuilder
from p10_pvp_rl.schemas import digest

def test_wave_seed_modes_preserve_lineup_and_change_cache_input(context):
    cfg,cat,_,dataset=context
    case=dataset.split('test')[0]
    builder=ArenaBattleConfigBuilder(cfg.battle,cat)
    slots=[0,1,2,6,7,8]
    fixed=builder.build(case,slots)
    assert fixed['waveSeed']==1
    cfg.battle.wave_seed_mode='battle_seed'
    varied=builder.build(case,slots)
    replay=builder.build(case,slots)
    other=builder.build(replace(case,battle_seed=case.battle_seed+1000000),slots)
    assert varied==replay
    assert varied['waveSeed']==varied['seed']==case.battle_seed
    assert other['waveSeed']!=varied['waveSeed']
    assert fixed['playerUnits']==varied['playerUnits']==other['playerUnits']
    assert fixed['waves']==varied['waves']==other['waves']
    assert digest(fixed)!=digest(varied)!=digest(other)
