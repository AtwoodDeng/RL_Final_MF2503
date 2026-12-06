"""Agent behaviour: mask discipline, terminals, value range, checkpoint roundtrip."""
import numpy as np
import pytest
import torch
from gymnasium import spaces

from offpolicy.agents import (DoubleDQNAgent, QRDQNAgent, create_agent,
                              gather_candidates, masked_argmax, masked_logits,
                              quantile_huber_loss)
from offpolicy.config import OffpolicyConfig

OBS = 12


def tiny_space():
    return spaces.Dict(dict(
        context=spaces.Box(-np.inf, np.inf, (4,), np.float32),
        candidates=spaces.Box(-np.inf, np.inf, (3, 5), np.float32),
        effects=spaces.Box(-np.inf, np.inf, (3, 2, 6), np.float32),
        banked=spaces.Box(-np.inf, np.inf, (2, 6), np.float32),
        mask=spaces.Box(0, 1, (3,), np.float32),
        hero_tokens=spaces.Box(0, 12, (6,), np.int64),
        attribute_levels=spaces.Box(0, np.inf, (6, 1), np.float32)))


REP = 'minimal_events_embedding'


def obs_dict(mask=(True, True, True), size=1):
    space = tiny_space()
    out = {}
    for key, spec in space.spaces.items():
        if key == 'mask':
            out[key] = np.tile(np.asarray(mask, dtype=np.float32), (size, 1))
        elif np.issubdtype(spec.dtype, np.integer):
            out[key] = np.zeros((size,) + spec.shape, dtype=np.int64)
        else:
            out[key] = np.random.default_rng(0).random((size,) + spec.shape).astype(np.float32)
    return out


def replay_batch(space, size=8, mask=(1, 1, 1), done_last=True):
    obs_size = sum(int(np.prod(s.shape)) for k, s in space.spaces.items() if k != 'mask')
    batch = dict(
        index=np.arange(size),
        obs=np.random.default_rng(1).random((size, obs_size)).astype(np.float32),
        next_obs=np.random.default_rng(2).random((size, obs_size)).astype(np.float32),
        action=np.zeros(size, dtype=np.int64),
        reward=np.zeros(size, dtype=np.float32),
        done=np.zeros(size, dtype=bool),
        mask=np.tile(np.asarray(mask, dtype=bool), (size, 1)),
        next_mask=np.tile(np.asarray(mask, dtype=bool), (size, 1)))
    if done_last:
        batch['done'][-1] = True
    return batch


# ------------------------------------------------------------- mask utilities

def test_masked_logits_makes_illegal_impossible():
    values = torch.tensor([[1.0, 2.0, 3.0]])
    mask = torch.tensor([[True, False, True]])
    out = masked_logits(values, mask)
    assert out[0, 1] == float('-inf')
    assert out[0, 0] == 1.0 and out[0, 2] == 3.0


def test_masked_argmax_never_picks_an_illegal_action():
    # Illegal candidate has by far the largest raw value.
    values = torch.tensor([[1.0, 99.0, 2.0]])
    mask = torch.tensor([[True, False, True]])
    assert int(masked_argmax(values, mask, 'test')) == 2


def test_masked_argmax_raises_on_empty_mask():
    values = torch.tensor([[1.0, 2.0, 3.0]])
    mask = torch.tensor([[False, False, False]])
    with pytest.raises(ValueError):
        masked_argmax(values, mask, 'test')


def test_gather_candidates_scalar_and_quantile():
    scalar = torch.tensor([[1.0, 2.0, 3.0]])
    assert gather_candidates(scalar, torch.tensor([2])).item() == 3.0
    quantiles = torch.arange(12, dtype=torch.float32).reshape(1, 3, 4)
    picked = gather_candidates(quantiles, torch.tensor([1]))
    assert picked.tolist() == [[4.0, 5.0, 6.0, 7.0]]


# ------------------------------------------------------------ action selection

