"""Predeclared multi-seed experiment; all artifacts stay in BattleLab output."""
import sys
sys.dont_write_bytecode=True
import json
import hashlib
import time
import traceback
from datetime import datetime
from contextlib import redirect_stdout,redirect_stderr
from pathlib import Path
from dataclasses import asdict
from p10_pvp_rl.config import OUT,REPO,TrainingConfig

def stamp(): return datetime.now().astimezone().isoformat(timespec='seconds')

def main():
    from p10_pvp_rl.trainer import PpoTrainingRunner,prepare
    from p10_pvp_rl.vector_env import make_env
    from p10_pvp_rl.evaluation import PairedEvaluator
    from p10_pvp_rl.baselines import RandomLegalPolicy,FixedTemplatePolicy,LearnedPolicyAdapter
    from p10_pvp_rl.checkpoint import CheckpointManager
    from sb3_contrib import MaskablePPO
    import torch
    torch.set_num_threads(1)
    suite=datetime.now().strftime('%Y%m%d_%H%M%S')+'_scale_v1'
    root=OUT/'results/_local'; root.mkdir(parents=True,exist_ok=True)
    record=OUT/'实验记录.md'
    if not record.exists(): record.write_text('# PVP RL 实验记录\n\n此前短程验收见 out/BattleLab/report/2026-11-27_1310_pvp_rl_implementation.md。\n',encoding='utf-8')
    def log(s):
        with record.open('a',encoding='utf-8') as f: f.write(s+'\n')
    suite_config={'suite':suite,'training_seeds':[11,22,33,44,55], 'dataset_seed':20261127,
                  'train_cases':256,'validation_cases':128,'test_cases':256,'updates':20,
                  'random_baseline_seeds':[700,701,702,703,704],
                  'hypothesis':'Same fixed hero pool: reproducible improvement over initialization and fixed-template baseline; report best and latest separately.',
                  'selection':'Best chosen only by validation; no test-based tuning; all five runs retained.'}
    source_hash={str(p.relative_to(REPO)):hashlib.sha256(p.read_bytes()).hexdigest()
                 for p in (REPO/'Research/PVP/Script').rglob('*.py')}
    folders=[]
    for seed in suite_config['training_seeds']:
        run_id=f'{suite}_seed{seed}'; folder=root/run_id
        for sub in ['raw','logs','config','analysis']: (folder/sub).mkdir(parents=True,exist_ok=False)
        cfg=TrainingConfig(seed=seed,dataset_seed=20261127,train_cases=256,validation_cases=128,test_cases=256,
                           max_updates=20,budget_seconds=900,finalization_seconds=120)
        current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
        cfg.battle.snapshot=str(REPO/'out/BattleLab/DataTables'/current['dir'])
        for name,obj in [('planned_config',cfg.to_dict()),('protocol',suite_config),('source_hashes',source_hash)]:
            (folder/'config'/f'{name}.json').write_text(json.dumps(obj,indent=2),encoding='utf-8')
        log(f'\n## {run_id}\n\n- 状态：准备中\n- 准备时间：{stamp()}\n- 目的：扩大规模验证 RL 是否稳定改进；真实 BattleLab 模型实验。\n- 计划：256/128/256 案例，20 次 PPO 更新，4 worker，训练 seed={seed}，数据 seed=20261127，每次预算 900 秒。\n- 数据：[本次运行](results/_local/{run_id}/)\n- 参数及源码 SHA256：config/；启动命令：python -B Research/PVP/Script/experiment_scale.py\n- 固定方案：测试集不用于选择模型，不根据中途成绩调参。\n\n### 执行与变更记录')
        folders.append((seed,folder,cfg))
    print('SUITE='+suite,flush=True)
    for seed,folder,cfg in folders:
        start=time.monotonic(); log(f'\n- {stamp()} {folder.name} 状态：运行中；实际参数见 planned_config.json。')
        print(f'START seed={seed}',flush=True)
        try:
            with (folder/'logs/run.log').open('w',encoding='utf-8') as stream,redirect_stdout(stream),redirect_stderr(stream):
                training=PpoTrainingRunner().train(cfg,run_dir=folder/'raw/training')
                catalog,vocab,dataset,manifest=prepare(cfg)
                initial=sorted((training/'checkpoints').glob('update_000000_*'))[0]
                best=CheckpointManager.resolve(training/'checkpoints/best.json')
                latest=CheckpointManager.resolve(training/'checkpoints/latest.json')
                policies={'current':LearnedPolicyAdapter(MaskablePPO.load(best/'model.zip',device='cpu')),
                          'initial':LearnedPolicyAdapter(MaskablePPO.load(initial/'model.zip',device='cpu')),
                          'latest':LearnedPolicyAdapter(MaskablePPO.load(latest/'model.zip',device='cpu')),
                          'fixed_template':FixedTemplatePolicy(),
                          **{f'random_{s}':RandomLegalPolicy(s) for s in suite_config['random_baseline_seeds']}}
                env=make_env(cfg,catalog,vocab,dataset.split('test'),manifest,folder/'raw/test',1000,time.monotonic()+300)
                try: result=PairedEvaluator().evaluate(policies,dataset.split('test'),env,time.monotonic()+290)
                finally: env.close()
                result_data={'complete':result.complete,'summary':result.summary,'rows':result.rows,
                             'checkpoints':{'initial':str(initial),'best':str(best),'latest':str(latest)}}
                (folder/'raw/test/evaluation.json').write_text(json.dumps(result_data,indent=2),encoding='utf-8')
                summary=json.loads((training/'result.json').read_text(encoding='utf-8'))
                status='完成' if result.complete and summary['updates']==20 else '未完整完成'
                (folder/'analysis/summary.json').write_text(json.dumps({'seed':seed,'seconds':time.monotonic()-start,
                   'status':status,'training':summary,'test':result.summary},indent=2),encoding='utf-8')
            log(f'- {stamp()} {folder.name} 状态：{status}；更新={summary["updates"]}，测试有效数={result.summary["current"]["valid"]}/256；耗时={time.monotonic()-start:.1f}秒；测试 best={result.summary["current"]["win_rate"]}，initial={result.summary["initial"]["win_rate"]}，fixed={result.summary["fixed_template"]["win_rate"]}。完整结果见该目录 raw/ 与 analysis/。')
            print(f'DONE seed={seed} best={result.summary["current"]["win_rate"]} initial={result.summary["initial"]["win_rate"]} latest={result.summary["latest"]["win_rate"]}',flush=True)
        except Exception:
            detail=traceback.format_exc(); (folder/'logs/failure.log').write_text(detail,encoding='utf-8')
            log(f'- {stamp()} {folder.name} 状态：失败；耗时={time.monotonic()-start:.1f}秒；错误见 logs/failure.log，失败产物保留。')
            print(detail,flush=True)
    print('SUITE_DONE='+suite,flush=True)

if __name__=='__main__': main()
