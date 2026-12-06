"""Resume v2 update 10 to cumulative update 50 with unchanged training configuration."""
import csv
import hashlib
import json
import shutil
import time
import traceback
from contextlib import redirect_stdout,redirect_stderr
from dataclasses import asdict
from datetime import datetime
from pathlib import Path
import numpy as np
from p10_pvp_v2.config import TrainingConfig,REPO
from experiment_account_smoke import archive_battles

ROOT=REPO/'Research/PVP/v2'
def stamp(): return datetime.now().astimezone().isoformat()


def main():
    import torch
    from sb3_contrib import MaskablePPO
    from p10_pvp_v2.trainer import PpoTrainingRunner,prepare
    from p10_pvp_v2.vector_env import make_env
    from p10_pvp_v2.evaluation import PairedEvaluator
    from p10_pvp_v2.baselines import LearnedPolicyAdapter,FixedTemplatePolicy,RandomLegalPolicy
    from p10_pvp_v2.v2_diagnostics import GrowthPriorityPolicy,probe_policy
    torch.set_num_threads(1)
    run_id=datetime.now().strftime('%Y%m%d_%H%M%S')+'_stats_pca8_v2_recovery50'
    root=ROOT/'results/_local'/run_id
    for d in ('config','logs','raw','analysis'): (root/d).mkdir(parents=True,exist_ok=False)
    def save(p,data): (root/p).write_text(json.dumps(data,ensure_ascii=False,indent=2,allow_nan=False),encoding='utf-8')
    def note(s):
        with (ROOT/'实验记录.md').open('a',encoding='utf-8') as f:f.write('\n'+s+'\n')
    parent=ROOT/'results/_local/20261127_170152_stats_pca8_v2_resume50'
    from p10_pvp_v2.checkpoint import CheckpointManager
    checkpoint=next((parent/'raw/training/checkpoints').glob('update_000030_*'))
    cfg=TrainingConfig.load(checkpoint/'config.json')
    cfg.seed=20261127;cfg.dataset_seed=2026112816
    cfg.max_updates=20;cfg.battle.timeout_s=60;cfg.train_cases=64;cfg.validation_cases=64;cfg.test_cases=128
    cfg.budget_seconds=1800;cfg.finalization_seconds=180
    note(f'## {run_id} — v2从超时前第30轮恢复至累计50轮\n- 状态：准备中；{stamp()}\n'
         f'- 数据：[运行目录](results/_local/{run_id}/)\n'
         '- 计划：CPU MaskablePPO，4 workers，192步/worker/更新，batch128，4epochs，恢复后新增20更新/15360步/2560局；累计50更新/38400步/6400局；'
         '动态食物账号，64固定验证、128固定测试，训练seed20261127，数据seed2026112816；'
         '训练预算1800秒含180秒收尾，测试预算300秒，单场等待从15秒延长至60秒，零重试；任何采样错误立即停止而不重置采样器。复用已对拍通过的同一运行快照及第30轮有效检查点，恢复优化器与随机采样状态；PCA仅拟合512个独立训练账号对局，种子2026112901；24项属性压缩8维并保留星级及英雄ID，S=187。诊断30/40/50更新的概率、价值、掩码、置换一致性、输入敏感性及梯度。'
         '第30轮/第50轮/验证最佳/固定模板/随机/高星高等级基线配对评测。单训练种子、早期趋势，不能确认最终收敛。\n'
         '- 启动：out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/v2/Script/experiment_recovery50.py\n'
         '- 仅Research内Python；现有BattleLab及bytes只读快照，不修改项目代码。')
    status='failed';started=time.monotonic()
    print('RUN='+str(root),flush=True)
    try:
        shutil.copytree(Path(cfg.battle.snapshot),root/'config/datatables')
        shutil.copytree(Path(cfg.battle.harness).parent,root/'config/runtime')
        shutil.copytree(REPO/'Research/PVP/v2/Script',root/'config/source',ignore=shutil.ignore_patterns('__pycache__'))
        shutil.copy2(cfg.battle.layout,root/'config/layout.json')
        save('config/resume.json',dict(parent=str(parent),checkpoint=str(checkpoint),from_update=30,target_update=50))
        shutil.copytree(checkpoint,root/'config/resume_checkpoint')
        # Preserve the best model from valid updates only; discard post-failure selections.
        candidates=[]
        original=ROOT/'results/_local/20261127_164052_stats_pca8_v2_early10'
        for source in (original,parent):
            with (source/'raw/training/metrics/eval.csv').open(encoding='utf-8') as f:
                for row in csv.DictReader(f):
                    u=int(row['update'])
                    if row['policy']=='current' and u<=30:
                        paths=list((source/'raw/training/checkpoints').glob(f'update_{u:06}_*'))
                        if paths:candidates.append((float(row['win_rate']),-u,paths[0]))
        best_checkpoint=max(candidates,key=lambda x:(x[0],x[1]))[2]
        save('config/best.json',dict(path=str(best_checkpoint)))
        checkpoint=root/'config/resume_checkpoint'
        cfg.battle.harness=str(root/'config/runtime/P10Battle.Harness.dll')
        cfg.battle.snapshot=str(root/'config/datatables');cfg.battle.layout=str(root/'config/layout.json')
        save('config/training.json',cfg.to_dict())
        save('config/hashes.json',{str(p.relative_to(root/'config')):hashlib.sha256(p.read_bytes()).hexdigest() for p in (root/'config').rglob('*') if p.is_file()})
        note(f'- {stamp()} 状态：运行中；实际参数见config/training.json。')
        with (root/'logs/run.log').open('w',encoding='utf-8') as log,redirect_stdout(log),redirect_stderr(log):
            from p10_pvp_v2.metrics import MetricsWriter
            original_write_error=MetricsWriter.write_error
            def stop_on_error(writer,error):
                original_write_error(writer,error)
                raise RuntimeError('Sampling failed; resume only from an intact checkpoint') from error
            MetricsWriter.write_error=stop_on_error
            train=PpoTrainingRunner().train(cfg,resume=checkpoint,run_dir=root/'raw/training')
            training=json.loads((train/'result.json').read_text())
            if training['updates']!=50 or not training['evaluation_complete']: raise RuntimeError('50-update run incomplete')
            note(f'- {stamp()} 累计50更新完成，开始只读策略诊断及独立测试。')
            catalog,vocab,dataset,manifest=prepare(cfg)
            models={};diagnostics={}
            for update in (30,40,50):
                checkpoint=next((train/'checkpoints').glob(f'update_{update:06}_*'))
                model=MaskablePPO.load(checkpoint/'model.zip',device='cpu')
                models[update]=model
                diagnostics[str(update)]=probe_policy(model,dataset.split('validation')[:32],catalog,vocab,root/f'raw/probe_{update:02}.npz')
            save('analysis/policy_diagnostics.json',diagnostics)
            best=MaskablePPO.load(CheckpointManager.resolve(train/'checkpoints/best.json')/'model.zip',device='cpu')
            test=dataset.split('test');deadline=time.monotonic()+300
            env=make_env(cfg,catalog,vocab,test,manifest,root/'raw/test',1000,deadline)
            try:
                result=PairedEvaluator().evaluate(dict(current=LearnedPolicyAdapter(models[50]),update30=LearnedPolicyAdapter(models[30]),best=LearnedPolicyAdapter(best),
                    fixed=FixedTemplatePolicy(),random=RandomLegalPolicy(77),growth=GrowthPriorityPolicy()),test,env,deadline)
            finally: env.close()
            save('raw/test/evaluation.json',asdict(result))
            if not result.complete: raise RuntimeError('Incomplete held-out evaluation')
            by_policy={name:{r['case_id']:r for r in result.rows if r['policy']==name and r['valid']} for name in result.summary}
            paired={};rng=np.random.default_rng(190)
            for name in by_policy:
                if name=='current':continue
                delta=np.array([by_policy['current'][c.case_id]['reward']-by_policy[name][c.case_id]['reward'] for c in test])
                bootstrap=rng.choice(delta,(2000,len(delta)),replace=True).mean(1)
                paired[name]=dict(gain=float(delta.mean()),bootstrap95=np.quantile(bootstrap,[.025,.975]).tolist())
            metrics=list(csv.DictReader((train/'metrics/train.csv').open(encoding='utf-8')))
            rollout=[]
            for path in sorted((train/'rollouts').glob('*.npz')):
                with np.load(path) as data:
                    returns=data['returns'].flatten();values=data['old_value'].flatten()
                    rollout.append(dict(update=path.stem,finite=bool(all(np.isfinite(data[k]).all() for k in data.files)),
                        return_mean=float(returns.mean()),value_mean=float(values.mean()),
                        value_mse=float(np.mean((values-returns)**2)),
                        explained_variance=float(1-np.var(returns-values)/np.var(returns)) if np.var(returns)>0 else None))
            save('analysis/summary.json',dict(training=training,test=result.summary,paired=paired,metrics=metrics,rollouts=rollout,diagnostics=diagnostics))
            status='complete'
    except Exception:
        (root/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8');raise
    finally:
        try: count=archive_battles(root)
        except Exception:
            count=None
            (root/'logs/archive_failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
            status='archive_failed'
        save('analysis/status.json',dict(status=status,elapsed_seconds=time.monotonic()-started,archived_battles=count))
        note(f'- {stamp()} 状态：{status}；耗时{time.monotonic()-started:.1f}秒；归档战斗{count}；结果analysis/summary.json，日志logs/。')
        print('STATUS='+status+' RUN='+str(root),flush=True)


if __name__=='__main__':main()
