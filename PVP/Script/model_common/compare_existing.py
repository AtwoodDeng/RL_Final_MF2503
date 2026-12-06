"""Recorded, single-seed comparison using the historical v2 valid training chain."""
import argparse
import copy
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from model_common import ROOT
from model_common.records import RunRecord, write_json

PVP = ROOT / 'Research/PVP'
SCRIPT = PVP / 'Script'
HISTORY = PVP / 'v2/results/_local'
CHAIN = [('20261127_164052_stats_pca8_v2_early10',0,10),
         ('20261127_170152_stats_pca8_v2_resume50',10,30),
         ('20261127_170933_stats_pca8_v2_recovery50',30,50)]


def read(path):
    return json.loads(Path(path).read_text('utf-8'))


def prepare_inputs(record):
    last = HISTORY / CHAIN[-1][0] / 'raw/training'
    source_hashes, contexts, all_ids = {}, [], set()
    for name, low, high in CHAIN:
        training = HISTORY / name / 'raw/training'
        for worker in range(4):
            case_path = training / 'trajectory_cases' / f'worker_{worker}.jsonl'
            trajectory_path = training / 'trajectories' / f'worker_{worker}.jsonl'
            for path in (case_path, trajectory_path):
                source_hashes[str(path)] = hashlib.sha256(path.read_bytes()).hexdigest()
            cases = {}
            with case_path.open(encoding='utf-8') as f:
                for line in f:
                    row= json.loads(line); cases[row['case_key']]=row['case']
            selected=[]
            with trajectory_path.open(encoding='utf-8') as f:
                for line in f:
                    row=json.loads(line)
                    if low <= row['policy_version'] < high:
                        case=copy.deepcopy(cases[row['case_key']])
                        if case['split'] != 'train' or case['case_id'] in all_ids:
                            raise ValueError('Invalid or duplicate historical training context')
                        all_ids.add(case['case_id'])
                        # Preserve every model/simulator input; bulky account-generation metadata
                        # remains in the immutable hashed source file instead of being duplicated.
                        case['metadata']={'historical_case_key':row['case_key']}
                        selected.append(dict(worker=worker,case=case))
            if len(selected) != (high-low)*32:
                raise ValueError(f'Historical chain count mismatch: {name} worker {worker}: {len(selected)}')
            contexts.extend(selected)
    if len(contexts)!=6400:
        raise ValueError('Expected 6400 historical contexts')
    context_path=record.path/'config/training_contexts.jsonl'
    with context_path.open('w',encoding='utf-8') as f:
        for row in contexts:f.write(json.dumps(row,separators=(',',':'))+'\n')
    write_json(record.path/'config/historical_source_hashes.json',source_hashes)
    for name in ('cases.jsonl','projection.json','catalog.json','vocabulary.json'):
        shutil.copy2(last/name,record.path/'config'/name)
    cfg=read(last/'resolved_config.json')
    cfg.update(seed=20261127,max_updates=50,budget_seconds=1800,finalization_seconds=180,
               historical_contexts=str(context_path),fixed_cases_path=str(record.path/'config/cases.jsonl'),
               projection_path=str(record.path/'config/projection.json'),catalog_path=str(record.path/'config/catalog.json'))
    cfg['battle'].update(timeout_s=60,retries=0)
    cfg['model']['architecture']='attention'
    write_json(record.path/'config/attention.json',cfg)
    dqn=read(SCRIPT/'double_dqn_v2/configs/food_account.json')
    env=copy.deepcopy(cfg);env.pop('ppo');env.pop('max_updates');env['model'].pop('architecture')
    dqn['environment']=env
    write_json(record.path/'config/dqn.json',dqn)
    # Verify old resources before any model calls or training, rather than silently use current tables.
    manifest=read(last/'manifest.json')
    for label,folder,pattern in [('data',Path(cfg['battle']['snapshot']),'*.bytes'),
                                  ('binaries',Path(cfg['battle']['harness']).parent,'*.dll')]:
        actual={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in folder.glob(pattern)}
        if actual!=manifest[label]:raise ValueError(f'Historical {label} changed')
    if hashlib.sha256(Path(cfg['battle']['layout']).read_bytes()).hexdigest()!=manifest['layout']:
        raise ValueError('Historical layout changed')
    write_json(record.path/'config/resource_manifest.json',manifest)
    return cfg


