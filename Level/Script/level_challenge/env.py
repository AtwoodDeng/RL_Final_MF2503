import copy
import gymnasium as gym
from gymnasium import spaces
from .reward_progress import ProgressReward
from .decision_router import DecisionRouter

class LevelEnv(gym.Env):
    """One episode per real stage. Technical errors abort rollout instead of becoming losses."""
    def __init__(self, bridge, encoder, configs, seeds, output, reward_config=None):
        super().__init__()
        if hasattr(encoder,'validate_bridge'):encoder.validate_bridge(bridge)
        if not configs or not seeds:
            raise ValueError("Nonempty configs/seeds required")
        self.bridge, self.encoder, self.configs, self.seeds, self.output = bridge, encoder, configs, seeds, output
        self.action_space = spaces.Discrete(encoder.kmax)
        self.observation_space = encoder.space
        self.serial = 0
        self.current = None
        self.router = DecisionRouter(encoder)
        self.reward_tracker = ProgressReward(reward_config)
    def reset(self, *, seed=None, options=None):
        super().reset(seed=seed)
        cfg = copy.deepcopy(self.configs[int(self.np_random.integers(len(self.configs)))])
        cfg["seed"] = cfg["waveSeed"] = int(self.seeds[int(self.np_random.integers(len(self.seeds)))])
        self.serial += 1
        episode = f"train_{self.serial:08d}"
        message = self.bridge.reset(cfg, self.output / episode, episode, action_timeout=300)
        self.router.records.clear()
        message, observation = self.router.advance(message,self.bridge)
        if message["type"] == "terminal":
            raise ValueError("No controlled decision; exclude this configuration from PPO")
        self.reward_tracker.reset(message)
        self.current = observation
        return self.current, {"stageId": cfg["stageId"]}
    def action_masks(self):
        return self.current["mask"].astype(bool)
    def step(self, action):
        message = self.bridge.step(int(action))
        message, observation = self.router.advance(message,self.bridge)
        reward = self.reward_tracker.step(message)
        if message["type"] == "terminal":
            self.current = self.encoder.empty()
            return self.current, reward, True, False, {"summary": message["data"]["summary"],
                "winFlag": int(message["data"]["summary"]["winTeam"] == 1)}
        self.current = observation
        return self.current, reward, False, False, {}
    def close(self):
        self.bridge.close()
