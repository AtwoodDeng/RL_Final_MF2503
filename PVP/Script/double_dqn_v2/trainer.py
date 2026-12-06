import copy
import json
import random
import time
import traceback
from dataclasses import asdict
import numpy as np
import torch
from torch.nn import functional as F
from .adapter import prepare, make_vec, make_env, write_json
from .checkpoint import save_checkpoint, load_checkpoint, restore_rng, rng_state
from .network import CandidateQNetwork, DqnPolicy, choose_actions, tensors, double_dqn_targets
from .replay import ReplayBuffer
from .records import RunRecord
from p10_pvp_v2.baselines import RandomLegalPolicy, FixedTemplatePolicy
from p10_pvp_v2.evaluation import PairedEvaluator
from p10_pvp_v2.schemas import digest, BattleExecutionError


def make_network(config, vocab):
    return CandidateQNetwork(max(vocab.heroes.values()) + 1, max(vocab.equipment.values()) + 1,
                             asdict(config.environment.model)).to(config.environment.device)


def append_jsonl(path, value):
    with path.open('a', encoding='utf-8') as f:
        f.write(json.dumps(value, ensure_ascii=False) + '\n')


def checkpoint_due(transitions, saved_transitions, interval):
    """Cross an absolute step boundary; only commit at a complete episode batch."""
    return transitions // interval > saved_transitions // interval


def collect_batch(vec, obs, network, epsilon, rng, device, deadline):
    """Commit is caller-owned: any failure discards the entire in-flight worker batch."""
    count = len(obs['draft_step'])
    if np.any(obs['draft_step'] != 0):
        raise ValueError('Collection must start at an episode boundary')
    workers = vec.env_method('get_state')
    keys = [digest(w['case']) for w in workers]
    episodes = [[] for _ in range(count)]
    terminal_infos = None
    for step in range(6):
        if time.monotonic() >= deadline:
            raise TimeoutError('Collection budget reached; incomplete batch discarded')
        masks = np.asarray(vec.env_method('action_masks'), dtype=bool)
        actions = choose_actions(network, obs, masks, epsilon, rng, device)
        following, rewards, dones, infos = vec.step(actions)
        expected = step == 5
        if not np.all(np.asarray(dones) == expected):
            raise ValueError('PvP episode must terminate exactly at pick six')
        next_masks = np.zeros_like(masks) if expected else np.asarray(vec.env_method('action_masks'), dtype=bool)
        for i in range(count):
            next_obs = infos[i]['terminal_observation'] if expected else {k: v[i] for k, v in following.items()}
            episodes[i].append(dict(obs={k: v[i].copy() for k, v in obs.items()}, mask=masks[i].copy(),
                                    action=int(actions[i]), reward=float(rewards[i]),
                                    next_obs={k: v.copy() for k, v in next_obs.items()},
                                    next_mask=next_masks[i].copy(), done=bool(dones[i]), case_key=keys[i]))
        obs = following
        if expected:
            terminal_infos = infos
    return obs, episodes, terminal_infos


def update_network(online, target, optimizer, replay, params, device):
    batch = replay.sample(params.batch_size)
    expected = double_dqn_targets(online, target, batch, params.gamma, device)
    q = online(tensors(batch['obs'], device))
    actions = torch.as_tensor(batch['action'], dtype=torch.long, device=device)
    chosen = q.gather(1, actions[:, None]).squeeze(1)
    loss = F.smooth_l1_loss(chosen, expected)
    if not torch.isfinite(loss):
        raise FloatingPointError('Nonfinite TD loss')
    optimizer.zero_grad(set_to_none=True)
    loss.backward()
    norm = torch.nn.utils.clip_grad_norm_(online.parameters(), params.max_grad_norm, error_if_nonfinite=True)
    optimizer.step()
    return dict(td_loss=float(loss.detach()), q_mean=float(chosen.detach().mean()),
                q_min=float(chosen.detach().min()), q_max=float(chosen.detach().max()),
                target_mean=float(expected.mean()), grad_norm=float(norm))


class MainRosterPolicy:
    def select_action(self, obs, mask, case, state):
        own = case.metadata.get('own_account', {})
        main = set(own.get('main_hero_ids', []))
        return min(np.flatnonzero(mask), key=lambda i: (case.candidates[i].hero_id not in main,
                                                       case.candidates[i].hero_id))


