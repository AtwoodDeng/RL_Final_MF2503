import copy
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import numpy as np
import torch
from torch import nn
from p10_pvp_dqn.config import Config, DqnConfig
from p10_pvp_dqn.network import CandidateQNetwork, masked_argmax, double_dqn_targets, choose_actions, tensors
from p10_pvp_dqn.replay import ReplayBuffer, episode_transitions
from p10_pvp_dqn.trainer import collect_batch, update_network
from p10_pvp_dqn.checkpoint import save_checkpoint, load_checkpoint, resolve_checkpoint, restore_rng


def observation(step=0):
    out = {}
    for prefix, size in [('candidate', 12), ('opponent', 6)]:
        out[prefix + '_hero_ids'] = np.arange(1, size + 1, dtype=np.int64)
        out[prefix + '_equipment_ids'] = np.ones((size, 4), dtype=np.int64)
        out[prefix + '_numeric'] = np.ones((size, 6), dtype=np.float32) * .3
    out['selected_slots'] = np.array(list(range(step)) + [-1] * (6 - step), dtype=np.int64)
    out['draft_step'] = np.array([step], dtype=np.int64)
    return out


def episode():
    rows = []
    for i in range(6):
        mask = np.arange(12) >= i
        rows.append(dict(obs=observation(i), mask=mask, action=i, reward=float(i == 5),
                         next_obs=observation(i + 1), next_mask=np.zeros(12, bool) if i == 5 else np.arange(12) > i,
                         done=i == 5, case_key='test'))
    return rows


class TableNetwork(nn.Module):
    def __init__(self, values):
        super().__init__()
        self.register_buffer('values', torch.tensor(values, dtype=torch.float32))
    def forward(self, obs):
        return self.values.expand(len(next(iter(obs.values()))), -1)


