"""Masked Double DQN and QR-DQN agents.

Three rules are enforced everywhere a value is read, because each one is a real
Level failure mode:

* **Argmax only over legal actions.** Illegal candidates carry no meaning.
* **Target evaluation also only over legal actions.** A state with no legal
  action is a protocol error, never a silent zero.
* **No bootstrap on termination.** The environment hands back an all-zero
  observation at the terminal step; running a max over it would invent a value.

With ``r0`` rewards and ``gamma = 1`` the true policy return lies in ``[0, 1]``.
Network estimates can exceed that range; convergence and numerical stability
are checked on known returns, without treating estimates as probability bounds.
"""
import math

import numpy as np
import torch
from torch import nn

from .config import (DEFAULT_BATCH_SIZE, DEFAULT_EPS_END, DEFAULT_EPS_START,
                     DEFAULT_EPS_STEPS, DEFAULT_GRAD_CLIP, DEFAULT_HUBER_KAPPA,
                     DEFAULT_LR, DEFAULT_TARGET_SYNC, DEFAULT_WARMUP,
                     MAX_CANDIDATES, OffpolicyConfig)
from .networks import build


def masked_logits(values, mask):
    """Set illegal candidates to -inf so they can never win an argmax."""
    if mask is None:
        return values
    mask = mask.bool()
    if values.dim() == 3:
        mask = mask.unsqueeze(-1).expand_as(values)
    return values.masked_fill(~mask, float('-inf'))


def masked_mean_quantiles(quantiles, mask):
    """Mean over quantiles for each candidate, with illegal candidates at -inf."""
    means = quantiles.mean(dim=-1)
    return masked_logits(means, mask)


def masked_argmax(values, mask, where):
    """Argmax over legal actions only; empty mask is a hard error."""
    legal = mask.bool()
    if not legal.any(dim=-1).all():
        raise ValueError(f'No legal action while computing {where}')
    scores = masked_logits(values, legal)
    return scores.argmax(dim=-1)


def gather_candidates(values, actions):
    """Gather per-candidate values for the taken actions.

    ``values`` is (B, 3) or (B, 3, K); ``actions`` is (B,).
    """
    index = actions.view(-1, 1, 1).expand(-1, 1, values.shape[-1]) \
        if values.dim() == 3 else actions.view(-1, 1)
    return values.gather(1, index).squeeze(1)


def quantile_huber_loss(prediction, target, taus, kappa=DEFAULT_HUBER_KAPPA):
    """Dabney et al. (2018) quantile Huber loss.

    prediction, target: (B, N); taus: (N,).
    """
    if not math.isfinite(kappa) or kappa <= 0:
        raise ValueError('huber_kappa must be finite and > 0')
    delta = target.unsqueeze(1) - prediction.unsqueeze(2)      # (B, N_pred, N_targ)
    abs_delta = delta.abs()
    huber = torch.where(abs_delta <= kappa,
                        0.5 * delta.pow(2),
                        kappa * (abs_delta - 0.5 * kappa))
    weight = (taus.view(1, -1, 1) - (delta < 0).to(delta.dtype)).abs()
    return (weight * huber / kappa).mean(dim=2).sum(dim=1).mean()


