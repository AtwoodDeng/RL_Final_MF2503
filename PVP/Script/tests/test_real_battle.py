"""Integration checks against the built C# Harness and current immutable snapshot."""
import copy
import json
import subprocess
from pathlib import Path
import pytest
from p10_pvp_rl.config import REPO,TrainingConfig,resolve
from p10_pvp_rl.catalog import BattleCatalog
from p10_pvp_rl.cases import CaseDataset
from p10_pvp_rl.schemas import DraftState,BattleResult
from p10_pvp_rl.rules import DraftRules
from p10_pvp_rl.battle_config import ArenaBattleConfigBuilder
from p10_pvp_rl.battle_client import BattleLabProcess

def test_real_catalog_parity_and_timeout(tmp_path):
    cfg=TrainingConfig(); cfg.train_cases=2; cfg.validation_cases=2; cfg.test_cases=2
    current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
    cfg.battle.snapshot=str(REPO/'out/BattleLab/DataTables'/current['dir'])
    catalog=BattleCatalog.export(cfg); ds=CaseDataset.generate(cfg,catalog)
    rules=DraftRules(catalog); state=DraftState(ds.cases[0])
    for _ in range(6): rules.apply(state,int(rules.action_mask(state).nonzero()[0][0]))
    a=ArenaBattleConfigBuilder(cfg.battle,catalog).build(state.case,state.selected_slots)
    b=copy.deepcopy(a); b['seed']+=11
    client=BattleLabProcess(cfg.battle,tmp_path/'harness.log')
    try:
        first=client.request(a,15); client.request(b,15); third=client.request(a,15)
        assert BattleResult(first).valid and first==third
        path=tmp_path/'config.json';path.write_text(json.dumps(a),encoding='utf-8')
        proc=subprocess.run(['dotnet',str(resolve(cfg.battle.harness)),'--config',str(path),'--out',str(tmp_path/'single')],
                            capture_output=True,timeout=20)
        assert proc.returncode==0
        single=json.loads((tmp_path/'single/summary.json').read_text(encoding='utf-8'))
        for k in ['winTeam','frames','exitReason','completed']: assert single[k]==first[k]
        time_limit=copy.deepcopy(a);time_limit['arenaTimeLimitSeconds']=1
        end=client.request(time_limit,15)
        assert BattleResult(end).valid and end['winTeam']==2 and end['exitReason']=='ArenaTimeLimit'
        guard=copy.deepcopy(a);guard['arenaTimeLimitSeconds']=0;guard['maxFrames']=1
        end=client.request(guard,15)
        assert not BattleResult(end).valid and end['timedOut'] and end['errors'], '\n'.join(end['errors'])
        invalid=copy.deepcopy(a);invalid['playerUnits'][0]['posRow']='Back'
        assert not BattleResult(client.request(invalid,15)).valid
        assert client.request(a,15)==first
    finally: client.close()
