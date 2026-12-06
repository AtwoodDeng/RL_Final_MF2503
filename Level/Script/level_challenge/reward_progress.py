"""Versioned reward accounting over a cumulative, authoritative combat ledger.

The ledger is a protocol requirement, not inferred from wave indices or monster IDs.
An old harness therefore remains usable for R0 and fails closed for R1/R2.

R3 is a wave-progress potential (Ng et al. 1999). It needs no ledger: it reads
``progress`` from the public snapshot through the shared ``wave_process`` helper,
so the potential the critic sees and the potential the reward pays are the same
number by construction.

R4 uses only a caller-supplied, frozen win probability as its potential.
"""
import math
import warnings
from .config import digest, read_json
from .progress_potential import wave_process
from .rewards import terminal_reward

VERSION = 'combat_progress_reward_v1'
LEDGER_VERSION = 'mainline_combat_ledger_v1'
# R3 reads the public progress block instead of the combat ledger.
LEDGER_MODES = ('r1_equal', 'r1_weighted', 'r2')
MODES = ('r0', 'r1_equal', 'r1_weighted', 'r2', 'r3', 'r4_value')

# R3 is the default from 2026-12-06 (S23). With alpha=1 its episode return
# telescopes to the R0 terminal reward minus a constant, so the objective is
# unchanged while the signal is delivered at the transition that caused it.
DEFAULT_MODE = 'r3'
# Retired: superseded for a stated reason, do not select in new experiments.
#   r1_equal / r1_weighted -> counts settled fights, i.e. the same launch-progress
#       number, without adding information (S22 sec.1); their boss weight is
#       also unreachable because the final fight never enters the ledger.
#   r2 -> Phi = accumulated weighted progress is not a function of the state,
#       so the critic cannot represent it (Plan/2026-12-04 sec.11.3-D).
DEPRECATED_MODES = ('r1_equal', 'r1_weighted', 'r2')
# Retained, not deprecated: R0 is R3 at alpha=0 and stays the paired control.
# It is no longer the default.
CONTROL_MODES = ('r0',)
FIELDS = ('enabled', 'mode', 'weights', 'alpha', 'terminalBonus', 'gamma')
VALUE_PROVENANCE_FIELDS = ('valueCheckpointFingerprint', 'valueSplit')
OPTIONAL_FIELDS = ('valueWeight', *VALUE_PROVENANCE_FIELDS)


def _value_split(split):
    """Copy the JSON-ready team split and reject leakage between its pools."""
    pools = ('train', 'validation', 'test')
    if not isinstance(split, dict) or set(split) != set(pools):
        raise ValueError('valueSplit requires train, validation and test team ID lists')
    result = {}
    seen = set()
    for pool in pools:
        teams = split[pool]
        if not isinstance(teams, (list, tuple)):
            raise ValueError('valueSplit pools must be team ID lists')
        for team in teams:
            if not (type(team) is int or (isinstance(team, str) and team.strip())):
                raise ValueError('valueSplit team IDs must be integers or nonempty strings')
            # Protocol team IDs may be written as either numbers or strings.
            if str(team) in seen:
                raise ValueError('valueSplit must contain mutually exclusive team IDs without duplicates')
            seen.add(str(team))
        result[pool] = list(teams)
    return result


def deprecation_notice(mode):
    """Return the retired-mode message, or None when the mode is current."""
    if mode in DEPRECATED_MODES:
        reason = {'r1_equal': 'counts settled fights (launch progress) without adding information',
                  'r1_weighted': 'counts settled fights; its boss weight is unreachable',
                  'r2': 'Phi is not a function of the state, so the critic cannot represent it'}
        return (f'reward mode {mode!r} is deprecated: {reason[mode]}. '
                f'Use {DEFAULT_MODE!r}; {", ".join(CONTROL_MODES)} stays available as the control.')
    return None


