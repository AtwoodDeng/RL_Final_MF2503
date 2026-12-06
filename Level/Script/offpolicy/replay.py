"""Whole-episode replay with quota eviction and verified ring successors.

Persistence contains numeric ndarrays and JSON metadata only. The caller owns
sampling RNG state and must checkpoint it separately.
"""
import json
import sys

import numpy as np

from .config import MAX_CANDIDATES, replay_bytes_per_transition


class ReplayBuffer:
    ARRAY_NAMES = ('obs', 'action', 'reward', 'done', 'mask', 'next_mask',
                   'episode', 'step', 'valid')
    FORMAT_VERSION = 2

    def __init__(self, capacity, obs_size, max_trajectories_per_instance=3,
                 obs_dtype=np.float32):
        if int(capacity) != capacity or capacity < 2:
            raise ValueError('capacity must be an integer >= 2')
        replay_bytes_per_transition(obs_size, obs_dtype)
        if int(max_trajectories_per_instance) != max_trajectories_per_instance or max_trajectories_per_instance < 1:
            raise ValueError('max_trajectories_per_instance must be positive')
        self.capacity = int(capacity)
        self.obs_size = int(obs_size)
        self.max_per_instance = int(max_trajectories_per_instance)
        self._obs = np.zeros((self.capacity, self.obs_size), dtype=obs_dtype)
        self._action = np.zeros(self.capacity, dtype=np.int8)
        self._reward = np.zeros(self.capacity, dtype=np.float32)
        self._done = np.zeros(self.capacity, dtype=bool)
        self._mask = np.zeros((self.capacity, MAX_CANDIDATES), dtype=bool)
        self._next_mask = np.zeros((self.capacity, MAX_CANDIDATES), dtype=bool)
        self._episode = np.full(self.capacity, -1, dtype=np.int64)
        self._step = np.zeros(self.capacity, dtype=np.int64)
        self._valid = np.zeros(self.capacity, dtype=bool)
        self._position = 0
        self._size = 0
        self._instance_trajectories = {}
        self._episode_instances = {}
        self._episode_slots = {}
        self.committed = 0
        self.rejected = 0
        self.skipped_samples = 0
        self.last_commit_count = 0

    def _sampleable_indices(self):
        forward_valid = np.roll(self._valid, -1)
        adjacent = ((np.roll(self._episode, -1) == self._episode)
                    & (np.roll(self._step, -1) == self._step + 1))
        return np.flatnonzero(self._valid & (self._done | (forward_valid & adjacent)))

    def __len__(self):
        return len(self._sampleable_indices())

    @property
    def position(self):
        return self._position

    def is_ready(self, minimum):
        return len(self) >= minimum

    def bytes_used(self):
        """Allocated fixed-column bytes, including currently unused rows."""
        return sum(getattr(self, '_' + name).nbytes for name in self.ARRAY_NAMES)

    def memory_report(self, batch_size=0, staged_steps=0):
        """Fixed bytes and separate estimates for memory outside the budget.

        Staging reports numeric payload only; caller container overhead depends
        on whether it supplies lists or arrays. Sampling also uses O(capacity)
        transient eligibility arrays, conservatively estimated below.
        """
        seen = set()
        def deep_size(value):
            if id(value) in seen:
                return 0
            seen.add(id(value))
            size = sys.getsizeof(value)
            if isinstance(value, dict):
                size += sum(deep_size(k) + deep_size(v) for k, v in value.items())
            elif isinstance(value, (list, tuple, set)):
                size += sum(map(deep_size, value))
            return size
        per_row = replay_bytes_per_transition(self.obs_size, self._obs.dtype)
        batch_row = 2 * self.obs_size * self._obs.dtype.itemsize + 8 + 8 + 4 + 1 + 2 * MAX_CANDIDATES
        return dict(bytes_per_transition=per_row, capacity=self.capacity,
                    array_bytes=self.bytes_used(),
                    variable_index_bytes=deep_size((self._instance_trajectories,
                                                   self._episode_instances, self._episode_slots)),
                    staging_numeric_bytes=int(staged_steps) * (per_row - 17),
                    batch_array_bytes=int(batch_size) * batch_row,
                    sampling_scratch_bytes_estimate=self.capacity * 40)

    def instances(self):
        return {key: len(value) for key, value in self._instance_trajectories.items()}

    @staticmethod
    def _instance_key(value):
        if isinstance(value, list):
            value = tuple(value)
        if not isinstance(value, (str, tuple)):
            raise ValueError('instance must be a stable string or (stageId, teamId, seed)')
        if isinstance(value, tuple) and (len(value) != 3 or any(
                not isinstance(v, (str, int)) or isinstance(v, bool) for v in value)):
            raise ValueError('instance tuple must contain three string/integer identities')
        return value

    def _validate(self, trajectory):
        instance = self._instance_key(trajectory['instance'])
        n = len(trajectory['actions'])
        if n == 0 or n > self.capacity:
            return instance, n, None
        arrays = {}
        fields = [('obs', 'observations', (n, self.obs_size)),
                  ('action', 'actions', (n,)), ('reward', 'rewards', (n,)),
                  ('done', 'dones', (n,)), ('mask', 'masks', (n, MAX_CANDIDATES)),
                  ('next_mask', 'next_masks', (n, MAX_CANDIDATES))]
        for name, field, shape in fields:
            raw = np.asarray(trajectory[field])
            if raw.shape != shape:
                raise ValueError(f'Trajectory field {field} has wrong shape')
            if raw.dtype.kind not in 'biuf' or not np.all(np.isfinite(raw)):
                raise ValueError(f'Trajectory field {field} must be finite numeric data')
            if name in ('done', 'mask', 'next_mask') and not np.all((raw == 0) | (raw == 1)):
                raise ValueError(f'Trajectory field {field} must contain booleans')
            if name == 'action' and not np.all((raw == np.floor(raw)) & (raw >= 0) & (raw < MAX_CANDIDATES)):
                raise ValueError('Trajectory action out of range or noninteger')
            with np.errstate(over='ignore'):
                arrays[name] = raw.astype(getattr(self, '_' + name).dtype, copy=True)
            if not np.all(np.isfinite(arrays[name])):
                raise ValueError(f'Trajectory field {field} overflows storage dtype')
        if not arrays['done'][-1] or arrays['done'][:-1].any():
            raise ValueError('Only the last transition must have done=True')
        if not arrays['mask'][np.arange(n), arrays['action']].all():
            raise ValueError('Trajectory action is illegal under current mask')
        if not np.array_equal(arrays['next_mask'][:-1], arrays['mask'][1:]):
            raise ValueError('Trajectory next mask continuity mismatch')
        # Optional redundant observations are checked, but never stored.
        if 'next_observations' in trajectory:
            next_obs = np.asarray(trajectory['next_observations'])
            if next_obs.shape != (n, self.obs_size) or not np.array_equal(next_obs[:-1], arrays['obs'][1:]):
                raise ValueError('Trajectory observation continuity mismatch')
        return instance, n, arrays

    def _invalidate(self, slot):
        if not self._valid[slot]:
            return
        episode = int(self._episode[slot])
        self._valid[slot] = False
        self._size -= 1
        slots = self._episode_slots[episode]
        slots.remove(slot)
        if not slots:
            instance = self._episode_instances.pop(episode)
            del self._episode_slots[episode]
            kept = self._instance_trajectories[instance]
            kept.remove(episode)
            if not kept:
                del self._instance_trajectories[instance]

    def commit(self, trajectory):
        """Validate before mutation, then append; empty/oversize episodes return False."""
        instance, n, arrays = self._validate(trajectory)
        if arrays is None:
            self.rejected += 1
            self.last_commit_count = 0
            return False
        kept = self._instance_trajectories.get(instance, [])
        if len(kept) >= self.max_per_instance:
            for slot in tuple(self._episode_slots[kept[0]]):
                self._invalidate(slot)
        episode = self.committed
        for i in range(n):
            slot = self._position
            self._invalidate(slot)
            # Register only after overwrite, which may remove this instance key.
            if episode not in self._episode_slots:
                self._episode_slots[episode] = set()
                self._episode_instances[episode] = instance
                self._instance_trajectories.setdefault(instance, []).append(episode)
            for name, values in arrays.items():
                getattr(self, '_' + name)[slot] = values[i]
            self._episode[slot] = episode
            self._step[slot] = i
            self._valid[slot] = True
            self._episode_slots[episode].add(slot)
            self._size += 1
            self._position = (slot + 1) % self.capacity
        self.committed += 1
        self.last_commit_count = n
        return True

    def _successor(self, index):
        forward = (index + 1) % self.capacity
        if (not self._valid[index] or self._done[index] or not self._valid[forward]
                or self._episode[forward] != self._episode[index]
                or self._step[forward] != self._step[index] + 1):
            return None
        return forward

    def sample(self, batch_size, rng):
        eligible = self._sampleable_indices()
        if batch_size < 1 or len(eligible) < batch_size:
            raise ValueError('Not enough transitions to sample or invalid batch size')
        picks = rng.choice(eligible, size=batch_size, replace=True)
        next_obs = np.zeros((batch_size, self.obs_size), dtype=self._obs.dtype)
        nonterminal = ~self._done[picks]
        next_obs[nonterminal] = self._obs[(picks[nonterminal] + 1) % self.capacity]
        return dict(index=picks, obs=self._obs[picks], next_obs=next_obs,
                    action=self._action[picks].astype(np.int64), reward=self._reward[picks],
                    done=self._done[picks], mask=self._mask[picks], next_mask=self._next_mask[picks])

    def state_dict(self):
        """Return {'arrays': numeric ndarray dict, 'metadata': JSON-safe dict}.

        Save arrays via np.savez and metadata via json.dump. Load NPZ with
        allow_pickle=False. Full physical arrays preserve ring slots and holes.
        """
        return dict(arrays={name: getattr(self, '_' + name).copy() for name in self.ARRAY_NAMES},
                    metadata=dict(formatVersion=self.FORMAT_VERSION, capacity=self.capacity,
                                  obs_size=self.obs_size, obs_dtype=self._obs.dtype.str,
                                  max_per_instance=self.max_per_instance, position=self._position,
                                  size=self._size, committed=self.committed, rejected=self.rejected,
                                  skipped_samples=self.skipped_samples,
                                  last_commit_count=self.last_commit_count,
                                  instance_trajectories=[dict(instance=list(k) if isinstance(k, tuple) else k,
                                                              episodes=list(v))
                                                        for k, v in self._instance_trajectories.items()]))

    def load_state_dict(self, state):
        """Validate checkpoint without mutating this buffer on failure."""
        if 'metadata' not in state or 'arrays' not in state:
            raise ValueError('Legacy replay lacks versioned validity and step indexes')
        meta, arrays = state['metadata'], state['arrays']
        expected = dict(formatVersion=self.FORMAT_VERSION, capacity=self.capacity,
                        obs_size=self.obs_size, obs_dtype=self._obs.dtype.str,
                        max_per_instance=self.max_per_instance)
        if any(meta.get(k) != v for k, v in expected.items()):
            raise ValueError('Replay shape, dtype, quota or format mismatch')
        for name in self.ARRAY_NAMES:
            value = arrays.get(name)
            target = getattr(self, '_' + name)
            if not isinstance(value, np.ndarray) or value.shape != target.shape or value.dtype != target.dtype:
                raise ValueError(f'Replay array mismatch: {name}')
        for key in ('position', 'size', 'committed', 'rejected', 'skipped_samples', 'last_commit_count'):
            if type(meta.get(key)) is not int or meta[key] < 0:
                raise ValueError(f'Invalid replay counter: {key}')
        if meta['position'] >= self.capacity or meta['size'] != int(arrays['valid'].sum()) or meta['last_commit_count'] > self.capacity:
            raise ValueError('Invalid replay position or size')
        instance_trajectories, episode_instances, episode_slots = {}, {}, {}
        for entry in meta['instance_trajectories']:
            key = self._instance_key(entry['instance'])
            episodes = entry['episodes']
            if key in instance_trajectories or not episodes or len(episodes) > self.max_per_instance:
                raise ValueError('Invalid replay quota index')
            if any(type(e) is not int or e < 0 or e >= meta['committed'] for e in episodes) or episodes != sorted(set(episodes)):
                raise ValueError('Invalid replay episode order')
            instance_trajectories[key] = list(episodes)
            for episode in episodes:
                slots = np.flatnonzero(arrays['valid'] & (arrays['episode'] == episode))
                if episode in episode_instances or not len(slots):
                    raise ValueError('Invalid replay episode references')
                order = slots[np.argsort(arrays['step'][slots])]
                steps = arrays['step'][order]
                if steps[0] < 0 or not np.all(np.diff(steps) == 1) or not np.all((order[:-1] + 1) % self.capacity == order[1:]):
                    raise ValueError('Invalid replay step continuity')
                if not arrays['done'][order[-1]] or arrays['done'][order[:-1]].any():
                    raise ValueError('Invalid replay terminal flags')
                if not np.array_equal(arrays['next_mask'][order[:-1]], arrays['mask'][order[1:]]):
                    raise ValueError('Invalid replay mask continuity')
                episode_instances[episode] = key
                episode_slots[episode] = set(map(int, slots))
        valid = arrays['valid']
        if set(map(int, arrays['episode'][valid])) != set(episode_instances):
            raise ValueError('Replay quota index does not cover valid slots')
        actions = arrays['action'][valid]
        if np.any((actions < 0) | (actions >= MAX_CANDIDATES)):
            raise ValueError('Invalid replay actions')
        if not arrays['mask'][valid][np.arange(len(actions)), actions].all():
            raise ValueError('Illegal replay actions')
        if not np.isfinite(arrays['obs'][valid]).all() or not np.isfinite(arrays['reward'][valid]).all():
            raise ValueError('Nonfinite replay values')
        for name in self.ARRAY_NAMES:
            getattr(self, '_' + name)[:] = arrays[name]
        self._position, self._size = meta['position'], meta['size']
        for key in ('committed', 'rejected', 'skipped_samples', 'last_commit_count'):
            setattr(self, key, meta[key])
        self._instance_trajectories = instance_trajectories
        self._episode_instances = episode_instances
        self._episode_slots = episode_slots

    def save(self, arrays_path, metadata_path):
        """Write numeric NPZ and JSON; checkpoint publisher handles atomicity."""
        state = self.state_dict()
        np.savez(arrays_path, **state['arrays'])
        with open(metadata_path, 'w', encoding='utf-8') as stream:
            json.dump(state['metadata'], stream, ensure_ascii=False)

    def load(self, arrays_path, metadata_path):
        with open(metadata_path, encoding='utf-8') as stream:
            metadata = json.load(stream)
        with np.load(arrays_path, allow_pickle=False) as archive:
            self.load_state_dict(dict(arrays={name: archive[name] for name in archive.files},
                                      metadata=metadata))
