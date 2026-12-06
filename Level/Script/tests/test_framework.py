import copy
import numpy as np
import pytest
import torch
from level_challenge.observation import fit_schema, ObservationEncoder
from level_challenge.policy import CandidateNetwork, CandidatePolicy
from level_challenge.bridge import BattleBridge, ProtocolError
from level_challenge.rewards import terminal_reward, IncompleteEpisode
from level_challenge.evaluation import choose

def decision():
    empty = {"template":"None", "status":"NotApplicable", "referenceStatus":"NotApplicable",
             "hasReference":False,"references":[],"modifiers":[]}
    main = {"template":"PropertySkill", "status":"Valid", "referenceStatus":"NotApplicable",
            "hasReference":False,"references":[],"modifiers":[{"property":"Attack","opId":1,
            "level":1,"rawValue":0,"isTeamProperty":False,"status":"Valid"}]}
    return {"progress":{"phase":"Stat", "waveIndex":1,"roundIndex":0,"roundStatus":"Valid"},
            "resources":{"status":"Valid","level":1,"lucky":0,"exp":0,"refreshCount":0,"tickets":0},
            "team":[{"slot":0,"unitId":"101","status":"Valid","alive":True,"level":1,"star":0,
                     "hp":100,"hpMax":100,"posRow":"Front","posIndex":1,"properties":{"Attack":10},
                     "installedSkills":["attack", "SS_AutoGenSkill_seed_123"]}],
            "candidates":[{"candidateIndex":i,"payload":i,"key":f"card{i}","rawCardKey":f"AutoGen_seed_{i}",
                           "target":"101","rarity":i+1,"category":"HeroProperty","status":"Valid",
                           "selectable":True,"main":copy.deepcopy(main),"secondary":copy.deepcopy(empty)} for i in range(3)],
            "mask":[True,True,True]}

def test_schema_shapes_zero_and_missing():
    data = decision()
    encoder = ObservationEncoder(fit_schema([data]))
    obs = encoder.encode(data)
    assert encoder.space.contains(obs)
    missing = copy.deepcopy(data)
    missing["candidates"][0]["main"]["status"] = "Missing"
    with pytest.raises(ValueError, match="Incomplete"):
        encoder.encode(missing)
    assert not np.array_equal(obs["candidates"], encoder.encode(missing, strict=False)["candidates"])

def test_no_seed_or_dynamic_key_features():
    data = decision()
    schema = fit_schema([data])
    assert not any("AutoGen" in key for key in schema["skills"])
    encoder = ObservationEncoder(schema)
    changed = copy.deepcopy(data)
    changed["seed"] = 999
    changed["episodeId"] = "other"
    for card in changed["candidates"]:
        card["key"] = card["rawCardKey"] = "another_rng_key"
    for key in encoder.encode(data):
        np.testing.assert_array_equal(encoder.encode(data)[key], encoder.encode(changed)[key])

def test_permutation_equivariance_and_value_invariance():
    data = decision()
    encoder = ObservationEncoder(fit_schema([data]))
    net = CandidateNetwork(encoder.space.spaces)
    obs = {key:torch.as_tensor(value[None]) for key,value in encoder.encode(data).items()}
    logits, value = net(obs)
    permutation = [2,0,1]
    shuffled = dict(obs, candidates=obs["candidates"][:,permutation],mask=obs["mask"][:,permutation])
    new_logits, new_value = net(shuffled)
    torch.testing.assert_close(logits[:,permutation], new_logits)
    torch.testing.assert_close(value, new_value)

def test_masked_policy_and_checkpoint(tmp_path):
    from sb3_contrib import MaskablePPO
    import gymnasium as gym
    class UnitEnv(gym.Env):
        def __init__(self):
            self.encoder = ObservationEncoder(fit_schema([decision()]))
            self.observation_space = self.encoder.space
            self.action_space = gym.spaces.Discrete(3)
        def action_masks(self):
            return np.asarray([False,True,False])
        def reset(self, *, seed=None, options=None):
            super().reset(seed=seed)
            self.obs = self.encoder.encode(decision())
            self.obs["mask"] = np.asarray([0,1,0],dtype=np.float32)
            return self.obs, {}
        def step(self, action):
            assert action == 1
            return self.obs, 1., True, False, {}
    env = UnitEnv()
    model = MaskablePPO(CandidatePolicy, env, n_steps=4, batch_size=4, n_epochs=1, device="cpu", seed=7)
    model.learn(8)
    obs,_ = env.reset()
    assert int(model.predict(obs, action_masks=env.action_masks())[0]) == 1
    path = tmp_path / "policy.zip"
    model.save(path)
    loaded = MaskablePPO.load(path)
    assert int(loaded.predict(obs, action_masks=env.action_masks())[0]) == 1

@pytest.mark.parametrize("summary", [
    {"completed":False,"timedOut":True,"winTeam":0},
    {"completed":False,"timedOut":False,"winTeam":0,"exitReason":"BlockDeadlock"},
    {"completed":True,"timedOut":False,"winTeam":0},
    {"completed":True,"timedOut":False,"winTeam":1,"errors":["error"]},
])
def test_failures_not_game_losses(summary):
    with pytest.raises(IncompleteEpisode):
        terminal_reward({"data":{"summary":summary}})

def test_strict_index_rejection():
    bridge = BattleBridge.__new__(BattleBridge)
    bridge.pending = {"data":{"mask":[True,False]}}
    for index in (-1,2,1,True,0.5):
        with pytest.raises(ProtocolError):
            bridge.step(index)

def test_capacity_never_silently_truncates():
    data = decision()
    encoder = ObservationEncoder(fit_schema([data]))
    data["candidates"].append(copy.deepcopy(data["candidates"][0]))
    data["mask"].append(True)
    with pytest.raises(ValueError, match="capacity"):
        encoder.encode(data)

def test_probability_mask_empty_and_unknown_are_distinct():
    data = decision()
    encoder = ObservationEncoder(fit_schema([data]))
    data["candidates"][0]["main"]["modifiers"][0]["status"] = "Unknown"
    with pytest.raises(ValueError, match="Unknown modifier"):
        encoder.encode(data)
