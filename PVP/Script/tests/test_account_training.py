import copy
import json
import numpy as np
from test_account_simulator import catalog as account_catalog
from p10_pvp_rl.account_simulator import AccountConfig
from p10_pvp_rl.catalog import BattleCatalog, FeatureVocabulary
from p10_pvp_rl.cases import AccountCaseSampler, CaseDataset, opponent_partition
from p10_pvp_rl.config import TrainingConfig
from p10_pvp_rl.env import PvpDraftEnv
from p10_pvp_rl.observation import SlimObservationEncoder
from p10_pvp_rl.rules import DraftRules
from p10_pvp_rl.battle_config import ArenaBattleConfigBuilder
from conftest import FakeBattleService


def setup():
    data=account_catalog(); data['arenaTimeSeconds']=180
    cat=BattleCatalog(data)
    cfg=TrainingConfig(hero_ids=list(range(1,13)),sampling_mode='food_account',
                       account=AccountConfig(hero_ids=tuple(range(1,13))),
                       train_cases=4,validation_cases=4,test_cases=4)
    return cfg,cat


def test_dynamic_frozen_evaluation_and_roster_split(tmp_path):
    cfg,cat=setup()
    ds=CaseDataset.generate(cfg,cat)
    assert ds.cases==CaseDataset.generate(cfg,cat).cases
    ds.save(tmp_path/'cases.jsonl')
    assert ds.cases==CaseDataset.load(tmp_path/'cases.jsonl').cases
    for case in ds.cases:
        DraftRules(cat).validate_case(case)
        ids=[h.hero_id for h in case.opponent_slots]
        assert opponent_partition(ids,cat.chase_type)==case.split
        assert opponent_partition(ids[::-1],cat.chase_type)==case.split
        assert len(case.metadata['enemy_account']['candidates'])==12
        assert case.metadata['own_account']['seed']!=case.metadata['enemy_account']['seed']
    sampler=AccountCaseSampler(cat,cfg.account,10)
    assert sampler.sample()!=sampler.sample()
    state=json.loads(json.dumps(sampler.get_state()))
    next_case=sampler.sample()
    sampler.set_state(state)
    assert sampler.sample()==next_case


def test_mid_draft_restore_and_next_account():
    cfg,cat=setup()
    def make():
        return PvpDraftEnv(AccountCaseSampler(cat,cfg.account,12),
            SlimObservationEncoder(FeatureVocabulary.fit(cat)),DraftRules(cat),
            ArenaBattleConfigBuilder(cfg.battle,cat),FakeBattleService())
    a,b=make(),make()
    try:
        a.reset()
        for _ in range(2): a.step(int(np.flatnonzero(a.action_masks())[0]))
        state=json.loads(json.dumps(a.get_state()))
        actual=b.set_state(state)
        expected=a.encoder.encode(a.state)
        for key in actual: np.testing.assert_array_equal(actual[key],expected[key])
        for _ in range(4):
            action=int(np.flatnonzero(a.action_masks())[0])
            aa=a.step(action); bb=b.step(action)
            assert aa[1:]==bb[1:]
        a.reset(); b.reset()
        assert a.state.case==b.state.case
    finally: a.close(); b.close()


def test_config_roundtrip(tmp_path):
    cfg,_=setup()
    path=tmp_path/'config.json'; path.write_text(json.dumps(cfg.to_dict()))
    loaded=TrainingConfig.load(path)
    assert loaded.sampling_mode=='food_account'
    assert loaded.account.food_budget is None
    assert list(loaded.account.stages)==[20,30,40]