def reward_config(value=None):
    value = dict(value or {})
    if set(value) - set(FIELDS) - set(OPTIONAL_FIELDS):
        raise ValueError('Unknown reward configuration field')
    result = dict(enabled=True, mode=DEFAULT_MODE, weights={'normal': 1., 'elite': 3., 'boss': 10.},
                  alpha=1., terminalBonus=0., gamma=1.)
    result.update(value)
    if type(result['enabled']) is not bool:
        raise ValueError('Reward enabled must be boolean')
    if result['mode'] not in MODES:
        raise ValueError('Unknown reward mode')
    if set(result['weights']) != {'normal', 'elite', 'boss'}:
        raise ValueError('Explicit normal/elite/boss weights required')
    for number in [*result['weights'].values(), result['alpha'], result['terminalBonus'], result['gamma']]:
        if isinstance(number, bool) or not isinstance(number, (int, float)) or not math.isfinite(number) or number < 0:
            raise ValueError('Reward parameters must be finite nonnegative numbers')
    if result['gamma'] != 1.:
        raise ValueError('Progress reward v1 requires gamma=1 at controlled decision boundaries')
    if result['enabled'] and result['mode'] in ('r0', 'r2', 'r3', 'r4_value') and result['terminalBonus'] != 0:
        raise ValueError('Terminal bonus is only supported for R1')
    if any(w <= 0 for w in result['weights'].values()):
        raise ValueError('Combat weights must be positive')
    provenance = set(value).intersection(VALUE_PROVENANCE_FIELDS)
    if result['mode'] == 'r4_value':
        if 'valueWeight' in value:
            raise ValueError('R4 uses alpha instead of valueWeight')
        if not result['enabled']:
            for field in provenance:
                del result[field]
        elif result['alpha'] > 0 or provenance:
            fingerprint = result.get('valueCheckpointFingerprint')
            if not isinstance(fingerprint, str) or not fingerprint.strip():
                raise ValueError('R4 requires a nonempty valueCheckpointFingerprint')
            result['valueSplit'] = _value_split(result.get('valueSplit'))
    elif provenance:
        raise ValueError('Value model provenance is only supported for R4')
    if not result['enabled']:
        result['mode'], result['terminalBonus'] = 'r0', 0.
    # Only R3 (or an explicit override) carries valueWeight, so that the digest
    # of r0/r1/r2 keeps matching the 275 historical checkpoints.
    if result['mode'] == 'r3' or 'valueWeight' in value:
        weight = float(value.get('valueWeight', 0.))
        if not math.isfinite(weight) or weight < 0:
            raise ValueError('valueWeight must be a finite nonnegative number')
        result['valueWeight'] = weight
    notice = deprecation_notice(result['mode'])
    if notice:
        warnings.warn(notice, DeprecationWarning, stacklevel=2)
    return result


def load_reward_config(path):
    """Read a complete JSON configuration once before a run; fail on typos/missing values."""
    value = read_json(path)
    if (not isinstance(value, dict) or not set(FIELDS) <= set(value)
            or set(value) - set(FIELDS) - set(OPTIONAL_FIELDS)):
        raise ValueError('Reward JSON must contain: ' + ', '.join(sorted(FIELDS))
                         + ' (optional: ' + ', '.join(sorted(OPTIONAL_FIELDS)) + ')')
    return reward_config(value)


def reward_contract(value=None):
    config = reward_config(value)
    return dict(rewardVersion=VERSION, rewardConfig=config,
                rewardFingerprint=digest(config),
                combatLedgerVersion=None if config['mode'] not in LEDGER_MODES else LEDGER_VERSION,
                # Explicit, machine-readable status so a report never has to guess
                # whether a mode is current, the control, or retired.
                defaultMode=DEFAULT_MODE, deprecatedModes=list(DEPRECATED_MODES),
                controlModes=list(CONTROL_MODES),
                deprecation=deprecation_notice(config['mode']))


