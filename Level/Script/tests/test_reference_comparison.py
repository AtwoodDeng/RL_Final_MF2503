import copy
import pytest
from Train.train_reference_comparison import ComparisonReward, win_flag, validate_episode_return
from level_challenge.reward_progress import LEDGER_VERSION, ProgressReward
from level_challenge.rewards import IncompleteEpisode


def test_legacy_timeout_is_local_and_preserves_raw_data():
    decision = dict(type='decision', episodeId='e', data=dict(combatLedger=dict(
        version=LEDGER_VERSION, episodeId='e', fights=[])))
    tracker = ComparisonReward(dict(mode='r2', alpha=.1))
    strict = ProgressReward(dict(mode='r2', alpha=.1))
    tracker.reset(decision)
    strict.reset(decision)
    decision['data']['combatLedger']['fights'].append(dict(fightInstanceId='e:fight:1',
        difficulty='elite', source='mainline', completed=True, winTeam=1, settledFrame=100))
    earned = tracker.step(decision)
    strict.step(decision)
    terminal = copy.deepcopy(decision)
    terminal.update(type='terminal')
    terminal['data']['summary'] = dict(timedOut=True, completed=False, winTeam=0, errors=['超过 maxFrames=27000'], exitReason='MaxFramesExceeded')
    original = copy.deepcopy(terminal)
    assert earned + tracker.step(terminal) == pytest.approx(0)
    assert win_flag(terminal) == 0
    assert terminal == original
    with pytest.raises(IncompleteEpisode): strict.step(terminal)
    terminal['data']['summary']['exitReason'] = 'ActionTimeout'
    with pytest.raises(IncompleteEpisode): win_flag(terminal)
    terminal['data']['summary'].update(exitReason='MaxFramesExceeded', errors=['unexpected error'])
    with pytest.raises(IncompleteEpisode): win_flag(terminal)


@pytest.mark.parametrize('outcome', ['win', 'loss', 'timeout'])
def test_weighted_rewards_keep_earned_points_and_settle_final_batch(outcome):
    from test_reward_progress import message, fight
    tracker = ComparisonReward(dict(mode='r1_weighted', terminalBonus=0))
    tracker.reset(message())
    rows = [fight(str(i)) for i in range(7)] + [fight('elite1', 'elite'), fight('elite2', 'elite')]
    earned = tracker.step(message(rows))
    assert earned == 13
    assert tracker.step(message(rows)) == 0
    # A normal fight can finish before a later battle times out in the same step.
    final_rows = rows + ([fight('boss', 'boss')] if outcome == 'win' else
                        [fight('late')] if outcome == 'timeout' else [fight('lost', 'boss', win=2)])
    terminal = message(final_rows, win=1 if outcome == 'win' else 2)
    if outcome == 'timeout':
        terminal['data']['summary'].update(completed=False, timedOut=True, winTeam=0,
            errors=['超过 maxFrames=27000'], exitReason='MaxFramesExceeded')
    original = copy.deepcopy(terminal)
    reward = tracker.step(terminal)
    assert reward == {'win':10, 'loss':0, 'timeout':1}[outcome]
    assert terminal == original
    validate_episode_return(tracker, earned + reward, terminal)
    assert win_flag(terminal) == int(outcome == 'win')
    with pytest.raises(ValueError): validate_episode_return(tracker, earned + reward + 1, terminal)
    with pytest.raises(ValueError): tracker.step(terminal)
