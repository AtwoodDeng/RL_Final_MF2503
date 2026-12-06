"""Fixed 64-step engineering check only. Does not change or bypass the formal trainer's signal gate."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import torch
from sb3_contrib import MaskablePPO
from level_challenge.config import HARNESS,read_json,write_json,snapshot_path,runtime_hash,file_hash
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.observation_v2 import StructuredEncoder
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.trainer import evaluate_model

def main():
    p=argparse.ArgumentParser();p.add_argument('--config',default='out/BattleLab/level_challenge/stage66/verification.json');p.add_argument('--snapshot')
    args=p.parse_args();spec=read_json(args.config);snapshot=snapshot_path(args.snapshot or spec.get('snapshot'))
    if read_json(spec['scope'])['dataFingerprint'] != read_json(snapshot/'manifest.json')['sha256']:
        raise ValueError('Scope snapshot mismatch')
    schema=read_json(spec['schema']);cases=[read_json(p) for p in spec['configs']]
    torch.set_num_threads(1)
    parameters=dict(spec=spec,configs=cases,schemaFingerprint=schema['fingerprint'],runtimeHash=runtime_hash(HARNESS),
        snapshot=str(snapshot),snapshotManifestHash=file_hash(snapshot/'manifest.json'),representations=['A','B1'],
        timestepsPerRepresentation=64,n_steps=32,batch_size=16,n_epochs=1,seed=73402,trainSeeds=[34567],
        inferenceSeeds=[45678],workers=1,retries=0,device='cpu',engineeringOnly=True)
    with Experiment('stage66_ppo_smoke',parameters) as exp:
        write_json(exp.path/'config/schema.json',schema);reports=[]
        for representation in ('A','B1'):
            encoder=StructuredEncoder(schema,representation)
            with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{representation}/train',snapshot_schema=2) as bridge:
                env=LevelEnv(bridge,encoder,cases,[34567],exp.path/f'raw/{representation}/train')
                model=MaskablePPO(CandidatePolicy,env,n_steps=32,batch_size=16,n_epochs=1,gamma=1.,seed=73402,device='cpu')
                before=[p.detach().clone() for p in model.policy.network.parameters()]
                model.learn(total_timesteps=64)
                changed=any(not torch.equal(x,y) for x,y in zip(before,model.policy.network.parameters()))
                if not changed or not all(torch.isfinite(p).all() for p in model.policy.parameters()): raise ValueError('Invalid PPO update')
                path=exp.path/f'analysis/{representation}_engineering_only.zip';model.save(path)
                loaded=MaskablePPO.load(path,device='cpu')
                for x,y in zip(model.policy.parameters(),loaded.policy.parameters()):torch.testing.assert_close(x,y)
                # Finish the pending engineering episode before closing; no partial trajectory claimed complete.
                drain_steps=0
                while bridge.pending is not None:
                    obs=encoder.encode(bridge.pending['data'])
                    action,_=loaded.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                    ending=bridge.step(int(action));drain_steps+=1
                if drain_steps:
                    from level_challenge.rewards import terminal_reward
                    terminal_reward(ending)
                write_json(exp.path/f'analysis/{representation}_checkpoint.json',dict(engineeringOnly=True,
                    representation=representation,schemaFingerprint=schema['fingerprint'],runtimeHash=parameters['runtimeHash'],
                    untrainedDrainSteps=drain_steps,pendingEpisodeAtClose=False,formalResumeCompatible=False))
            with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{representation}/inference',snapshot_schema=2) as bridge:
                rows=evaluate_model(loaded,bridge,encoder,cases,[45678],exp.path/f'raw/{representation}/inference',representation)
            reports.append(dict(representation=representation,steps=model.num_timesteps,parameterUpdate=changed,
                saveLoadExact=True,parameters=sum(p.numel() for p in model.policy.parameters()),inference=rows,shapes=encoder.describe()))
            write_json(exp.path/'analysis/progress.json',reports)
            print(representation,'PASS',flush=True)
        write_json(exp.path/'analysis/result.json',dict(passed=True,engineeringOnly=True,trainingEligible=False,reports=reports))
        print(exp.path)

if __name__=='__main__':main()
