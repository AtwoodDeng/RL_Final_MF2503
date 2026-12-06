"""Run one controlled trajectory with the shared Level protocol and reward."""
import math

import numpy as np

from level_challenge.bridge import ProtocolError
from level_challenge.decision_router import DecisionRouter
from level_challenge.progress_potential import wave_process
from level_challenge.rewards import IncompleteEpisode, terminal_reward
from level_challenge.reward_progress import ProgressReward

from .inputs import offpolicy_reward_contract


class EpisodeAborted(RuntimeError):
    def __init__(self, reason, decisions=0, status='technical_failure'):
        super().__init__(reason)
        self.decisions = decisions
        self.status = status


class RewardInputError(ValueError):
    """A fatal input contract error, distinct from a retryable failed episode."""


def _reward_error(reason, config, instance, episode_id, message=None):
    message = message or {}
    progress = message.get('data', {}).get('progress')
    stage = config.get('stageId', instance[0] if isinstance(instance, tuple) and instance else None)
    return RewardInputError(
        f'{reason}; stageId={stage!r}, case={instance!r}, episodeId={episode_id!r}, '
        f'state={message.get("type")!r}, decisionId={message.get("decisionId")!r}, progress={progress!r}')


def _check_progress(message, obs, *, required):
    p, _ = wave_process(message['data'].get('progress'))
    if required and p is None:
        raise ValueError('R3 requires visible wave progress')
    expected = np.asarray((0., 0.) if p is None else (p, 1.), dtype=np.float32)
    if not np.array_equal(obs.get('progress_extra'), expected):
        raise ValueError('Encoded progress_extra must match shared wave progress [p, valid]')


def run_episode(bridge, encoder, config, output, episode_id, policy,
                reward_config, *, instance, action_timeout=300, artifacts='full'):
    """Return a complete trajectory, including normal zero-decision terminals."""
    router = DecisionRouter(encoder)
    has_progress = 'progress_extra' in encoder.space.spaces
    try:
        reward = offpolicy_reward_contract(reward_config, progress_input=has_progress)
    except ValueError as exc:
        raise _reward_error(str(exc), config, instance, episode_id) from exc
    tracker = ProgressReward(reward['rewardConfig'])
    r3 = tracker.config['mode'] == 'r3'
    observations, actions, rewards, dones, masks, next_masks = [], [], [], [], [], []
    decisions = 0

    def reward_at(message, obs, *, reset=False):
        try:
            if has_progress and message['type'] == 'decision':
                _check_progress(message, obs, required=r3)
            if reset:
                tracker.reset(message)
                return None
            return float(tracker.step(message))
        except ValueError as exc:
            raise _reward_error(str(exc), config, instance, episode_id, message) from exc

    try:
        message = bridge.reset(config, output, episode_id, action_timeout=action_timeout,
                               artifacts=artifacts)
        message, obs = router.advance(message, bridge)
        if message['type'] == 'decision':
            reward_at(message, obs, reset=True)
        while message['type'] == 'decision':
            mask = obs['mask'].astype(bool)
            if not mask.any():
                raise EpisodeAborted('No legal action at a non-terminal decision', decisions)
            action = int(policy(obs, decisions))
            if not 0 <= action < len(mask) or not mask[action]:
                raise ValueError(f'Policy chose illegal action {action}')
            observations.append(encoder_flat(encoder, obs))
            actions.append(action)
            masks.append(mask)
            decisions += 1
            message, obs = router.advance(bridge.step(action), bridge)
            done = message['type'] == 'terminal'
            dones.append(done)
            next_masks.append(np.zeros_like(mask) if done else obs['mask'].astype(bool))
            if not done:
                rewards.append(reward_at(message, obs))
        summary = message['data']['summary']
        if summary.get('timedOut'):
            raise EpisodeAborted(str(summary.get('exitReason')), decisions, 'timeout')
        if summary.get('truncated'):
            raise EpisodeAborted(str(summary.get('exitReason')), decisions, 'truncated')
        win = terminal_reward(message)
        if actions:
            rewards.append(reward_at(message, obs))
    except (ProtocolError, IncompleteEpisode) as exc:
        status = 'timeout' if isinstance(exc, ProtocolError) and str(exc) == 'Harness response timeout' else 'technical_failure'
        raise EpisodeAborted(str(exc), decisions, status) from exc

    episode_return = initial_potential = terminal = nonterminal_total = positive_fraction = None
    if decisions:
        episode_return = math.fsum(rewards)
        initial_potential = tracker.initial_potential
        expected_return = win - initial_potential
        if not math.isclose(episode_return, expected_return, rel_tol=0., abs_tol=1e-8):
            reason = f'Reward return identity failed: got {episode_return}, expected {expected_return}'
            raise _reward_error(reason, config, instance, episode_id, message)
        terminal = rewards[-1]
        nonterminal = rewards[:-1]
        nonterminal_total = math.fsum(nonterminal)
        if nonterminal:
            positive_fraction = sum(value > 0. for value in nonterminal) / len(nonterminal)
    return dict(instance=instance, observations=observations, actions=actions,
                rewards=rewards, dones=dones, masks=masks, next_masks=next_masks,
                win=win, decisions=decisions, episodeReturn=episode_return,
                initialPotential=initial_potential, terminalReward=terminal,
                nonterminalReward=nonterminal_total, nonterminalPositiveFraction=positive_fraction)


def encoder_flat(encoder, obs):
    return np.concatenate([np.asarray(obs[key], dtype=np.float32).reshape(-1)
                           for key in encoder.space.spaces if key != 'mask'])
