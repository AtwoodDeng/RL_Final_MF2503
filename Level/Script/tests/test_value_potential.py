"""S19 pure win-probability potential tests on constructed trajectories."""
import json
from pathlib import Path
import struct

import pytest

from level_challenge.reward_progress import ProgressReward, load_reward_config, reward_contract
from level_challenge.rewards import IncompleteEpisode


def config(**overrides):
    return dict(mode='r4_value', valueCheckpointFingerprint='a' * 64,
                valueSplit=dict(train=['team-a'], validation=['team-b'], test=['team-c'])) | overrides


def decision(probability=None):
    return dict(type='decision', data={} if probability is None else dict(probability=probability))


def terminal(win):
    return dict(type='terminal', data=dict(summary=dict(completed=True, winTeam=win)))


@pytest.mark.parametrize('win', [1, 2])
def test_zero_alpha_is_bit_identical_to_r0_and_never_predicts(win):
    def forbidden(_snapshot):
        pytest.fail('alpha=0 must bypass value inference')

    zero = dict(mode='r4_value', alpha=0)
    for r4 in (ProgressReward(zero), ProgressReward(zero, value_fn=forbidden)):
        r0 = ProgressReward(dict(mode='r0'))
        r4.reset(decision())
        r0.reset(decision())
        assert r4.initial_potential == 0.
        for message in (decision(), decision(), terminal(win)):
            assert struct.pack('!d', r4.step(message)) == struct.pack('!d', r0.step(message))


@pytest.mark.parametrize('win', [1, 2])
@pytest.mark.parametrize('alpha', [.5, 1.])
def test_pure_value_potential_telescopes_and_skips_terminal_inference(win, alpha):
    calls = []

    def predict(snapshot):
        calls.append(snapshot)
        return snapshot['probability']

    tracker = ProgressReward(config(alpha=alpha), value_fn=predict)
    # The predictor sees decision snapshots even without wave progress or a ledger.
    states = [decision(p) for p in (.25, .75, .5)]
    tracker.reset(states[0])
    assert tracker.initial_potential == .25 * alpha
    rewards = [tracker.step(state) for state in states[1:]]
    assert rewards == [.5 * alpha, -.25 * alpha]
    rewards.append(tracker.step(terminal(win)))
    base = float(win == 1)
    assert rewards[-1] == base - .5 * alpha
    assert tracker.potential == 0.
    assert sum(rewards) == base - tracker.initial_potential
    assert calls == [state['data'] for state in states]
    with pytest.raises(ValueError, match='reset'):
        tracker.step(decision(.5))


def test_invalid_terminal_preserves_pending_potential():
    tracker = ProgressReward(config(), value_fn=lambda snapshot: snapshot['probability'])
    tracker.reset(decision(.5))
    message = terminal(2)
    message['data']['summary']['timedOut'] = True
    with pytest.raises(IncompleteEpisode):
        tracker.step(message)
    assert tracker.potential == .5
    assert tracker.step(terminal(2)) == -.5


@pytest.mark.parametrize('prediction', [-.1, 1.1, float('nan'), float('inf')])
def test_injected_predictor_must_return_a_win_probability(prediction):
    tracker = ProgressReward(config(), value_fn=lambda _snapshot: prediction)
    with pytest.raises(ValueError, match='win probability'):
        tracker.reset(decision())


def test_active_value_mode_requires_callable():
    with pytest.raises(ValueError, match='injected value function'):
        ProgressReward(config())


def test_config_round_trip_and_provenance_fingerprints(monkeypatch):
    contract = reward_contract(config())
    expected = contract['rewardFingerprint']
    recorded = contract['rewardConfig']
    assert recorded['valueCheckpointFingerprint'] == 'a' * 64
    assert recorded['valueSplit'] == config()['valueSplit']
    assert 'valueWeight' not in recorded
    assert contract['combatLedgerVersion'] is None
    assert reward_contract(config(valueCheckpointFingerprint='b' * 64))['rewardFingerprint'] != expected
    changed = config()
    changed['valueSplit']['test'] = ['team-d']
    assert reward_contract(changed)['rewardFingerprint'] != expected
    monkeypatch.setattr(Path, 'read_text', lambda _path, **_kwargs: json.dumps(recorded))
    loaded = load_reward_config('reward.json')
    assert loaded == recorded
    assert reward_contract(loaded)['rewardFingerprint'] == expected


@pytest.mark.parametrize('overrides,match', [
    (dict(valueCheckpointFingerprint=''), 'valueCheckpointFingerprint'),
    (dict(valueSplit=None), 'valueSplit'),
    (dict(valueSplit=dict(train=['a'], validation=['a'], test=['b'])), 'mutually exclusive'),
    (dict(gamma=.99), 'gamma=1'),
    (dict(terminalBonus=1.), 'only supported for R1'),
    (dict(valueWeight=.5), 'uses alpha'),
])
def test_invalid_config_rejected(overrides, match):
    with pytest.raises(ValueError, match=match):
        reward_contract(config(**overrides))


@pytest.mark.filterwarnings('ignore:reward mode .* is deprecated:DeprecationWarning')
@pytest.mark.parametrize('legacy,expected', [
    (dict(mode='r0'), '1357614c545d96ea5f5fe70a284754129042fed52d4d9e69ce8ea318a5efbc0d'),
    (dict(mode='r1_equal'), 'efaea03c54e03b2c6335dbd463a88a3506e454d58716787420bbb61c7abb9a0a'),
    (dict(mode='r1_weighted'), '74c0460ff5764ead19ec008a52471ed11e6b084ca362e2fc468450c88162b004'),
    (dict(mode='r2'), 'b1e075eacd411285f6033903d365483450389be217fc8e2214ef607388047677'),
    (dict(mode='r3'), '40f843336620dc84f898b5d42234fc67567c2d0bd05017b7d3e33808a26352e9'),
    (dict(mode='r3', valueWeight=.25), 'f7efb7811412f1d3818d04e01bce6282f43f82346c6a802987afc0e067919273'),
])
def test_legacy_fingerprints_are_unchanged(legacy, expected):
    assert reward_contract(legacy)['rewardFingerprint'] == expected
