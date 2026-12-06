"""Continue untouched cases only. Reserved interrupted cases stay unknown, never retried."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy,json,shutil,sqlite3,time
from pathlib import Path
from Evaluate.evaluate_heldout_50x100 import *
from level_challenge.bridge import ProtocolError

def main():
 torch.set_num_threads(1)
 p=Path(read_json(OUT/'heldout_50x100_latest.json')['path'])
 exp=Experiment.__new__(Experiment);exp.path=p;exp.id=p.name;exp.start=time.monotonic();exp.record=OUT/'实验记录.md';exp.parameters=read_json(p/'config/parameters.json')
 attempt=1+len(list((p/'config').glob('resume_attempt_*')))
 dest=p/f'config/resume_attempt_{attempt}';dest.mkdir();shutil.copy2(__file__,dest/Path(__file__).name)
 write_json(dest/'parameters.json',dict(retry=False,limits=exp.parameters['limits'],technicalInterrupted='unknown, excluded from valid and paired rates; retain planned-count bounds',timeout=60))
 exp.append(f'- {now()}：续跑 attempt {attempt}，不重试已启动案例；中断案例单列技术缺失，不算战斗失败。预算不变。\n')
 budget=RunBudget(p/'config/budget.sqlite',exp.parameters['limits']);results=[];allrows={}
 with exp:
  for stage,source in HISTORIES.items():
   cfg=read_json(source/'config/experiment.json');schema=read_json(p/f'config/schema_{stage}.json')
   encoder,_,_=encoder_for(dict(obsVersion=schema['version'],representation=cfg['representation'],**OPTIONS),schema)
   data=read_json(p/f'config/cases_{stage}.json');cases=data['cases'];teams=data['teams']
   for label,checkpoint in data['models'].items():
    bucket=f'{stage}.{label}';file=p/f'analysis/{bucket}.ndjson'
    rows=[json.loads(x) for x in file.read_text(encoding='utf-8').splitlines()] if file.exists() else []
    done={r['caseId'] for r in rows}
    with sqlite3.connect(p/'config/budget.sqlite') as db:reserved={json.loads(r[0])['episode'] for r in db.execute('select detail from starts where bucket=?',(bucket,))}
    def save(row):
     rows.append(row)
     with file.open('a',encoding='utf-8') as f:f.write(json.dumps(row,ensure_ascii=False)+'\n')
    for case in cases:
     if case['caseId'] in reserved-done:save(dict(**case,winFlag=None,technicalFailure=True,reason='Interrupted engine response without terminal summary; not retried',timeoutCountedAsFailure=False))
    pending=[c for c in cases if c['caseId'] not in reserved];model=MaskablePPO.load(checkpoint['path'],device='cpu')
    segment=0
    while pending:
     segment+=1
     with BoundedBridge(p/'config/runtime/P10Battle.Harness.dll',p/f'config/data_{stage}',p/f'logs/{bucket}_attempt{attempt}_{segment}',snapshot_schema=4,budget=budget,bucket=bucket,record_transport=True) as bridge:
      encoder.validate_bridge(bridge);router=DecisionRouter(encoder)
      while pending:
       case=pending.pop(0);config=dict(copy.deepcopy(teams[case['teamId']]),seed=case['seed'],waveSeed=case['waveSeed']);actions=[]
       try:
        router.records.clear();message,obs=router.advance(bridge.reset(config,p/f'raw/{bucket}/{case["caseId"]}',case['caseId'],artifacts='summary'),bridge)
        while message['type']=='decision':
         action,_=model.predict(obs,deterministic=True,action_masks=obs['mask'].astype(bool));actions.append(int(action))
         message,obs=router.advance(bridge.step(int(action)),bridge)
        assert not router.records
        save(dict(**case,winFlag=win_flag(message),timeoutCountedAsFailure=allowed_timeout(message),actions=actions,summary=message['data']['summary']))
       except ProtocolError as error:
        save(dict(**case,winFlag=None,technicalFailure=True,reason=str(error),actions=actions,timeoutCountedAsFailure=False))
        exp.append(f'- {now()}：{bucket}/{case["caseId"]} 技术缺失：{error}，未重试。\n')
        if sum(r.get('technicalFailure',False) for r in rows)>=3:raise
        break
       if len(rows)%100==0:
        print(f'EVAL {bucket} {len(rows)}/5000 wins={sum(r["winFlag"] or 0 for r in rows)} unknown={sum(r["winFlag"] is None for r in rows)}',flush=True)
        write_json(p/'analysis/status.json',dict(bucket=bucket,completed=len(rows),counts=budget.counts(),time=now()))
       if len(rows)%1000==0:exp.append(f'- {now()}：{bucket} {len(rows)}/5000。\n')
    assert len(rows)==5000 and len({r['caseId'] for r in rows})==5000
    wins=sum(r['winFlag'] or 0 for r in rows);unknown=sum(r['winFlag'] is None for r in rows)
    result=dict(stage=stage,model=label,step=checkpoint['step'],episodes=5000,wins=wins,technicalMissing=unknown,validEpisodes=5000-unknown,winRate=wins/(5000-unknown),plannedRateBounds=[wins/5000,(wins+unknown)/5000],timeouts=sum(r['timeoutCountedAsFailure'] for r in rows))
    results.append(result);allrows[bucket]=rows;write_json(p/'analysis/results_partial.json',results);print('COMPLETE',json.dumps(result),flush=True)
  paired=[]
  for stage in HISTORIES:
   a={r['caseId']:r for r in allrows[f'{stage}.best']};b={r['caseId']:r for r in allrows[f'{stage}.final']};assert a.keys()==b.keys()
   for key in read_json(p/f'config/cases_{stage}.json')['teams']:
    pairs=[(u,b[cid]) for cid,u in a.items() if u['teamId']==key and u['winFlag'] is not None and b[cid]['winFlag'] is not None]
    paired.append(dict(stage=stage,teamId=key,validPairs=len(pairs),bestWins=sum(u['winFlag'] for u,v in pairs),finalWins=sum(v['winFlag'] for u,v in pairs),bestOnly=sum(u['winFlag'] and not v['winFlag'] for u,v in pairs),finalOnly=sum(v['winFlag'] and not u['winFlag'] for u,v in pairs)))
  assert budget.counts()['total']==20000
  write_json(p/'analysis/result.json',dict(status='completed_with_technical_missing' if any(r['technicalMissing'] for r in results) else 'completed',results=results,pairedTeams=paired,counts=budget.counts()))
  print(json.dumps(results),flush=True)
if __name__=='__main__':main()