@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_select_action_only_returns_legal(algo):
    cfg = OffpolicyConfig(algo=algo, gamma=1.0)
    agent = create_agent(tiny_space(), REP, cfg)
    rng = np.random.default_rng(0)
    single = {k: v[0] for k, v in obs_dict((True, False, False)).items()}
    for _ in range(50):
        action, _eps = agent.select_action(single, rng, steps_done=0)
        assert action == 0


def test_select_action_raises_when_no_legal_action():
    cfg = OffpolicyConfig(algo='double_dqn')
    agent = create_agent(tiny_space(), REP, cfg)
    obs = {k: v[0] for k, v in obs_dict((False, False, False)).items()}
    with pytest.raises(ValueError):
        agent.select_action(obs, np.random.default_rng(0), 0)


def test_greedy_beats_random_at_zero_epsilon():
    """With epsilon forced to 0 the choice must be a single deterministic action."""
    cfg = OffpolicyConfig(algo='double_dqn', eps_end=0.0)
    agent = create_agent(tiny_space(), REP, cfg)
    rng = np.random.default_rng(0)
    obs = {k: v[0] for k, v in obs_dict().items()}
    choices = {agent.select_action(obs, rng, 10**9, epsilon=0.0)[0] for _ in range(30)}
    assert len(choices) == 1                       # deterministic when eps == 0


def test_epsilon_is_still_exploring_at_the_floor():
    """eps_end is a floor, not zero: the floor must still produce randomness."""
    cfg = OffpolicyConfig(algo='double_dqn', eps_start=1.0, eps_end=0.05, eps_steps=10)
    agent = create_agent(tiny_space(), REP, cfg)
    rng = np.random.default_rng(0)
    obs = {k: v[0] for k, v in obs_dict().items()}
    choices = {agent.select_action(obs, rng, 10**9)[0] for _ in range(200)}
    assert len(choices) > 1


def test_epsilon_schedule_endpoints():
    cfg = OffpolicyConfig(algo='double_dqn', eps_start=1.0, eps_end=0.05, eps_steps=100)
    agent = create_agent(tiny_space(), REP, cfg)
    assert agent.epsilon(0) == pytest.approx(1.0)
    assert agent.epsilon(50) == pytest.approx(0.525)
    assert agent.epsilon(100) == pytest.approx(0.05)
    assert agent.epsilon(10**6) == pytest.approx(0.05)


# ---------------------------------------------------------------- update rules

@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_update_runs_and_reports_loss(algo):
    cfg = OffpolicyConfig(algo=algo, batch_size=4, warmup=1, target_sync=10)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)
    batch = replay_batch(space, 4)
    batch['action'] = batch['action'].astype(np.int8)  # replay storage dtype
    loss = agent.update(batch)
    assert np.isfinite(loss)
    assert agent.updates == 1


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_terminal_target_equals_reward(algo):
    """done=True must not bootstrap: the target is exactly the reward."""
    cfg = OffpolicyConfig(algo=algo, batch_size=2, target_sync=1000)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)
    batch = replay_batch(space, 2)
    batch['done'][:] = True
    batch['reward'][:] = 1.0
    # Poison the successor so any accidental bootstrap would be obvious.
    batch['next_obs'][:] = 1e6
    loss = agent.update(batch)
    assert np.isfinite(loss)


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_update_rejects_empty_next_mask(algo):
    cfg = OffpolicyConfig(algo=algo, batch_size=2)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)
    batch = replay_batch(space, 2, done_last=False)
    batch['next_mask'][:] = False
    with pytest.raises(ValueError):
        agent.update(batch)


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_q_converges_to_known_win_probability(algo):
    """r0 + gamma=1 makes Q the win probability. Verify it is actually learned.

    All transitions terminate immediately with reward 1, so every Q must
    converge to 1.0 and every quantile mean must converge to 1.0. This is a
    convergence assertion, not an initialisation invariant: an untrained head
    legitimately outputs values outside [0, 1].
    """
    cfg = OffpolicyConfig(algo=algo, batch_size=32, learning_rate=1e-3,
                          target_sync=20)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)

    batch = replay_batch(space, 32)
    batch['done'][:] = True
    batch['reward'][:] = 1.0

    for _ in range(600):
        agent.update(batch)

    obs = agent._batch_to_obs(batch['obs'])
    with torch.no_grad():
        values = agent.online(obs).mean(-1)
    # Every legal candidate should have learned P(win) = 1. Threshold is loose
    # because a single random init can lag; the point is that it converges at
    # all, which an incorrect TD target would prevent.
    legal = torch.as_tensor(batch['mask'])
    picked = values[legal]
    assert float(picked.min()) > 0.75, f'{algo} did not converge: min={picked.min()}'
    assert float(picked.max()) <= 1.5, f'{algo} overshot: max={picked.max()}'