class DqnTests(unittest.TestCase):
    def setUp(self):
        torch.set_num_threads(1)
        torch.manual_seed(12)
        self.config = Config()
        self.model = CandidateQNetwork(20, 3, dict(hero_embedding_dim=4, equipment_embedding_dim=2,
                                                   unit_hidden_dim=8, context_hidden_dim=16))

    def test_double_selection_and_terminal_no_bootstrap(self):
        batch = dict(reward=np.array([.2, 1.]), done=np.array([False, True]), n=np.array([3, 1]),
                     next_obs={'x': np.zeros((2, 1))}, next_mask=np.array([[True, True, False], [False]*3]))
        # Online selects action 1. Target would select action 0; illegal action 2 is largest.
        value = double_dqn_targets(TableNetwork([1, 3, 100]), TableNetwork([9, 2, 200]), batch, .5, 'cpu')
        np.testing.assert_allclose(value.numpy(), [.45, 1.])
        batch['next_mask'][0] = False
        with self.assertRaises(ValueError):
            double_dqn_targets(TableNetwork([1, 3, 100]), TableNetwork([9, 2, 200]), batch, 1, 'cpu')

    def test_n_step_tail_and_reject_incomplete(self):
        rows = episode_transitions(episode(), 3, .5)
        self.assertEqual([r['reward'] for r in rows], [0, 0, 0, .25, .5, 1])
        self.assertEqual([r['n'] for r in rows], [3, 3, 3, 3, 2, 1])
        self.assertEqual([r['done'] for r in rows], [False, False, False, True, True, True])
        replay = ReplayBuffer(12, 1)
        with self.assertRaises(ValueError):
            replay.add_episode(episode()[:5], 3, 1)
        self.assertEqual(replay.size, 0)

    def test_masked_exploration(self):
        obs = {k: np.stack([v] * 20) for k, v in observation().items()}
        masks = np.zeros((20, 12), bool); masks[:, [2, 4]] = True
        for epsilon in [0, 1]:
            selected = choose_actions(self.model, obs, masks, epsilon, np.random.default_rng(1), 'cpu')
            self.assertTrue(set(selected).issubset({2, 4}))
        with self.assertRaises(ValueError):
            masked_argmax(torch.zeros(1, 12), torch.zeros(1, 12, dtype=torch.bool))

    def test_candidate_permutation_with_selected_remapping(self):
        original = observation(2)
        permutation = np.array([8, 3, 0, 11, 5, 1, 9, 6, 10, 2, 7, 4])
        inverse = np.argsort(permutation)
        changed = copy.deepcopy(original)
        for key in changed:
            if key.startswith('candidate_'):
                changed[key] = changed[key][permutation]
        changed['selected_slots'][:2] = inverse[changed['selected_slots'][:2]]
        def forward(obs):
            return self.model(tensors({k: v[None] for k, v in obs.items()}, 'cpu')).detach().numpy()[0]
        np.testing.assert_allclose(forward(changed), forward(original)[permutation], atol=1e-6)

    def test_ring_restore_rng_and_no_unused_rows(self):
        replay = ReplayBuffer(10, 4)
        replay.add_episode(episode(), 3, 1)
        state = replay.state_dict()
        self.assertEqual(len(state['arrays']['action']), 6)
        replay.add_episode(episode(), 3, 1)
        restored = ReplayBuffer(10, 999)
        restored.load_state_dict(replay.state_dict())
        self.assertEqual(restored.position, 2)
        np.testing.assert_array_equal(replay.sample(8)['action'], restored.sample(8)['action'])

    def test_gradient_update_and_checkpoint_resume(self):
        replay = ReplayBuffer(24, 9)
        replay.add_episode(episode(), 3, 1)
        target = copy.deepcopy(self.model)
        optimizer = torch.optim.Adam(self.model.parameters(), lr=.001)
        params = DqnConfig(batch_size=6)
        first = update_network(self.model, target, optimizer, replay, params, 'cpu')
        self.assertTrue(np.isfinite(first['td_loss']))
        rng = np.random.default_rng(6)
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            folder = save_checkpoint(root, self.config, {'v': 1}, self.model, target, optimizer, replay, rng,
                                     [], {'episodes': 1}, None)
            self.assertEqual(resolve_checkpoint(root), folder)
            with self.assertRaises(ValueError):
                load_checkpoint(folder, {'v': 2})
            state = load_checkpoint(folder, {'v': 1})
            second = copy.deepcopy(self.model)
            second.load_state_dict(state['online'])
            opt2 = torch.optim.Adam(second.parameters(), lr=.001); opt2.load_state_dict(state['optimizer'])
            buffer2 = ReplayBuffer(24, 1); buffer2.load_state_dict(state['replay'])
            update_network(self.model, target, optimizer, replay, params, 'cpu')
            update_network(second, target, opt2, buffer2, params, 'cpu')
            for a, b in zip(self.model.parameters(), second.parameters()):
                torch.testing.assert_close(a, b, rtol=0, atol=0)

    def test_collect_uses_terminal_not_autoreset(self):
        class FakeVec:
            def __init__(self): self.step_index = 0
            def env_method(self, method):
                if method == 'get_state': return [{'case': {'id': 1}}]
                return [np.ones(12, bool)]
            def step(self, actions):
                self.step_index += 1
                done = self.step_index == 6
                obs = observation(0 if done else self.step_index)
                info = {'terminal_observation': observation(6)} if done else {}
                return {k: v[None] for k, v in obs.items()}, [float(done)], [done], [info]
        obs = {k: v[None] for k, v in observation().items()}
        following, episodes, _ = collect_batch(FakeVec(), obs, self.model, 0, np.random.default_rng(1), 'cpu', float('inf'))
        self.assertEqual(episodes[0][-1]['next_obs']['draft_step'][0], 6)
        self.assertEqual(following['draft_step'][0, 0], 0)
        self.assertFalse(episodes[0][-1]['next_mask'].any())

    def test_config_roundtrip_and_validation(self):
        self.config.environment.workers = 1
        self.config.validate()  # Independent of PPO batch divisibility.
        with tempfile.TemporaryDirectory() as temp:
            import json
            path = Path(temp) / 'config.json'
            path.write_text(json.dumps(self.config.to_dict()), encoding='utf-8')
            loaded = Config.load(path)
            self.assertEqual(loaded.to_dict(), self.config.to_dict())
        with self.assertRaises(ValueError): DqnConfig(target_interval=0).validate()

    def test_failed_collection_does_not_commit(self):
        class FailingVec:
            def env_method(self, method):
                if method == 'get_state': return [{'case': {'id': 1}}]
                return [np.ones(12, bool)]
            def step(self, actions):
                raise RuntimeError('simulator failure')
        replay = ReplayBuffer(24, 1)
        obs = {k: v[None] for k, v in observation().items()}
        with self.assertRaisesRegex(RuntimeError, 'simulator failure'):
            _, episodes, _ = collect_batch(FailingVec(), obs, self.model, 0, np.random.default_rng(1), 'cpu', float('inf'))
            for row in episodes:
                replay.add_episode(row, 3, 1)
        self.assertEqual(replay.size, 0)


if __name__ == '__main__':
    unittest.main()
