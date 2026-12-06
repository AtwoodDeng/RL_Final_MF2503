"""Reuse checkpoint format while bounding complete replay snapshots per run."""
import shutil
from p10_pvp_dqn.checkpoint import resolve_checkpoint, pointer, rng_state, restore_rng, load_checkpoint
from p10_pvp_dqn.checkpoint import save_checkpoint as base_save


def save_checkpoint(root, *args, **kwargs):
    folder = base_save(root, *args, **kwargs)
    root = root.resolve()
    # Latest training.pt includes both current and validation-best weights and the full replay.
    for old in root.glob('episode_*'):
        resolved = old.resolve()
        if resolved.parent == root and old.is_dir() and not old.is_symlink() and resolved != folder.resolve():
            shutil.rmtree(resolved)
    return folder
