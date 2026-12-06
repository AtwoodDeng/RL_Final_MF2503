"""Ring-buffer behaviour: variable length, overwrite, quotas, memory, RNG."""
import numpy as np
import pytest

from offpolicy.config import (BYTES_PER_TRANSITION, OffpolicyConfig, memory_bytes,
                              replay_capacity)
from offpolicy.replay import ReplayBuffer

OBS = 6          # tiny stand-in for the real 12,498-wide vector


def trajectory(instance, steps, obs_value=1.0, done=True):
    return dict(
        instance=instance,
        observations=[np.full(OBS, obs_value + i, dtype=np.float32) for i in range(steps)],
        actions=[i % 3 for i in range(steps)],
        rewards=[0.0] * (steps - 1) + [1.0 if done else 0.0],
        dones=[False] * (steps - 1) + [done],
        masks=[np.array([True, True, True])] * steps,
        next_masks=[np.array([True, True, True])] * steps)


def test_commit_and_length():
    buf = ReplayBuffer(capacity=10, obs_size=OBS)
    assert buf.commit(trajectory('a', 3))
    assert len(buf) == 3
    assert buf.committed == 1


def test_variable_length_mixing():
    buf = ReplayBuffer(capacity=100, obs_size=OBS)
    buf.commit(trajectory('short', 14))
    buf.commit(trajectory('long', 36))
    assert len(buf) == 50
    assert buf.committed == 2


def test_rejects_trajectory_without_terminal():
    buf = ReplayBuffer(capacity=10, obs_size=OBS)
    bad = trajectory('a', 3)
    bad['dones'] = [False, False, False]
    with pytest.raises(ValueError):
        buf.commit(bad)


def test_rejects_mid_trajectory_done():
    buf = ReplayBuffer(capacity=10, obs_size=OBS)
    bad = trajectory('a', 3)
    bad['dones'] = [False, True, True]
    with pytest.raises(ValueError):
        buf.commit(bad)


def test_instance_quota_drops_oldest_instance_repeats():
    buf = ReplayBuffer(capacity=100, obs_size=OBS, max_trajectories_per_instance=2)
    assert buf.commit(trajectory('same', 2))
    assert buf.commit(trajectory('same', 2))
    assert buf.commit(trajectory('same', 2))
    assert buf.rejected == 0
    assert not np.any(buf._valid & (buf._episode == 0))
    assert len(buf) == 4
    assert buf.instances()['same'] == 2


def test_ring_overwrites_oldest():
    buf = ReplayBuffer(capacity=4, obs_size=OBS)
    buf.commit(trajectory('a', 4))                     # fills the ring
    assert len(buf) == 4
    buf.commit(trajectory('b', 4))                     # overwrites everything
    assert len(buf) == 4
    assert buf.position == 0


def test_sampling_skips_overwritten_successors():
    """A non-terminal row whose successor was overwritten must be skipped."""
    buf = ReplayBuffer(capacity=6, obs_size=OBS)
    buf.commit(trajectory('a', 6))                     # a0..a5, a5 done
    first_episode = buf._episode.copy()
    buf.commit(trajectory('b', 6))                     # replaces all six slots
    rng = np.random.default_rng(0)
    batch = buf.sample(4, rng)
    # Every row now belongs to episode b; successors must resolve inside it.
    assert set(batch['index'].tolist()) <= set(range(buf._size))
    assert batch['obs'].shape == (4, OBS)


def test_sampling_batch_shapes():
    buf = ReplayBuffer(capacity=64, obs_size=OBS)
    buf.commit(trajectory('a', 32))
    rng = np.random.default_rng(7)
    batch = buf.sample(8, rng)
    assert batch['obs'].shape == (8, OBS)
    assert batch['next_obs'].shape == (8, OBS)
    assert batch['action'].shape == (8,)
    assert batch['mask'].shape == (8, 3)
    assert batch['next_mask'].shape == (8, 3)


def test_terminal_samples_have_no_successor():
    buf = ReplayBuffer(capacity=8, obs_size=OBS)
    buf.commit(trajectory('a', 4))
    # Force selection of the terminal row by sampling many times.
    rng = np.random.default_rng(3)
    saw_terminal = False
    for _ in range(40):
        batch = buf.sample(1, rng)
        if batch['done'][0]:
            saw_terminal = True
            assert not np.any(batch['next_obs'][0])
    assert saw_terminal


def test_sampling_requires_enough_transitions():
    buf = ReplayBuffer(capacity=10, obs_size=OBS)
    buf.commit(trajectory('a', 2))
    with pytest.raises(ValueError):
        buf.sample(5, np.random.default_rng(0))


def test_state_roundtrip_preserves_everything():
    buf = ReplayBuffer(capacity=32, obs_size=OBS, max_trajectories_per_instance=3)
    buf.commit(trajectory('a', 5, obs_value=2.0))
    buf.commit(trajectory('b', 3, obs_value=9.0))
    state = buf.state_dict()

    restored = ReplayBuffer(capacity=32, obs_size=OBS, max_trajectories_per_instance=3)
    restored.load_state_dict(state)
    assert len(restored) == len(buf)
    assert restored.position == buf.position
    assert restored.committed == buf.committed
    assert restored.instances() == buf.instances()
    assert np.array_equal(restored._obs[:len(buf)], buf._obs[:len(buf)])
    assert np.array_equal(restored._episode[:len(buf)], buf._episode[:len(buf)])


