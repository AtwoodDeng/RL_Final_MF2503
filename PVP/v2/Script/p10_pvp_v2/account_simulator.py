"""Budget-based account generation. No battle or learning dependencies."""
from dataclasses import asdict, dataclass
import math
import json
import json
import random
from .schemas import EquipmentSpec, HeroSpec, digest


DEFAULT_HERO_IDS = tuple(list(range(1011001, 1011008)) +
                         [1012001, 1012002, 1012003, 1013001, 1013002])


@dataclass(frozen=True)
class AccountConfig:
    hero_ids: tuple = DEFAULT_HERO_IDS
    stages: tuple = (20, 30, 40)
    food_budget: int | None = None
    budget_variation: float = .10
    main_share: float = .80
    star_min: int = 0
    star_max: int = 5
    enhance_base: int = 10
    enhance_variation: float = .10

    def validate(self):
        if len(self.hero_ids) != 12 or len(set(self.hero_ids)) != 12:
            raise ValueError('Exactly 12 distinct heroes required')
        if not self.stages or any(x < 20 or x % 10 for x in self.stages):
            raise ValueError('Stages must be multiples of ten, starting at 20')
        if not 0 <= self.star_min <= self.star_max:
            raise ValueError('Invalid star range')
        if not 0 <= self.budget_variation <= 1 or not 0 <= self.main_share <= 1:
            raise ValueError('Invalid budget variation/share')
        if self.food_budget is not None and (type(self.food_budget) is not int or self.food_budget < 0):
            raise ValueError('Food budget must be a nonnegative integer')
        if self.enhance_base < 0 or not 0 <= self.enhance_variation <= 1:
            raise ValueError('Invalid equipment levels')


