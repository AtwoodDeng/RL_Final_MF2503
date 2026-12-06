"""Independent v2 adapter, reusing the tested DQN replay and checkpoint modules."""
from pathlib import Path
from model_common import ROOT
SOURCE = Path(__file__).resolve().parent
from model_common.output import output_root
RESULTS = output_root(SOURCE)
__path__.append(str(ROOT / 'Research/PVP/DoubleDQN/p10_pvp_dqn'))
