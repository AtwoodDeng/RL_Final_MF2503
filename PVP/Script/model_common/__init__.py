"""Shared infrastructure for independent model experiments."""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[4]
for path in (ROOT / 'Research/PVP/v2/Script', ROOT / 'Research/PVP/DoubleDQN'):
    if str(path) not in sys.path:
        sys.path.insert(0, str(path))
