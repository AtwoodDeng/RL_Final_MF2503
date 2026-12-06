"""Replay one independent validation seed per fixed team using candidate bytes."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import json,shutil,struct
from datetime import datetime
from pathlib import Path
import Calibration.tune_suite_level70 as s
c=s.c
source=Path(c.read(c.SUITE/'pending_suite_level70.json')['path'])
assert c.read(source/'analysis/completion.json')['completed']
out=c.BASE/'results/_local'/(datetime.now().strftime('%Y%m%d_%H%M%S')+'_suite_candidate_replay')
for folder in ['config','raw','logs','analysis']:(out/folder).mkdir(parents=True)
c.note(out,'准备中：逐关20队各回放一个已复核种子，共220局，使用候选bytes且无系数覆盖；最多4个战斗进程。检验等级、非目标行不变、实际结果一致。')
for folder in ['harness','config']:shutil.copytree(source/folder,out/folder,dirs_exist_ok=True)
shutil.copytree(source/'candidate/snapshot',out/'snapshot')
assert (out/'config/teams.json').read_bytes()==(source/'config/teams.json').read_bytes()
params=c.read(out/'config/parameters.json');params.update(purpose='candidate byte replay',sourceRun=str(source),runsPerTeam=1,workers=4,stageWorkers=1)
c.dump(out/'config/parameters.json',params)
shutil.copy2(__file__,out/'config/replay_script.py')
fields=c.migration.fields_for('P10BattleEventFight')
old=c.migration.records((source/'snapshot/P10BattleEventFight.bytes').read_bytes())
new=c.migration.records((out/'snapshot/P10BattleEventFight.bytes').read_bytes())
coefs=c.read(source/'analysis/all_coefficients.json');ids={a['eventId'] for a in coefs}
assert old.keys()==new.keys()
assert all(old[k]==new[k] for k in old if k not in ids)
for a in coefs:
    row=s.m.decode(new[a['eventId']],fields)
    assert row['MonsterLevel']==a['monsterLevel'] and 70<=row['MonsterLevel']<=80
    for field,key in [('LifeCoef','lifeCoef'),('AttackCoef','attackCoef')]:
        assert row[field]==struct.unpack('<f',struct.pack('<f',a[key]))[0]
for p in (source/'snapshot').glob('*.bytes'):
    if p.name!='P10BattleEventFight.bytes':assert p.read_bytes()==(out/'snapshot'/p.name).read_bytes()
c.note(out,'运行中：123条战斗等级/系数序列化检查通过；其他战斗行及其他bytes未改变。开始220局无覆盖回放。')
checks=[]
for sid in c.read(out/'config/stages.json'):
    final=c.read(source/'analysis'/f'{sid}_final.json')
    ref=Path(final.get('referenceRun',source))/'raw'/sid/final['result']['label']
    seed=c.read(ref/'parameters.json')['seeds'][0]
    result=c.batch(out,int(sid),{},[seed],'candidate_replay')
    requests=[json.loads(line) for line in (out/'raw'/sid/'candidate_replay/requests.ndjson').read_text().splitlines()]
    for req in requests:
        current=Path(req['outDir']);before=c.read(ref/current.parent.name/current.name/'summary.json');after=c.read(current/'summary.json')
        fields_to_compare=['completed','exitReason','timedOut','frames','winTeam','blocks']
        mismatch=[k for k in fields_to_compare if before.get(k)!=after.get(k)]
        checks.append(dict(stage=int(sid),team=current.parent.name,seed=int(current.name),matches=not mismatch,mismatch=mismatch))
    assert not result['timeouts'] and not result['technical']
c.dump(out/'analysis/replay_checks.json',checks)
success=all(x['matches'] for x in checks)
c.dump(out/'analysis/completion.json',dict(completed=success,runs=len(checks),matched=sum(x['matches'] for x in checks),fightRows=len(ids),finishedAt=c.now()))
c.dump(source/'analysis/candidate_verification.json',dict(run=str(out),completed=success,runs=len(checks),matched=sum(x['matches'] for x in checks)))
c.note(out,f'结束：{sum(x["matches"] for x in checks)}/{len(checks)}局与覆盖系数运行一致，状态{"完成" if success else "失败"}。')
assert success, 'Candidate replay differs; inspect replay_checks.json'
print(out,flush=True)
