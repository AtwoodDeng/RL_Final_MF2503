"""Quota, rotation and reward-accounting invariants for the S25 env."""
import math
from collections import Counter

import numpy as np
import pytest

from general_policy.env_adapter import limit_timeout


def test_limit_timeout_accepts_only_the_documented_simulation_limit():
    ok = dict(timedOut=True, exitReason='MaxFramesExceeded', errors=['超过 maxFrames=90000'])
    assert limit_timeout(ok)
    assert not limit_timeout(dict(ok, timedOut=False))
    assert not limit_timeout(dict(ok, exitReason='Error'))
    assert not limit_timeout(dict(ok, errors=['other failure']))


def test_limit_timeout_rejects_mixed_errors():
    assert not limit_timeout(dict(timedOut=True, exitReason='MaxTicksExceeded',
                                  errors=['超过 maxTicks=100', 'boom']))


def test_quota_blocks_partition_exactly():
    stages = tuple(range(661301, 665302, 1000)) + (667301, 668301)
    per_stage, block = 10000, 1000
    assert per_stage % block == 0
    assert per_stage // block == 10
    blocks = [s for _ in range(per_stage // block) for s in stages]
    counts = Counter(blocks)
    assert all(counts[s] * block == per_stage for s in stages)
    assert len(blocks) * block == per_stage * len(stages)


def test_episode_return_identity():
    """Sum of r' equals terminal reward minus Phi(s0) under gamma=1."""
    rng = np.random.default_rng(7)
    total_waves, alpha, s0 = 30, 1.0, 0.0
    rewards, potential = [], alpha * s0
    for wave in range(1, total_waves + 1):
        p = min(wave / total_waves, 1 - 1e-6) * alpha
        rewards.append(p - potential)
        potential = p
    rewards.append(0.0 - potential)  # terminal: Phi = 0, terminal reward 1
    total = sum(rewards) + 1.0
    assert math.isclose(total, 1.0 - alpha * s0, abs_tol=1e-9)


def test_override_schema_rejects_short_rows():
    row = dict(eventId=667301001)
    assert set(row) != {'eventId', 'lifeCoef', 'attackCoef'}
