"""Single-owner serial queue; never overlap an existing Python/Core training job."""

# Support direct execution while keeping frozen-source imports authoritative.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import hashlib
import json
import msvcrt
import os
from pathlib import Path
import subprocess
import sys
import time
from datetime import datetime

REPO = Path(__file__).resolve().parents[4]
OUT = REPO/'out/BattleLab/level_challenge'
STAGES = [661301,664301,665301,667601,668601]
RUNNER = REPO/'Research/Level/Script/Train/train_abc_15000.py'
STATE = OUT/'abc15000_finalonly_status.json'

def save(state):
    state['updated'] = datetime.now().astimezone().isoformat()
    temp = STATE.with_suffix('.tmp')
    temp.write_text(json.dumps(state,ensure_ascii=False,indent=2),encoding='utf-8')
    temp.replace(STATE)

def others():
    command = "@(Get-Process python*,dotnet* -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id) | ConvertTo-Json -Compress"
    result = subprocess.run(['powershell','-NoProfile','-Command',command],capture_output=True,text=True)
    if result.returncode: raise RuntimeError('Cannot check other training processes: '+result.stderr)
    ids = json.loads(result.stdout) if result.stdout.strip() else []
    if isinstance(ids,int): ids=[ids]
    return [pid for pid in ids if pid not in (os.getpid(),os.getppid())]

def main():
    with (OUT/'serial_five_stages.lock').open('a+b') as lock:
        lock.seek(0); lock.write(b'0'); lock.flush(); lock.seek(0)
        msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
        previous=None
        if STATE.exists():
            if '--resume' not in sys.argv:raise RuntimeError('Existing queue requires --resume')
            previous=json.loads(STATE.read_text(encoding='utf-8'))
            if previous['status']!='waiting_for_other_processes':raise RuntimeError('Only idle waiting queue can resume safely')
            for job in previous['completed']:
                result=json.loads((Path(job['path'])/'analysis/result.json').read_text(encoding='utf-8'))
                assert result['passed'] and result['counts']['evaluation']==500
                assert result['curve'][-1]['step']==15000
        package=json.loads((OUT/'suite_original_preparation_latest.json').read_text(encoding='utf-8'))['path']
        audit=json.loads((OUT/'latest_C_rerun_input_audit.json').read_text(encoding='utf-8'))
        jobs=[(stage,arm) for stage in (662301,664301,665301,661301) for arm in ('A','B','C')]
        state=dict(status='preparing',pid=os.getpid(),package=package,order=jobs,completed=[],librarySha256=audit['sha256'],zeroReferenceControl=[661301])
        if previous:
            assert previous['package']==package and previous['librarySha256']==audit['sha256']
            state['completed']=previous['completed']
            state['resumeCount']=previous.get('resumeCount',0)+1
        save(state)
        try:
            for stage,arm in jobs:
                if any(j['stage']==stage and j['arm']==arm for j in state['completed']):continue
                state.update(stage=stage,arm=arm,status='waiting_for_other_processes');save(state)
                while True:
                    blockers=others()
                    if not blockers: break
                    state['blockingPids']=blockers;save(state);time.sleep(30)
                state.pop('blockingPids',None)
                pointer=json.loads((REPO/'Analysis/Data/Latest/database_manifest.json').read_text(encoding='utf-8'))
                assert pointer==audit['publishedPointer'],'Published version changed; re-audit required'
                manifest_path=REPO/'Analysis/Data/Latest'/pointer['publishedManifest']
                assert hashlib.sha256(manifest_path.read_bytes()).hexdigest()==pointer['manifestSha256']
                manifest=json.loads(manifest_path.read_text(encoding='utf-8'))
                for name,digest in manifest['files'].items():assert hashlib.sha256((manifest_path.parent/name).read_bytes()).hexdigest()==digest
                assert hashlib.sha256(Path(audit['source']).read_bytes()).hexdigest()==audit['sha256']
                state.update(status='running',stage=stage,arm=arm);save(state)
                with (OUT/f'abc15000_finalonly_{stage}_{arm}_launch.log').open('x',encoding='utf-8') as log:
                    result=subprocess.run([sys.executable,'-X','utf8','-B',str(RUNNER),'--package',package,'--stage',str(stage),'--arm',arm,'--audit',str(OUT/'latest_C_rerun_input_audit.json')],
                                          cwd=REPO,stdout=log,stderr=subprocess.STDOUT)
                if result.returncode: raise RuntimeError(f'Stage {stage} failed with exit code {result.returncode}')
                latest=json.loads((OUT/f'curve15000_{stage}_{arm}_latest.json').read_text(encoding='utf-8'))
                if latest['status']!='complete':raise RuntimeError('Stage did not finish')
                state['completed'].append(dict(stage=stage,arm=arm,path=latest['path']));save(state)
            state.update(status='completed');save(state)
        except BaseException as exc:
            state.update(status='failed',error=str(exc));save(state);raise

if __name__=='__main__':main()
