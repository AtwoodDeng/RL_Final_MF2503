"""Entry stats matching the existing HarnessHeroAttr, including float32 rounding.

No research bonuses or in-battle buffs. This is the harness formula, not a claim
of parity with the current Unity client growth formula.
"""
from functools import lru_cache
import numpy as np
from .account_catalog import read_table
from .config import REPO

ATTRIBUTES = {
    1:'attack',2:'defense',3:'magic_defense',4:'hp',6:'attack_speed',
    7:'physical_damage',8:'physical_reduction',9:'magic_damage',10:'magic_reduction',
    11:'all_damage',12:'all_reduction',13:'critical',14:'critical_resist',
    15:'critical_bonus',16:'accuracy',17:'dodge',19:'mp_max',20:'magic_attack',
    21:'attack_interval',22:'healing',23:'healing_received',24:'effect_accuracy',
    25:'effect_resist',27:'mp_recovery',
}
PERCENT = set(range(6,18)) | {22,23,24,25}
SCALED = PERCENT | {21,27}
F = np.float32

def properties(packed):
    result={}
    for part in packed.split('|'):
        fields=part.split('#')
        if len(fields)>=3:
            result.setdefault(int(float(fields[0])),(int(float(fields[1])),F(fields[2])))
    return result

class AttributeCalculator:
    def __init__(self,snapshot):
        self.tables={};self.sources={}
        for name in ('Hero','HeroLvUp','HeroStarUp','Equipment','EquipmentEnhance'):
            self.tables[name],self.sources[name]=read_table(snapshot,name,REPO)
        self.heroes={r['Id']:r for r in self.tables['Hero']}
        self.levels={(r['Qua'],r['Lv']):r for r in self.tables['HeroLvUp']}
        self.stars={(r['Qua'],r['StarLv']):r for r in self.tables['HeroStarUp']}
        self.equipment={r['Id']:r for r in self.tables['Equipment']}
        self.enhance={(r['Type'],r['Level']):r for r in self.tables['EquipmentEnhance']}
        for table in self.tables.values():
            for row in table:
                for key in ('BaseProperty','ExtraProperty','Property'):
                    if key in row: row[key]=properties(row[key])

    def calculate(self,hero):
        return dict(zip(ATTRIBUTES.values(),self._calculate(hero.hero_id,hero.level,hero.star,
                    tuple((e.equipment_id,e.enhance_level) for e in hero.equipment))))

    @lru_cache(maxsize=32768)
    def _calculate(self,hid,level,star,equips):
        h=self.heroes[hid];q=h['Qua'];out=[]
        for attr in ATTRIBUTES:
            flat_base=pct_base=flat_extra=pct_extra=F(0)
            kind,value=h['BaseProperty'].get(attr,(0,F(0)))
            if kind==0:flat_base=F(flat_base+value)
            else:pct_base=F(pct_base+value)
            kind,value=h['ExtraProperty'].get(attr,(0,F(0)));value=F(value*F(level-1))
            if kind==0:flat_base=F(flat_base+value)
            else:pct_base=F(pct_base+value)
            for row in (self.levels[q,level],self.stars[q,star]):
                kind,value=row['ExtraProperty'].get(attr,(0,F(0)))
                if kind==1:pct_extra=F(pct_extra+value)
                else:flat_extra=F(flat_extra+value)
            for eid,elv in equips:
                if not eid:continue
                e=self.equipment[eid]
                factor=F(1)
                if e['SetID'] and e['MaxLevel']>0:
                    factor=F(F(.25)+F(F(F(.75)*F(min(max(elv,0),e['MaxLevel'])))/F(e['MaxLevel'])))
                kind,value=e['Property'].get(attr,(0,F(0)));value=F(value*factor)
                if kind==0:flat_extra=F(flat_extra+value)
                else:pct_extra=F(pct_extra+value)
                enhance=self.enhance.get((e['EnhanceType'],elv),{})
                kind,value=enhance.get('Property',{}).get(attr,(0,F(0)))
                if kind==0:flat_extra=F(flat_extra+value)
                else:pct_extra=F(pct_extra+value)
            total=F(F(F(flat_base+flat_extra)+pct_base)+pct_extra) if attr in PERCENT else F(F(F(flat_base+flat_extra)*F(F(1)+pct_extra))+pct_base)
            value=int(F(total*F(1000 if attr in SCALED else 1)))
            if attr==19 and value<=0:value=100
            out.append(value)
        return tuple(out)
