"""Evaluation must not change the stochastic training stream or policy mode."""
from types import SimpleNamespace
import random
import numpy as np
import pytest
import torch
import Train.train_minimal_events_recorded as recorded


@pytest.mark.parametrize('fail', [False, True])
def test_evaluation_restores_rng_and_policy_mode(tmp_path, monkeypatch, fail):
    class Bridge:
        def __init__(self, *args, **kwargs): pass
        def __enter__(self): return self
        def __exit__(self, *args): pass

    class Policy:
        training = True
        def set_training_mode(self, mode): self.training = mode

    model = SimpleNamespace(num_timesteps=10, policy=Policy())
    def evaluate_model(*args, **kwargs):
        random.random(); np.random.random(); torch.rand(3)
        model.policy.set_training_mode(False)
        if fail:
            raise RuntimeError('evaluation failed')
        return [dict(reward=10., winFlag=1, stageId=663111, seed=1, decisions=2, hostDecisions=0)]

    monkeypatch.setattr(recorded, 'BattleBridge', Bridge)
    monkeypatch.setattr(recorded, 'evaluate_model', evaluate_model)
    random.seed(123); np.random.seed(123); torch.manual_seed(123)
    expected = random.random(), np.random.random(), torch.rand(3)
    random.seed(123); np.random.seed(123); torch.manual_seed(123)
    history = []
    call = lambda: recorded.evaluate(SimpleNamespace(path=tmp_path), 'test', model, None, [], None, [1], history)
    if fail:
        with pytest.raises(RuntimeError): call()
        assert not history
    else:
        call()
        assert history[0]['step'] == 10
        assert history[0]['winRate'] == 1.
    assert model.policy.training
    assert random.random() == expected[0]
    assert np.random.random() == expected[1]
    assert torch.equal(torch.rand(3), expected[2])
