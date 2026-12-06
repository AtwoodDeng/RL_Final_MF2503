import json
import pytest
from level_challenge.reward_progress import load_reward_config, ProgressReward
from test_reward_progress import fight, message

def config():
    return dict(enabled=True,mode='r1_weighted',weights=dict(normal=2,elite=5,boss=11),alpha=1,terminalBonus=7,gamma=1)

def test_json_values_drive_actual_settlement(tmp_path):
    path=tmp_path/'reward.json';path.write_text(json.dumps(config()),encoding='utf-8')
    tracker=ProgressReward(load_reward_config(path));tracker.reset(message())
    assert tracker.step(message([fight('a'),fight('b','elite'),fight('c','boss')],win=1))==25

@pytest.mark.parametrize('mutation', ['missing','typo','negative','gamma'])
def test_invalid_json_fails_before_training(tmp_path,mutation):
    value=config()
    if mutation=='missing':value.pop('terminalBonus')
    if mutation=='typo':value['terminalBonuss']=value.pop('terminalBonus')
    if mutation=='negative':value['weights']['boss']=-1
    if mutation=='gamma':value['gamma']=.99
    path=tmp_path/'reward.json';path.write_text(json.dumps(value),encoding='utf-8')
    with pytest.raises(ValueError):load_reward_config(path)