def evaluate(network, config, catalog, vocab, dataset, manifest, run, split, deadline, tag):
    cfg = config.environment
    cases = dataset.split(split)
    env = make_env(cfg, catalog, vocab, cases, manifest, run, 999, deadline)
    state = rng_state()
    try:
        policies = {'current': DqnPolicy(network, cfg.device),
                    'random': RandomLegalPolicy(cfg.dataset_seed if cfg.dataset_seed is not None else cfg.seed),
                    'fixed_template': FixedTemplatePolicy()}
        if cfg.sampling_mode == 'food_account':
            policies['account_main'] = MainRosterPolicy()
        result = PairedEvaluator().evaluate(policies, cases, env, deadline)
        write_json(run / 'analysis' / f'{tag}.json', dict(complete=result.complete, summary=result.summary, rows=result.rows))
        return result
    finally:
        env.close()
        restore_rng(state)


def train(config, resume=None):
    record = RunRecord('resume' if resume else 'train', config)
    run = record.path
    cfg, params = config.environment, config.dqn
    deadline = record.started + cfg.budget_seconds
    training_deadline = deadline - cfg.finalization_seconds
    vec = None
    counters = dict(episodes=0, transitions=0, updates=0, update_credit=0, last_eval=0,
                    last_checkpoint=0, battle_frames=0, collection_seconds=0., update_seconds=0.,
                    evaluation_seconds=0., checkpoint_seconds=0.)
    saved = None
    best = None
    status = 'complete'
    try:
        torch.set_num_threads(1)
        random.seed(cfg.seed); np.random.seed(cfg.seed); torch.manual_seed(cfg.seed)
        rng = np.random.default_rng(cfg.seed + 100000)
        catalog, vocab, dataset, manifest = prepare(config, run)
        record.log('运行中', {'config': config.to_dict(), 'resume': str(resume) if resume else None})
        online = make_network(config, vocab)
        write_json(run / 'analysis/model_summary.json', dict(
            architecture='double_dqn_v2_mlp', parameters=sum(p.numel() for p in online.parameters())))
        target = copy.deepcopy(online).eval()
        target.requires_grad_(False)
        optimizer = torch.optim.Adam(online.parameters(), lr=params.learning_rate)
        replay = ReplayBuffer(params.capacity, cfg.seed + 200000)
        state = load_checkpoint(resume, manifest) if resume else None
        vec = make_vec(cfg, catalog, vocab, dataset, manifest, run, training_deadline)
        if state:
            online.load_state_dict(state['online']); target.load_state_dict(state['target'])
            optimizer.load_state_dict(state['optimizer']); replay.load_state_dict(state['replay'])
            counters, best = state['counters'], state['best']
            observations = [vec.env_method('set_state', worker, indices=i)[0] for i, worker in enumerate(state['workers'])]
            obs = {k: np.stack([o[k] for o in observations]) for k in observations[0]}
            rng.bit_generator.state = state['exploration_rng']; restore_rng(state['rng'])
        else:
            obs = vec.reset()
        def save():
            nonlocal saved
            started = time.monotonic()
            counters['last_checkpoint'] = counters['episodes']
            counters['last_checkpoint_steps'] = counters['transitions']
            saved = save_checkpoint(run / 'checkpoints', config, manifest, online, target, optimizer,
                                    replay, rng, vec.env_method('get_state'), counters, best)
            counters['checkpoint_seconds'] += time.monotonic() - started

        def validate():
            nonlocal best
            if deadline - time.monotonic() < max(10., cfg.finalization_seconds / 2):
                return
            start = time.monotonic()
            result = evaluate(online, config, catalog, vocab, dataset, manifest, run, 'validation',
                              deadline - max(5., cfg.finalization_seconds / 2), f"validation_{counters['episodes']:08}")
            counters['evaluation_seconds'] += time.monotonic() - start
            counters['last_eval'] = counters['episodes']
            score = result.summary['current']['win_rate']
            if result.complete and (best is None or score > best['score']):
                best = dict(score=score, episodes=counters['episodes'],
                            weights={k: v.detach().cpu().clone() for k, v in online.state_dict().items()})
            append_jsonl(run / 'analysis/evaluations.jsonl', dict(episodes=counters['episodes'],
                         seconds=time.monotonic() - record.started, complete=result.complete, summary=result.summary))

        save()
        if not resume:
            validate()
            save()
        estimate = 0.
        while counters['episodes'] + cfg.workers <= params.max_episodes:
            if time.monotonic() + max(1., estimate * 1.5) >= training_deadline:
                status = 'budget_reached'; break
            start = time.monotonic()
            epsilon = params.epsilon(counters['episodes'])
            vec.set_attr('policy_version', counters['updates'])
            try:
                obs, episodes, infos = collect_batch(vec, obs, online, epsilon, rng, cfg.device, training_deadline)
            except TimeoutError:
                # Last safe checkpoint remains valid. Do not save an in-flight worker state.
                status = 'budget_partial_batch_discarded'; break
            for episode in episodes:
                replay.add_episode(episode, params.n_step, params.gamma)
            estimate = time.monotonic() - start
            counters['collection_seconds'] += estimate
            counters['episodes'] += len(episodes)
            counters['transitions'] += 6 * len(episodes)
            counters['battle_frames'] += sum(int(info['battle'].get('frames', 0)) for info in infos)
            update_stats = {}
            start = time.monotonic()
            if counters['episodes'] >= params.warmup_episodes and replay.size >= params.batch_size:
                counters['update_credit'] += 6 * len(episodes)
                while counters['update_credit'] >= params.transitions_per_update:
                    if time.monotonic() >= training_deadline:
                        break
                    update_stats = update_network(online, target, optimizer, replay, params, cfg.device)
                    counters['updates'] += 1
                    counters['update_credit'] -= params.transitions_per_update
                    if counters['updates'] % params.target_interval == 0:
                        target.load_state_dict(online.state_dict())
            counters['update_seconds'] += time.monotonic() - start
            workers = vec.env_method('get_state')
            append_jsonl(run / 'analysis/train.jsonl', dict(counters, epsilon=epsilon, replay_size=replay.size,
                         elapsed_seconds=time.monotonic() - record.started,
                         battle_calls=sum(w['calls'] for w in workers), cache_hits=sum(w['hits'] for w in workers),
                         errors=sum(w['errors'] for w in workers), mean_reward=float(np.mean([e[-1]['reward'] for e in episodes])),
                         **update_stats))
            if counters['episodes'] - counters['last_eval'] >= params.eval_every_episodes:
                validate(); save()
            elif checkpoint_due(counters['transitions'], counters.get('last_checkpoint_steps',
                                counters['last_checkpoint'] * 6), params.checkpoint_every_steps):
                save()
            if counters['episodes'] == cfg.workers or counters['episodes'] % (cfg.workers * 10) == 0:
                print(f"episodes={counters['episodes']} updates={counters['updates']} remaining={deadline-time.monotonic():.1f}s", flush=True)
        if status != 'budget_partial_batch_discarded':
            if counters['last_eval'] != counters['episodes'] or best is None:
                validate()
            save()
        result = dict(status=status, counters=counters, elapsed_seconds=time.monotonic() - record.started,
                      latest=str(saved), best_validation=None if best is None else best['score'],
                      best_episodes=None if best is None else best['episodes'],
                      test_evaluated=False, run_dir=str(run))
        record.finish(result)
        return run
    except BaseException as exc:
        (run / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='failed', error=str(exc), counters=counters, latest=str(saved) if saved else None))
        raise
    finally:
        if vec is not None:
            vec.close()


def evaluate_checkpoint(config, checkpoint, split='test', policy='best'):
    record = RunRecord('evaluate_' + split, config)
    try:
        torch.set_num_threads(1)
        catalog, vocab, dataset, manifest = prepare(config, record.path)
        state = load_checkpoint(checkpoint, manifest)
        network = make_network(config, vocab)
        if policy == 'best' and state['best'] is None:
            raise ValueError('No complete validation selected a best policy; use --policy latest explicitly')
        network.load_state_dict(state['best']['weights'] if policy == 'best' else state['online'])
        record.log('运行中', dict(checkpoint=str(checkpoint), split=split, policy=policy))
        result = evaluate(network, config, catalog, vocab, dataset, manifest, record.path, split,
                          record.started + config.environment.budget_seconds, 'evaluation')
        record.finish(dict(status='complete' if result.complete else 'incomplete', summary=result.summary))
        return record.path
    except BaseException as exc:
        (record.path / 'logs/failure.txt').write_text(traceback.format_exc(), encoding='utf-8')
        record.finish(dict(status='failed', error=str(exc)))
        raise