def launch(record,label,script,*args):
    command=[sys.executable,'-B',str(script),*map(str,args)]
    write_json(record.path/'config'/f'{label}_command.json',command)
    output=(record.path/'logs'/f'{label}.log').open('w',encoding='utf-8')
    environment=dict(os.environ,P10_PVP_OUTPUT_ROOT=str(PVP/'results/models'))
    process=subprocess.Popen(command,cwd=ROOT,stdout=output,stderr=subprocess.STDOUT,env=environment,
                             creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    return process,output


def child_run(record,label):
    lines=(record.path/'logs'/f'{label}.log').read_text('utf-8').splitlines()
    paths=[line.split('RUN_DIR=',1)[1].strip() for line in lines if line.startswith('RUN_DIR=')]
    if not paths:raise RuntimeError(f'{label} produced no final RUN_DIR; see child log')
    return Path(paths[-1])


def evaluate_all(record,cfg_data,attention_run,dqn_run,predictor_path):
    import numpy as np
    import torch
    from sb3_contrib import MaskablePPO
    from ppo_attention.config import TrainingConfig
    from ppo_attention.checkpoint import CheckpointManager
    from model_common.catalog import BattleCatalog,FeatureVocabulary
    from model_common.historical import dataset_for
    from ppo_attention.vector_env import make_env
    from p10_pvp_v2.baselines import LearnedPolicyAdapter
    from p10_pvp_v2.evaluation import PairedEvaluator
    from double_dqn_v2.config import Config
    from double_dqn_v2.checkpoint import resolve_checkpoint
    from double_dqn_v2.trainer import make_network
    from double_dqn_v2.network import DqnPolicy
    from lineup_search.network import MatchupPredictor
    from lineup_search.search import SearchPolicy
    torch.set_num_threads(1)
    cfg=TrainingConfig.load(record.path/'config/attention.json')
    catalog=BattleCatalog.export(cfg);vocab=FeatureVocabulary.fit(catalog);dataset=dataset_for(cfg,catalog)
    last=HISTORY/CHAIN[-1][0]/'raw/training'
    policies={}
    for label,pointer in [('v2_best',last/'checkpoints/best.json'),('v2_last',last/'checkpoints/latest.json'),
                          ('attention_best',attention_run/'raw/training/checkpoints/best.json'),
                          ('attention_last',attention_run/'raw/training/checkpoints/latest.json')]:
        folder=CheckpointManager.resolve(pointer)
        policies[label]=LearnedPolicyAdapter(MaskablePPO.load(folder/'model.zip',device='cpu'))
    dqn_folder=resolve_checkpoint(dqn_run/'checkpoints/latest.json')
    state=torch.load(dqn_folder/'training.pt',map_location='cpu',weights_only=False)
    dqn_cfg=Config.load(dqn_folder/'config.json')
    for label,weights in [('dqn_best',state['best']['weights']),('dqn_last',state['online'])]:
        network=make_network(dqn_cfg,vocab);network.load_state_dict(weights);network.eval()
        policies[label]=DqnPolicy(network,'cpu')
    saved=torch.load(predictor_path,map_location='cpu',weights_only=False)
    predictor=MatchupPredictor(saved['heroes'],saved['config']);predictor.load_state_dict(saved['weights'])
    policies['prediction_search']=SearchPolicy(predictor,catalog,seed=20261127,
                                  log_path=record.path/'raw/search_decisions.jsonl')
    deadline=time.monotonic()+900
    env=make_env(cfg,catalog,vocab,dataset.split('test'),read(record.path/'config/resource_manifest.json'),
                 record.path/'raw/paired_test',999,deadline)
    try:
        result=PairedEvaluator().evaluate(policies,dataset.split('test'),env,deadline)
    finally:env.close()
    write_json(record.path/'raw/paired_test/evaluation.json',dict(rows=result.rows,summary=result.summary,complete=result.complete))
    if not result.complete:raise RuntimeError('Paired evaluation incomplete')
    previous=read(HISTORY/CHAIN[-1][0]/'raw/test/evaluation.json')
    expected={row['case_id']:row['reward'] for row in previous['rows'] if row['policy']=='current' and row['valid']}
    actual={row['case_id']:row['reward'] for row in result.rows if row['policy']=='v2_last'}
    if actual!=expected:raise RuntimeError('Historical v2 replay did not reproduce all 128 test outcomes')
    by_policy={name:{row['case_id']:row['reward'] for row in result.rows if row['policy']==name} for name in policies}
    rng=np.random.default_rng(2026120401);paired={}
    for name in policies:
        if name.startswith('v2_'):continue
        for baseline in ('v2_best','v2_last'):
            delta=np.array([by_policy[name][case.case_id]-by_policy[baseline][case.case_id] for case in dataset.split('test')])
            draws=delta[rng.integers(0,len(delta),size=(10000,len(delta)))].mean(1)
            paired[name+'_vs_'+baseline]=dict(gain=float(delta.mean()),ci95=np.quantile(draws,[.025,.975]).tolist(),
                                             newly_won=int((delta>0).sum()),newly_lost=int((delta<0).sum()))
    return result.summary,paired


def report(record,result):
    lines=['# 历史数据上的新模型与 v2 对照','',
           '单训练种子；固定旧资源、原128个测试上下文。历史测试集已在先前研究中使用，本次属于同集回归对照，不是全新盲测。','',
           '| 模型 | 胜场 / 128 | 胜率 |','|---|---:|---:|']
    for name,summary in result['test'].items():
        lines.append(f"| {name} | {int(summary['wins'])}/128 | {summary['win_rate']:.2%} |")
    lines += ['', '## 配对差异','', '| 对照 | 胜率差 | 配对 bootstrap 95% 区间 |','|---|---:|---:|']
    for name,comparison in result['paired'].items():
        low,high=comparison['ci95']
        lines.append(f"| {name} | {comparison['gain']*100:+.2f} 个百分点 | [{low*100:.2f}, {high*100:.2f}] |")
    lines += ['', '## 数据与范围','',
              '- Attention 与 DQN各使用同一6400个历史训练上下文，重新模拟其策略选出的阵容；并非离线复用旧PPO奖励。',
              '- 预测器只使用有效历史训练链的阵容标签，按上下文分为训练/内部验证；搜索不额外查询战斗。',
              '- 主比较为各算法验证最佳对v2验证最佳；最终模型对v2第50轮属于补充固定终点比较。',
              '- 本轮只有一个训练种子，区间仅反映这批测试案例的配对不确定性。不能证明训练种子上的稳定优势。',
              '- v2最后模型逐案例胜负与历史128局完全一致。',
              '- 不涉及当前12月4日的新配表；不等同于当前客户端的效果。','',
              '## 运行与成本','', '```json',json.dumps(result['runs'],ensure_ascii=False,indent=2),'```']
    (record.path/'analysis/comparison.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    names=list(result['test']);rates=[result['test'][name]['win_rate']*100 for name in names]
    fig,ax=plt.subplots(figsize=(10,4.5));bars=ax.bar(names,rates,color=['#64748b','#64748b','#2563eb','#60a5fa','#16a34a','#86efac','#f59e0b'])
    ax.bar_label(bars,labels=[f'{rate:.1f}%' for rate in rates],padding=3)
    ax.set_ylim(0,100);ax.set_ylabel('Win rate (%)');ax.tick_params(axis='x',rotation=20)
    ax.set_title('Same historical test set (128 cases), one training seed')
    fig.tight_layout();fig.savefig(record.path/'analysis/comparison.png',dpi=160);plt.close(fig)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--prepared-inputs', help='Reuse the immutable prepared inputs of a failed launch')
    args=parser.parse_args()
    record=RunRecord(PVP,'historical_new_models_vs_v2',dict(seed=20261127,contexts=6400,
                     attention_updates=50,dqn_episodes=6400,predictor_epochs=30,workers_per_rl=4,
                     validation_cases=64,test_cases=128,timeout_s=60,retries=0,training_budget_per_rl=1800,
                     evaluation_budget=900,chain=CHAIN,prepared_inputs=args.prepared_inputs))
    print(f'COMPARISON_RUN={record.path}',flush=True)
    children={}
    try:
        record.log('运行中',{'phase':'prepare historical valid chain'})
        if args.prepared_inputs:
            prepared=Path(args.prepared_inputs).resolve()
            if not prepared.is_relative_to(PVP.resolve()):raise ValueError('Prepared inputs must be in PVP')
            for filename in ('attention.json','dqn.json','resource_manifest.json','historical_source_hashes.json'):
                shutil.copy2(prepared/'config'/filename,record.path/'config'/filename)
            cfg=read(record.path/'config/attention.json')
            (record.path/'raw/prediction_data').mkdir()
            for filename in ('dataset.json','dataset.npz'):
                shutil.copy2(prepared/'raw/prediction_data'/filename,record.path/'raw/prediction_data'/filename)
            metadata=read(record.path/'raw/prediction_data/dataset.json')
            write_json(record.path/'config/prepared_inputs.json',{'source':str(prepared),
                       'files':{str(path.relative_to(prepared)):hashlib.sha256(path.read_bytes()).hexdigest()
                                for path in (prepared/'config').glob('*.json')}})
        else:
            cfg=prepare_inputs(record)
            from lineup_search.dataset import build_dataset
            ranges={str((HISTORY/name/'raw/training').resolve()):(low,high) for name,low,high in CHAIN}
            metadata=build_dataset(list(ranges),record.path/'raw/prediction_data',policy_ranges=ranges)
        if metadata['examples']!=6400:raise ValueError('Prediction dataset must contain the same 6400 training outcomes')
        print(f'DATA_READY examples={metadata["examples"]} train={metadata["training"]} validation={metadata["validation"]}',flush=True)
        record.log('运行中',{'phase':'training','predictor_data':{k:v for k,v in metadata.items() if k not in ('reference','source_hashes')}})
        children['attention']=launch(record,'attention',SCRIPT/'ppo_attention/train.py','train','--config',record.path/'config/attention.json')
        children['dqn']=launch(record,'dqn',SCRIPT/'double_dqn_v2/train.py','train','--config',record.path/'config/dqn.json')
        children['predictor']=launch(record,'predictor',SCRIPT/'lineup_search/train.py','train','--dataset',record.path/'raw/prediction_data','--epochs',30,'--seed',20261127)
        completed=set();last_print=0
        while len(completed)<len(children):
            for name,(process,output) in children.items():
                if name in completed:continue
                code=process.poll()
                if code is not None:
                    output.close();completed.add(name)
                    print(f'CHILD_FINISHED {name} code={code}',flush=True)
                    record.log('运行中',dict(phase='child_finished',child=name,exit_code=code))
            if time.monotonic()-last_print>30:
                print('TRAINING pending='+','.join(name for name in children if name not in completed),flush=True);last_print=time.monotonic()
            if len(completed)<len(children):time.sleep(1)
        failures={name:process.returncode for name,(process,_) in children.items() if process.returncode}
        if failures:raise RuntimeError(f'Child failures: {failures}')
        runs={name:child_run(record,name) for name in children}
        attention_result=read(runs['attention']/'raw/training/result.json')
        dqn_result=read(runs['dqn']/'analysis/result.json')
        if attention_result['updates']!=50 or dqn_result['counters']['episodes']!=6400:
            raise RuntimeError('Training budget incomplete; resume needed before comparison')
        record.log('运行中',{'phase':'paired_test','runs':{k:str(v) for k,v in runs.items()}})
        print('PAIRED_TEST_STARTED',flush=True)
        summary,paired=evaluate_all(record,cfg,runs['attention'],runs['dqn'],runs['predictor']/'analysis/best.pt')
        result=dict(status='complete',test=summary,paired=paired,
                    runs={k:str(v) for k,v in runs.items()},seconds=time.monotonic()-record.started)
        record.finish(result);report(record,result)
        print(json.dumps(result,ensure_ascii=False),flush=True)
    except BaseException as exc:
        (record.path/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
        record.finish(dict(status='failed',error=str(exc)))
        raise
    finally:
        for process,output in children.values():
            if process.poll() is None:
                # A normal failure is detected only after all children finish. Ctrl-C terminates
                # the process tree to avoid orphan BattleLab workers.
                if os.name=='nt':subprocess.run(['taskkill','/PID',str(process.pid),'/T','/F'],capture_output=True)
                else:process.terminate()
            if not output.closed:output.close()


if __name__=='__main__':main()
