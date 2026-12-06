from pathlib import Path
import json
import unittest
from unittest.mock import patch
from p10_pvp_rl.account_catalog import Reader, export_snapshot_catalog
from p10_pvp_rl.account_simulator import AccountSimulator


class CatalogTests(unittest.TestCase):
    def test_integer_and_truncation(self):
        self.assertEqual(Reader(bytes([172,2])).integer(),300)
        self.assertEqual(Reader(bytes([255,255,255,255,15])).integer(),-1)
        self.assertEqual(Reader(bytes([3])+b'abc').string(),'abc')
        for raw in (bytes([128]),bytes([255]*5)):
            with self.assertRaises(ValueError): Reader(raw).integer()
        with self.assertRaises(ValueError): Reader(bytes([5])+b'abc').string()

    def test_real_snapshot_read_only(self):
        repo=Path(__file__).resolve().parents[4]
        pointer=repo/'out/BattleLab/DataTables/current.json'
        if not pointer.exists(): self.skipTest('No local table snapshot')
        snapshot=pointer.parent/json.loads(pointer.read_text(encoding='utf-8'))['dir']
        catalog=export_snapshot_catalog(snapshot,repo)
        self.assertEqual(catalog['accountCatalogVersion'],'python_bytes_v1')
        self.assertEqual(len(catalog['sources']),7)
        from p10_pvp_rl.config import TrainingConfig
        from p10_pvp_rl.catalog import BattleCatalog
        cfg=TrainingConfig(sampling_mode='food_account')
        cfg.battle.snapshot=str(snapshot)
        with patch('subprocess.run',side_effect=AssertionError('Account catalog must not run C#')):
            self.assertEqual(BattleCatalog.export(cfg).data,catalog)
        sim=AccountSimulator(catalog)
        for stage in (20,30,40):
            account=sim.generate(20261127,stage)
            self.assertEqual(len(account['candidates']),12)
            self.assertEqual(account['food_budget'],account['food_spent']+account['food_remaining'])
            self.assertTrue(all(len(h['equipment'])==4 for h in account['candidates']))


if __name__=='__main__': unittest.main()
