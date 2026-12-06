import unittest
from p10_pvp_rl.account_simulator import AccountConfig, AccountSimulator


def catalog():
    return dict(heroes=[dict(heroId=h, chaseType=1 if h<7 else 2, quality=2, maxStar=5)
                         for h in range(1, 13)],
                levels=[dict(quality=2, level=l, cost={'1':l*10, '4':max(0,l-14)},
                             isAdvance=l in (20,30), extraProperty='') for l in range(1,41)],
                stars=[dict(quality=2, star=s, maxLevel=40) for s in range(6)],
                equipment=[dict(equipmentId=s*100+i, slot=s, maxLevel=30, validSet=True)
                           for s in range(1,5) for i in range(3)])


class AccountTests(unittest.TestCase):
    def simulator(self, data=None, **kwargs):
        return AccountSimulator(data or catalog(), AccountConfig(hero_ids=tuple(range(1,13)), **kwargs))

    def test_cost_uses_current_level(self):
        sim = self.simulator()
        self.assertEqual(sim.cost(1,20,21), {'1':200,'4':6})
        self.assertEqual(sim.cost(1,1,20)['1'],1900)

    def test_seed_and_budget_and_ledger(self):
        sim = self.simulator()
        self.assertEqual(sim.generate(7),sim.generate(7))
        self.assertNotEqual(sim.generate(7)['account_id'],sim.generate(8)['account_id'])
        for seed in range(100):
            a=sim.generate(seed)
            self.assertEqual(a['food_budget'],a['food_spent']+a['food_remaining'])
            self.assertEqual(a['food_spent'],sum(x['cost'].get('1',0) for x in a['upgrade_ledger']))
            self.assertEqual(a['supplied_resources']['4'],sum(x['cost']['4'] for x in a['upgrade_ledger']))
            for item in a['upgrade_ledger']:
                self.assertEqual(item['cost']['1'],sum(x['cost']['1'] for x in item['steps']))
            self.assertTrue(all(x>=0 for x in a['remaining_by_group'].values()))
            for hero in a['candidates']:
                self.assertIn(hero['level'],(1,20,30,40))
                self.assertLessEqual(hero['level'],a['stage'])
                self.assertTrue(0<=hero['star']<=5)
                self.assertEqual([e['equipment_id']//100 for e in hero['equipment']],[1,2,3,4])
                self.assertTrue(all(9<=e['enhance_level']<=11 for e in hero['equipment']))
            main=set(a['main_hero_ids'])
            for chase in (1,2):
                selected=[h['star'] for h in a['candidates'] if h['hero_id'] in main and (1 if h['hero_id']<7 else 2)==chase]
                rest=[h['star'] for h in a['candidates'] if h['hero_id'] not in main and (1 if h['hero_id']<7 else 2)==chase]
                self.assertEqual(len(selected),3)
                self.assertGreaterEqual(min(selected),max(rest))

    def test_zero_budget(self):
        a=self.simulator(food_budget=0).generate(1)
        self.assertEqual(a['food_spent'],0)
        self.assertTrue(all(h['level']==1 for h in a['candidates']))

    def test_star_cap(self):
        data=catalog()
        for row in data['stars']: row['maxLevel']=20
        a=self.simulator(data, food_budget=10000000).generate(1,40)
        self.assertTrue(all(h['level']<=20 for h in a['candidates']))

    def test_invalid_data_rejected(self):
        data=catalog(); data['equipment']=[e for e in data['equipment'] if e['slot']!=4]
        with self.assertRaises(ValueError): self.simulator(data)
        data=catalog(); data['stars'].pop()
        with self.assertRaises(ValueError): self.simulator(data)
        data=catalog(); data['heroes'][0]['maxStar']=3
        with self.assertRaises(ValueError): self.simulator(data)

    def test_invalid_equipment_excluded_and_levels_intersected(self):
        data=catalog()
        data['equipment'].append(dict(equipmentId=999,slot=1,maxLevel=30,validSet=False))
        for e in data['equipment']:
            if e['slot']==4: e['maxLevel']=9
        sim=self.simulator(data)
        self.assertEqual(sim.excluded_equipment,[dict(equipment_id=999,reason='invalid_set')])
        self.assertTrue(all(h['equipment'][3]['enhance_level']==9 for h in sim.generate(1)['candidates']))


if __name__ == '__main__':
    unittest.main()
