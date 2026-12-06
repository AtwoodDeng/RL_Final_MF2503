from datetime import datetime
from pathlib import Path
import time
import uuid
import shutil
import os
from .config import OUT, REPO, write_json, file_hash

def now():
    return datetime.now().astimezone().isoformat(timespec="seconds")

class Experiment:
    """Register before launch; immutable raw directories, append-only status history."""
    def __init__(self, purpose, parameters):
        self.id = datetime.now().strftime("%Y%m%d_%H%M%S") + "_" + purpose + "_" + uuid.uuid4().hex[:6]
        self.path = OUT / "results/_local" / self.id
        for folder in ("raw", "logs", "config", "analysis"):
            (self.path / folder).mkdir(parents=True, exist_ok=False)
        self.start = time.monotonic()
        self.record = OUT / "实验记录.md"
        self.parameters = parameters
        sources = []
        for folder, dirs, files in os.walk(REPO / "Research/Level/Script"):
            dirs[:] = [d for d in dirs if d not in ('obj','bin','__pycache__','.pytest_cache')
                       and not d.startswith(('pytest-', 'pytest_'))]
            sources.extend(Path(folder)/name for name in files
                           if Path(name).suffix in ('.py','.cs','.csproj','.json','.ps1'))
        sources += [REPO / "Tools/BattleLab/P10Battle.Harness" / name for name in ("HarnessBattle.cs", "Program.cs", "P10Battle.Harness.csproj")]
        sources += [REPO / "Tools/BattleLab/tests/AdventureResponder" / name for name in ("Program.cs", "AdventureResponder.csproj")]
        parameters["sourceSha256"] = {str(path.relative_to(REPO)):file_hash(path) for path in sources}
        for path in sources:
            destination = self.path / "config/source" / path.relative_to(REPO)
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, destination)
        write_json(self.path / "config/parameters.json", parameters)
        self.append(f"\n## {self.id}\n\n- 状态：准备中\n- 时间：{now()}\n- 目的：{purpose}（真实 Core 离线实验，非在线模型调用）\n- 数据：[运行目录](results/_local/{self.id}/)\n- 实际参数：[parameters.json](results/_local/{self.id}/config/parameters.json)\n")
    def append(self, text):
        with self.record.open("a", encoding="utf-8") as stream:
            stream.write(text)
    def __enter__(self):
        self.append(f"- {now()}：运行中\n")
        return self
    def __exit__(self, kind, value, traceback):
        status = "失败" if kind else "完成"
        self.append(f"- {now()}：{status}；耗时 {time.monotonic()-self.start:.2f}s；{str(value) if value else '结果见 analysis/result.json'}\n")
        if kind:
            write_json(self.path / "analysis/error.json", {"type": kind.__name__, "message": str(value)})
        report_dir = REPO / "out/BattleLab/report"
        report_dir.mkdir(parents=True, exist_ok=True)
        report = report_dir / (datetime.now().strftime("%Y-%m-%d_%H%M_") + self.id + ".md")
        relative = self.path.relative_to(report_dir.parent).as_posix()
        report.write_text(f"# 关卡研究运行：{self.id}\n\n> 生成时间：{datetime.now():%Y-%m-%d %H:%M}\n\n"
                          f"- 状态：{status}\n- 总记录：[实验记录](../level_challenge/实验记录.md)\n"
                          f"- 参数：[parameters.json](../{relative}/config/parameters.json)\n"
                          f"- 原始数据：[raw](../{relative}/raw/)\n- 日志：[logs](../{relative}/logs/)\n"
                          f"- 结果：[{'error.json' if kind else 'result.json'}](../{relative}/analysis/{'error.json' if kind else 'result.json'})\n\n"
                          "本报告索引原始产物；模型效果仅以实际完成的独立评测为准。\n", encoding="utf-8")
        self.append(f"- 报告：[{report.name}](../report/{report.name})\n")
        return False
