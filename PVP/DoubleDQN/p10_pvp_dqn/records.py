import json
import shutil
import sys
import time
from datetime import datetime
from . import ROOT, RESULTS
from .adapter import write_json, source_hashes


class RunRecord:
    def __init__(self, purpose, config):
        self.started = time.monotonic()
        self.name = datetime.now().astimezone().strftime('%Y%m%d_%H%M%S_%f_') + purpose
        self.path = RESULTS / 'results/_local' / self.name
        for sub in ('config', 'raw', 'logs', 'analysis', 'checkpoints'):
            (self.path / sub).mkdir(parents=True, exist_ok=False)
        write_json(self.path / 'config/requested_config.json', config.to_dict())
        write_json(self.path / 'config/command.json', {'argv': sys.argv, 'purpose': purpose})
        sources = source_hashes()
        write_json(self.path / 'config/source_hashes.json', sources)
        for relative in sources:
            dest = self.path / 'config/source' / relative
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(ROOT / relative, dest)
        self.log('准备中', {'purpose': purpose, 'parameters': config.to_dict(), 'argv': sys.argv})

    def log(self, status, details):
        stamp = datetime.now().astimezone().isoformat()
        with (RESULTS / '实验记录.md').open('a', encoding='utf-8') as f:
            f.write(f'\n## {self.name} — {status}\n\n- 时间：{stamp}\n'
                    f'- 数据：[本次运行](results/_local/{self.name}/)\n'
                    f'- 耗时：{time.monotonic() - self.started:.2f} 秒\n'
                    f'- 记录：{json.dumps(details, ensure_ascii=False)}\n')
        with (self.path / 'logs/lifecycle.jsonl').open('a', encoding='utf-8') as f:
            f.write(json.dumps(dict(time=stamp, status=status, details=details), ensure_ascii=False) + '\n')

    def finish(self, result):
        write_json(self.path / 'analysis/result.json', result)
        self.log(result['status'], result)

