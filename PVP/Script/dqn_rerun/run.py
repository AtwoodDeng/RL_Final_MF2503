"""One-model, one-sampling-worker DQN rerun using the published training split."""
import json
import argparse
import os
import shutil
import sys
import traceback
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from model_common import ROOT
from model_common.records import RunRecord, write_json
from dataset_registry.registry import load, read, sha

PVP = ROOT / 'Research/PVP'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--resume-checkpoint')
    args = parser.parse_args()
    dataset = next(p for p in (PVP / 'Data').glob('20261204-105810_*') if (p / 'READY').exists())
    manifest = load(dataset)
    record = RunRecord(PVP, 'dqn_steps512_rerun', dict(dataset=str(dataset), dataset_hash=sha(dataset/'manifest.json'),
                       checkpoint_every_steps=512, workers=1, model_jobs=1, max_resident_battle_processes=2,
                       mode='online_training_with_frozen_training_contexts', seed=20261127,
                       resume_checkpoint=args.resume_checkpoint))
    print('RUN_DIR='+str(record.path), flush=True)
    try:
        shutil.copy2(__file__, record.path/'config/run.py')
        config = read(PVP/'results/_local/20261204_013029_551421_historical_new_models_vs_v2/config/dqn.json')
        env = config['environment']
        contexts = []
        for line in (dataset/'contexts/training.jsonl').read_text('utf-8').splitlines():
            row = json.loads(line)
            if row['case']['split'] == 'train':
                contexts.append(dict(worker=0, case=row['case']))
        if len(contexts) != manifest['counts']['train_episodes']:
            raise ValueError('Training split mismatch')
        context_path = record.path/'config/training_contexts.jsonl'
        context_path.write_text(''.join(json.dumps(x,separators=(',',':'))+'\n' for x in contexts),encoding='utf-8')
        env.update(workers=1, budget_seconds=3600, finalization_seconds=240, historical_contexts=str(context_path),
                   projection_path=str(dataset/'resources/projection.json'), catalog_path=str(dataset/'resources/catalog.json'))
        env['battle'].update(snapshot=str(dataset/'resources/datatables'), harness=str(dataset/'resources/runtime/P10Battle.Harness.dll'),
                             layout=str(dataset/'resources/layout.json'), timeout_s=60, retries=0)
        config['dqn'].pop('checkpoint_every_episodes', None)
        config['dqn'].update(checkpoint_every_steps=512, max_episodes=len(contexts))
        path = record.path/'config/dqn.json'
        write_json(path, config)
        record.log('运行中',dict(phase='train',episodes=len(contexts),config=str(path)))
        os.environ['P10_PVP_OUTPUT_ROOT'] = str(record.path/'raw/models')
        from double_dqn_v2.config import Config
        from double_dqn_v2.trainer import train, evaluate_checkpoint
        cfg = Config.load(path)
        if args.resume_checkpoint:
            from double_dqn_v2.checkpoint import resolve_checkpoint
            cfg = Config.load(resolve_checkpoint(args.resume_checkpoint) / 'config.json')
            write_json(record.path/'config/actual_resume_config.json', cfg.to_dict())
            record.log('运行中', dict(phase='resume', checkpoint=args.resume_checkpoint))
        resume = resolve_checkpoint(args.resume_checkpoint) if args.resume_checkpoint else None
        run = train(cfg, resume)
        result = read(run/'analysis/result.json')
        if result['counters']['episodes'] != len(contexts):
            raise RuntimeError(f'Training incomplete: {result}')
        # Training processes are closed before the separate test task is created.
        record.log('运行中',dict(phase='test',training_run=str(run)))
        from double_dqn_v2.checkpoint import resolve_checkpoint
        evaluation = evaluate_checkpoint(cfg, resolve_checkpoint(run/'checkpoints/latest.json'), split='test', policy='best')
        test = read(evaluation/'analysis/evaluation.json')
        if not test['complete']:
            raise RuntimeError('Test incomplete')
        summary = dict(status='完成',training_run=str(run),test_run=str(evaluation),training=result,test=test['summary'],
                       dataset=str(dataset),note='5733 training contexts; fresh battles; one seed; historical resources')
        write_json(record.path/'analysis/report.json',summary)
        # Restore the parent record destination before updating its lifecycle.
        record.finish(summary)
        print(json.dumps(summary,ensure_ascii=False),flush=True)
    except BaseException as exc:
        (record.path/'logs/failure.txt').write_text(traceback.format_exc(),encoding='utf-8')
        record.finish(dict(status='失败',error=str(exc)))
        raise


if __name__ == '__main__':
    main()
