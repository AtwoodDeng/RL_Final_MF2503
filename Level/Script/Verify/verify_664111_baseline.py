"""Strict 400-case repair acceptance with the original, untrained model. No training."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import os
import shutil
import sys
import torch
from sb3_contrib import MaskablePPO
from level_challenge.config import REPO, read_json, write_json, file_hash
from level_challenge.records import Experiment, now
from level_challenge.bridge import BattleBridge
from level_challenge.schema_minimal_events import encoder_for
from level_challenge.decision_router import DecisionRouter
from level_challenge.rewards import terminal_reward

def main():
    p=argparse.ArgumentParser(); p.add_argument('--harness',required=True); args=p.parse_args()
    torch.set_num_threads(1)
    package=REPO/'Research/Learn/Train/20261202_214927_简单版_664111_5000步'
    old=REPO/'out/BattleLab/level_challenge/results/_local/20261202_215737_simple_664111_5000_09a807'
    checkpoint=old/'analysis/checkpoints/step_00000.zip'
    model=MaskablePPO.load(checkpoint,device='cpu')
    schema=read_json(package/'config/schema.json'); cfg=read_json(package/'config/experiment.json')
    encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=cfg['representation']),schema)
    cases=read_json(package/'config/evaluation_cases.json')
    harness=(REPO/args.harness).resolve()
    os.environ.pop('P10_TRACE_LIFECYCLE',None)
    params=dict(command=sys.argv,checkpoint=str(checkpoint),checkpointSha256=file_hash(checkpoint),cases=cases,
        seedMode='original evaluation cases',training=False,deterministic=True,workers=1,retries=0,
        snapshot=str(package/'frozen/data'),harness=str(harness),technicalFailures='abort; never loss')
    with Experiment('664111_fixed_baseline',params) as exp:
        frozen=exp.path/'config/runtime'; shutil.copytree(harness.parent,frozen)
        shutil.copytree(package/'config',exp.path/'config/original')
        core=REPO/'Assets/Scripts/FrameSyncBattle/Core'
        # Archive actual Core sources independently of the runtime DLL fingerprint.
        for source in core.rglob('*.cs'):
            target=exp.path/'config/core_source'/source.relative_to(core); target.parent.mkdir(parents=True,exist_ok=True); shutil.copy2(source,target)
        write_json(exp.path/'config/runtime_hashes.json',{x.name:file_hash(x) for x in frozen.glob('*') if x.is_file()})
        rows=[]; print(exp.path,flush=True)
        with BattleBridge(frozen/'P10Battle.Harness.dll',package/'frozen/data',exp.path/'logs/eval',snapshot_schema=4) as bridge:
            encoder.validate_bridge(bridge); router=DecisionRouter(encoder)
            for case in cases:
                config=read_json(package/f'config/teams/{case["teamId"]}.json')
                config['seed']=case['seed']; config['waveSeed']=case['waveSeed']
                msg=bridge.reset(config,exp.path/'raw'/case['caseId'],case['caseId'],action_timeout=300)
                router.records.clear(); msg,obs=router.advance(msg,bridge); count=0
                while msg['type']=='decision':
                    action,_=model.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                    msg=bridge.step(int(action)); msg,obs=router.advance(msg,bridge); count+=1
                reward=terminal_reward(msg)
                rows.append(dict(**case,reward=reward,decisions=count,summary=msg['data']['summary']))
                write_json(exp.path/'analysis/results.json',rows)
                if len(rows)%20==0:
                    print(f'{len(rows)}/400 wins={sum(x["reward"] for x in rows):g}',flush=True)
                    exp.append(f'- {now()}：{len(rows)}/400 真实终局，无技术失败。\n')
        result=dict(completed=len(rows),wins=sum(x['reward'] for x in rows),technicalFailures=0,trainingSteps=0)
        write_json(exp.path/'analysis/result.json',result); print(result,flush=True)

if __name__=='__main__': main()
