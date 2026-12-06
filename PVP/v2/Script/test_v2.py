"""Focused formula and compression contract tests; no battles."""
import numpy as np
from p10_pvp_v2.attributes import AttributeCalculator,properties
from p10_pvp_v2.schemas import HeroSpec,EquipmentSpec
from p10_pvp_v2.stat_projection import StatProjection

def calculator():
    c=AttributeCalculator.__new__(AttributeCalculator)
    c.heroes={1:dict(Qua=1,BaseProperty=properties('1#0#100|13#1#0.1'),ExtraProperty=properties('1#0#10'))}
    c.levels={(1,20):dict(ExtraProperty=properties('1#1#0.2'))}
    c.stars={(1,5):dict(ExtraProperty=properties('1#1#0.3'))}
    c.equipment={10:dict(SetID='set',MaxLevel=20,EnhanceType=1,Property=properties('1#0#100|13#1#0.1'))}
    c.enhance={(1,10):dict(Property=properties('1#0#5'))}
    return c

def test_harness_growth_and_equipment():
    c=calculator()
    bare=c.calculate(HeroSpec(1,20,5))
    geared=c.calculate(HeroSpec(1,20,5,(EquipmentSpec(10,10),EquipmentSpec(),EquipmentSpec(),EquipmentSpec())))
    assert bare['attack']==435 # (100 + 19*10) * (1 + .2 + .3)
    assert geared['attack']==536 # (290 + 100*.625 + 5) * 1.5, truncation
    assert bare['critical']==100 and geared['critical']==162
    assert geared['mp_max']==100
    assert len(geared)==24

def test_projection_uses_all_stats_and_no_identity():
    c=calculator();hero=HeroSpec(1,20,5)
    meta=dict(mean=[0]*24,scale=[1]*24,components=np.eye(24)[:8].tolist())
    projection=StatProjection(c,meta)
    values=projection.encode([hero,hero])
    assert values.shape==(2,8) and values.dtype==np.float32
    np.testing.assert_array_equal(values[0],values[1])
    assert np.isfinite(values).all()
