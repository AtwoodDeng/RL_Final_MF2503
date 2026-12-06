"""Keep every tenth update and the best/latest pointers, only within this run."""
import json
import shutil
from p10_pvp_v2.checkpoint import CheckpointManager as BaseManager


class CheckpointManager(BaseManager):
    def prune(self):
        root = self.root.resolve()
        keep = set()
        for name in ('best', 'latest'):
            pointer = root / (name + '.json')
            if pointer.exists():
                keep.add(self.resolve(pointer).resolve())
        for folder in root.glob('update_*'):
            resolved = folder.resolve()
            if resolved.parent != root or folder.is_symlink() or not folder.is_dir():
                continue
            update = int(folder.name.split('_')[1])
            if update % 10 and resolved not in keep:
                shutil.rmtree(resolved)
