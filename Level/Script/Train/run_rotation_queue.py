"""Run a frozen, recorded S21 command queue after an existing experiment exits."""
import argparse
from datetime import datetime
import hashlib
import json
import msvcrt
import os
from pathlib import Path
import subprocess
import time


def now():
    return datetime.now().astimezone().isoformat()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--config', type=Path, required=True)
    args = parser.parse_args()
    config = json.loads(args.config.read_text(encoding='utf-8'))
    root = args.config.resolve().parents[1]
    record = Path(config['record'])
    state = dict(status='waiting', pid=os.getpid(), started=now(), completed=[])

    def save():
        state['updated'] = now()
        temp = root / 'status.tmp'
        temp.write_text(json.dumps(state, ensure_ascii=False, indent=2), encoding='utf-8')
        temp.replace(root / 'status.json')

    def note(message):
        with record.open('a', encoding='utf-8') as stream:
            stream.write(f"\n- {now()} [{root.name}] {message}\n")
        print(message, flush=True)

    def verify_sources():
        for filename, expected in config['sourceHashes'].items():
            if hashlib.sha256(Path(filename).read_bytes()).hexdigest() != expected:
                raise RuntimeError(f'Source changed after freeze: {filename}')

    child = None
    save()
    note('等待既有实验结束；本次尚未启动战斗。')
    try:
        with Path(config['lock']).open('a+b') as lock:
            lock.seek(0)
            lock.write(b'0')
            lock.flush()
            while True:
                try:
                    lock.seek(0)
                    msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
                    break
                except OSError:
                    time.sleep(15)
            for blocker in config['waitPids']:
                while True:
                    result = subprocess.run(['powershell', '-NoProfile', '-Command',
                        f'if (Get-Process -Id {int(blocker)} -ErrorAction SilentlyContinue) {{ exit 1 }}'],
                        capture_output=True)
                    if result.returncode == 0:
                        break
                    if result.returncode != 1:
                        raise RuntimeError('Cannot inspect blocking process')
                    time.sleep(15)
            for job in config['jobs']:
                verify_sources()
                state.update(status='running', stage=job['stage'], actualStart=now())
                save()
                note(f"运行中：{job['stage']}，10000 步，每 2000 步评估 500 局。")
                with (root / 'logs' / f"{job['stage']}.log").open('x', encoding='utf-8') as log:
                    child = subprocess.Popen(job['command'], cwd=config['repo'], stdout=log,
                                             stderr=subprocess.STDOUT)
                    state['childPid'] = child.pid
                    save()
                    seen = None
                    progress = Path(job['output']) / '73403/C3/progress.json'
                    while child.poll() is None:
                        if progress.exists():
                            try:
                                row = json.loads(progress.read_text(encoding='utf-8'))
                            except json.JSONDecodeError:
                                time.sleep(1)
                                continue
                            if row['step'] != seen:
                                seen = row['step']
                                state['progress'] = row
                                save()
                                note(f"{job['stage']} step={seen}: {row['select']}")
                        time.sleep(10)
                    if child.returncode:
                        raise RuntimeError(f"Stage {job['stage']} failed, exit={child.returncode}; see logs")
                result = json.loads((Path(job['output']) / '73403/C3/result.json').read_text(encoding='utf-8'))
                state['completed'].append(dict(stage=job['stage'], result=result))
                state.pop('progress', None)
                save()
                note(f"{job['stage']} 完成：{result['report']}；选中 step={result['selectedStep']}。")
            state.update(status='completed', ended=now())
            save()
            note('两关完成；实际结果见各关 result.json，周期评估见 select_*.json。')
    except BaseException as exc:
        if child is not None and child.poll() is None:
            child.terminate()
            child.wait()
        state.update(status='failed', ended=now(), error=str(exc))
        save()
        note(f'失败：{exc}；保留原始数据，不自动重跑报告池。')
        raise


if __name__ == '__main__':
    main()
