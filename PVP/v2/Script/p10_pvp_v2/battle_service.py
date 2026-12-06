import time
import json
from .schemas import BattleResult,BattleExecutionError,digest

class BattleService:
    def __init__(self,client,cache,manifest,deadline=float('inf')):
        self.client=client; self.cache=cache; self.manifest=manifest; self.deadline=deadline
        self.calls=0; self.hits=0; self.errors=0
    def simulate(self,request):
        config=request.config
        key=digest({'config':config,'manifest':self.manifest})
        cached=self.cache.get(key)
        if cached: self.hits+=1; return cached
        last=None
        for attempt in range(self.client.runtime.retries+1):
            remaining=self.deadline-time.monotonic()
            if remaining<=0: raise BattleExecutionError('Battle deadline exhausted')
            try:
                self.calls+=1
                raw=self.client.request(config,min(remaining,self.client.runtime.timeout_s))
                result=BattleResult(raw,False,key)
                if not result.valid: raise BattleExecutionError(json.dumps(raw))
                self.cache.put_success(key,config,result)
                return result
            except BattleExecutionError as ex:
                self.errors+=1; last=ex
                with self.client.log_path.with_suffix('.errors.jsonl').open('a',encoding='utf-8') as f:
                    f.write(json.dumps({'config':config,'attempt':attempt,'error':str(ex)})+'\n')
                self.client.close()
        raise BattleExecutionError(f'Battle failed after retries: {last}')
    def close(self): self.client.close(); self.cache.close()
