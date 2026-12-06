"""Finalize a fully saved run whose legacy plotting step failed; never retrain."""
import csv
import json
import os
import shutil
import sys
import time
import traceback
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import model_common
from model_common import ROOT
from model_common.records import RunRecord,write_json


def main():
    run=Path(sys.argv[1]).resolve()
    record=RunRecord(ROOT/'Research/PVP','attention_finalize',dict(source_run=str(run),mode='saved_model_test_only'))
    print('FINALIZE_RUN='+str(record.path),flush=True)
    try:
        shutil.copy2(__file__,record.path/'config/finalize.py')
        from ppo_attention.config import TrainingConfig
        from ppo_attention.checkpoint import CheckpointManager
        from ppo_attention.trainer import prepare
        from ppo_attention.vector_env import make_env
        from p10_pvp_v2.baselines import LearnedPolicyAdapter,RandomLegalPolicy,FixedTemplatePolicy
        from model_common.baselines import MainRosterPolicy
        from p10_pvp_v2.evaluation import PairedEvaluator
        from sb3_contrib import MaskablePPO
        import torch
        torch.set_num_threads(1)
        cfg=TrainingConfig.load(run/'resolved_config.json')
        catalog,vocab,cases,manifest=prepare(cfg)
        latest=CheckpointManager.resolve(run/'checkpoints/latest.json')
        best=CheckpointManager.resolve(run/'checkpoints/best.json')
        CheckpointManager.validate_manifest(latest,manifest)
        CheckpointManager.validate_manifest(best,manifest)
        state=torch.load(latest/'state.pt',map_location='cpu',weights_only=False)
        training=list(csv.DictReader((run/'metrics/train.csv').open(encoding='utf-8')))
        assert state['update']==63 and int(training[-1]['timesteps'])==34398 and int(training[-1]['battle_calls'])==5733
        model=MaskablePPO.load(best/'model.zip',device='cpu')
        record.log('运行中',dict(phase='test',best=str(best),updates=63,steps=34398,episodes=5733))
        deadline=time.monotonic()+900
        env=make_env(cfg,catalog,vocab,cases.split('test'),manifest,record.path/'raw/test',999,deadline)
        try:
            result=PairedEvaluator().evaluate(dict(current=LearnedPolicyAdapter(model),random=RandomLegalPolicy(cfg.dataset_seed),
                fixed_template=FixedTemplatePolicy(),account_main=MainRosterPolicy()),cases.split('test'),env,deadline)
        finally:env.close()
        write_json(record.path/'raw/test/evaluation.json',dict(rows=result.rows,summary=result.summary,complete=result.complete))
        if not result.complete:raise RuntimeError('Test incomplete')
        output=dict(status='完成',train_run=str(run),best=str(best),latest=str(latest),updates=63,steps=34398,
                    episodes=5733,training_seconds=float(training[-1]['elapsed_seconds']),test=result.summary,
                    plotting_error='Legacy plotter rejected new output path; training completed and checkpoint verified')
        write_json(record.path/'analysis/report.json',output)
        record.finish(output)
        print(json.dumps(output,ensure_ascii=False),flush=True)
    except BaseException as exc:
        (record.path/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
        record.finish(dict(status='失败',error=str(exc)))
        raise


if __name__=='__main__':main()
