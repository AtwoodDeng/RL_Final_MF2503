"""Recorded Attention PPO training followed by a held-out, serial evaluation."""
import argparse
import json
import os
import shutil
import sys
import time
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from model_common import ROOT
from model_common.records import RunRecord, write_json
from dataset_registry.registry import load, read, sha

PVP = ROOT/'Research/PVP'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--resume-checkpoint')
    args = parser.parse_args()
    dataset = next(p for p in (PVP/'Data').glob('20261204-105810_*') if (p/'READY').exists())
    manifest = load(dataset)
    record = RunRecord(PVP, 'attention_5733', dict(dataset=str(dataset), dataset_hash=sha(dataset/'manifest.json'),
                       workers=1, model_jobs=1, battle_processes=1, n_steps=546, batch_size=91,
                       updates=63, episodes=5733, seed=20261127, resume=args.resume_checkpoint))
    print('EXPERIMENT='+str(record.path), flush=True)
    try:
        shutil.copy2(__file__, record.path/'config/run.py')
        cfgdata = read(PVP/'results/_local/20261204_012758_399476_historical_new_models_vs_v2/config/attention.json')
        contexts = []
        for line in (dataset/'contexts/training.jsonl').read_text('utf-8').splitlines():
            row = json.loads(line)
            if row['case']['split'] == 'train':
                contexts.append(dict(worker=0, case=row['case']))
        if len(contexts) != 5733 or manifest['counts']['train_episodes'] != 5733:
            raise ValueError('Unexpected corpus size')
        cp = record.path/'config/training_contexts.jsonl'
        cp.write_text(''.join(json.dumps(x,separators=(',',':'))+'\n' for x in contexts),encoding='utf-8')
        cfgdata.update(workers=1, max_updates=63, budget_seconds=3600, finalization_seconds=180,
                       historical_contexts=str(cp), catalog_path=str(dataset/'resources/catalog.json'),
                       projection_path=str(dataset/'resources/projection.json'))
        cfgdata['ppo'].update(n_steps=546,batch_size=91,n_epochs=4)
        cfgdata['battle'].update(harness=str(dataset/'resources/runtime/P10Battle.Harness.dll'),
                                snapshot=str(dataset/'resources/datatables'),layout=str(dataset/'resources/layout.json'),
                                timeout_s=60,retries=0)
        cfgdata['model']['architecture']='attention'
        path=record.path/'config/attention.json';write_json(path,cfgdata)
        from ppo_attention.config import TrainingConfig
        from ppo_attention.checkpoint import CheckpointManager
        cfg=TrainingConfig.load(path)
        checkpoint=None
        if args.resume_checkpoint:
            checkpoint=CheckpointManager.resolve(args.resume_checkpoint)
            cfg=TrainingConfig.load(checkpoint/'config.json')
            import torch
            previous=torch.load(checkpoint/'state.pt',map_location='cpu',weights_only=False)['update']
            cfg.max_updates=63-previous
            if cfg.max_updates<=0: raise ValueError('Checkpoint already reached target')
        write_json(record.path/'config/actual_config.json',cfg.to_dict())
        os.environ['P10_PVP_OUTPUT_ROOT']=str(record.path/'raw/models')
        from ppo_attention.trainer import PpoTrainingRunner,prepare
        from ppo_attention.vector_env import make_env
        from model_common.baselines import MainRosterPolicy
        from p10_pvp_v2.baselines import LearnedPolicyAdapter,RandomLegalPolicy,FixedTemplatePolicy
        from p10_pvp_v2.evaluation import PairedEvaluator
        from sb3_contrib import MaskablePPO
        record.log('运行中',dict(phase='train',config=cfg.to_dict()))
        run=PpoTrainingRunner().train(cfg,resume=checkpoint)
        result=read(run/'result.json')
        if result['status']!='complete' or result['updates']!=63:
            raise RuntimeError(f'Training not complete: {result}')
        best=Path(result['best'])
        catalog,vocab,cases,environment=prepare(cfg)
        CheckpointManager.validate_manifest(best,environment)
        model=MaskablePPO.load(best/'model.zip',device='cpu')
        record.log('运行中',dict(phase='test',train_run=str(run),best=str(best)))
        deadline=time.monotonic()+900
        env=make_env(cfg,catalog,vocab,cases.split('test'),environment,record.path/'raw/test',999,deadline)
        try:
            evaluation=PairedEvaluator().evaluate(dict(current=LearnedPolicyAdapter(model),
                random=RandomLegalPolicy(cfg.dataset_seed),fixed_template=FixedTemplatePolicy(),
                account_main=MainRosterPolicy()),cases.split('test'),env,deadline)
        finally:env.close()
        write_json(record.path/'raw/test/evaluation.json',dict(complete=evaluation.complete,rows=evaluation.rows,summary=evaluation.summary))
        if not evaluation.complete:raise RuntimeError('Incomplete test')
        final=dict(status='完成',train_run=str(run),training=result,test=evaluation.summary,
                   episodes=5733,steps=34398,best=str(best),dataset=str(dataset))
        write_json(record.path/'analysis/report.json',final)
        record.finish(final)
        print(json.dumps(final,ensure_ascii=False),flush=True)
    except BaseException as exc:
        (record.path/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
        record.finish(dict(status='失败',error=str(exc)))
        raise


if __name__=='__main__':main()