class ProgressReward:
    """Account for rewards at controlled decision boundaries.

    For active R4, ``value_fn(data) -> float`` predicts a win probability
    from the public decision snapshot. The caller owns observation encoding,
    checkpoint loading and freezing the predictor for the whole run.
    """

    def __init__(self, config=None, value_fn=None):
        self.config = reward_config(config)
        self.value_fn = value_fn
        if self.config['mode'] == 'r3' and self.config.get('valueWeight', 0.) > 0 and value_fn is None:
            raise ValueError('R3 with valueWeight>0 requires an injected value function')
        if self.config['mode'] == 'r4_value' and self.config['alpha'] > 0 and not callable(value_fn):
            raise ValueError('R4 with alpha>0 requires an injected value function')
        self.started = False
        self.initial_potential = 0.
        self.total = None
        self.wave = None

    def _read(self, message):
        ledger = message['data'].get('combatLedger')
        if not isinstance(ledger, dict) or ledger.get('version') != LEDGER_VERSION:
            raise ValueError('Authoritative combat ledger required for progress reward')
        episode = message.get('episodeId')
        if not episode or ledger.get('episodeId') != episode:
            raise ValueError('Combat ledger episode mismatch')
        rows = {}
        for row in ledger['fights']:
            key = row.get('fightInstanceId')
            if not isinstance(key, str) or not key or key in rows:
                raise ValueError('Missing or duplicate combat instance')
            if row.get('source') not in ('mainline', 'extra') or type(row.get('completed')) is not bool:
                raise ValueError('Unverified combat provenance/completion')
            if row['completed'] is not True or type(row.get('winTeam')) is not int or row['winTeam'] not in (1, 2):
                raise ValueError('Ledger must contain settled game combats only')
            if type(row.get('settledFrame')) is not int or row['settledFrame'] < 0:
                raise ValueError('Missing combat settlement frame')
            if row['source'] == 'mainline' and self.config['mode'] != 'r1_equal' and row.get('difficulty') not in self.config['weights']:
                raise ValueError('Explicit verified combat difficulty required')
            rows[key] = dict(row)
        return episode, rows

    def _live_progress(self, message):
        """Read and validate the public progress block for R3."""
        progress = (message.get('data') or {}).get('progress')
        p, wave = wave_process(progress)
        if p is None:
            raise ValueError('R3 requires visible wave progress')
        total = progress.get('totalWaves')
        if self.total is None:
            self.total = total
        elif total != self.total:
            raise ValueError('totalWaves changed within an episode')
        if self.wave is not None and wave < self.wave:
            raise ValueError('Wave progress decreased within an episode')
        self.wave = wave
        return p

    def _phi(self, message):
        """Potential for the current state. Only uses the current public snapshot."""
        config = self.config
        if config['mode'] == 'r2':
            return config['alpha'] * self.progress
        if config['mode'] == 'r4_value':
            prediction = float(self.value_fn(message['data']))
            if not 0. <= prediction <= 1.:
                raise ValueError('R4 value function must return a win probability in [0, 1]')
            return config['alpha'] * prediction
        phi = config['alpha'] * self._live_progress(message)
        if config.get('valueWeight', 0.) > 0:
            phi += config['valueWeight'] * float(self.value_fn(message['data']))
        return phi

    def reset(self, message):
        self.started = False
        self.progress = 0.
        self.potential = 0.
        self.seen = {}
        self.total, self.wave = None, None
        self.episode = message.get('episodeId')
        if self.config['mode'] in LEDGER_MODES:
            self.episode, self.seen = self._read(message)
        mode = self.config['mode']
        if mode == 'r3' or (mode == 'r4_value' and self.config['alpha'] > 0
                            and message.get('type') != 'terminal'):
            # Phi(s_0), not 0: the start state can have a nonzero potential. The
            # episode return carries that constant offset. Translating it away
            # would make Phi depend on s_0.
            self.potential = self._phi(message)
        self.initial_potential = self.potential
        # Combat before the first controlled decision is outside this trajectory.
        self.started = True

    def step(self, message):
        if not self.started:
            raise ValueError('Reward tracker requires reset; terminal trajectories cannot continue')
        done = message['type'] == 'terminal'
        base = terminal_reward(message) if done else 0.
        mode = self.config['mode']
        if mode == 'r0' or (mode == 'r4_value' and self.config['alpha'] == 0):
            self.started = not done
            return base
        if mode in ('r3', 'r4_value'):
            potential = 0. if done else self._phi(message)
            reward = base + potential - self.potential
            self.potential = potential
            self.started = not done
            return float(reward)
        episode, rows = self._read(message)
        if episode != self.episode or any(key not in rows or rows[key] != row for key, row in self.seen.items()):
            raise ValueError('Combat ledger changed episode, lost entries, or rewrote settlement')
        increment = 0.
        for key, row in rows.items():
            if key not in self.seen and row['source'] == 'mainline' and row['winTeam'] == 1:
                increment += 1. if mode == 'r1_equal' else self.config['weights'][row['difficulty']]
        progress = self.progress + increment
        potential = 0. if done else self.config['alpha'] * progress
        reward = (base + potential - self.potential if mode == 'r2'
                  else increment + self.config['terminalBonus'] * base)
        self.seen, self.progress, self.potential = rows, progress, potential
        self.started = not done
        return float(reward)
