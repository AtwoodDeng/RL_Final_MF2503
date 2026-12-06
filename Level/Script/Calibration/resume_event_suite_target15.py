"""Resume the recorded calibration with a bounded battle-process pool."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import os
os.environ['P10_CALIBRATION_WORKERS'] = '4'
os.environ['P10_CALIBRATION_STAGE_WORKERS'] = '2'
os.environ['DOTNET_PROCESSOR_COUNT'] = '1'
os.environ['OMP_NUM_THREADS'] = '1'
os.environ['MKL_NUM_THREADS'] = '1'
from pathlib import Path
import shutil
import traceback
import Calibration.calibrate_event_suite as c

if __name__ == '__main__':
    out = Path(c.read(c.SUITE / 'pending_target15.json')['path'])
    attempt = 1
    while (out / 'config' / f'resume_attempt{attempt}.json').exists():
        attempt += 1
    params = c.read(out / 'config/parameters.json')
    c.dump(out / 'config' / f'parameters_before_attempt{attempt}.json', params)
    params.update(workers=4, stageWorkers=2, dotnetProcessorCount=1)
    c.dump(out / 'config/parameters.json', params)
    c.dump(out / 'config' / f'resume_attempt{attempt}.json', dict(start=c.now(), pid=os.getpid(),
        workers=4, stageWorkers=2, dotnetProcessorCount=1,
        runnerSha256=c.migration.sha(Path(__file__)), calibrationSha256=c.migration.sha(Path(c.__file__))))
    shutil.copy2(c.__file__, out / 'config' / f'calibrate_attempt{attempt}.py')
    shutil.copy2(__file__, out / 'config' / f'resume_attempt{attempt}.py')
    c.note(out, f'续跑attempt{attempt}：前一进程已结束，保留已有逐局产物；按用户要求限制全局4个战斗进程、2关调度，每个.NET进程按1逻辑核配置（运行时辅助线程不属于战斗并发槽）。')
    try:
        c.run(out, params['stages'])
    except BaseException:
        c.note(out, f'attempt{attempt}失败；详情见logs，保留断点。')
        traceback.print_exc()
        raise
