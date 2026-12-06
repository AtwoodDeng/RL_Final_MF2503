"""S23 R3 wave-progress potential: numeric acceptance tests.

No combat is started; every case is a constructed protocol message.
"""
import copy
import json
import warnings

import pytest

from level_challenge.progress_potential import EPS, wave_process
from level_challenge.reward_progress import (DEFAULT_MODE, LEDGER_VERSION, ProgressReward,
                                             load_reward_config, reward_config,
                                             reward_contract)


def decision(wave, total=50, win=None, episode='e', ledger=None):
    data = dict(progress=dict(stageId=667501, waveIndex=wave, totalWaves=total))
    if ledger is not None:
        data['combatLedger'] = ledger
    if win is not None:
        data['summary'] = dict(completed=True, timedOut=False, errors=[], winTeam=win)
    return dict(type='decision' if win is None else 'terminal', episodeId=episode, data=data)


def tracker(**config):
    return ProgressReward(dict(mode='r3', **config))


# --- 1. r0 / r1 / r2 fingerprints are untouched ------------------------------

def test_historical_fingerprints_unchanged():
    # Digests read from real run parameters before S23; must not move.
    cases = [
        (dict(enabled=False, mode='r0', weights=dict(normal=1, elite=3, boss=10),
              alpha=1, terminalBonus=0., gamma=1),
         '2026ba257bc214edd199bbd9372e6ee2ca3ddc0c39b486ca4c3bc09db5196a22'),
    ]
    for config, expected in cases:
        assert reward_contract(config)['rewardFingerprint'] == expected


def test_value_weight_only_enters_r3_digest():
    base = reward_contract(dict(mode='r0'))['rewardFingerprint']
    assert reward_contract(dict(mode='r0'))['rewardFingerprint'] == base
    assert 'valueWeight' not in reward_contract(dict(mode='r0'))['rewardConfig']
    assert 'valueWeight' in reward_contract(dict(mode='r3'))['rewardConfig']
    assert reward_contract(dict(mode='r3'))['rewardConfig']['valueWeight'] == 0.


# --- 1b. default mode and deprecation status -------------------------------

def test_r3_is_the_default_mode():
    config = reward_config()
    assert config['mode'] == DEFAULT_MODE == 'r3'
    assert config['enabled'] is True and config['alpha'] == 1 and config['valueWeight'] == 0.
    assert reward_contract()['rewardConfig']['mode'] == 'r3'
    assert reward_contract()['combatLedgerVersion'] is None      # R3 needs no ledger


def test_retired_modes_are_marked_not_deleted():
    contract = reward_contract()
    assert contract['defaultMode'] == 'r3'
    assert set(contract['deprecatedModes']) == {'r1_equal', 'r1_weighted', 'r2'}
    assert contract['controlModes'] == ['r0']
    assert contract['deprecation'] is None                       # r3 itself is current
    # r0 is the control, not retired: R3 at alpha=0 is exactly R0.
    assert 'r0' not in contract['deprecatedModes']
    for mode in contract['deprecatedModes']:
        other = reward_contract(dict(mode=mode))
        assert other['deprecation'], mode
        assert other['rewardConfig']['mode'] == mode             # still implemented


def test_retired_mode_emits_a_deprecation_warning():
    with pytest.warns(DeprecationWarning, match='deprecated'):
        reward_config(dict(mode='r2'))
    with pytest.warns(DeprecationWarning, match='deprecated'):
        reward_config(dict(mode='r1_weighted'))
    with warnings.catch_warnings():
        warnings.simplefilter('error')                            # r3 and r0 must be silent
        reward_config()
        reward_config(dict(mode='r0'))


# --- 2. alpha=0 degenerates to r0 -------------------------------------------

