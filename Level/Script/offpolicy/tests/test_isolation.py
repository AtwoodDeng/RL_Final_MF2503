"""Prove ``offpolicy`` is really independent of the PPO stack.

Two independent checks, both required:

1. **Static**: parse every module in this package and assert the import graph
   only touches the allowed read-only surface of ``level_challenge``.
2. **Runtime**: install a ``sys.meta_path`` blocker that makes the forbidden
   modules unimportable, then import and exercise the package. If someone
   re-adds an SB3 or PPO import, this fails loudly even if the static scan is
   bypassed by a dynamic import.
"""
import ast
import subprocess
import sys
from pathlib import Path

import pytest

PACKAGE = Path(__file__).resolve().parents[1]        # .../Script/offpolicy
SCRIPT_ROOT = PACKAGE.parent                          # .../Script

ALLOWED_LEVEL_CHALLENGE = {
    'level_challenge.bridge',
    'level_challenge.contracts',
    'level_challenge.decision_router',
    'level_challenge.reward_progress',
    'level_challenge.progress_potential',
    'level_challenge.rewards',
    'level_challenge.records',
    'level_challenge.config',
    'level_challenge.observation_minimal_events',
    'level_challenge.schema_minimal_events',
}

FORBIDDEN_PREFIXES = (
    'stable_baselines3',
    'sb3_contrib',
    'level_challenge.policy',
    'level_challenge.env',
    'level_challenge.trainer',
    'level_challenge.networks_minimal_events',
    'level_challenge.networks_v2',
    'level_challenge.networks_v3',
    'level_challenge.networks_minimal',
    'Train',
    'Evaluate',
    'Verify',
    'Calibration',
    'Report',
    'Audit',
    'Prepare',
)


def package_modules():
    """Production modules only.

    The ``tests/`` directory is excluded on purpose: tests are allowed to import
    ``pytest``, and ``test_networks.py`` must touch the PPO network to assert
    structural parity. The isolation guarantee is about shipped code.
    """
    return sorted(path for path in PACKAGE.glob('*.py')
                  if '__pycache__' not in path.parts)


def imported_modules(path):
    """Collect every module name an ``import``/``from`` statement references."""
    tree = ast.parse(path.read_text(encoding='utf-8'))
    found = set()
    for node in ast.walk(tree):
        if isinstance(node, ast.Import):
            for alias in node.names:
                found.add(alias.name)
        elif isinstance(node, ast.ImportFrom):
            if node.level:                        # relative import inside the package
                found.add('.' * node.level + (node.module or ''))
            else:
                found.add(node.module or '')
                for alias in node.names:          # from X import Y -> may be a module
                    found.add(f'{node.module}.{alias.name}' if node.module else alias.name)
    return found


def test_isolation_static_no_forbidden_imports():
    violations = []
    for path in package_modules():
        for name in imported_modules(path):
            if name.startswith('.'):
                continue
            for prefix in FORBIDDEN_PREFIXES:
                if name == prefix or name.startswith(prefix + '.'):
                    violations.append(f'{path.name}: {name}')
            if name.startswith('level_challenge'):
                if name not in ALLOWED_LEVEL_CHALLENGE and \
                        not any(name == allowed or name.startswith(allowed + '.')
                                for allowed in ALLOWED_LEVEL_CHALLENGE):
                    violations.append(f'{path.name}: {name} (not whitelisted)')
    assert not violations, 'Forbidden imports in offpolicy:\n' + '\n'.join(violations)


def test_isolation_static_only_stdlib_torch_numpy():
    allowed_third_party = {'torch', 'numpy', 'gymnasium'}
    stdlib = set(sys.stdlib_module_names)
    violations = []
    for path in package_modules():
        for name in imported_modules(path):
            if name.startswith('.'):
                continue
            root = name.split('.')[0]
            if root in stdlib or root in allowed_third_party or root in ('offpolicy', 'level_challenge'):
                continue
            violations.append(f'{path.name}: {root}')
    assert not violations, 'Unexpected third-party imports:\n' + '\n'.join(violations)


def test_isolation_runtime_blocks_ppo_and_sb3():
    """Import and exercise the package with the PPO stack made unimportable."""
    code = r'''
import sys, importlib.abc, importlib.machinery

BLOCKED = ('stable_baselines3', 'sb3_contrib', 'level_challenge.policy',
           'level_challenge.env', 'level_challenge.trainer',
           'level_challenge.networks_minimal_events')

class Blocker(importlib.abc.MetaPathFinder):
    def find_spec(self, fullname, path=None, target=None):
        for prefix in BLOCKED:
            if fullname == prefix or fullname.startswith(prefix + '.'):
                raise ImportError('blocked by isolation test: ' + fullname)
        return None

sys.meta_path.insert(0, Blocker())

import numpy as np
from offpolicy.agents import create_agent
from offpolicy.config import OffpolicyConfig
from offpolicy.networks import LevelQNetwork
from offpolicy.replay import ReplayBuffer
import offpolicy.train, offpolicy.evaluate

from gymnasium import spaces
space = spaces.Dict(dict(
    context=spaces.Box(-np.inf, np.inf, (36,), np.float32),
    candidates=spaces.Box(-np.inf, np.inf, (3, 45), np.float32),
    effects=spaces.Box(-np.inf, np.inf, (3, 4, 8), np.float32),
    banked=spaces.Box(-np.inf, np.inf, (2, 8), np.float32),
    mask=spaces.Box(0, 1, (3,), np.float32),
    hero_tokens=spaces.Box(0, 12, (6,), np.int64),
    attribute_levels=spaces.Box(0, np.inf, (6, 1), np.float32)))

net = LevelQNetwork(space, 'minimal_events_embedding', quantiles=1)
obs = {k: (torch_zero := __import__('torch').zeros((2,) + v.shape, dtype=(
        __import__('torch').long if str(v.dtype).endswith('int64') else __import__('torch').float32)))
       for k, v in space.spaces.items()}
out = net(obs)
assert tuple(out.shape) == (2, 3, 1), out.shape

for algo in ('double_dqn', 'qr_dqn'):
    cfg = OffpolicyConfig(algo=algo)
    agent = create_agent(space, 'minimal_events_embedding', cfg)
    assert agent.obs_size() > 0

buf = ReplayBuffer(capacity=10, obs_size=17)
print('ISOLATION_OK')
'''
    result = subprocess.run([sys.executable, '-B', '-c', code], cwd=str(SCRIPT_ROOT),
                            capture_output=True, text=True, timeout=180)
    assert result.returncode == 0, result.stderr
    assert 'ISOLATION_OK' in result.stdout


def test_package_does_not_import_sb3_at_all():
    """A direct, fast guard: no module under offpolicy may pull in SB3."""
    code = r'''
import sys
import offpolicy, offpolicy.config, offpolicy.networks, offpolicy.replay
import offpolicy.agents, offpolicy.env_adapter
loaded = [m for m in sys.modules if m.startswith('stable_baselines3') or m.startswith('sb3_contrib')]
assert not loaded, loaded
print('NO_SB3')
'''
    result = subprocess.run([sys.executable, '-B', '-c', code], cwd=str(SCRIPT_ROOT),
                            capture_output=True, text=True, timeout=120)
    assert result.returncode == 0, result.stderr
    assert 'NO_SB3' in result.stdout