class BaseAgent:
    def __init__(self, space, representation, config: OffpolicyConfig):
        # Accept either a gymnasium Dict space or its ``.spaces`` mapping, so
        # callers cannot get this subtly wrong.
        self.dict_space = space if hasattr(space, 'spaces') else None
        self.space = space.spaces if self.dict_space is not None else space
        self.spaces = self.space
        self.representation = representation
        self.config = config
        self.device = torch.device(config.device)
        if not math.isfinite(config.huber_kappa) or config.huber_kappa <= 0:
            raise ValueError('huber_kappa must be finite and > 0')
        if config.gamma != 1.0:
            raise ValueError('gamma must be 1.0')
        self.online = build(space, representation, config.algo,
                            quantiles=config.quantiles).to(self.device)
        self.target = build(space, representation, config.algo,
                            quantiles=config.quantiles).to(self.device)
        self.target.load_state_dict(self.online.state_dict())
        self.target.eval()
        self.optimizer = torch.optim.Adam(self.online.parameters(), lr=config.learning_rate)
        self.updates = 0
        self.last_loss = None

    # ------------------------------------------------------------------ shared
    def _to_tensor(self, obs_dict):
        """Convert a dict of observation blocks (batched arrays) to tensors.

        ``mask`` is optional: replay stores it in its own column, so unflattened
        batches do not carry it.
        """
        out = {}
        for key, spec in self.spaces.items():
            if key not in obs_dict:
                continue
            block = obs_dict[key]
            tensor = torch.as_tensor(np.asarray(block), device=self.device)
            if key == 'mask':
                out[key] = tensor.float()
            elif np.issubdtype(spec.dtype, np.integer):
                out[key] = tensor.long()
            else:
                out[key] = tensor.float()
        return out

    def _batch_to_obs(self, flat_batch):
        """Unflatten stored rows back into block dict + tensors."""
        return self._to_tensor(self._unflatten(np.asarray(flat_batch)))

    def _flatten(self, obs):
        """Turn one encoder obs dict into a single flat vector for storage."""
        parts = []
        for key, spec in self.spaces.items():
            if key == 'mask':
                continue
            parts.append(np.asarray(obs[key], dtype=np.float32).reshape(-1))
        return np.concatenate(parts)

    def _unflatten(self, batch_flat):
        out = {}
        offset = 0
        for key, spec in self.spaces.items():
            if key == 'mask':
                continue
            size = int(np.prod(spec.shape))
            piece = batch_flat[:, offset:offset + size]
            offset += size
            out[key] = piece.reshape((batch_flat.shape[0],) + spec.shape)
        return out

    def obs_size(self):
        return sum(int(np.prod(spec.shape))
                   for key, spec in self.spaces.items() if key != 'mask')

    # --------------------------------------------------------------- behaviour
    def epsilon(self, steps_done):
        c = self.config
        if steps_done >= c.eps_steps:
            return c.eps_end
        span = max(c.eps_steps, 1)
        return c.eps_start + (c.eps_end - c.eps_start) * (steps_done / span)

    def select_action(self, obs, rng, steps_done, epsilon=None):
        """epsilon-greedy restricted to legal candidates."""
        mask = np.asarray(obs['mask'], dtype=bool)
        legal = np.flatnonzero(mask)
        if legal.size == 0:
            raise ValueError('No legal action available')
        eps = self.epsilon(steps_done) if epsilon is None else float(epsilon)
        if eps > 0.0 and rng.random() < eps:
            return int(legal[rng.integers(0, legal.size)]), eps
        with torch.no_grad():
            batch = {}
            for key in self.spaces:
                if key == 'mask':
                    continue
                value = np.asarray(obs[key])
                tensor = torch.as_tensor(value, device=self.device)
                if np.issubdtype(self.spaces[key].dtype, np.integer):
                    tensor = tensor.long()
                else:
                    tensor = tensor.float()
                batch[key] = tensor.unsqueeze(0)
            self.online.eval()
            quantiles = self.online(batch)
            self.online.train()
        values = quantiles.mean(dim=-1)[0].detach().cpu().numpy()
        values = np.where(mask, values, -np.inf)
        return int(values.argmax()), eps

    def predict_value(self, obs):
        """Maximum legal estimated Q; this is not a probability lower bound."""
        mask = np.asarray(obs['mask'], dtype=bool)
        with torch.no_grad():
            batch = {}
            for key in self.spaces:
                if key == 'mask':
                    continue
                tensor = torch.as_tensor(np.asarray(obs[key]), device=self.device)
                tensor = tensor.long() if np.issubdtype(
                    self.spaces[key].dtype, np.integer) else tensor.float()
                batch[key] = tensor.unsqueeze(0)
            quantiles = self.online(batch)
            best = masked_argmax(quantiles.mean(dim=-1), torch.as_tensor(mask, device=self.device).unsqueeze(0), 'predict_value')
            return float(quantiles.mean(dim=-1)[0, best].item())

    # ------------------------------------------------------------------ update
    def _validate_actions(self, actions, masks):
        """Reject invalid replay actions before any network or optimizer work."""
        if actions.ndim != 1 or masks.shape != (actions.shape[0], MAX_CANDIDATES):
            raise ValueError('Actions and current mask have incompatible shapes')
        if actions.dtype not in (torch.uint8, torch.int8, torch.int16, torch.int32, torch.int64):
            raise ValueError('Current actions must be integer indices')
        if ((actions < 0) | (actions >= MAX_CANDIDATES)).any():
            raise ValueError('Current action is outside the candidate range')
        if not masks.gather(1, actions.long().unsqueeze(1)).all():
            raise ValueError('Current action is not legal in current mask')

    def update(self, batch):
        raise NotImplementedError

    def sync_target(self):
        self.target.load_state_dict(self.online.state_dict())

    # ------------------------------------------------------------ persistence
    def state_dict(self):
        return dict(algo=self.config.algo,
                    quantiles=self.config.quantiles,
                    online=self.online.state_dict(),
                    target=self.target.state_dict(),
                    optimizer=self.optimizer.state_dict(),
                    updates=self.updates,
                    config=self.config.to_dict())

    def load_state_dict(self, state):
        if state['algo'] != self.config.algo:
            raise ValueError('Checkpoint algo mismatch')
        self.online.load_state_dict(state['online'])
        self.target.load_state_dict(state['target'])
        self.optimizer.load_state_dict(state['optimizer'])
        self.updates = int(state['updates'])


