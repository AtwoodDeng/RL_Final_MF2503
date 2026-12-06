from Train.train_original_100k import campaign_parameters, OPTIONS
from level_challenge.reward_progress import reward_contract


def test_requested_schedule_has_finite_separate_budgets_and_original_reward():
    config = campaign_parameters()
    assert config['evaluationSteps'] == list(range(0, 100001, 5000))
    assert config['limits']['total'] == 57638
    assert sum(v for k,v in config['limits'].items() if k != 'total') == 57638
    for stage in config['stages']:
        assert config['limits'][f'{stage}.eval'] == 400 * len(config['evaluationSteps'])
        assert config['limits'][f'{stage}.replay'] == len(config['evaluationSteps']) - 2
        assert config['limits'][f'{stage}.random'] == 400
    assert not OPTIONS['skillDamageInput']['enabled']
    assert not OPTIONS['reward']['enabled']
    assert reward_contract(OPTIONS['reward'])['rewardConfig']['mode'] == 'r0'