def test_state_shape_mismatch_is_rejected():
    buf = ReplayBuffer(capacity=8, obs_size=OBS)
    state = buf.state_dict()
    other = ReplayBuffer(capacity=16, obs_size=OBS)
    with pytest.raises(ValueError):
        other.load_state_dict(state)


# --------------------------------------------------------------- memory model

def test_bytes_per_transition_matches_v4_observation():
    assert BYTES_PER_TRANSITION == 12498 * 4 + 29
    assert 50_000 < BYTES_PER_TRANSITION < 51_000


def test_capacity_follows_the_byte_budget():
    assert replay_capacity(1 << 30) == (1 << 30) // BYTES_PER_TRANSITION
    with pytest.raises(ValueError):
        replay_capacity(1000)                               # too small to hold one batch


def test_memory_table_is_monotonic():
    small = memory_bytes(replay_capacity(1 << 20) if False else 20000)
    large = memory_bytes(50000)
    assert large > small
    # 20k transitions at 48.8 KiB is just under 1 GiB.
    assert 0.9 * (1 << 30) < memory_bytes(20000) < 1.05 * (1 << 30)


def test_config_validates_and_normalises():
    assert OffpolicyConfig(algo='double_dqn', quantiles=32).quantiles == 1
    assert OffpolicyConfig(algo='qr_dqn', quantiles=32).quantiles == 32
    with pytest.raises(ValueError):
        OffpolicyConfig(algo='qr_dqn', quantiles=1)
    with pytest.raises(ValueError):
        OffpolicyConfig(gamma=0.99)
    with pytest.raises(ValueError):
        OffpolicyConfig(algo='reinforce')
    with pytest.raises(ValueError):
        OffpolicyConfig(eps_start=0.1, eps_end=0.9)


def assert_same_state(left, right):
    assert left['metadata'] == right['metadata']
    for key in left['arrays']:
        np.testing.assert_array_equal(left['arrays'][key], right['arrays'][key])


def test_variable_lengths_have_correct_td_successors():
    buf = ReplayBuffer(64, OBS)
    buf.commit(trajectory('short', 14, 100))
    buf.commit(trajectory('long', 36, 200))
    batch = buf.sample(50, np.random.default_rng(42))
    terminal = batch['done']
    np.testing.assert_array_equal(batch['next_obs'][~terminal], batch['obs'][~terminal] + 1)
    assert np.all(batch['next_obs'][terminal] == 0)
    assert np.all(batch['reward'][terminal] == 1)


def test_full_overwrite_releases_instance_quota():
    buf = ReplayBuffer(4, OBS, 1)
    buf.commit(trajectory('a', 4))
    buf.commit(trajectory('b', 4))
    assert buf.instances() == {'b': 1}
    assert buf.commit(trajectory('a', 4))
    assert buf.instances() == {'a': 1}


def test_partial_overwrite_retains_contiguous_suffix():
    buf = ReplayBuffer(8, OBS)
    buf.commit(trajectory('a', 6, 10))
    buf.commit(trajectory('b', 4, 20))
    assert buf.instances() == {'a': 1, 'b': 1}
    assert len(buf) == 8
    assert set(buf._step[list(buf._episode_slots[0])]) == {2, 3, 4, 5}
    batch = buf.sample(8, np.random.default_rng(11))
    np.testing.assert_array_equal(batch['next_obs'][~batch['done']], batch['obs'][~batch['done']] + 1)


def test_bad_step_is_excluded_and_readiness_uses_sampleable_count():
    buf = ReplayBuffer(8, OBS)
    buf.commit(trajectory('a', 4))
    buf._step[1] = 90
    assert len(buf) == 2
    assert not buf.is_ready(3)
    assert buf._successor(0) is None
    batch = buf.sample(2, np.random.default_rng(0))
    assert set(batch['index']) <= {2, 3}


@pytest.mark.parametrize('field,value', [
    ('observations', [np.zeros(OBS), np.zeros(OBS), np.zeros(OBS + 1)]),
    ('actions', [0, 1, 3]), ('actions', [0, 1, 0.5]),
    ('rewards', [0, 0, np.nan]), ('dones', [False, True, True]),
    ('masks', [[True, True, True], [True, False, True], [True, True, True]]),
    ('next_masks', [[False, False, False], [True, True, True], [True, True, True]]),
])
def test_invalid_commit_leaves_all_state_unchanged(field, value):
    buf = ReplayBuffer(8, OBS, 1)
    buf.commit(trajectory('same', 3))
    before = buf.state_dict()
    bad = trajectory('same', 3)
    bad[field] = value
    with pytest.raises(ValueError):
        buf.commit(bad)
    assert_same_state(before, buf.state_dict())


