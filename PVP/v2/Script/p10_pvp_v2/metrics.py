import csv
import json
from pathlib import Path

class MetricsWriter:
    def __init__(self,root): self.root=Path(root); self.root.mkdir(parents=True,exist_ok=True)
    def _csv(self,name,row):
        path=self.root/name; exists=path.exists()
        with path.open('a',newline='',encoding='utf-8') as f:
            w=csv.DictWriter(f,fieldnames=list(row))
            if not exists: w.writeheader()
            w.writerow(row)
    def write_train(self,row): self._csv('train.csv',row)
    def write_evaluation(self,update,elapsed,result):
        for name,stats in result.summary.items():
            self._csv('eval.csv',dict(update=update,elapsed_seconds=elapsed,policy=name,valid=stats['valid'],
                                       win_rate=stats['win_rate'],complete=result.complete))
        with (self.root/'eval_cases.jsonl').open('a',encoding='utf-8') as f:
            for row in result.rows: f.write(json.dumps({'update':update,**row})+'\n')
    def write_error(self,detail):
        with (self.root/'errors.jsonl').open('a',encoding='utf-8') as f:f.write(json.dumps({'error':str(detail)})+'\n')
