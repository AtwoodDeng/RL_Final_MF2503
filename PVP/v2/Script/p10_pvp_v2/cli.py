import argparse
import json
import subprocess
import time
from pathlib import Path
from .config import REPO,OUT,TrainingConfig,resolve

def build_parser():
    p=argparse.ArgumentParser(description='P10 PvP slim-S masked PPO')
    p.add_argument('command',choices=['validate','benchmark','train','resume','evaluate','plot'])
    p.add_argument('--config',default='Research/PVP/v2/Script/configs/pvp_food_account_v1.json')
    p.add_argument('--checkpoint'); p.add_argument('--run-dir'); p.add_argument('--cases')
    p.add_argument('--split', choices=['validation','test'], default='validation')
    p.add_argument('--budget-seconds',type=float); p.add_argument('--max-updates',type=int)
    return p

def main(argv=None):
    args=build_parser().parse_args(argv)
    if args.command in ('resume','evaluate') and not args.checkpoint:
        raise ValueError('--checkpoint is required')
    if args.command=='plot' and not args.run_dir:
        raise ValueError('--run-dir is required')
    if args.command=='plot':
        from .plotting import TrainingPlotter
        print(TrainingPlotter().render(args.run_dir)); return
    from .checkpoint import CheckpointManager
    path=CheckpointManager.resolve(args.checkpoint) if args.checkpoint else None
    cfg=TrainingConfig.load(path/'config.json' if path and args.command in ('resume','evaluate') else resolve(args.config))
    if args.budget_seconds:
        cfg.budget_seconds=args.budget_seconds; cfg.finalization_seconds=min(cfg.finalization_seconds,args.budget_seconds/3)
    if args.max_updates is not None: cfg.max_updates=args.max_updates
    from .trainer import prepare,PpoTrainingRunner
    if args.command in ('train','resume'):
        PpoTrainingRunner().train(cfg,resume=path,run_dir=args.run_dir); return
    catalog,vocab,dataset,manifest=prepare(cfg)
    if args.command=='validate':
        print(json.dumps({'valid':True,'cases':len(dataset.cases),'arena_seconds':catalog.arena_seconds,'manifest':manifest},indent=2)); return
    from .vector_env import make_env
    from .baselines import FixedTemplatePolicy,RandomLegalPolicy,LearnedPolicyAdapter
    from .evaluation import PairedEvaluator
    output_root=REPO/'Research/PVP/v2' if cfg.sampling_mode=='food_account' else OUT
    run=output_root/'checks'/str(time.time_ns()); run.mkdir(parents=True)
    env=make_env(cfg,catalog,vocab,dataset.split('validation'),manifest,run,0,time.monotonic()+cfg.budget_seconds-5)
    try:
        if args.command=='evaluate':
            if path is None: raise ValueError('--checkpoint required')
            CheckpointManager.validate_manifest(path,manifest)
            from sb3_contrib import MaskablePPO
            from .cases import CaseDataset
            cases=CaseDataset.load(args.cases).cases if args.cases else dataset.split(args.split)
            policies={'current':LearnedPolicyAdapter(MaskablePPO.load(path/'model.zip',device=cfg.device)),
                      'random':RandomLegalPolicy(cfg.seed),'fixed_template':FixedTemplatePolicy()}
            result=PairedEvaluator().evaluate(policies,cases,env,env.service.deadline)
            (run/'evaluation.json').write_text(json.dumps({'complete':result.complete,'summary':result.summary,'rows':result.rows},indent=2),encoding='utf-8')
            print(json.dumps(result.summary,indent=2)); print(run); return
        # Direct requests deliberately bypass cache to test process isolation, not cache equality.
        case=dataset.split('validation')[0]
        obs,_=env.reset(options={'case':case}); policy=FixedTemplatePolicy()
        from .schemas import DraftState
        state=DraftState(case)
        for _ in range(6): env.rules.apply(state,policy.select_action(None,env.rules.action_mask(state),case,state))
        a=env.builder.build(case,state.selected_slots)
        import copy
        b=copy.deepcopy(a); b['seed']+=1
        started=time.monotonic(); responses=[env.service.client.request(c,15) for c in [a,b,a]]
        config_path=run/'config.json'; config_path.write_text(json.dumps(a),encoding='utf-8')
        single=run/'single'
        proc=subprocess.run(['dotnet',str(resolve(cfg.battle.harness)),'--config',str(config_path),'--out',str(single)],
                            cwd=REPO,capture_output=True,timeout=30)
        summary=json.loads((single/'summary.json').read_text(encoding='utf-8'))
        keys=['completed','winTeam','frames','exitReason','errors']
        comparison={'aba_equal':responses[0]==responses[2],
                    'single_equal':all(summary.get(k)==responses[0].get(k) for k in keys),
                    'seconds':time.monotonic()-started,'responses':responses,'single_returncode':proc.returncode}
        (run/'benchmark.json').write_text(json.dumps(comparison,indent=2),encoding='utf-8')
        print(json.dumps(comparison,indent=2)); print(run)
        if not comparison['aba_equal'] or not comparison['single_equal']: raise RuntimeError('Simulator parity gate failed')
    finally: env.close()
