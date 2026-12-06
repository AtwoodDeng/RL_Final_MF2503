"""Recorded engineering smoke: live ledger, all reward modes, both input switches.

No optimizer updates and no learning-effect claim. Rebuild the static registry
from the explicitly frozen data rather than silently reusing an old fingerprint.
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import copy
import math
import torch
from gymnasium import spaces
from Audit.audit_minimal_events import audit
from level_challenge.config import REPO, HARNESS, read_json, write_json, snapshot_path, runtime_hash, file_hash
from level_challenge.records import Experiment
from level_challenge.bridge import BattleBridge
from level_challenge.schema_minimal_events import create_schema
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from level_challenge.reward_progress import ProgressReward, LEDGER_VERSION
from level_challenge.rewards import terminal_reward


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--snapshot', required=True)
    parser.add_argument('--seeds', type=int, nargs='+', default=[202612041, 202612042])
    args = parser.parse_args()
    snapshot = snapshot_path(args.snapshot)
    reference = REPO/'Docs/Analysis/Skill/Latest/skill_benchmark_reference_v1.json'
    cases = []
    for stage in (664111, 664210):
        case = read_json(REPO/f'out/BattleLab/level_challenge/stage66/config/{stage}.json')
        for level in (30,100):
            cfg = copy.deepcopy(case)
            for unit in cfg['playerUnits']: unit['level'] = level
            cases.append(cfg)
    parameters = dict(engineeringOnly=True, trainingEligible=False, optimizerUpdates=0,
        snapshot=str(snapshot), runtimeHash=runtime_hash(HARNESS), snapshotManifestHash=file_hash(snapshot/'manifest.json'),
        referenceSha256=file_hash(reference), seeds=args.seeds, cases=cases, workers=1, retries=0,
        actionPolicy='first legal except continue Scout; independent of reward/input switches',
        modes=['r0','r1_equal','r1_weighted','r2'], inputModes=['off','strict','benchmark'],
        command='python -B Research/Level/Script/Verify/verify_reference_rewards.py --snapshot '+str(snapshot),
        modelSeed=73403, device='cpu', torchThreads=1)
    torch.set_num_threads(1); torch.manual_seed(73403)
    with Experiment('reference_reward_switches', parameters) as exp:
        print('EXPERIMENT '+str(exp.path),flush=True)
        with BattleBridge(HARNESS,snapshot,exp.path/'logs/catalog',snapshot_schema=4) as bridge:
            bridge.send(dict(type='catalog', protocolVersion=1))
            response = bridge.receive()
            if response['type'] != 'catalog': raise ValueError('Catalog response required')
            catalog = response['data']
        write_json(exp.path/'config/catalog.json',catalog)
        registry = audit(catalog); write_json(exp.path/'config/registry.json',registry)
        schema = create_schema('minimal_events_embedding',registry)
        encoders, policies = {}, {}
        for mode in ('off','strict','benchmark'):
            cfg = dict(obsVersion=schema['version'],representation=schema['representation'],
                       skillDamageInput=dict(enabled=mode!='off',mode='strict' if mode=='off' else mode, reference=str(reference)))
            enc,_,contract = encoder_for(cfg,schema); encoders[mode] = enc
            policies[mode] = CandidatePolicy(enc.space,spaces.Discrete(3),lambda _:3e-4,
                                            network_version=enc.schema['networkVersion'],representation=enc.representation)
            write_json(exp.path/f'config/{mode}.schema.json',enc.schema)
        write_json(exp.path/'config/reference.json',read_json(reference))
        rows=[]
        for index,case in enumerate(cases):
            for seed in args.seeds:
                cfg = dict(case,seed=seed,waveSeed=seed)
                name=f'case{index}_seed{seed}'
                write_json(exp.path/f'config/{name}.json',cfg)
                with BattleBridge(HARNESS,snapshot,exp.path/f'logs/{name}',snapshot_schema=4) as bridge:
                    if bridge.hello['data'].get('combatLedgerVersion') != LEDGER_VERSION: raise ValueError('Missing ledger capability')
                    for enc in encoders.values(): enc.validate_bridge(bridge)
                    msg=bridge.reset(cfg,exp.path/f'raw/{name}',name,action_timeout=300)
                    trackers={mode:ProgressReward(dict(mode=mode,alpha=.1)) for mode in parameters['modes']}
                    if msg['type']!='decision': raise ValueError('No initial decision')
                    initial_count=len(msg['data']['combatLedger']['fights'])
                    for tracker in trackers.values(): tracker.reset(msg)
                    totals={mode:0. for mode in trackers}; trace=[]; reference_hits=0
                    while msg['type']=='decision':
                        for mode,enc in encoders.items():
                            obs=enc.encode(msg['data'])
                            if not enc.space.contains(obs): raise ValueError('Observation shape mismatch')
                            if mode=='strict' and obs['skill_reference'].any(): raise ValueError('Unverified strict transfer')
                            if mode=='benchmark': reference_hits+=int((obs['skill_reference'][:,3]>0).sum())
                            with torch.no_grad():
                                action,_=policies[mode].predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool))
                            if not msg['data']['mask'][int(action)]: raise ValueError('Illegal policy action')
                        legal=[i for i,valid in enumerate(msg['data']['mask']) if valid]
                        semantic=msg['data'].get('semantic',{})
                        action=next((i for i in legal if semantic.get('candidates',[{}]*len(legal))[i].get('actionKind')=='ContinueScout'),legal[0])
                        msg=bridge.step(action)
                        rewards={mode:tracker.step(msg) for mode,tracker in trackers.items()}
                        for mode,value in rewards.items(): totals[mode]+=value
                        trace.append(dict(action=action,rewards=rewards,fights=len(msg['data']['combatLedger']['fights'])))
                    win=terminal_reward(msg)
                    fights=msg['data']['combatLedger']['fights']
                    counted=[r for r in fights[initial_count:] if r['source']=='mainline' and r['winTeam']==1]
                    assert math.isclose(totals['r0'],win) and math.isclose(totals['r2'],win,abs_tol=1e-8)
                    assert totals['r1_equal']==len(counted)
                    assert totals['r1_weighted']==sum({'normal':1,'elite':3,'boss':10}[r['difficulty']] for r in counted)
                    assert len({r['fightInstanceId'] for r in fights})==len(fights)
                    write_json(exp.path/f'analysis/{name}.json',dict(trace=trace,terminal=msg))
                    row=dict(case=name,stageId=cfg['stageId'],level=cfg['playerUnits'][0]['level'],winFlag=int(win),
                             decisions=len(trace),referenceCandidates=reference_hits,fights=len(fights),
                             extraFights=sum(r['source']=='extra' for r in fights),
                             difficulties=sorted(set(r['difficulty'] for r in fights)),returns=totals)
                    rows.append(row);print(row,flush=True)
                    write_json(exp.path/'analysis/result.json',dict(engineeringOnly=True,trainingEligible=False,rows=rows,
                        parameters={k:sum(p.numel() for p in m.parameters()) for k,m in policies.items()},
                        dimensions={k:enc.describe() for k,enc in encoders.items()}))
        print('RESULT '+str(exp.path),flush=True)


if __name__=='__main__':main()
