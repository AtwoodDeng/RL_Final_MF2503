"""Recorded integration acceptance: dynamic accounts, real battles, PPO and resume."""
import hashlib
import json
from contextlib import redirect_stdout, redirect_stderr
from dataclasses import asdict
from datetime import datetime
from pathlib import Path
import shutil
import sqlite3
import sys
import time
import traceback
from p10_pvp_v2.config import TrainingConfig, REPO

OUT = REPO/'Research/PVP/v2'


def stamp(): return datetime.now().astimezone().isoformat()


def archive_battles(root):
    keys=set()
    for path in (root/'raw').rglob('trajectories/*.jsonl'):
        for line in path.read_text(encoding='utf-8').splitlines(): keys.add(json.loads(line)['cache_key'])
    if not keys:
        (root/'raw/battle_requests_results.jsonl').write_text('',encoding='utf-8')
        return 0
    with sqlite3.connect(OUT/'cache/battles.sqlite3') as db, (root/'raw/battle_requests_results.jsonl').open('w',encoding='utf-8') as f:
        for key in sorted(keys):
            row=db.execute('SELECT config,result FROM battles WHERE key=?',(key,)).fetchone()
            if row is None: raise RuntimeError(f'Missing battle archive: {key}')
            f.write(json.dumps(dict(key=key,config=json.loads(row[0]),result=json.loads(row[1])))+'\n')
    return len(keys)


def main():
    run_id=datetime.now().strftime('%Y%m%d_%H%M%S')+'_food_account_smoke'
    root=OUT/'results/_local'/run_id
    for name in ('raw','logs','config','analysis'): (root/name).mkdir(parents=True,exist_ok=False)
    def save(path, value): (root/path).write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf-8')
    def note(value):
        with (OUT/'实验记录.md').open('a',encoding='utf-8') as f: f.write('\n'+value+'\n')
    cfg=TrainingConfig.load(REPO/'Research/PVP/v2/Script/configs/pvp_food_account_v1.json')
    cfg.workers=2; cfg.ppo.n_steps=12; cfg.ppo.batch_size=24; cfg.ppo.n_epochs=1
    cfg.train_cases=3; cfg.validation_cases=3; cfg.test_cases=3
    cfg.max_updates=2; cfg.budget_seconds=180; cfg.finalization_seconds=45
    note(f'## {run_id} — 随机账号训练接入验收\n- 状态：准备中；时间：{stamp()}\n'
         f'- 数据：[本次运行](results/_local/{run_id}/)\n'
         '- 计划：真实 BattleLab + CPU MaskablePPO；2 workers，n_steps=12，batch=24，1 epoch；'
         '首次2更新，再从latest续训1更新；每次180秒含45秒收尾；3/3/3样本；训练动态生成，验证测试固定；'
         'seed=20261127，dataset_seed=20261128；零失败重试。仅验证管线，不评估策略强度。\n'
         '- 启动：out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/experiment_account_smoke.py\n'
         '- 版本：保存Python源码、现有运行DLL与数据快照及SHA256；不修改或编译项目代码。')
    started=time.monotonic(); status='failed'
    print('RUN='+str(root),flush=True)
    try:
        current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
        snapshot=REPO/'out/BattleLab/DataTables'/current['dir']
        shutil.copytree(snapshot,root/'config/datatables')
        shutil.copytree((REPO/cfg.battle.harness).parent,root/'config/runtime')
        shutil.copytree(REPO/'Research/PVP/v2/Script',root/'config/source/python',ignore=shutil.ignore_patterns('__pycache__'))
        shutil.copy2(REPO/'out/BattleLab/Data/layout_battlejd.json',root/'config/layout.json')
        cfg.battle.harness=str(root/'config/runtime/P10Battle.Harness.dll')
        cfg.battle.snapshot=str(root/'config/datatables'); cfg.battle.layout=str(root/'config/layout.json')
        save('config/training.json',cfg.to_dict())
        save('config/hashes.json',{str(p.relative_to(root/'config')):hashlib.sha256(p.read_bytes()).hexdigest()
                                  for p in (root/'config').rglob('*') if p.is_file()})
        note(f'- {stamp()} 状态：运行中；实际参数见 config/training.json。')
        from p10_pvp_v2.trainer import PpoTrainingRunner,prepare
        from p10_pvp_v2.vector_env import make_env
        from p10_pvp_v2.checkpoint import CheckpointManager
        from p10_pvp_v2.baselines import FixedTemplatePolicy,RandomLegalPolicy,LearnedPolicyAdapter
        from p10_pvp_v2.evaluation import PairedEvaluator
        from sb3_contrib import MaskablePPO
        with (root/'logs/acceptance.log').open('w',encoding='utf-8') as log,redirect_stdout(log),redirect_stderr(log):
            train=PpoTrainingRunner().train(cfg,run_dir=root/'raw/training')
            first=json.loads((train/'result.json').read_text())
            if first['updates']!=2 or not first['evaluation_complete']: raise RuntimeError('Initial training did not finish acceptance updates/evaluation')
            checkpoint=CheckpointManager.resolve(train/'checkpoints/latest.json')
            # Resume with serialized configuration, not a reused Python object.
            resume_cfg=TrainingConfig.load(checkpoint/'config.json'); resume_cfg.max_updates=1
            save('config/resume.json',resume_cfg.to_dict())
            resumed=PpoTrainingRunner().train(resume_cfg,resume=checkpoint,run_dir=root/'raw/resumed')
            second=json.loads((resumed/'result.json').read_text())
            if second['updates']!=3 or not second['evaluation_complete']: raise RuntimeError('Resume did not complete its additional update/evaluation')
            catalog,vocab,dataset,manifest=prepare(resume_cfg)
            latest=CheckpointManager.resolve(resumed/'checkpoints/latest.json')
            deadline=time.monotonic()+90
            env=make_env(resume_cfg,catalog,vocab,dataset.split('test'),manifest,root/'raw/test',1000,deadline)
            try:
                result=PairedEvaluator().evaluate({
                    'current':LearnedPolicyAdapter(MaskablePPO.load(latest/'model.zip',device='cpu')),
                    'fixed':FixedTemplatePolicy(),'random':RandomLegalPolicy(77)},dataset.split('test'),env,deadline)
            finally: env.close()
            save('raw/test/evaluation.json',asdict(result))
            if not result.complete: raise RuntimeError('Incomplete held-out test')
            save('analysis/summary.json',dict(training=first,resumed=second,test=result.summary))
            status='complete'
    except Exception:
        (root/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
        raise
    finally:
        # Archive exact battle requests even when a worker fails or a cache hit occurs.
        try:
            count=archive_battles(root)
        except Exception:
            status='archive_failed'
            save('analysis/status.json',dict(status=status,seconds=time.monotonic()-started))
            note(f'- {stamp()} 状态：archive_failed；战斗归档失败，训练原始轨迹仍保留。')
            raise
        save('analysis/status.json',dict(status=status,seconds=time.monotonic()-started,archived_battles=count))
        note(f'- {stamp()} 状态：{status}；耗时{time.monotonic()-started:.1f}秒；'
             f'归档唯一战斗{count}；结果见 analysis/summary.json，失败日志见 logs/。')
        print('STATUS='+status+' RUN='+str(root),flush=True)


if __name__=='__main__': main()
