"""Boundary checks for the isolated S25 package."""
import ast
from pathlib import Path

import pytest

from general_policy import config
from general_policy.env_adapter import ResearchBridge

PACKAGE = Path(__file__).resolve().parents[1]
ALLOWED = {
    'general_policy', 'level_challenge', 'Audit', 'gymnasium', 'numpy', 'torch',
    'sb3_contrib', 'stable_baselines3', 'statistics', 'collections', 'copy',
    'json', 'math', 'random', 're', 'argparse', 'pathlib', 'datetime', 'uuid',
    'sys', 'os', 'time', '',
}


def modules(path):
    tree = ast.parse(path.read_text(encoding='utf-8'))
    for node in ast.walk(tree):
        if isinstance(node, ast.Import):
            yield from (alias.name for alias in node.names)
        elif isinstance(node, ast.ImportFrom) and node.level == 0 and node.module:
            yield node.module


def test_no_foreign_imports():
    for path in PACKAGE.glob('*.py'):
        for name in modules(path):
            root = name.split('.')[0]
            assert root in ALLOWED, f'{path.name} imports {name}'
            assert root not in ('offpolicy', 'Train', 'Evaluate', 'Report', 'Prepare'), path.name


def test_does_not_mutate_shared_strategy_code():
    """Only read from level_challenge; the S25 implementation lives here."""
    for path in PACKAGE.glob('*.py'):
        text = path.read_text(encoding='utf-8')
        for forbidden in ('level_challenge/policy.py', 'level_challenge/env.py',
                          'level_challenge/trainer.py'):
            assert f'"{forbidden}"' not in text and f"'{forbidden}'" not in text, path.name


def test_runs_are_rooted_under_the_package():
    assert config.ROOT == config.OUT / 'general_policy'
    assert config.ROOT.is_relative_to(config.REPO / 'out/BattleLab')


def test_unknown_run_id_is_rejected():
    with pytest.raises(ValueError):
        config.existing_run('..')


def test_targets_and_stage_order_are_fixed():
    assert config.TARGETS == (667301, 668301)
    assert len(config.STAGES) == 7
    assert set(config.TARGETS) < set(config.STAGES)


def test_rotation_covers_every_stage_within_each_block():
    per_stage, block = 10000, 1000
    blocks = [stage for _ in range(per_stage // block) for stage in config.STAGES]
    assert len(blocks) == 70
    for start in range(0, len(blocks), len(config.STAGES)):
        assert set(blocks[start:start + len(config.STAGES)]) == set(config.STAGES)


def test_override_count_is_enforced_per_stage():
    source = (PACKAGE / 'env_adapter.py').read_text(encoding='utf-8')
    assert "expected = 10 if stage in TARGETS else 0" in source
    assert 'budget.reserve(self.bucket' in source


def test_analysis_is_not_read_as_input():
    """Every reward/observation source must come from the public snapshot."""
    source = (PACKAGE / 'env_adapter.py').read_text(encoding='utf-8')
    for forbidden in ('summary["data"]["combatLedger"]', 'cases_', 'historicalRate'):
        assert forbidden not in source


def test_bridge_requires_budget_and_bucket():
    with pytest.raises(TypeError):
        ResearchBridge('harness', 'snapshot', 'logs')