@pytest.mark.parametrize('win', [1, 2])
def test_alpha_zero_matches_r0_exactly(win):
    r3 = tracker(alpha=0, valueWeight=0)
    r0 = ProgressReward(dict(mode='r0'))
    waves = [0, 1, 2, 5, 9]
    r3.reset(decision(waves[0]))
    r0.reset(decision(waves[0]))
    for wave in waves[1:]:
        assert r3.step(decision(wave)) == pytest.approx(r0.step(decision(wave)), abs=1e-12)
    assert r3.step(decision(waves[-1], win=win)) == pytest.approx(r0.step(decision(waves[-1], win=win)), abs=1e-12)


# --- 3. telescoping ---------------------------------------------------------

@pytest.mark.parametrize('win', [1, 2])
@pytest.mark.parametrize('start', [0, 1])
def test_potential_telescopes_to_terminal_minus_start(win, start):
    tr = tracker(alpha=1)
    first = decision(start)
    tr.reset(first)
    phi0 = tr.initial_potential
    assert phi0 == pytest.approx(start / 50, abs=1e-9)
    total = 0.
    for wave in range(start + 1, 11):
        total += tr.step(decision(wave))
    total += tr.step(decision(10, win=win))
    assert total == pytest.approx(float(win == 1) - phi0, abs=1e-9)


def test_same_wave_twice_gives_zero_shaping():
    tr = tracker(alpha=1)
    tr.reset(decision(4))
    assert tr.step(decision(4)) == pytest.approx(0., abs=1e-12)


def test_step_magnitude_is_one_over_total():
    tr = tracker(alpha=1)
    tr.reset(decision(10))
    assert tr.step(decision(11)) == pytest.approx(1. / 50, abs=1e-9)


def test_death_step_is_large_and_negative():
    tr = tracker(alpha=1)
    tr.reset(decision(46))
    tr.step(decision(47))
    reward = tr.step(decision(47, win=2))
    # p(47) = 0.94, so the terminal loss carries -0.94 plus zero base reward.
    assert reward == pytest.approx(-47 / 50, abs=1e-9)


# --- 4. reward density ------------------------------------------------------

def test_shaping_is_nonzero_where_r1_was_zero():
    """Every wave advance pays; r1 pays only when a fight is settled."""
    ledger = dict(version=LEDGER_VERSION, episodeId='e', fights=[])
    r3, r1 = tracker(alpha=1), ProgressReward(dict(mode='r1_equal'))
    r3.reset(decision(0, ledger=ledger))
    r1.reset(decision(0, ledger=ledger))
    nonzero_r3 = nonzero_r1 = 0
    for wave in range(1, 30):
        nonzero_r3 += int(r3.step(decision(wave, ledger=ledger)) != 0)
        nonzero_r1 += int(r1.step(decision(wave, ledger=ledger)) != 0)
    assert nonzero_r3 == 29
    assert nonzero_r1 == 0


# --- 5. fail-closed boundary cases -----------------------------------------

def test_missing_progress_aborts():
    tr = tracker()
    with pytest.raises(ValueError, match='visible wave progress'):
        tr.reset(dict(type='decision', data={}))


@pytest.mark.parametrize('progress', [
    dict(waveIndex=3),
    dict(waveIndex=3, totalWaves=0),
    dict(waveIndex=-1, totalWaves=50),
    dict(waveIndex='3', totalWaves=50),
])
def test_invalid_progress_aborts(progress):
    assert wave_process(progress) == (None, None)
    with pytest.raises(ValueError, match='visible wave progress'):
        tracker().reset(dict(type='decision', data=dict(progress=progress)))


def test_decreasing_wave_aborts():
    tr = tracker()
    tr.reset(decision(5))
    with pytest.raises(ValueError, match='decreased'):
        tr.step(decision(4))


def test_total_waves_change_aborts():
    tr = tracker()
    tr.reset(decision(5, total=50))
    with pytest.raises(ValueError, match='totalWaves changed'):
        tr.step(decision(6, total=52))


