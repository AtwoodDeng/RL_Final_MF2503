import json
import subprocess
import uuid
from pathlib import Path
from .config import REPO, OUT, resolve
from .schemas import digest

class BattleCatalog:
    def __init__(self,data):
        self.data = data
        self.heroes = {int(x['heroId']): x for x in data['heroes']}
        self.equipment = {int(x['equipmentId']): x for x in data['equipment']}
        self.levels = {(r['quality'],r['level']):r for r in data.get('levels',[])}
        self.stars = {(r['quality'],r['star']):r for r in data.get('stars',[])}
        self.arena_seconds = int(data['arenaTimeSeconds'])
        if self.arena_seconds <= 0: raise ValueError('Invalid Arena time limit')

    @classmethod
    def load(cls,path): return cls(json.loads(Path(path).read_text(encoding='utf-8')))

    @classmethod
    def export(cls, cfg):
        if not cfg.battle.snapshot:
            if cfg.sampling_mode == 'food_account':
                # Read an existing snapshot only; account generation never syncs project tables.
                current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
                cfg.battle.snapshot=str(REPO/'out/BattleLab/DataTables'/current['dir'])
            else:
                import sys
                sys.path.insert(0,str(REPO/'Tools/BattleLab/tools'))
                import datatable
                cfg.battle.snapshot = str(datatable.current())
        cfg.battle.snapshot = str(resolve(cfg.battle.snapshot).resolve())
        if cfg.sampling_mode == 'food_account':
            from .account_catalog import export_snapshot_catalog
            catalog=cls(export_snapshot_catalog(cfg.battle.snapshot,REPO))
            from .attributes import AttributeCalculator
            from .stat_projection import fit_projection
            catalog.calculator=AttributeCalculator(cfg.battle.snapshot)
            catalog.projection=fit_projection(cfg,catalog)
            dest=REPO/'Research/PVP/v2/Data/catalog'/digest(catalog.data)/'catalog.json'
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_text(json.dumps(catalog.data,indent=2),encoding='utf-8')
            return catalog
        OUT.mkdir(parents=True,exist_ok=True)
        path = OUT/'catalog'/f'export_{uuid.uuid4().hex}.json'; path.parent.mkdir(parents=True,exist_ok=True)
        try:
            subprocess.run(['dotnet',str(resolve(cfg.battle.harness)),'--export-rl-catalog',str(path),
                            '--datatable-dir',cfg.battle.snapshot],cwd=REPO,check=True,capture_output=True,timeout=30)
            catalog = cls.load(path)
        finally:
            path.unlink(missing_ok=True)
        dest = OUT/'catalog'/digest(catalog.data)/'catalog.json'
        dest.parent.mkdir(parents=True,exist_ok=True)
        dest.write_text(json.dumps(catalog.data,indent=2),encoding='utf-8')
        return catalog

    def chase_type(self,hero_id):
        value = self.heroes.get(hero_id,{}).get('chaseType')
        if value not in (1,2): raise ValueError(f'Unknown ChaseType: {hero_id}')
        return value

    def validate_hero(self,h):
        self.chase_type(h.hero_id)
        if h.level < 1 or h.star < 0 or len(h.equipment)!=4: raise ValueError('Invalid hero fields')
        if self.stars:
            hero = self.heroes[h.hero_id]
            star = self.stars.get((hero['quality'],h.star))
            if star is None or h.star>hero['maxStar'] or h.level>star['maxLevel'] or (hero['quality'],h.level) not in self.levels:
                raise ValueError('Invalid hero growth configuration')
        for slot,e in enumerate(h.equipment,1):
            if not e.equipment_id:
                if e.enhance_level: raise ValueError('Empty equipment with enhancement')
                continue
            row = self.equipment[e.equipment_id]
            if not row.get('validSet',True): raise ValueError('Invalid equipment set reference')
            if row['slot']!=slot or not 0<=e.enhance_level<=row['maxLevel']: raise ValueError('Invalid equipment slot/level')

class FeatureVocabulary:
    def __init__(self,heroes,equipment):
        self.heroes = {int(k):int(v) for k,v in heroes.items()}
        self.equipment = {int(k):int(v) for k,v in equipment.items()}

    @classmethod
    def fit(cls,catalog):
        return cls({h:i+1 for i,h in enumerate(sorted(catalog.heroes))},
                   {0:0,**{e:i+1 for i,e in enumerate(sorted(catalog.equipment))}})
    def to_dict(self): return {'heroes':self.heroes,'equipment':self.equipment}
    def save(self,path): Path(path).write_text(json.dumps(self.to_dict(),indent=2),encoding='utf-8')
    @classmethod
    def load(cls,path): return cls(**json.loads(Path(path).read_text(encoding='utf-8')))
