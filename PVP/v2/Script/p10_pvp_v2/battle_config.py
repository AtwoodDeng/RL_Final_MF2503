from .config import resolve

class ArenaBattleConfigBuilder:
    def __init__(self,runtime,catalog): self.runtime=runtime; self.catalog=catalog
    def build(self,case,slots):
        if len(slots)!=6 or len(set(slots))!=6 or any(i<0 or i>=12 for i in slots): raise ValueError('Incomplete lineup')
        def units(heroes):
            return [dict(isEnabled=True,unitId=str(h.hero_id),unitKind='hero',useTableProperty=True,
                         level=h.level,star=h.star,posRow='Front' if i<3 else 'Mid',posIndex=i%3+1,
                         equipSpecs='|'.join(f'{e.equipment_id}#{e.enhance_level}' for e in h.equipment if e.equipment_id))
                    for i,h in enumerate(heroes)]
        wave_seed = case.battle_seed if self.runtime.wave_seed_mode == 'battle_seed' else 1
        return dict(schemaVersion=1,name='pvp_slim_v1',fps=self.runtime.fps,seed=case.battle_seed,waveSeed=wave_seed,
                    maxFrames=(self.catalog.arena_seconds+60)*self.runtime.fps,
                    arenaTimeLimitSeconds=self.catalog.arena_seconds,sceneName='Level_Factory',
                    waveSourceMode='manual',battleType='Arena',enemyUnitSource='hero',isDuelMode=True,
                    layoutFile=str(resolve(self.runtime.layout)),dataTableDir=self.runtime.snapshot,
                    playerUnits=units([case.candidates[i] for i in slots]),
                    waves=[dict(type='enemy',mapId=1001,units=units(case.opponent_slots))],
                    autoRespond=dict(mode='firstOption',fixedCode=1,delayFrames=1),battleLog=dict(enabled=False))
    @staticmethod
    def canonicalize(config):
        import copy
        c=copy.deepcopy(config)
        def key(u): return ({'Front':0,'Mid':1,'Back':2}[u['posRow']],u['posIndex'])
        c['playerUnits'].sort(key=key)
        for w in c['waves']: w['units'].sort(key=key)
        return c
