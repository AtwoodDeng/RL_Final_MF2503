import json
import numpy as np
from pathlib import Path
from .schemas import HeroSpec,EquipmentSpec,DraftCase,digest

class CaseDataset:
    def __init__(self,cases): self.cases=cases; self.validate_splits()
    def split(self,name): return [c for c in self.cases if c.split==name]
    def validate_splits(self):
        groups={}; ids=set()
        for c in self.cases:
            if c.case_id in ids: raise ValueError('Duplicate case ID')
            ids.add(c.case_id)
            d=c.to_dict(); key=digest({'candidates':sorted(d['candidates'],key=lambda h:h['hero_id']), 'opponent':d['opponent_slots']})
            if key in groups and groups[key]!=c.split: raise ValueError('Context leakage across splits')
            groups[key]=c.split
    def save(self,path): Path(path).write_text(''.join(json.dumps(c.to_dict())+'\n' for c in self.cases),encoding='utf-8')
    @classmethod
    def load(cls,path): return cls([DraftCase.from_dict(json.loads(x)) for x in Path(path).read_text(encoding='utf-8').splitlines() if x])
    @classmethod
    def generate(cls,cfg,catalog):
        if cfg.sampling_mode == 'food_account':
            seed = cfg.seed if cfg.dataset_seed is None else cfg.dataset_seed
            cases = []
            for split, count in [('train',cfg.train_cases),('validation',cfg.validation_cases),('test',cfg.test_cases)]:
                sampler = AccountCaseSampler(catalog, cfg.account, seed, split)
                cases.extend(sampler.sample() for _ in range(count))
            return cls(cases)
        rng=np.random.default_rng(cfg.seed if cfg.dataset_seed is None else cfg.dataset_seed); heroes=[]
        for hid in cfg.hero_ids:
            eq=[EquipmentSpec() for _ in range(4)]
            if cfg.equipment_id:
                slot=catalog.equipment[cfg.equipment_id]['slot']-1
                eq[slot]=EquipmentSpec(cfg.equipment_id,cfg.enhance_level)
            h=HeroSpec(hid,cfg.level,cfg.star,tuple(eq)); catalog.validate_hero(h); heroes.append(h)
        melee=[h for h in heroes if catalog.chase_type(h.hero_id)==1]
        ranged=[h for h in heroes if catalog.chase_type(h.hero_id)==2]
        if min(len(melee),len(ranged))<3: raise ValueError('Need at least 3 melee and 3 ranged')
        seen=set(); cases=[]
        for split,count in [('train',cfg.train_cases),('validation',cfg.validation_cases),('test',cfg.test_cases)]:
            for i in range(count):
                for attempt in range(10000):
                    opponent=[melee[j] for j in rng.choice(len(melee),3,replace=False)]+[ranged[j] for j in rng.choice(len(ranged),3,replace=False)]
                    key=tuple(h.hero_id for h in opponent)
                    if key not in seen: break
                else: raise ValueError('Insufficient unique opponent lineups')
                seen.add(key)
                offset={'train':1000,'validation':100000,'test':200000}[split]
                cases.append(DraftCase(f'{split}_{i:04}',heroes,opponent,offset+i,split))
        return cls(cases)

class FixedCaseSampler:
    def __init__(self,cases,seed): self.cases=cases; self.rng=np.random.default_rng(seed)
    def sample(self): return self.cases[int(self.rng.integers(len(self.cases)))]
    def get_state(self): return self.rng.bit_generator.state
    def set_state(self,state): self.rng.bit_generator.state=state


def opponent_partition(hero_ids, chase_type):
    # Split by roster, ignoring within-row ordering and all growth/battle seeds.
    rows = [sorted(h for h in hero_ids if chase_type(h) == t) for t in (1,2)]
    bucket = int(digest(rows)[:16],16) % 10
    return 'train' if bucket < 8 else ('validation' if bucket == 8 else 'test')


class AccountCaseSampler:
    VERSION = 'account_cases_v1'

    def __init__(self, catalog, config, seed, split='train'):
        from .account_simulator import AccountSimulator
        if split not in ('train','validation','test'): raise ValueError('Unknown split')
        self.simulator = AccountSimulator(catalog.data, config)
        self.catalog = catalog
        self.split = split
        self.cases = []
        self.rng = np.random.default_rng(seed)
        self.sequence = 0

    def sample(self):
        def next_seed(side):
            raw = int(self.rng.integers(0, 2**63-1))
            return int(digest([self.VERSION,self.split,side,raw])[:15],16)
        stage = int(self.rng.choice(self.simulator.config.stages))
        own = self.simulator.generate(next_seed('own'),stage)
        for _ in range(10000):
            enemy = self.simulator.generate(next_seed('enemy'),stage)
            if opponent_partition(enemy['main_hero_ids'], self.catalog.chase_type) == self.split:
                break
        else: raise ValueError('Unable to sample opponent in requested roster partition')
        def heroes(rows):
            return [HeroSpec(r['hero_id'],r['level'],r['star'],tuple(EquipmentSpec(**e) for e in r['equipment'])) for r in rows]
        by_id = {h.hero_id:h for h in heroes(enemy['candidates'])}
        ids = enemy['main_hero_ids']
        ordered = [int(h) for t in (1,2) for h in self.rng.permutation([h for h in ids if self.catalog.chase_type(h)==t])]
        self.sequence += 1
        key = digest([own['account_id'],enemy['account_id'],ordered])[:20]
        return DraftCase(f'{self.split}_{key}', heroes(own['candidates']), [by_id[h] for h in ordered],
                         int(self.rng.integers(1,2**31-1)), self.split,
                         dict(sampler_version=self.VERSION, sequence=self.sequence, own_account=own, enemy_account=enemy))

    def get_state(self):
        import copy
        return dict(version=self.VERSION, rng=copy.deepcopy(self.rng.bit_generator.state), sequence=self.sequence)

    def set_state(self,state):
        if state['version'] != self.VERSION: raise ValueError('Sampler version mismatch')
        self.rng.bit_generator.state = state['rng']
        self.sequence = state['sequence']
