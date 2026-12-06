import json
import shutil
import run

old=run.ROOT/'out/BattleLab/level_challenge/results/_local/20261202_215737_simple_664111_5000_09a807/raw/eval_00000/T13_0_202612200'
actions=[json.loads(l)['candidateIndex'] for l in (old/'protocol.ndjson').read_text(encoding='utf-8').splitlines() if json.loads(l).get('type')=='action']
harness=run.ROOT/'out/BattleLab/level_harness_diagnostic/P10Battle.Harness.dll'
for name in ['P10Battle.Core.dll','P10Framework.dll']:
    shutil.copy2(run.HERE/'frozen/runtime'/name,harness.parent/name)
params=dict(purpose='Replay baseline timeout; no training',actions=actions,harness=str(harness),snapshot=str(run.SNAPSHOT))
with run.Experiment('simple_664111_timeout_units',params) as exp:
    c=run.read_json(run.HERE/'config/teams/T13.json');c['seed']=c['waveSeed']=202612200
    with run.BattleBridge(harness,run.SNAPSHOT,exp.path/'logs/replay',snapshot_schema=4) as b:
        m=b.reset(c,exp.path/'raw/replay','diagnostic',action_timeout=300)
        for a in actions:m=b.step(a)
        run.write_json(exp.path/'analysis/result.json',m)
    print(exp.path)
    print((exp.path/'logs/replay/stderr.log').read_text(encoding='utf-8')[-1800:])
