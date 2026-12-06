"""Allow experiment outputs to live outside read-only source directories."""
import os
from pathlib import Path
from . import ROOT


def output_root(feature):
    requested = os.environ.get('P10_PVP_OUTPUT_ROOT')
    if not requested:
        return Path(feature).resolve()
    path = (Path(requested) / Path(feature).name).resolve()
    if not path.is_relative_to((ROOT / 'Research/PVP').resolve()):
        raise ValueError('P10_PVP_OUTPUT_ROOT must stay under Research/PVP')
    return path
