"""Paths, budgets and the memory model for off-policy training.

The memory model is the load-bearing part. A V4 observation is
``rawScalars = 12,498`` floats, so one transition is ~48.8 KiB at float32.
Storing ``next_obs`` as well would double that; ``replay.py`` therefore stores
one observation per transition and recovers the successor by index.
"""
import numpy as np
from dataclasses import dataclass, field, asdict

# V4 encoder raw scalar count (effects 3x23x152 + banked 12x152 + the rest).
# Verified against level_challenge.observation_minimal_events.describe().
V4_RAW_SCALARS = 12498
BYTES_PER_FLOAT = 4
# Action space is Discrete(3) in every Level representation so far.
MAX_CANDIDATES = 3
# float32 observation plus action/reward/done/masks/episode/step/valid.
BYTES_PER_TRANSITION = V4_RAW_SCALARS * BYTES_PER_FLOAT + 29

DEFAULT_REPLAY_BYTES = 1 << 30        # 1 GiB
DEFAULT_BATCH_SIZE = 256
DEFAULT_LR = 3e-4
DEFAULT_GRAD_CLIP = 10.0
DEFAULT_TARGET_SYNC = 500            # gradient updates between hard syncs
DEFAULT_WARMUP = 5000                # transitions before the first update
DEFAULT_GAMMA = 1.0                  # forced by the reward contract
DEFAULT_EPS_START = 1.0
DEFAULT_EPS_END = 0.05
DEFAULT_EPS_STEPS = 50000            # decayed on decision steps, not episodes
DEFAULT_QUANTILES = 32
DEFAULT_MAX_TRAJECTORIES_PER_INSTANCE = 3
DEFAULT_HUBER_KAPPA = 1.0


def replay_bytes_per_transition(obs_size, obs_dtype=np.float32):
    """Exact fixed-column cost; excludes Python indexes and temporary batches."""
    if int(obs_size) != obs_size or obs_size <= 0:
        raise ValueError('obs_size must be a positive integer')
    dtype = np.dtype(obs_dtype)
    if dtype.kind != 'f':
        raise ValueError('obs_dtype must be floating point')
    # action i1, reward f4, done ?, two masks, episode i8, step i8, valid ?.
    return int(obs_size) * dtype.itemsize + 1 + 4 + 1 + 2 * MAX_CANDIDATES + 8 + 8 + 1


def replay_capacity(replay_bytes=DEFAULT_REPLAY_BYTES, bytes_per_transition=None,
                    minimum=1000, *, obs_size=None, obs_dtype=np.float32):
    if replay_bytes <= 0:
        raise ValueError('replay_bytes must be positive')
    if bytes_per_transition is None:
        bytes_per_transition = replay_bytes_per_transition(
            V4_RAW_SCALARS if obs_size is None else obs_size, obs_dtype)
    if bytes_per_transition <= 0:
        raise ValueError('bytes_per_transition must be positive')
    capacity = int(replay_bytes) // int(bytes_per_transition)
    if capacity < minimum:
        raise ValueError(f'replay_bytes too small: capacity {capacity} < {minimum}')
    return capacity


def memory_bytes(capacity, bytes_per_transition=None, *, obs_size=None,
                 obs_dtype=np.float32):
    """Total preallocated ndarray bytes (all fixed columns)."""
    if bytes_per_transition is None:
        bytes_per_transition = replay_bytes_per_transition(
            V4_RAW_SCALARS if obs_size is None else obs_size, obs_dtype)
    return int(capacity) * int(bytes_per_transition)


@dataclass
class OffpolicyConfig:
    algo: str = 'double_dqn'
    batch_size: int = DEFAULT_BATCH_SIZE
    learning_rate: float = DEFAULT_LR
    grad_clip: float = DEFAULT_GRAD_CLIP
    target_sync: int = DEFAULT_TARGET_SYNC
    warmup: int = DEFAULT_WARMUP
    gamma: float = DEFAULT_GAMMA
    eps_start: float = DEFAULT_EPS_START
    eps_end: float = DEFAULT_EPS_END
    eps_steps: int = DEFAULT_EPS_STEPS
    quantiles: int = DEFAULT_QUANTILES
    huber_kappa: float = DEFAULT_HUBER_KAPPA
    replay_bytes: int = DEFAULT_REPLAY_BYTES
    max_trajectories_per_instance: int = DEFAULT_MAX_TRAJECTORIES_PER_INSTANCE
    seed: int = 20261205
    device: str = 'cpu'
    extra: dict = field(default_factory=dict)

    def __post_init__(self):
        if self.algo not in ('double_dqn', 'qr_dqn'):
            raise ValueError(f'Unknown algo: {self.algo}')
        if self.gamma != 1.0:
            # reward_progress.reward_config refuses anything else at controlled
            # decision boundaries, so a different value is a configuration bug.
            raise ValueError('gamma must be 1.0 for the Level reward contract')
        if self.batch_size < 2:
            raise ValueError('batch_size must be >= 2')
        if not 0.0 <= self.eps_end <= self.eps_start <= 1.0:
            raise ValueError('epsilon schedule must satisfy 0 <= end <= start <= 1')
        if self.algo == 'qr_dqn' and self.quantiles < 2:
            raise ValueError('qr_dqn needs at least 2 quantiles')
        if self.algo == 'double_dqn':
            # Scalar Q is the special case N=1; normalise rather than reject.
            self.quantiles = 1
        if not np.isfinite(self.huber_kappa) or self.huber_kappa <= 0:
            raise ValueError('huber_kappa must be positive and finite')
        if self.warmup < 0 or self.max_trajectories_per_instance < 1:
            raise ValueError('warmup must be nonnegative and trajectory quota positive')
        # Provisional V4 capacity; actual encoder width is checked before allocation.
        self.capacity = replay_capacity(self.replay_bytes, minimum=0)

    def replay_memory(self, obs_size, obs_dtype=np.float32):
        card = describe_memory(self.replay_bytes, obs_size=obs_size,
                               obs_dtype=obs_dtype,
                               minimum=max(self.warmup, self.batch_size))
        self.capacity = card['capacity']
        return card

    def to_dict(self):
        data = asdict(self)
        data.pop('extra', None)
        return data


def describe_memory(replay_bytes=DEFAULT_REPLAY_BYTES, *, obs_size=V4_RAW_SCALARS,
                    obs_dtype=np.float32, minimum=1000):
    """Manifest cost card based on the actual encoder width and column dtypes."""
    per_row = replay_bytes_per_transition(obs_size, obs_dtype)
    capacity = replay_capacity(replay_bytes, per_row, minimum)
    rows = []
    for label, size in (('1 MiB', 1 << 20), ('64 MiB', 64 << 20),
                        ('256 MiB', 256 << 20), ('1 GiB', 1 << 30), ('4 GiB', 4 << 30)):
        cap = size // per_row
        rows.append(dict(budget=label, capacity=cap, array_bytes=cap * per_row,
                         obs_bytes=cap * obs_size * np.dtype(obs_dtype).itemsize))
    return dict(bytes_per_transition=per_row, replay_bytes=int(replay_bytes),
                default_replay_bytes=int(replay_bytes), obs_size=int(obs_size),
                obs_dtype=np.dtype(obs_dtype).str, capacity=capacity,
                default_memory=capacity * per_row, array_bytes=capacity * per_row,
                variable_index_overhead='Python episode/instance dictionaries and slot sets; measured by ReplayBuffer.memory_report',
                staging_overhead='One complete caller-owned trajectory plus validated numeric columns',
                sampling_overhead='Two observation batches, scalar/mask batches, and O(capacity) eligibility scratch',
                table=rows)