def test_target_sync_copies_weights():
    cfg = OffpolicyConfig(algo='double_dqn', batch_size=2, target_sync=2)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)
    with torch.no_grad():
        for p in agent.online.parameters():
            p.add_(1.0)
    assert not all(torch.equal(a, b) for a, b in
                   zip(agent.online.parameters(), agent.target.parameters()))
    agent.sync_target()
    assert all(torch.equal(a, b) for a, b in
               zip(agent.online.parameters(), agent.target.parameters()))


# ---------------------------------------------------------------- persistence

@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_checkpoint_roundtrip_is_exact(algo):
    cfg = OffpolicyConfig(algo=algo)
    space = tiny_space()
    agent = create_agent(space, REP, cfg)
    agent.update(replay_batch(space, 4))
    state = agent.state_dict()

    fresh = create_agent(space, REP, OffpolicyConfig(algo=algo))
    fresh.load_state_dict(state)
    assert fresh.updates == agent.updates
    for a, b in zip(agent.online.parameters(), fresh.online.parameters()):
        assert torch.equal(a, b)
    for a, b in zip(agent.target.parameters(), fresh.target.parameters()):
        assert torch.equal(a, b)


def test_checkpoint_rejects_algo_mismatch():
    space = tiny_space()
    dqn = create_agent(space, REP, OffpolicyConfig(algo='double_dqn'))
    state = dqn.state_dict()
    qr = create_agent(space, REP, OffpolicyConfig(algo='qr_dqn'))
    with pytest.raises(ValueError):
        qr.load_state_dict(state)


def test_quantile_huber_loss_is_zero_for_perfect_prediction():
    taus = torch.tensor([0.25, 0.75])
    target = torch.tensor([[1.0, 1.0]])
    prediction = target.clone()
    assert quantile_huber_loss(prediction, target, taus).item() == pytest.approx(0.0, abs=1e-7)


def test_quantile_huber_loss_positive_when_wrong():
    taus = torch.tensor([0.25, 0.75])
    target = torch.tensor([[1.0, 0.0]])
    prediction = torch.tensor([[0.0, 1.0]])
    assert quantile_huber_loss(prediction, target, taus).item() > 0.0


@pytest.mark.parametrize('kappa, expected', [(1.0, 0.25), (0.5, 0.375)])
def test_quantile_loss_hand_calculation(kappa, expected):
    prediction = torch.zeros(1, 2, requires_grad=True)
    loss = quantile_huber_loss(prediction, torch.tensor([[0., 1.]]),
                               torch.tensor([.25, .75]), kappa)
    assert loss.item() == pytest.approx(expected)
    loss.backward()
    assert prediction.grad.tolist()[0] == pytest.approx([-.125, -.375])


def test_target_permutation_preserves_quantile_loss_and_gradient():
    target = torch.tensor([[-2., .3, 4.], [3., -1., 2.]])
    prediction = torch.tensor([[.1, .4, .8], [-.3, .2, .9]], requires_grad=True)
    taus = torch.tensor([1/6, .5, 5/6])
    loss = quantile_huber_loss(prediction, target, taus, .5)
    gradient, = torch.autograd.grad(loss, prediction)
    permuted = quantile_huber_loss(prediction, target[:, [2, 0, 1]], taus, .5)
    permuted_gradient, = torch.autograd.grad(permuted, prediction)
    torch.testing.assert_close(loss, permuted)
    torch.testing.assert_close(gradient, permuted_gradient)


