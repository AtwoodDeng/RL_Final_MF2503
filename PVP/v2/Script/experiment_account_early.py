"""Ten full-size PPO updates with fixed held-out policy diagnostics."""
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
    run_id=datetime.now().strftime('%Y%m%d_%H%M%S')+'_stats_pca8_v2_early10'
    root=ROOT/'results/_local'/run_id
    for d in ('config','logs','raw','analysis'): (root/d).mkdir(parents=True,exist_ok=False)
    def save(p,data): (root/p).write_text(json.dumps(data,ensure_ascii=False,indent=2,allow_nan=False),encoding='utf-8')
    def note(s):
        with (ROOT/'实验记录.md').open('a',encoding='utf-8') as f:f.write('\n'+s+'\n')
    cfg=TrainingConfig.load(REPO/'Research/PVP/v2/Script/configs/pvp_food_account_v1.json')
    cfg.seed=20261127;cfg.dataset_seed=2026112816
    cfg.max_updates=10;cfg.train_cases=64;cfg.validation_cases=64;cfg.test_cases=128
    cfg.budget_seconds=900;cfg.finalization_seconds=180
    note(f'## {run_id} — v2最终属性压缩前10轮诊断\n- 状态：准备中；{stamp()}\n'
         f'- 数据：[运行目录](results/_local/{run_id}/)\n'
         '- 计划：CPU MaskablePPO，4 workers，192步/worker/更新，batch128，4epochs，10更新/7680步/1280局；'
         '动态食物账号，64固定验证、128固定测试，训练seed20261127，数据seed2026112816；'
         '训练预算900秒含180秒收尾，测试预算300秒，零重试。先在20/30/40档用原DLL核对入场属性；PCA仅拟合512个独立训练账号对局，种子2026112901；24项属性压缩8维并保留星级及英雄ID，S=187。诊断0/1/5/10更新的概率、价值、掩码、置换一致性、输入敏感性及梯度。'
         '初始/最终/固定模板/随机/高星高等级基线配对评测。单训练种子、早期趋势，不能确认最终收敛。\n'
         '- 启动：out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/v2/Script/experiment_account_early.py\n'
         '- 仅Research内Python；现有BattleLab及bytes只读快照，不修改项目代码。')
    status='failed';started=time.monotonic()
    print('RUN='+str(root),flush=True)
    try:
        current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
        shutil.copytree(REPO/'out/BattleLab/DataTables'/current['dir'],root/'config/datatables')
        shutil.copytree((REPO/cfg.battle.harness).parent,root/'config/runtime')
        shutil.copytree(REPO/'Research/PVP/v2/Script',root/'config/source',ignore=shutil.ignore_patterns('__pycache__'))
        shutil.copy2(REPO/'out/BattleLab/Data/layout_battlejd.json',root/'config/layout.json')
        cfg.battle.harness=str(root/'config/runtime/P10Battle.Harness.dll')
        cfg.battle.snapshot=str(root/'config/datatables');cfg.battle.layout=str(root/'config/layout.json')
        save('config/training.json',cfg.to_dict())
        save('config/hashes.json',{str(p.relative_to(root/'config')):hashlib.sha256(p.read_bytes()).hexdigest() for p in (root/'config').rglob('*') if p.is_file()})
        note(f'- {stamp()} 状态：运行中；实际参数见config/training.json。')
        with (root/'logs/run.log').open('w',encoding='utf-8') as log,redirect_stdout(log),redirect_stderr(log):
            from p10_pvp_v2.attribute_validation import validate_attributes
            check_catalog,check_vocab,check_dataset,check_manifest=prepare(cfg)
            validate_attributes(cfg,check_catalog,check_dataset.cases,root/'raw/attribute_validation')
            train=PpoTrainingRunner().train(cfg,run_dir=root/'raw/training')
            training=json.loads((train/'result.json').read_text())
            if training['updates']!=10 or not training['evaluation_complete']: raise RuntimeError('Ten-update run incomplete')
            note(f'- {stamp()} 10更新完成，开始只读策略诊断及独立测试。')
            catalog,vocab,dataset,manifest=prepare(cfg)
            models={};diagnostics={}
            for update in (0,1,5,10):
                checkpoint=next((train/'checkpoints').glob(f'update_{update:06}_*'))
                model=MaskablePPO.load(checkpoint/'model.zip',device='cpu')
                models[update]=model
                diagnostics[str(update)]=probe_policy(model,dataset.split('validation')[:32],catalog,vocab,root/f'raw/probe_{update:02}.npz')
            save('analysis/policy_diagnostics.json',diagnostics)
            test=dataset.split('test');deadline=time.monotonic()+300
            env=make_env(cfg,catalog,vocab,test,manifest,root/'raw/test',1000,deadline)
            try:
                result=PairedEvaluator().evaluate(dict(current=LearnedPolicyAdapter(models[10]),initial=LearnedPolicyAdapter(models[0]),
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