def test_wave_beyond_total_saturates_without_error():
    tr = tracker(alpha=1)
    tr.reset(decision(49))
    assert tr.step(decision(50)) == pytest.approx((1 - EPS) - 49 / 50, abs=1e-9)
    assert tr.step(decision(55)) == pytest.approx(0., abs=1e-12)


# --- 6. configuration surface ----------------------------------------------

def test_value_weight_requires_injected_function():
    with pytest.raises(ValueError, match='value function'):
        ProgressReward(dict(mode='r3', valueWeight=1.))


def test_value_weight_is_used_when_injected():
    tr = ProgressReward(dict(mode='r3', alpha=0, valueWeight=1.), value_fn=lambda d: d['progress']['waveIndex'] / 100)
    tr.reset(decision(10))
    assert tr.step(decision(20)) == pytest.approx(0.1, abs=1e-9)


def test_terminal_bonus_still_rejected_for_r3():
    with pytest.raises(ValueError, match='R1'):
        reward_config(dict(mode='r3', terminalBonus=1))


@pytest.mark.parametrize('bad', [dict(valueWeight=-1), dict(valueWeight=float('nan')),
                                 dict(mode='r3', valueWeight=float('inf'))])
def test_bad_value_weight_rejected(bad):
    with pytest.raises(ValueError):
        reward_config(bad)


def test_json_loads_with_and_without_optional_key():
    from pathlib import Path
    from level_challenge.config import REPO
    base = dict(enabled=True, mode='r3', weights=dict(normal=1, elite=3, boss=10),
                alpha=1, terminalBonus=0, gamma=1)
    folder = Path(REPO) / 'tmp' / 'r3_config_test'
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / 'r.json'
    try:
        path.write_text(json.dumps(base), encoding='utf-8')
        assert load_reward_config(path)['mode'] == 'r3'
        base['valueWeight'] = 0.5
        path.write_text(json.dumps(base), encoding='utf-8')
        assert load_reward_config(path)['valueWeight'] == 0.5
        base.pop('terminalBonus')
        path.write_text(json.dumps(base), encoding='utf-8')
        with pytest.raises(ValueError):
            load_reward_config(path)
        base['terminalBonus'] = 0
        base['typo'] = 1
        path.write_text(json.dumps(base), encoding='utf-8')
        with pytest.raises(ValueError):
            load_reward_config(path)
    finally:
        path.unlink(missing_ok=True)


def test_shipped_config_file_is_valid():
    from pathlib import Path
    from level_challenge.config import REPO
    config = load_reward_config(REPO / 'Research/Level/Script/configs/reward_wave_potential.json')
    assert config['mode'] == 'r3' and config['alpha'] == 1 and config['valueWeight'] == 0.
    assert config['terminalBonus'] == 0 and config['gamma'] == 1


# --- 7. the two controlled edits in train_reference_comparison -------------

def test_episode_return_validator_accepts_r3_offset():
    from Train.train_reference_comparison import validate_episode_return
    tr = tracker(alpha=1)
    tr.reset(decision(1))
    score = 0.
    for wave in range(2, 6):
        score += tr.step(decision(wave))
    score += tr.step(decision(5, win=1))
    validate_episode_return(tr, score, decision(5, win=1))       # must not raise
    with pytest.raises(ValueError, match='accounting'):
        validate_episode_return(tr, score, decision(5, win=2))


def test_timeout_treatment_covers_r3():
    from Train.train_reference_comparison import ComparisonReward
    tr = ComparisonReward(dict(mode='r3', alpha=1))
    tr.reset(decision(40))
    tr.step(decision(46))
    pending = tr.potential
    # Exact shape the legacy Core emits for the allowed simulation limit.
    bad = decision(46, win=2)
    bad['data']['summary'].update(timedOut=True, exitReason='MaxFramesExceeded',
                                  errors=['超过 maxFrames=90000'])
    assert tr.step(bad) == pytest.approx(-pending, abs=1e-12)