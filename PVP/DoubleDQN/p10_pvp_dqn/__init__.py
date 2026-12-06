"""Independent masked Double DQN implementation for P10 PvP."""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[4]
SOURCE = Path(__file__).resolve().parents[1]
RESULTS = ROOT / 'Research/PVP/DoubleDQNResults'
# Reuse read-only game adapters without changing the PPO package.
sys.path.insert(0, str(ROOT / 'Research/PVP/Script'))

