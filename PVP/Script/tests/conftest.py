import sys
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import pytest
from p10_pvp_rl.config import TrainingConfig
from p10_pvp_rl.catalog import BattleCatalog,FeatureVocabulary
from p10_pvp_rl.cases import CaseDataset,FixedCaseSampler
from p10_pvp_rl.rules import DraftRules
from p10_pvp_rl.observation import SlimObservationEncoder
from p10_pvp_rl.battle_config import ArenaBattleConfigBuilder
from p10_pvp_rl.env import PvpDraftEnv
from p10_pvp_rl.schemas import BattleResult

@pytest.fixture
def context():
    cfg=TrainingConfig(); cfg.hero_ids=list(range(1,13)); cfg.equipment_id=101
    cat=BattleCatalog({'arenaTimeSeconds':180,'heroes':[{'heroId':i,'chaseType':1 if i<=6 else 2} for i in range(1,13)],
                      'equipment':[{'equipmentId':101,'slot':1,'maxLevel':30}]})
    vocab=FeatureVocabulary.fit(cat); dataset=CaseDataset.generate(cfg,cat)
    return cfg,cat,vocab,dataset

class FakeBattleService:
    calls=0; hits=0; errors=0
    def simulate(self,request):
        self.calls+=1
        return BattleResult({'completed':True,'winTeam':1,'errors':[],'timedOut':False},False,'fake')
    def close(self): pass

@pytest.fixture
def env(context):
    cfg,cat,vocab,ds=context
    return PvpDraftEnv(FixedCaseSampler(ds.split('train'),0),SlimObservationEncoder(vocab),DraftRules(cat),
                       ArenaBattleConfigBuilder(cfg.battle,cat),FakeBattleService())