class DoubleDQNAgent(BaseAgent):
    def update(self, batch):
        obs = self._batch_to_obs(batch['obs'])
        actions = torch.as_tensor(batch['action'], device=self.device)
        rewards = torch.as_tensor(batch['reward'], device=self.device)
        done = torch.as_tensor(batch['done'], device=self.device).bool()
        masks = torch.as_tensor(batch['mask'], device=self.device).bool()
        self._validate_actions(actions, masks)
        actions = actions.long()

        q = self.online(obs).squeeze(-1)                       # (B, 3)

        with torch.no_grad():
            bootstrap = rewards.clone()
            live = ~done
            if live.any():
                next_obs = self._batch_to_obs(batch['next_obs'][live.cpu().numpy()])
                next_masks = torch.as_tensor(batch['next_mask'][live.cpu().numpy()], device=self.device).bool()
                online_next = self.online(next_obs).squeeze(-1)
                best = masked_argmax(online_next, next_masks, 'target selection')
                target_next = self.target(next_obs).squeeze(-1)
                evaluated = gather_candidates(target_next, best)
                bootstrap[live] = rewards[live] + self.config.gamma * evaluated

        taken = gather_candidates(q, actions)
        loss = nn.functional.smooth_l1_loss(taken, bootstrap)

        self.optimizer.zero_grad()
        loss.backward()
        nn.utils.clip_grad_norm_(self.online.parameters(), self.config.grad_clip)
        self.optimizer.step()
        self.updates += 1
        self.last_loss = float(loss.item())
        self.last_selected_q_mean = float(taken.detach().mean().item())
        if self.updates % self.config.target_sync == 0:
            self.sync_target()
        return self.last_loss


class QRDQNAgent(BaseAgent):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, **kwargs)
        count = self.config.quantiles
        self.taus = torch.tensor([(i + 0.5) / count for i in range(count)],
                                 device=self.device)

    def update(self, batch):
        obs = self._batch_to_obs(batch['obs'])
        actions = torch.as_tensor(batch['action'], device=self.device)
        rewards = torch.as_tensor(batch['reward'], device=self.device)
        done = torch.as_tensor(batch['done'], device=self.device).bool()
        masks = torch.as_tensor(batch['mask'], device=self.device).bool()
        self._validate_actions(actions, masks)
        actions = actions.long()
        count = self.config.quantiles

        quantiles = self.online(obs)                            # (B, 3, N)
        taken = gather_candidates(quantiles, actions)           # (B, N)

        with torch.no_grad():
            target_quantiles = rewards.unsqueeze(1).expand(-1, count).clone()
            live = ~done
            if live.any():
                next_obs = self._batch_to_obs(batch['next_obs'][live.cpu().numpy()])
                next_masks = torch.as_tensor(batch['next_mask'][live.cpu().numpy()], device=self.device).bool()
                online_next = self.online(next_obs)
                best = masked_argmax(online_next.mean(dim=-1), next_masks,
                                     'target selection')
                target_next = self.target(next_obs)
                index = best.view(-1, 1, 1).expand(-1, 1, count)
                evaluated = target_next.gather(1, index).squeeze(1)
                target_quantiles[live] = rewards[live].unsqueeze(1) + \
                    self.config.gamma * evaluated

        loss = quantile_huber_loss(taken, target_quantiles, self.taus,
                                   self.config.huber_kappa)
        self.optimizer.zero_grad()
        loss.backward()
        nn.utils.clip_grad_norm_(self.online.parameters(), self.config.grad_clip)
        self.optimizer.step()
        self.updates += 1
        self.last_loss = float(loss.item())
        self.last_selected_q_mean = float(taken.detach().mean().item())
        if self.updates % self.config.target_sync == 0:
            self.sync_target()
        return self.last_loss


def create_agent(space, representation, config: OffpolicyConfig):
    if config.algo == 'double_dqn':
        return DoubleDQNAgent(space, representation, config)
    if config.algo == 'qr_dqn':
        return QRDQNAgent(space, representation, config)
    raise ValueError(f'Unknown algo: {config.algo}')
