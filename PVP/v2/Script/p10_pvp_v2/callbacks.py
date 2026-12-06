import time
from stable_baselines3.common.callbacks import BaseCallback

class WallClockBudget:
    def __init__(self,seconds,reserve):
        self.started=time.monotonic(); self.deadline=self.started+seconds; self.reserve=reserve
    def remaining_s(self): return max(0,self.deadline-time.monotonic())
    def can_start_rollout(self,estimate_s): return self.remaining_s()>self.reserve+estimate_s
    @property
    def training_deadline(self): return self.deadline-self.reserve

class TrainingLifecycleCallback(BaseCallback):
    def __init__(self,budget): super().__init__(); self.budget=budget
    def _on_step(self): return time.monotonic()<self.budget.training_deadline
