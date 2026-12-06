"""Audit a completed run against its frozen 400-case schedule and timeout policy."""
import json
from pathlib import Path
HERE=Path(__file__).resolve().parent
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
state=read(HERE/'运行状态.json');run=Path(state['runPath']);result=read(run/'analysis/result.json')
assert result['status']=='completed'
steps=read(run/'analysis/training_steps.json');updates=read(run/'analysis/updates.json')
history=read(run/'analysis/evaluations.json');replays=read(run/'analysis/replays.json')
expected=read(run/'config/initialized/evaluation_cases.json')
assert len(steps)==10000 and [r['step'] for r in steps]==list(range(1,10001))
assert [r['step'] for r in updates]==list(range(100,10001,100))
assert [r['step'] for r in history]==list(range(0,10001,1000))
assert [r['step'] for r in replays]==list(range(1000,10001,1000))
assert all(r['exactSnapshot'] for r in replays)
summary_count=0
for h in history:
 assert len(h['rows'])==400
 assert [(r['caseId'],r['teamId'],r['seed']) for r in h['rows']]==[(r['caseId'],r['teamId'],r['seed']) for r in expected]
 assert h['wins']==sum(r['reward'] for r in h['rows']) and h['winRate']==h['wins']/400
 assert h['timeoutFailures']==sum(r['timeoutCountedAsFailure'] for r in h['rows'])
 assert (run/f'analysis/checkpoints/step_{h["step"]:05d}.zip').exists()
 for r in h['rows']:
  p=run/f'raw/eval_{h["step"]:05d}/{r["teamId"]}_0_{r["seed"]}/summary.json'
  s=read(p);summary_count+=1
  assert s['seed']==s['waveSeed']==r['seed']
  if r['timeoutCountedAsFailure']:
   assert r['reward']==0 and s['timedOut'] and s['exitReason'] in ('MaxFramesExceeded','MaxTicksExceeded')
  else:
   assert s['completed'] and not s['timedOut'] and not s['errors']
   assert r['reward']==float(s['winTeam']==1)
for r in steps:
 assert (r['loss'] is None)==(r['step']%100!=0)
 if r['timeoutCountedAsFailure']:assert r['terminal'] and r['reward']==0
out=dict(status='PASS',trainingSteps=len(steps),updates=len(updates),evaluations=len(history),
         rawEvaluationSummariesVerified=summary_count,exactSnapshotReplays=len(replays),
         fixedCaseOrder=True,timeoutLabelsVerified=True)
(run/'analysis/verification.json').write_text(json.dumps(out,indent=2),encoding='utf-8')
print(json.dumps(out))
