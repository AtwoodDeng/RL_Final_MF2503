"""Read-only progress report from preserved calibration batches."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

from pathlib import Path
import Calibration.calibrate_event_suite as c

def status():
    out = Path(c.read(c.SUITE / 'pending_target15.json')['path'])
    params = c.read(out / 'config/parameters.json')
    stages = c.read(out / 'config/stages.json')
    lines = ['# 15%目标标定进度', '', f'更新时间：{c.now()}。并发上限：4个战斗进程、2关调度。', '',
             '每关20队，每批400局。用户范围10%–20%，优化目标13%–17%。仅独立验证通过且无超时/技术错误才标记达标；尚未代表已落表。', '',
             '|关卡|内容|最新批次|通过率|超时|状态|', '|---|---|---|---:|---:|---|']
    done = 0
    for stage in params['stages']:
        final = out / 'analysis' / f'{stage}_final.json'
        if final.exists() and c.read(final)['converged']:
            result = c.read(final)['result']; label = '独立验证达标'; done += 1
        else:
            results = sorted((out / 'raw' / str(stage)).glob('*/result.json'), key=lambda p:p.stat().st_mtime)
            result = c.read(results[-1]) if results else None
            label = '调参/复核中' if result else '等待批次完成'
        lines.append(f'|{stage}|{stages[str(stage)]["name"]}|{result["label"] if result else "—"}|'
                     f'{format(result["rate"], ".2%") if result else "—"}|{result["timeouts"] if result else "—"}|{label}|')
    lines += ['', f'独立验证达标：{done}/11。', '', '[实验记录](../../../../实验记录.md)', '']
    (out / 'analysis/progress.md').write_text('\n'.join(lines), encoding='utf-8')
    print('\n'.join(lines))

if __name__ == '__main__': status()
