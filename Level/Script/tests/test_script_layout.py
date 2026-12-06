"""Regression checks for relocated runners and self-contained frozen imports."""
import ast
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def test_root_contains_only_unified_python_entrypoint():
    assert sorted(path.name for path in ROOT.glob('*.py')) == ['challenge.py']


def test_generator_preserves_current_serial_runner(tmp_path):
    """Regenerating must not remove the hero stage used by B/C training."""
    for name in ('Prepare/prepare_serial_runner.py', 'Train/train_hero_upgrade_base.py'):
        destination = tmp_path / name
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(ROOT / name, destination)
    subprocess.run([sys.executable, '-B', str(tmp_path / 'Prepare/prepare_serial_runner.py')],
                   check=True, capture_output=True, text=True, timeout=30)
    generated = (tmp_path / 'Train/train_serial_stage_base.py').read_text(encoding='utf-8')
    current = (ROOT / 'Train/train_serial_stage_base.py').read_text(encoding='utf-8')
    assert generated == current


def test_frozen_sources_resolve_without_falling_back_to_live_code(tmp_path):
    # Extract the actual collection expression without executing the publisher,
    # which would update real preparation packages.
    publisher = ROOT / 'Prepare/finalize_suite_original.py'
    tree = ast.parse(publisher.read_text(encoding='utf-8'))
    assignment = next(node for node in tree.body if isinstance(node, ast.Assign)
                      and any(isinstance(t, ast.Name) and t.id == 'source_paths' for t in node.targets))
    sources = eval(compile(ast.Expression(assignment.value), str(publisher), 'eval'), {'script_root': ROOT})
    frozen = tmp_path / 'Research/Level/Script'
    for source in sources:
        destination = frozen / source.relative_to(ROOT)
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, destination)
    mapping = json.loads((ROOT / 'configs/script_layout.json').read_text(encoding='utf-8'))['implementations']
    for old, new in mapping.items():
        assert not (frozen / old).exists()
        assert (frozen / new).is_file()
    code = '''
import pathlib, sys
from Train import train_reference_comparison as reference
from Train import train_suite_original as suite
from Audit import audit_minimal_events as audit
from Prepare import prepare_stage66 as prepare
from Verify import verify_wide_table_runtime as verify
from level_challenge import config, trainer
frozen = pathlib.Path(sys.argv[1])
for module in (reference, suite, audit, prepare, verify, config, trainer):
    assert pathlib.Path(module.__file__).is_relative_to(frozen), module.__file__
assert suite.RecordedPPO is reference.RecordedPPO
assert config.REPO == frozen.parents[2]
assert pathlib.Path(trainer.__file__) == frozen / 'Train/trainer.py'
'''
    env = dict(os.environ, PYTHONPATH=os.pathsep.join((str(frozen), str(ROOT))))
    result = subprocess.run([sys.executable, '-B', '-c', code, str(frozen)], cwd=tmp_path,
                            env=env, capture_output=True, text=True, timeout=45)
    assert result.returncode == 0, result.stderr
