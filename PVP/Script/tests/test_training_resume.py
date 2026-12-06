import pytest
import torch
from sb3_contrib import MaskablePPO
from p10_pvp_rl.policy import CandidateMaskablePolicy
from p10_pvp_rl.checkpoint import CheckpointManager

def test_checkpoint_resume(env,context,tmp_path):
    cfg,_,vocab,_=context
    model=MaskablePPO(CandidateMaskablePolicy,env,n_steps=12,batch_size=12,n_epochs=1,device='cpu')
    model.learn(12); manager=CheckpointManager(tmp_path)
    folder=manager.save_latest(model,{'version':1},cfg,vocab,[env.get_state()],1)
    assert manager.resolve(tmp_path)==folder
    manager.validate_manifest(folder,{'version':1})
    with pytest.raises(ValueError): manager.validate_manifest(folder,{'version':2})
    state=manager.load_state(folder); assert state['update']==1
    loaded=MaskablePPO.load(folder/'model.zip',env=env)
    loaded.learn(12,reset_num_timesteps=False); assert loaded.num_timesteps==24
    assert not (tmp_path/'best.json').exists()