@pytest.mark.parametrize('kappa', [0., -1., float('nan'), float('inf')])
def test_quantile_loss_rejects_invalid_kappa(kappa):
    with pytest.raises(ValueError, match='huber_kappa'):
        quantile_huber_loss(torch.zeros(1, 2), torch.ones(1, 2),
                            torch.tensor([.25, .75]), kappa)


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
@pytest.mark.parametrize('action', [-1, 1, 3, .5])
def test_update_rejects_invalid_current_action_without_update(algo, action):
    agent = create_agent(tiny_space(), REP, OffpolicyConfig(algo=algo))
    batch = replay_batch(tiny_space(), 2, mask=(1, 0, 1))
    batch['action'] = np.full(2, action)
    before = [p.detach().clone() for p in agent.online.parameters()]
    with pytest.raises(ValueError, match='[Aa]ction'):
        agent.update(batch)
    assert agent.updates == 0
    assert not agent.optimizer.state
    assert all(torch.equal(a, b) for a, b in zip(before, agent.online.parameters()))


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
@pytest.mark.parametrize('all_terminal', [False, True])
def test_exact_td_targets_and_terminal_network_exclusion(algo, all_terminal, monkeypatch):
    import offpolicy.agents as module
    agent = create_agent(tiny_space(), REP, OffpolicyConfig(algo=algo))
    count = agent.config.quantiles
    batch = replay_batch(tiny_space(), 3)
    batch['done'][:] = [all_terminal, True, True]
    batch['reward'][:] = [.25, -1., 1.]
    batch['next_mask'][:] = False
    batch['next_mask'][0] = [True, False, True]
    batch['next_obs'][1:] = np.nan
    online_calls, target_calls = [], []
    parameter = next(agent.online.parameters()).flatten()[0]

    def online(obs):
        size = obs['context'].shape[0]
        online_calls.append(size)
        assert all(torch.isfinite(v).all() for v in obs.values())
        # Illegal candidate wins raw ranking; legal action 2 beats action 0.
        return torch.tensor([1., 99., 3.]).view(1, 3, 1).expand(size, 3, count) + parameter * 0

    def target(obs):
        size = obs['context'].shape[0]
        target_calls.append(size)
        assert all(torch.isfinite(v).all() for v in obs.values())
        # Target ranking reverses legal actions. Must still evaluate action 2.
        return torch.tensor([20., 100., 2.]).view(1, 3, 1).expand(size, 3, count) + torch.arange(count) / count

    monkeypatch.setattr(agent.online, 'forward', online)
    monkeypatch.setattr(agent.target, 'forward', target)
    captured = []
    if algo == 'double_dqn':
        original = module.nn.functional.smooth_l1_loss
        def loss(prediction, targets):
            captured.append(targets.clone())
            return original(prediction, targets)
        monkeypatch.setattr(module.nn.functional, 'smooth_l1_loss', loss)
    else:
        original = module.quantile_huber_loss
        def loss(prediction, targets, taus, kappa):
            captured.append(targets.clone())
            return original(prediction, targets, taus, kappa)
        monkeypatch.setattr(module, 'quantile_huber_loss', loss)
    assert np.isfinite(agent.update(batch))
    expected = torch.tensor(batch['reward']).view(3, 1).expand(3, count).clone()
    if not all_terminal:
        expected[0] += 2 + torch.arange(count) / count
    actual = captured[0].reshape(3, count)
    torch.testing.assert_close(actual, expected, rtol=0, atol=0)
    assert online_calls == ([3] if all_terminal else [3, 1])
    assert target_calls == ([] if all_terminal else [1])


@pytest.mark.parametrize('algo', ['double_dqn', 'qr_dqn'])
def test_predict_value_is_maximum_legal_estimate(algo, monkeypatch):
    agent = create_agent(tiny_space(), REP, OffpolicyConfig(algo=algo))
    count = agent.config.quantiles
    values = torch.tensor([-.5, 99., 1.5]).view(1, 3, 1).expand(1, 3, count)
    monkeypatch.setattr(agent.online, 'forward', lambda obs: values)
    obs = {key: value[0] for key, value in obs_dict((1, 0, 1)).items()}
    assert agent.predict_value(obs) == pytest.approx(1.5)
