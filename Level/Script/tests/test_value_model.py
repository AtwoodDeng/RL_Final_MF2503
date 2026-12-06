"""Check the value model's observation wiring and the offline metrics."""
import numpy as np
import pytest
import torch

from Evaluate.evaluate_value import auc
from Report.report_value import ranking_stability
from level_challenge.value_model import ValueNetwork, build_encoder


def test_v9_value_model_uses_state_residual():
    encoder, _, _, _ = build_encoder('v9-RH')
    model = ValueNetwork(encoder.space, encoder.representation)
    assert model.backbone.state_branch is not None
    obs = encoder.empty()
    obs['state_extra'].fill(1.)
    batch = {key: torch.from_numpy(value).unsqueeze(0) for key, value in obs.items()}
    model(batch).sum().backward()
    gradient = model.backbone.state_branch[-1].weight.grad
    assert gradient is not None and torch.count_nonzero(gradient).item() > 0
    assert 0 < model.predict_value(obs) < 1
    base, _, _, _ = build_encoder('v4')
    assert ValueNetwork(base.space, base.representation).backbone.state_branch is None


def test_auc_counts_ties_and_single_class():
    assert auc([0, 1, 0, 1], [0., .5, .5, 1.]) == .875
    assert auc([1, 1], [.1, .2]) is None


def test_checkpoint_rank_stability_is_paired_by_case():
    def cases(win_flags, predictions):
        return [dict(caseId=f'case-{i}', teamId=f'team-{i}', winFlag=win, predictedWin=probability)
                for i, (win, probability) in enumerate(zip(win_flags, predictions))]
    checkpoint_a = cases([1, 0, 0], [.8, .8, .8])
    checkpoint_b = cases([0, 1, 0], [.6, .6, .6])
    result = ranking_stability(dict(a=checkpoint_a, b=checkpoint_b[::-1]), replicates=64)
    assert result['predictedWin']['best'] == ['a']
    assert result['winFlag']['best'] == ['a', 'b']
    assert result['predictedWin']['checkpoints']['a']['rankVariance'] == 0
    assert np.isfinite(result['winFlag']['checkpoints']['a']['rankVariance'])
    with pytest.raises(ValueError, match='fixed cases'):
        ranking_stability(dict(a=checkpoint_a, b=checkpoint_b[:-1]))
