"""Small run archives; source hashes plus only the actually used source trees."""
import hashlib
import json
import shutil
import sys
import time
from datetime import datetime
from pathlib import Path
from . import ROOT


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False), encoding='utf-8')


def source_hashes(feature):
    folders = [ROOT / 'Research/PVP/v2/Script/p10_pvp_v2',
               ROOT / 'Research/PVP/Script/model_common', Path(feature)]
    if Path(feature).name == 'double_dqn_v2':
        folders += [ROOT / 'Research/PVP/DoubleDQN/p10_pvp_dqn', ROOT / 'Research/PVP/Script/p10_pvp_rl']
    if Path(feature).resolve() == (ROOT / 'Research/PVP').resolve():
        folders += [ROOT / 'Research/PVP/Script' / name for name in ('ppo_attention','double_dqn_v2','lineup_search')]
        folders += [ROOT / 'Research/PVP/DoubleDQN/p10_pvp_dqn', ROOT / 'Research/PVP/Script/p10_pvp_rl']
    paths = {p for folder in folders for p in folder.glob('*.py')}
    return {str(p.relative_to(ROOT)).replace('\\', '/'): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(paths)}


class RunRecord:
    def __init__(self, feature, purpose, config):
        self.started = time.monotonic()
        from .output import output_root
        self.feature = output_root(feature)
        self.name = datetime.now().astimezone().strftime('%Y%m%d_%H%M%S_%f_') + purpose
        self.path = self.feature / 'results/_local' / self.name
        for name in ('config', 'raw', 'logs', 'analysis'):
            (self.path / name).mkdir(parents=True, exist_ok=False)
        write_json(self.path / 'config/requested.json', config)
        write_json(self.path / 'config/command.json', {'argv': sys.argv})
        hashes = source_hashes(feature)
        write_json(self.path / 'config/source_hashes.json', hashes)
        for relative in hashes:
            dest = self.path / 'config/source' / relative
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(ROOT / relative, dest)
        self.log('准备中', config)

    def log(self, status, details):
        event = dict(time=datetime.now().astimezone().isoformat(), status=status,
                     seconds=time.monotonic()-self.started, details=details)
        with (self.path / 'logs/lifecycle.jsonl').open('a', encoding='utf-8') as f:
            f.write(json.dumps(event, ensure_ascii=False) + '\n')
        with (self.feature / '实验记录.md').open('a', encoding='utf-8') as f:
            f.write(f'\n## {self.name} — {status}\n\n- 时间：{event["time"]}\n'
                    f'- 数据：[运行目录](results/_local/{self.name}/)\n'
                    f'- 详情：{json.dumps(details, ensure_ascii=False)}\n')

    def finish(self, result):
        write_json(self.path / 'analysis/result.json', result)
        self.log(result['status'], result)