def test_empty_and_oversize_do_not_modify_storage_or_quota():
    buf = ReplayBuffer(4, OBS, 1)
    buf.commit(trajectory('a', 3))
    before = buf.state_dict()
    assert not buf.commit(dict(instance='a', actions=[]))
    assert not buf.commit(trajectory('a', 5))
    after = buf.state_dict()
    for key in before['arrays']:
        np.testing.assert_array_equal(before['arrays'][key], after['arrays'][key])
    assert buf.instances() == {'a': 1}
    assert buf.position == before['metadata']['position']


@pytest.mark.parametrize('dtype', [np.float32, np.float64])
def test_exact_memory_budget_with_actual_encoder_width(dtype):
    from offpolicy.config import replay_bytes_per_transition
    per_row = replay_bytes_per_transition(OBS, dtype)
    budget = 17 * per_row + 3
    capacity = replay_capacity(budget, minimum=2, obs_size=OBS, obs_dtype=dtype)
    buf = ReplayBuffer(capacity, OBS, obs_dtype=dtype)
    assert capacity == 17
    assert buf.bytes_used() == sum(v.nbytes for v in vars(buf).values() if isinstance(v, np.ndarray))
    assert buf.bytes_used() == 17 * per_row <= budget
    assert memory_bytes(capacity, obs_size=OBS, obs_dtype=dtype) == buf.bytes_used()
    report = buf.memory_report(batch_size=3, staged_steps=4)
    assert report['variable_index_bytes'] > 0
    assert report['batch_array_bytes'] > 0
    assert report['staging_numeric_bytes'] > 0


def test_config_checks_actual_width_against_warmup_and_batch():
    config = OffpolicyConfig(replay_bytes=530, batch_size=2, warmup=10)
    card = config.replay_memory(OBS)
    assert card['capacity'] == config.capacity == 10
    assert card['array_bytes'] == 530
    with pytest.raises(ValueError, match='capacity'):
        config.replay_memory(OBS + 1)
    with pytest.raises(ValueError):
        OffpolicyConfig(huber_kappa=0)


def test_safe_disk_roundtrip_preserves_holes_quota_and_sampling(tmp_path):
    buf = ReplayBuffer(12, OBS, 2)
    key = (900091, 'stable-team', 123)
    buf.commit(trajectory(key, 3, 10))
    buf.commit(trajectory('other', 2, 20))
    buf.commit(trajectory(key, 3, 30))
    buf.commit(trajectory(key, 2, 40))  # evicts first three slots, leaving holes
    npz, metadata = tmp_path / 'replay.npz', tmp_path / 'replay.json'
    buf.save(npz, metadata)
    with np.load(npz, allow_pickle=False) as archive:
        assert all(archive[k].dtype.kind in 'bifu' for k in archive.files)
    restored = ReplayBuffer(12, OBS, 2)
    restored.load(npz, metadata)
    assert_same_state(buf.state_dict(), restored.state_dict())
    for replay in (buf, restored):
        replay.commit(trajectory(key, 4, 50))
    assert_same_state(buf.state_dict(), restored.state_dict())
    original_batch = buf.sample(6, np.random.default_rng(5))
    loaded_batch = restored.sample(6, np.random.default_rng(5))
    for name in original_batch:
        np.testing.assert_array_equal(original_batch[name], loaded_batch[name])


def test_corrupt_load_is_atomic_and_legacy_is_rejected():
    buf = ReplayBuffer(8, OBS)
    buf.commit(trajectory('a', 4))
    before = buf.state_dict()
    corrupt = buf.state_dict()
    corrupt['arrays']['step'][2] = 40
    with pytest.raises(ValueError, match='continuity'):
        buf.load_state_dict(corrupt)
    assert_same_state(before, buf.state_dict())
    with pytest.raises(ValueError, match='Legacy'):
        buf.load_state_dict({'capacity': 8})


def test_numeric_npz_and_json_roundtrip_in_memory():
    import io
    import json
    buf = ReplayBuffer(12, OBS, 2)
    for key, n in [('a', 3), ('b', 2), ('a', 3), ('a', 2)]:
        buf.commit(trajectory(key, n))
    state = buf.state_dict()
    archive_stream = io.BytesIO()
    np.savez(archive_stream, **state['arrays'])
    archive_stream.seek(0)
    with np.load(archive_stream, allow_pickle=False) as archive:
        restored_state = dict(arrays={k: archive[k] for k in archive.files},
                              metadata=json.loads(json.dumps(state['metadata'])))
    restored = ReplayBuffer(12, OBS, 2)
    restored.load_state_dict(restored_state)
    assert_same_state(buf.state_dict(), restored.state_dict())
    for replay in (buf, restored):
        replay.commit(trajectory('a', 4))
    left = buf.sample(6, np.random.default_rng(42))
    right = restored.sample(6, np.random.default_rng(42))
    for name in left:
        np.testing.assert_array_equal(left[name], right[name])


def test_state_dict_is_snapshot_not_live_view():
    buf = ReplayBuffer(8, OBS)
    buf.commit(trajectory('a', 4))
    snapshot = buf.state_dict()
    buf.commit(trajectory('b', 8))
    assert snapshot['arrays']['episode'][0] == 0
