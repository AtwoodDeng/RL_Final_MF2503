import copy
import pytest
from level_challenge.reward_progress import ProgressReward, LEDGER_VERSION, reward_contract
from level_challenge.rewards import IncompleteEpisode


def fight(key, difficulty='normal', source='mainline', win=1):
    return dict(fightInstanceId=key, difficulty=difficulty, source=source,
                completed=True, winTeam=win, settledFrame=100)


def message(rows=(), win=None, episode='e'):
    data = dict(combatLedger=dict(version=LEDGER_VERSION, episodeId=episode, fights=list(rows)))
    if win is not None:
        data['summary'] = dict(completed=True, timedOut=False, errors=[], winTeam=win)
    return dict(type='decision' if win is None else 'terminal', episodeId=episode, data=data)


@pytest.mark.parametrize('win', [1, 2])
def test_potential_telescopes_including_terminal_loss(win):
    tracker = ProgressReward(dict(mode='r2', alpha=.1))
    before = fight('before', 'boss')
    tracker.reset(message([before]))
    rows = [before, fight('a'), fight('b', 'elite'), fight('extra', 'boss', 'extra')]
    rewards = [tracker.step(message(rows)), tracker.step(message(rows))]
    rewards.append(tracker.step(message(rows + [fight('c', 'boss')], win=win)))
    assert rewards[0] == pytest.approx(.4)
    assert rewards[1] == 0
    assert sum(rewards) == pytest.approx(float(win == 1))
    assert rewards[-1] == pytest.approx(float(win == 1) - .4)
    with pytest.raises(ValueError, match='reset'):
        tracker.step(message(rows))


@pytest.mark.parametrize('mode,expected', [('r1_equal', 3.), ('r1_weighted', 14.)])
def test_all_new_combats_between_decisions_and_final_batch(mode, expected):
    tracker = ProgressReward(dict(mode=mode))
    tracker.reset(message())
    rows = [fight('a'), fight('b', 'elite')]
    result = tracker.step(message(rows))
    assert tracker.step(message(rows)) == 0
    result += tracker.step(message(rows + [fight('c', 'boss'), fight('d', win=2)], win=2))
    assert result == expected


def test_technical_terminal_is_not_loss_or_potential_reset():
    tracker = ProgressReward(dict(mode='r2'))
    tracker.reset(message())
    rows = [fight('a')]
    assert tracker.step(message(rows)) == 1
    bad = message(rows, win=2)
    bad['data']['summary']['timedOut'] = True
    with pytest.raises(IncompleteEpisode):
        tracker.step(bad)
    assert tracker.potential == 1


@pytest.mark.parametrize('bad', [message([]), message([fight('a', win=2)]), message([fight('a')], episode='other')])
def test_ledger_is_immutable_and_cumulative(bad):
    tracker = ProgressReward(dict(mode='r2'))
    tracker.reset(message([fight('a')]))
    with pytest.raises(ValueError):
        tracker.step(bad)


def test_no_inference_from_wave_index_and_no_duplicate_instances():
    tracker = ProgressReward(dict(mode='r2'))
    with pytest.raises(ValueError, match='ledger'):
        tracker.reset(dict(type='decision', data={'progress': {'waveIndex': 10}}))
    with pytest.raises(ValueError, match='duplicate'):
        tracker.reset(message([fight('a'), fight('a')]))
    with pytest.raises(ValueError, match='difficulty'):
        tracker.reset(message([fight('a', 'unknown')]))


def test_r0_backwards_compatible_and_configuration_fingerprinted():
    # R0 is no longer the default (S23 made R3 the default), but it must still
    # behave exactly as before when selected explicitly, and stay the control arm.
    tracker = ProgressReward(dict(mode='r0'))
    tracker.reset(dict(type='decision', data={}))
    assert tracker.step(dict(type='decision', data={})) == 0
    assert tracker.step(message(win=1)) == 1
    assert reward_contract(dict(mode='r2'))['rewardFingerprint'] != reward_contract(dict(mode='r0'))['rewardFingerprint']
    for config in [dict(mode='bad'), dict(mode='r2', gamma=.99), dict(alpha=float('nan')),
                   dict(mode='r2', terminalBonus=1), dict(unknown=True)]:
        with pytest.raises(ValueError):
            ProgressReward(config)


def test_reward_switch_off_overrides_saved_parameters_without_ledger():
    tracker = ProgressReward(dict(enabled=False, mode='r1_weighted', terminalBonus=10))
    tracker.reset(dict(type='decision', data={}))
    assert tracker.step(message(win=1)) == 1


def test_replay_normalizes_only_episode_identity():
    from level_challenge.evaluation import replay_snapshot
    a=message([fight('e:fight:1')])['data']
    b=message([fight('other:fight:1')],episode='other')['data']
    assert replay_snapshot(a)==replay_snapshot(b)
    b['combatLedger']['fights'][0]['winTeam']=2
    assert replay_snapshot(a)!=replay_snapshot(b)


def test_r1_bonus_is_explicit_and_reset_clears_history():
    tracker = ProgressReward(dict(mode='r1_weighted', terminalBonus=2))
    tracker.reset(message())
    assert tracker.step(message([fight('a')], win=1)) == 3
    tracker.reset(message(episode='new'))
    assert tracker.step(message([fight('a')], win=2, episode='new')) == 1


def test_environment_and_evaluation_separate_return_from_win(tmp_path):
    import numpy as np
    from gymnasium import spaces
    from level_challenge.env import LevelEnv
    from level_challenge.trainer import evaluate_model

    class Encoder:
        schema = {}
        kmax = 1
        space = spaces.Dict({'mask': spaces.Box(0, 1, (1,), dtype=np.float32)})
        def encode(self, data): return {'mask': np.ones(1, dtype=np.float32)}
        def empty(self): return {'mask': np.zeros(1, dtype=np.float32)}

    class Bridge:
        def reset(self, *args, **kwargs): return message()
        def step(self, action): return message([fight('a', 'boss')], win=2)

    class Model:
        def predict(self, *args, **kwargs): return 0, None

    config = dict(mode='r1_weighted')
    env = LevelEnv(Bridge(), Encoder(), [{'stageId': 1}], [1], tmp_path, config)
    env.reset(seed=1)
    _, reward, done, truncated, info = env.step(0)
    assert (reward, done, truncated, info['winFlag']) == (10., True, False, 0)
    rows = evaluate_model(Model(), Bridge(), Encoder(), [{'stageId': 1}], [1], tmp_path, 'test', reward_config=config)
    assert rows[0]['reward'] == 10 and rows[0]['winFlag'] == 0
