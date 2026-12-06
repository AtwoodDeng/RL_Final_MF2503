"""Five training seeds, diverse wave seeds and grouped held-out evaluation."""
import sys
sys.dont_write_bytecode=True
import json,time,shutil,hashlib,traceback,sqlite3,os
from pathlib import Path
from datetime import datetime
from dataclasses import replace
from contextlib import redirect_stdout,redirect_stderr
from p10_pvp_rl.config import REPO,OUT,TrainingConfig

def stamp():return datetime.now().astimezone().isoformat()
def main():
    from p10_pvp_rl.trainer import PpoTrainingRunner,prepare
    from p10_pvp_rl.vector_env import make_env
    from p10_pvp_rl.evaluation import PairedEvaluator
    from p10_pvp_rl.baselines import RandomLegalPolicy,FixedTemplatePolicy,LearnedPolicyAdapter
    from p10_pvp_rl.checkpoint import CheckpointManager
    from sb3_contrib import MaskablePPO
    import torch
    torch.set_num_threads(1)
    run_id=datetime.now().strftime('%Y%m%d_%H%M%S')+'_duel_scale5'
    root=OUT/'results/_local'/run_id
    for d in ['raw','logs','config/runtime','config/source','analysis']:(root/d).mkdir(parents=True,exist_ok=False)
    record=OUT/'实验记录.md'
    def note(s):
        with record.open('a',encoding='utf-8') as f:f.write('\n'+s+'\n')
    protocol={'training_seeds':[11,22,33,44,55],'dataset_seed':2026112715,'train_cases':512,'validation_cases':128,'test_contexts':256,'test_seed_offsets':[0,1000000,2000000],'updates':30,'random_baseline_seeds':[700,701,702],'wave_seed_mode':'battle_seed','selection':'best strictly by validation; no test-based tuning','analysis':'paired bootstrap by opponent context across 3 battle seeds; Holm across 5 training seeds; shared test cases not independent across runs'}
    note(f'## {run_id} — 对决洗牌后五种子扩大训练\n- 状态：准备中；时间：{stamp()}\n- 目的：真实BattleLab实验，检查配队学习稳定性及不同轮询种子下的泛化。\n- 数据：[本次运行](results/_local/{run_id}/)\n- 计划：5训练seed=11/22/33/44/55，数据seed=2026112715，512/128/256训练/验证/测试对手；每个测试对手3个战斗seed，waveSeed=battleSeed；每种子30次PPO更新（3840配队），4worker，训练预算900秒含120秒收尾，独立测试预算600秒；无失败重试。测试initial/best/latest/fixed及3次random，best只由验证集选取。保持固定英雄池和养成，不续训旧模型。\n- 启动：out/BattleLab/rl/.venv/Scripts/python.exe -B Research/PVP/Script/experiment_duel_scale.py\n- 实际参数及版本快照：config/。')
    (root/'config/protocol.json').write_text(json.dumps(protocol,indent=2),encoding='utf-8')
    for p in (REPO/'out/BattleLab/harness').iterdir():
        if p.is_file():shutil.copy2(p,root/'config/runtime'/p.name)
    current=json.loads((REPO/'out/BattleLab/DataTables/current.json').read_text(encoding='utf-8'))
    shutil.copytree(REPO/'out/BattleLab/DataTables'/current['dir'],root/'config/datatables')
    shutil.copy2(REPO/'out/BattleLab/Data/layout_battlejd.json',root/'config/layout.json')
    shutil.copytree(REPO/'Research/PVP/Script',root/'config/source/python',ignore=shutil.ignore_patterns('__pycache__','.venv'))
    for rel in ['FsBattleLogic.cs','WaveProcessor/FsBattleWaveState.cs','Skill/SkillBase.cs','AI/FsUnitStrategyAI.cs','AI/FsUniteStrategyState.cs']:
        shutil.copy2(REPO/'Assets/Scripts/FrameSyncBattle/Core/Logic'/rel,root/'config/source'/Path(rel).name)
    configs=[]
    for seed in protocol['training_seeds']:
        cfg=TrainingConfig(seed=seed,dataset_seed=protocol['dataset_seed'],train_cases=512,validation_cases=128,test_cases=256,max_updates=30,budget_seconds=900,finalization_seconds=120)
        cfg.battle.wave_seed_mode='battle_seed';cfg.battle.retries=0
        cfg.battle.harness=str(root/'config/runtime/P10Battle.Harness.dll');cfg.battle.snapshot=str(root/'config/datatables');cfg.battle.layout=str(root/'config/layout.json')
        (root/'config'/f'seed{seed}.json').write_text(json.dumps(cfg.to_dict(),indent=2),encoding='utf-8')
        configs.append(cfg)
    (root/'config/environment.json').write_text(json.dumps({k:v for k,v in os.environ.items() if k.startswith('P10_TEST')},indent=2),encoding='utf-8')
    (root/'config/hashes.json').write_text(json.dumps({str(p.relative_to(root/'config')):hashlib.sha256(p.read_bytes()).hexdigest() for p in (root/'config').rglob('*') if p.is_file()},indent=2),encoding='utf-8')
    print('SUITE='+str(root),flush=True); started=time.monotonic();summaries=[]
    note(f'- {stamp()} 状态：运行中；实际参数同计划，配置与运行版本快照已保存。')
    for cfg in configs:
        folder=root/'raw'/f'seed{cfg.seed}';folder.mkdir()
        start=time.monotonic();note(f'- {stamp()} seed={cfg.seed} 状态：运行中；独立训练与测试目录raw/seed{cfg.seed}。')
        print(f'START seed={cfg.seed}',flush=True)
        try:
            with (root/'logs'/f'seed{cfg.seed}.log').open('w',encoding='utf-8') as log,redirect_stdout(log),redirect_stderr(log):
                train=PpoTrainingRunner().train(cfg,run_dir=folder/'training')
                catalog,vocab,dataset,manifest=prepare(cfg)
                tests=[replace(c,case_id=f'{c.case_id}_r{i}',battle_seed=c.battle_seed+offset) for c in dataset.split('test') for i,offset in enumerate(protocol['test_seed_offsets'])]
                (folder/'test_cases.jsonl').write_text(''.join(json.dumps(c.to_dict())+'\n' for c in tests),encoding='utf-8')
                initial=sorted((train/'checkpoints').glob('update_000000_*'))[0]
                best=CheckpointManager.resolve(train/'checkpoints/best.json');latest=CheckpointManager.resolve(train/'checkpoints/latest.json')
                policies={n:LearnedPolicyAdapter(MaskablePPO.load(p/'model.zip',device='cpu')) for n,p in [('current',best),('initial',initial),('latest',latest)]}
                policies['fixed_template']=FixedTemplatePolicy()
                policies.update({f'random_{s}':RandomLegalPolicy(s) for s in protocol['random_baseline_seeds']})
                deadline=time.monotonic()+600
                env=make_env(cfg,catalog,vocab,tests,manifest,folder/'test',1000,deadline)
                try:result=PairedEvaluator().evaluate(policies,tests,env,deadline-5)
                finally:env.close()
                evaluation={'complete':result.complete,'summary':result.summary,'rows':result.rows,'checkpoints':{'initial':str(initial),'best':str(best),'latest':str(latest)},'ci_note':'summary ci95 is ungrouped; use grouped analysis for inference'}
                (folder/'test/evaluation.json').write_text(json.dumps(evaluation,indent=2),encoding='utf-8')
                summary={'seed':cfg.seed,'seconds':time.monotonic()-start,'training':json.loads((train/'result.json').read_text()),'test_complete':result.complete,'test':result.summary}
                (folder/'summary.json').write_text(json.dumps(summary,indent=2),encoding='utf-8')
            summaries.append(summary)
            ok=result.complete and summary['training']['updates']==30
            note(f'- {stamp()} seed={cfg.seed} 状态：{"完成" if ok else "未完整完成"}；更新{summary["training"]["updates"]}/30；测试完整={result.complete}；耗时{summary["seconds"]:.1f}秒；best={result.summary["current"]["win_rate"]:.4f}，initial={result.summary["initial"]["win_rate"]:.4f}。')
            print(f'DONE seed={cfg.seed} best={result.summary["current"]["win_rate"]:.4f} initial={result.summary["initial"]["win_rate"]:.4f} seconds={summary["seconds"]:.1f}',flush=True)
        except Exception:
            detail=traceback.format_exc();(root/'logs'/f'seed{cfg.seed}_failure.log').write_text(detail,encoding='utf-8')
            note(f'- {stamp()} seed={cfg.seed} 状态：失败；耗时{time.monotonic()-start:.1f}秒；见logs/seed{cfg.seed}_failure.log。')
            print(detail,flush=True)
    keys=set()
    for p in (root/'raw').rglob('worker_*.jsonl'):
        for line in p.read_text(encoding='utf-8').splitlines():
            r=json.loads(line)
            if 'cache_key' in r:keys.add(r['cache_key'])
    db=sqlite3.connect((OUT/'cache/battles.sqlite3').as_uri()+'?mode=ro',uri=True)
    with (root/'raw/battle_requests_results.jsonl').open('w',encoding='utf-8') as out:
        for key in sorted(keys):
            row=db.execute('SELECT config,result FROM battles WHERE key=?',(key,)).fetchone()
            if row:out.write(json.dumps({'cache_key':key,'config':json.loads(row[0]),'result':json.loads(row[1])})+'\n')
    db.close()
    complete=len(summaries)==5 and all(s['test_complete'] and s['training']['updates']==30 for s in summaries)
    (root/'analysis/run_summary.json').write_text(json.dumps({'complete':complete,'seconds':time.monotonic()-started,'runs':summaries,'archived_unique_battles':len(keys)},indent=2),encoding='utf-8')
    note(f'- {stamp()} 整体状态：{"完成" if complete else "未完整完成"}；完成结果{len(summaries)}/5；耗时{time.monotonic()-started:.1f}秒；唯一战斗请求与结果归档{len(keys)}条。')
    print('SUITE_DONE='+str(root),flush=True)
if __name__=='__main__':main()