class AccountSimulator:
    VERSION = 'food_account_v1'

    def __init__(self, catalog, config=None):
        self.catalog = catalog
        self.config = config or AccountConfig()
        self.config.validate()
        self.heroes = {h['heroId']: h for h in catalog['heroes']}
        self.levels = {(r['quality'], r['level']): r for r in catalog['levels']}
        self.stars = {(r['quality'], r['star']): r for r in catalog['stars']}
        self.pools = {s: [] for s in range(1, 5)}
        self.excluded_equipment = []
        lo = math.ceil(self.config.enhance_base * (1-self.config.enhance_variation))
        hi = math.floor(self.config.enhance_base * (1+self.config.enhance_variation))
        self.enhance_low, self.enhance_high = lo, hi
        for e in sorted(catalog['equipment'], key=lambda x: x['equipmentId']):
            reason = None
            if e['slot'] not in self.pools:
                reason = 'invalid_slot'
            elif not e['validSet']:
                reason = 'invalid_set'
            elif min(hi, e['maxLevel']) < lo:
                reason = 'empty_level_range'
            if reason:
                self.excluded_equipment.append(dict(equipment_id=e['equipmentId'], reason=reason))
            else:
                self.pools[e['slot']].append(e)
        if any(not p for p in self.pools.values()):
            raise ValueError('Every equipment slot needs a valid equipment pool')
        for hid in self.config.hero_ids:
            h = self.heroes[hid]
            if h['chaseType'] not in (1, 2):
                raise ValueError(f'Unknown chase type: {hid}')
            if h['maxStar'] < self.config.star_max:
                raise ValueError(f'Hero {hid} does not support requested stars')
            for s in range(self.config.star_min, self.config.star_max+1):
                if (h['quality'], s) not in self.stars:
                    raise ValueError(f'Missing star row: {hid}/{s}')
            for lv in range(1, max(self.config.stages)+1):
                if (h['quality'], lv) not in self.levels:
                    raise ValueError(f'Missing level row: {hid}/{lv}')
        if any(sum(self.heroes[h]['chaseType'] == t for h in self.config.hero_ids) < 3 for t in (1, 2)):
            raise ValueError('Need at least three melee and three ranged heroes')

    def cost(self, hero_id, start, target):
        """Cost for start -> target: charge rows start through target-1."""
        result = {}
        quality = self.heroes[hero_id]['quality']
        for lv in range(start, target):
            for item, amount in self.levels[quality, lv]['cost'].items():
                if int(amount) < 0:
                    raise ValueError('Negative upgrade cost')
                result[str(item)] = result.get(str(item), 0) + int(amount)
        return result

    def generate(self, seed, stage=None):
        rng = random.Random(seed)
        cfg = self.config
        stage = rng.choice(cfg.stages) if stage is None else stage
        if stage not in cfg.stages:
            raise ValueError('Stage is not configured')
        stars = {h: rng.randint(cfg.star_min, cfg.star_max) for h in cfg.hero_ids}
        # Shuffle before stable sorting to randomize equal-star preferences.
        priority = list(cfg.hero_ids)
        rng.shuffle(priority)
        priority.sort(key=lambda h: -stars[h])
        main = sum(([h for h in priority if self.heroes[h]['chaseType'] == t][:3] for t in (1, 2)), [])
        main_set = set(main)
        groups = {'main': [h for h in priority if h in main_set],
                  'reserve': [h for h in priority if h not in main_set]}
        reserve_target = max(20, stage-10)
        reference = sum(self.cost(h, 1, stage if h in main_set else reserve_target).get('1', 0)
                        for h in cfg.hero_ids)
        base = reference if cfg.food_budget is None else cfg.food_budget
        budget = rng.randint(math.ceil(base*(1-cfg.budget_variation)),
                             math.floor(base*(1+cfg.budget_variation)))
        allocations = {'main': math.floor(budget*cfg.main_share)}
        allocations['reserve'] = budget-allocations['main']
        remaining = dict(allocations)
        levels = {h: 1 for h in cfg.hero_ids}
        ledger, required = [], {}
        for group, ids in groups.items():
            cap = stage if group == 'main' else reserve_target
            for target in range(20, cap+1, 10):
                for hid in ids:
                    quality = self.heroes[hid]['quality']
                    if target > self.stars[quality, stars[hid]]['maxLevel']:
                        continue
                    start = levels[hid]
                    cost = self.cost(hid, start, target)
                    if cost.get('1', 0) > remaining[group]:
                        continue
                    remaining[group] -= cost.get('1', 0)
                    levels[hid] = target
                    for item, amount in cost.items():
                        required[item] = required.get(item, 0)+amount
                    steps = [dict(from_level=lv, to_level=lv+1,
                                  cost=self.levels[quality, lv]['cost'],
                                  breakthrough=self.levels[quality, lv]['isAdvance'])
                             for lv in range(start, target)]
                    ledger.append(dict(hero_id=hid, group=group, from_level=start,
                                       to_level=target, cost=cost, steps=steps))
        heroes = []
        for hid in cfg.hero_ids:
            equipment = []
            for slot in range(1, 5):
                e = rng.choice(self.pools[slot])
                equipment.append(EquipmentSpec(e['equipmentId'], rng.randint(
                    self.enhance_low, min(self.enhance_high, e['maxLevel']))))
            heroes.append(asdict(HeroSpec(hid, levels[hid], stars[hid], tuple(equipment))))
        result = dict(version=self.VERSION, seed=seed, stage=stage, config=asdict(cfg),
                      catalog_hash=digest(self.catalog), candidates=heroes,
                      main_hero_ids=main, priority=priority, reference_food=reference,
                      base_food=base, food_budget=budget, food_spent=required.get('1', 0),
                      food_remaining=sum(remaining.values()), allocations=allocations,
                      remaining_by_group=remaining,
                      supplied_resources={k:v for k,v in required.items() if k != '1'},
                      resource_mode='food_limited_other_resources_supplied',
                      upgrade_ledger=ledger, excluded_equipment=self.excluded_equipment)
        # Keep in-memory checkpoints identical to JSON-loaded checkpoints (tuples -> lists).
        result = json.loads(json.dumps(result))
        # Keep in-memory checkpoints identical to JSON-loaded checkpoints (tuples -> lists).
        result = json.loads(json.dumps(result))
        result['account_id'] = digest(result)
        return result
