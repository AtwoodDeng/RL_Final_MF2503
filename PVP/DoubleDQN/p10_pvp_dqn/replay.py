"""Ring buffer containing only validated, completed six-pick episodes."""
import numpy as np


def episode_transitions(episode, n_step, gamma):
    if len(episode) != 6 or not episode[-1]['done'] or any(x['done'] for x in episode[:-1]):
        raise ValueError('Only complete six-step episodes may enter replay')
    for row in episode:
        if not row['mask'][row['action']] or not np.isfinite(row['reward']):
            raise ValueError('Invalid episode transition')
        if not row['done'] and not np.any(row['next_mask']):
            raise ValueError('Missing next legal actions')
    result = []
    for i, row in enumerate(episode):
        tail = episode[i:min(i + n_step, len(episode))]
        last = tail[-1]
        result.append(dict(obs=row['obs'], mask=row['mask'], action=row['action'],
                           reward=sum(gamma ** j * x['reward'] for j, x in enumerate(tail)),
                           next_obs=last['next_obs'], next_mask=last['next_mask'], done=last['done'],
                           n=len(tail), case_key=row['case_key']))
    return result


class ReplayBuffer:
    def __init__(self, capacity, seed):
        self.capacity, self.position, self.size = capacity, 0, 0
        self.rng = np.random.default_rng(seed)
        self.arrays = None

    def add_episode(self, episode, n_step, gamma):
        rows = episode_transitions(episode, n_step, gamma)
        if self.arrays is None:
            first = rows[0]
            self.arrays = {}
            for name in ('obs', 'next_obs'):
                self.arrays[name] = {k: np.empty((self.capacity, *v.shape), dtype=v.dtype) for k, v in first[name].items()}
            for key in ('mask', 'next_mask', 'action', 'reward', 'done', 'n', 'case_key'):
                value = np.asarray(first[key], dtype={'reward': np.float32, 'case_key': 'U64'}.get(key))
                self.arrays[key] = np.empty((self.capacity, *value.shape), dtype=value.dtype)
        for row in rows:
            for key, value in row.items():
                if isinstance(value, dict):
                    for name, item in value.items():
                        self.arrays[key][name][self.position] = item
                else:
                    self.arrays[key][self.position] = value
            self.position = (self.position + 1) % self.capacity
            self.size = min(self.capacity, self.size + 1)

    def sample(self, count):
        if self.size < count:
            raise ValueError('Insufficient replay samples')
        indexes = self.rng.integers(self.size, size=count)
        return {k: {n: a[indexes] for n, a in v.items()} if isinstance(v, dict) else v[indexes]
                for k, v in self.arrays.items()}

    def state_dict(self):
        # Save only initialized rows, not unused capacity (which may contain arbitrary memory).
        arrays = None if self.arrays is None else {
            k: {n: a[:self.size].copy() for n, a in v.items()} if isinstance(v, dict) else v[:self.size].copy()
            for k, v in self.arrays.items()}
        return dict(capacity=self.capacity, position=self.position, size=self.size,
                    rng=self.rng.bit_generator.state, arrays=arrays)

    def load_state_dict(self, state):
        if state['capacity'] != self.capacity:
            raise ValueError('Replay capacity mismatch')
        self.position, self.size = state['position'], state['size']
        self.rng.bit_generator.state = state['rng']
        def expand(a):
            out = np.empty((self.capacity, *a.shape[1:]), dtype=a.dtype)
            out[:self.size] = a
            return out
        self.arrays = None if state['arrays'] is None else {
            k: {n: expand(a) for n, a in v.items()} if isinstance(v, dict) else expand(v)
            for k, v in state['arrays'].items()}
