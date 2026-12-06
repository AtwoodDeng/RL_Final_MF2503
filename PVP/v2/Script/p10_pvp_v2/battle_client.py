import json
import queue
import subprocess
import threading
from pathlib import Path
from .config import REPO,resolve
from .schemas import BattleExecutionError

class BattleLabProcess:
    def __init__(self,runtime,log_path):
        self.runtime=runtime; self.log_path=Path(log_path); self.proc=None; self.read_thread=None; self.responses=None
    def start(self):
        self.log_path.parent.mkdir(parents=True,exist_ok=True)
        self.log=self.log_path.open('a',encoding='utf-8')
        self.proc=subprocess.Popen(['dotnet',str(resolve(self.runtime.harness)),'--batch-stdin',
                                    '--datatable-dir',self.runtime.snapshot],cwd=REPO,stdin=subprocess.PIPE,
                                   stdout=subprocess.PIPE,stderr=self.log,text=True,encoding='utf-8',errors='replace',bufsize=1,
                                   creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        self.responses=queue.Queue(); proc=self.proc; responses=self.responses
        def pump():
            try:
                for line in proc.stdout: responses.put(line)
            finally: responses.put(None)
        self.read_thread=threading.Thread(target=pump,daemon=True); self.read_thread.start()
    def request(self,config,timeout_s):
        if self.proc is None: self.start()
        try:
            self.proc.stdin.write(json.dumps({'config':config})+'\n'); self.proc.stdin.flush()
            line=self.responses.get(timeout=max(.01,timeout_s))
            if line is None: raise BattleExecutionError('Harness EOF')
            data=json.loads(line)
            if not isinstance(data,dict): raise ValueError('Expected response object')
            return data
        except (OSError,ValueError,queue.Empty) as ex:
            raise BattleExecutionError(f'BattleLab request failed: {ex}') from ex
    def restart(self): self.close(); self.start()
    def close(self):
        if self.proc is None: return
        try:
            self.proc.stdin.close()
            try: self.proc.wait(timeout=1)
            except subprocess.TimeoutExpired: self.proc.kill(); self.proc.wait(timeout=2)
        finally:
            if self.read_thread: self.read_thread.join(timeout=1)
            self.proc.stdout.close(); self.log.close(); self.proc=None
