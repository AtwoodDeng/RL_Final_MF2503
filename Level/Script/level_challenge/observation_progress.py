"""Progress input: route the R3 wave potential into the critic as a zero-init residual.

Why this module exists
----------------------
R3 shapes the reward with ``Phi(s) = w_w * p(s) + ...``. Potential shaping moves
the optimal value function by ``-Phi(s)``, so a critic that cannot see ``p`` must
spend capacity memorising it, and two states that differ only in wave progress
become indistinguishable. The base V4 projection does not carry progress at all
(``projection_minimal_events.project`` only reads it for range validation).

Why not just widen ``context``
-----------------------------
That is exactly the trap documented in Plan/2026-12-04 sec.11.2: widening a
shared ``Linear`` input changes the random draws for every downstream matrix, so
the 0-step policy moves and every A/B comparison loses its footing (the reference
arm drifted 6.00% -> 38.75% this way).

So progress enters through a dedicated zero-initialised residual branch. At
initialisation the branch contributes exactly 0.0 to ``state``, which makes the
initial logits and the initial value bit-identical to the base network.

Payload
-------
``progress_extra = [p, valid]`` where ``p`` comes from the *same*
``wave_process`` helper the reward uses. Observation and reward therefore agree
by construction: one implementation, one number.
"""
import copy
import numpy as np
from gymnasium import spaces
from .config import digest
from .progress_potential import wave_process

VERSION = 'level_minimal_events_progress_v12'
NETWORK = 'minimal_events_progress_candidate_v12'
WIDTH = 2          # p, valid


def input_config(value=None):
    value = dict(value or {})
    if set(value) - {'enabled'}:
        raise ValueError('Unknown progressInput option')
    result = dict(enabled=False)
    result.update(value)
    if type(result['enabled']) is not bool:
        raise ValueError('progressInput.enabled must be boolean')
    return result


class ProgressEncoder:
    """Decorator: base V4 encoder plus a two-dimension progress block."""

    def __init__(self, base):
        self.base = base
        self.representation, self.kmax = base.representation, base.kmax
        self.space = spaces.Dict(dict(base.space.spaces,
                                      progress_extra=spaces.Box(-np.inf, np.inf, (WIDTH,), np.float32)))
        self.schema = dict(copy.deepcopy(base.schema), version=VERSION, networkVersion=NETWORK,
                           progressInput=dict(enabled=True, width=WIDTH,
                                              rule='wave_process_shared_with_reward_v1'))
        self.schema['fingerprint'] = digest({k: v for k, v in self.schema.items() if k != 'fingerprint'})
        self.coverage = dict(observations=0, visible=0, hidden=0)

    def validate_bridge(self, bridge):
        self.base.validate_bridge(bridge)

    def empty(self):
        return {k: np.zeros(v.shape, dtype=v.dtype) for k, v in self.space.spaces.items()}

    def encode(self, data):
        obs = self.base.encode(data)
        # The base encoder builds its own dict; progress_extra is ours to add.
        if 'progress_extra' not in obs:
            obs = dict(obs, progress_extra=np.zeros(WIDTH, np.float32))
        p, _ = wave_process(data.get('progress') or {})
        self.coverage['observations'] += 1
        if p is None:
            # Progress not published is "not visible", not "wave 0". The valid
            # bit keeps the two distinguishable; inside the observation this is
            # a soft miss, unlike the reward which fails closed.
            self.coverage['hidden'] += 1
            obs['progress_extra'][:] = (0., 0.)
        else:
            self.coverage['visible'] += 1
            obs['progress_extra'][:] = (p, 1.)
        return obs

    def describe(self):
        result = self.base.describe()
        result.update(shapes={k: list(v.shape) for k, v in self.space.spaces.items()},
                      rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                      fingerprint=self.schema['fingerprint'], progressInput=self.schema['progressInput'])
        return result


def attach_progress_input(result, config):
    options = input_config((config or {}).get('progressInput'))
    if not options['enabled']:
        return result
    base, snapshot, contract = result
    if snapshot != 4:
        raise ValueError('Progress input requires the V4 base encoder')
    encoder = ProgressEncoder(base)
    contract = dict(contract, obsVersion=VERSION, networkVersion=NETWORK,
                    schemaFingerprint=encoder.schema['fingerprint'],
                    progressInput=encoder.schema['progressInput'])
    contract['representationFingerprint'] = digest(
        {k: v for k, v in contract.items() if k != 'representationFingerprint'})
    return encoder, snapshot, contract