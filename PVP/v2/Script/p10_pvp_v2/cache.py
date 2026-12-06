import sqlite3
import json
from pathlib import Path
from .schemas import BattleResult

class BattleCache:
    def __init__(self,path):
        Path(path).parent.mkdir(parents=True,exist_ok=True)
        self.db=sqlite3.connect(path,timeout=15)
        self.db.execute('PRAGMA journal_mode=WAL')
        self.db.execute('CREATE TABLE IF NOT EXISTS battles (key TEXT PRIMARY KEY, config TEXT NOT NULL, result TEXT NOT NULL)')
        self.db.commit()
    def get(self,key):
        row=self.db.execute('SELECT result FROM battles WHERE key=?',(key,)).fetchone()
        return None if row is None else BattleResult(json.loads(row[0]),True,key)
    def put_success(self,key,config,result):
        if not result.valid: raise ValueError('Cannot cache invalid battle')
        with self.db:
            self.db.execute('INSERT OR IGNORE INTO battles VALUES (?,?,?)',(key,json.dumps(config),json.dumps(result.raw)))
    def close(self): self.db.close()
