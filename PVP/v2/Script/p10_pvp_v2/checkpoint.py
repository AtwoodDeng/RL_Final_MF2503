import json
import os
import random
import shutil
import time
from pathlib import Path
import numpy as np
import torch

class CheckpointManager:
    def __init__(self,root): self.root=Path(root); self.root.mkdir(parents=True,exist_ok=True)
    def save_latest(self,model,manifest,cfg,vocab,workers,update):
        # Immutable checkpoint directory + atomic pointer; interrupted writes never replace a valid pointer.
        folder=self.root/f'update_{update:06}_{time.time_ns()}'
        folder.mkdir()
        model.save(folder/'model.zip')
        (folder/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
        (folder/'config.json').write_text(json.dumps(cfg.to_dict(),indent=2),encoding='utf-8')
        vocab.save(folder/'vocabulary.json')
        torch.save({'python':random.getstate(),'numpy':np.random.get_state(),'torch':torch.get_rng_state(),
                    'cuda':torch.cuda.get_rng_state_all() if torch.cuda.is_available() else None,
                    'workers':workers,'update':update},folder/'state.pt')
        self._pointer('latest',folder)
        return folder
    def _pointer(self,name,folder):
        p=self.root/(name+'.json'); tmp=p.with_suffix('.tmp')
        tmp.write_text(json.dumps({'path':str(folder.resolve())}),encoding='utf-8'); os.replace(tmp,p)
    def promote_best(self,folder): self._pointer('best',folder)
    @staticmethod
    def resolve(path):
        p=Path(path)
        if p.is_dir() and not (p/'model.zip').exists(): p=p/'latest.json'
        if p.suffix=='.json': p=Path(json.loads(p.read_text(encoding='utf-8'))['path'])
        return p
    @staticmethod
    def validate_manifest(path,manifest):
        saved=json.loads((Path(path)/'manifest.json').read_text(encoding='utf-8'))
        if saved!=manifest: raise ValueError('Checkpoint environment/data/schema/dependency manifest mismatch')
    @staticmethod
    def load_state(path):
        # Local trusted checkpoints only; state contains Python/NumPy objects.
        state=torch.load(Path(path)/'state.pt',weights_only=False,map_location='cpu')
        random.setstate(state['python']); np.random.set_state(state['numpy']); torch.set_rng_state(state['torch'])
        if state['cuda'] is not None and torch.cuda.is_available(): torch.cuda.set_rng_state_all(state['cuda'])
        return state
