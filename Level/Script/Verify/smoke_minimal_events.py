"""64-step per-representation engineering update; never grants formal training eligibility."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import torch
from sb3_contrib import MaskablePPO
from level_challenge.schema_minimal_events import create_schema,encoder_for,REPRESENTATIONS
from level_challenge.config import read_json,write_json,HARNESS,snapshot_path,runtime_hash,file_hash
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.env import LevelEnv
from level_challenge.policy import CandidatePolicy
from level_challenge.trainer import evaluate_model
from level_challenge.rewards import terminal_reward


def main():
    p=argparse.ArgumentParser();p.add_argument('--snapshot',required=True);a=p.parse_args()
    torch.set_num_threads(1);snapshot=snapshot_path(a.snapshot)
    case=read_json('out/BattleLab/level_challenge/stage66/config/663111.json')
    schemas=[create_schema(rep) for rep in REPRESENTATIONS]
    if schemas[0]['registry']['dataFingerprint']!=read_json(snapshot/'manifest.json')['sha256']:raise ValueError('Registry/data mismatch')
    parameters=dict(engineeringOnly=True,stageId=663111,gameSeeds=[20261202],modelSeed=73403,
                    timesteps=64,n_steps=32,batch_size=16,n_epochs=2,gamma=1.,device='cpu',workers=1,retries=0,
                    snapshot=str(snapshot),runtimeHash=runtime_hash(HARNESS),snapshotManifestHash=file_hash(snapshot/'manifest.json'),
                    inferenceSeeds=[20261203,20261204],inference='independent process; engineering check, not learning claim')
    with Experiment('minimal_events_v4_ppo_smoke',parameters) as exp:
        rows=[];write_json(exp.path/'config/stage.json',case)
        for schema in schemas:
            rep=schema['representation'];encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=rep),schema)
            write_json(exp.path/f'config/{rep}.schema.json',schema)
            with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{rep}/train',snapshot_schema=4) as bridge:
                env=LevelEnv(bridge,encoder,[case],parameters['gameSeeds'],exp.path/f'raw/{rep}/train')
                model=MaskablePPO(CandidatePolicy,env,n_steps=32,batch_size=16,n_epochs=2,gamma=1.,seed=73403,device='cpu',
                                 policy_kwargs=dict(network_version=schema['networkVersion'],representation=rep))
                before=[p.detach().clone() for p in model.policy.parameters()];model.learn(64)
                changed=any(not torch.equal(x,y) for x,y in zip(before,model.policy.parameters()))
                if not changed or not all(torch.isfinite(p).all() for p in model.policy.parameters()):raise ValueError('Invalid parameter update')
                checkpoint=exp.path/f'analysis/{rep}_engineering_only.zip';model.save(checkpoint)
                loaded=MaskablePPO.load(checkpoint,device='cpu')
                for x,y in zip(model.policy.parameters(),loaded.policy.parameters()):torch.testing.assert_close(x,y,rtol=0,atol=0)
                drain=0
                while bridge.pending is not None:
                    obs=encoder.encode(bridge.pending['data'])
                    action,_=loaded.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                    ending=bridge.step(int(action));drain+=1
                    if ending['type']=='terminal':terminal_reward(ending)
                write_json(exp.path/f'analysis/{rep}_checkpoint.json',dict(engineeringOnly=True,formalResumeCompatible=False,
                           schemaFingerprint=schema['fingerprint'],runtimeHash=parameters['runtimeHash'],drainSteps=drain))
            with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{rep}/inference',snapshot_schema=4) as bridge:
                results=evaluate_model(loaded,bridge,encoder,[case],parameters['inferenceSeeds'],exp.path/f'raw/{rep}/inference',rep)
            rows.append(dict(representation=rep,steps=model.num_timesteps,parameterUpdate=changed,saveLoadExact=True,
                             inference=results,dimensions=encoder.describe(),parameters=sum(p.numel() for p in model.policy.parameters())))
            write_json(exp.path/'analysis/result.json',dict(engineeringOnly=True,trainingEligible=False,reports=rows))
            print(rep+' PASS',flush=True)
        print(exp.path,flush=True)

if __name__=='__main__':main()
