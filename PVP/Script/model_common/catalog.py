"""Read-only catalog construction: no writes into historical v1/v2 directories."""
from . import ROOT
import json
from pathlib import Path
from p10_pvp_v2.catalog import BattleCatalog as BaseCatalog, FeatureVocabulary
from p10_pvp_v2.account_catalog import export_snapshot_catalog
from p10_pvp_v2.attributes import AttributeCalculator
from p10_pvp_v2.stat_projection import fit_projection
from p10_pvp_v2.config import resolve


class BattleCatalog(BaseCatalog):
    @classmethod
    def export(cls, cfg):
        if cfg.sampling_mode != 'food_account':
            raise ValueError('New v2 experiments require food_account sampling')
        if not cfg.battle.snapshot:
            base = ROOT / 'out/BattleLab/DataTables'
            cfg.battle.snapshot = str(base / json.loads((base / 'current.json').read_text('utf-8'))['dir'])
        cfg.battle.snapshot = str(resolve(cfg.battle.snapshot).resolve())
        catalog_path = getattr(cfg, 'catalog_path', '')
        catalog = cls(json.loads(Path(catalog_path).read_text('utf-8')) if catalog_path
                      else export_snapshot_catalog(cfg.battle.snapshot, ROOT))
        catalog.calculator = AttributeCalculator(cfg.battle.snapshot)
        projection_path = getattr(cfg, 'projection_path', '')
        catalog.projection = (json.loads(Path(projection_path).read_text('utf-8')) if projection_path
                              else fit_projection(cfg, catalog))
        if catalog.projection['source_hashes'] != catalog.calculator.sources:
            raise ValueError('Historical projection/table fingerprint mismatch')
        return catalog
