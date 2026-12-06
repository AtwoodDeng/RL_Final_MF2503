"""Run artifacts scoped to the Level off-policy output tree."""

from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import shutil
from uuid import uuid4

DEFAULT_OUTPUT_ROOT = (Path(__file__).resolve().parents[4] / 'out' / 'BattleLab'
                       / 'level_challenge' / 'offpolicy')
_DIRECTORIES = ('config', 'raw', 'logs', 'analysis', 'config/source', 'checkpoints', 'evaluations', 'report')
_SOURCE_SUFFIXES = {'.py', '.cs', '.csproj', '.json', '.ps1'}


def _component(name):
    name = str(name)
    path = Path(name)
    if (not name or name in ('.', '..') or len(path.parts) != 1
            or any(c in name for c in '/\\:') or path.is_absolute()):
        raise ValueError(f'Expected a single directory name, got {name!r}')
    return name


class RunRecorder:
    def __init__(self, root):
        self.root = Path(root).resolve()
        self.config = self.root / 'config'
        self.raw = self.root / 'raw'
        self.source = self.config / 'source'
        self.checkpoints = self.root / 'checkpoints'
        self.evaluations = self.root / 'evaluations'
        self.report = self.root / 'report'

    @classmethod
    def create(cls, run_name, output_root=DEFAULT_OUTPUT_ROOT):
        """Create a fresh run. A repeated name raises FileExistsError."""
        root = Path(output_root).resolve() / _component(run_name)
        root.mkdir(parents=True, exist_ok=False)
        for directory in _DIRECTORIES:
            (root / directory).mkdir()
        return cls(root)

    @classmethod
    def create_unique(cls, purpose):
        stamp = datetime.now().strftime('%Y%m%d_%H%M%S_%f')
        return cls.create(f'{stamp}_{_component(purpose)}_{uuid4().hex[:8]}')

    @classmethod
    def open(cls, path):
        """Open an existing run without creating any directories."""
        recorder = cls(path)
        for directory in _DIRECTORIES:
            if not recorder._path(directory).is_dir():
                raise ValueError(f'Invalid offpolicy run directory {path}: missing {directory}')
        return recorder

    def _path(self, relative):
        relative = Path(relative)
        if relative.anchor or '..' in relative.parts:
            raise ValueError(f'Expected a path relative to the run directory: {relative}')
        destination = (self.root / relative).resolve()
        if destination == self.root or not destination.is_relative_to(self.root):
            raise ValueError(f'Artifact path escapes the run directory: {relative}')
        return destination

    def write_json(self, relative, value):
        """Publish one JSON artifact with a same-directory atomic replace."""
        destination = self._path(relative)
        text = json.dumps(value, ensure_ascii=False, allow_nan=False, indent=2) + '\n'
        destination.parent.mkdir(parents=True, exist_ok=True)
        pending = destination.parent / f'.record-{uuid4().hex}.tmp'
        stream = pending.open('x', encoding='utf-8')
        try:
            with stream:
                stream.write(text)
            os.replace(pending, destination)
        finally:
            pending.unlink(missing_ok=True)
        return destination

    def append_jsonl(self, relative, row):
        """Append one row to a run log."""
        destination = self._path(relative)
        line = json.dumps(row, ensure_ascii=False, allow_nan=False, separators=(',', ':')) + '\n'
        destination.parent.mkdir(parents=True, exist_ok=True)
        with destination.open('a', encoding='utf-8') as stream:
            stream.write(line)
        return destination

    def archive_source(self, source_root):
        """Copy source files and return their SHA-256 hashes by archived path."""
        source_root = Path(source_root).resolve(strict=True)
        if not source_root.is_dir() or self.source.is_relative_to(source_root):
            raise ValueError('Source must be a directory outside the archive tree')
        hashes = {}
        for folder, dirs, files in os.walk(source_root):
            dirs[:] = sorted(d for d in dirs if not d.startswith(('.', 'pytest-', 'pytest_'))
                             and d not in ('bin', 'obj', '__pycache__')
                             and not (Path(folder) / d).is_symlink())
            for name in sorted(files):
                source = Path(folder) / name
                if source.is_symlink() or source.suffix.lower() not in _SOURCE_SUFFIXES:
                    continue
                relative = source.relative_to(source_root)
                destination = self._path(Path('config/source') / relative)
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, destination)
                hashes[relative.as_posix()] = hashlib.sha256(destination.read_bytes()).hexdigest()
        return hashes

    def new_evaluation(self, label='eval'):
        """Allocate an independent directory for an evaluation invocation."""
        label = _component(label)
        stamp = datetime.now().strftime('%Y%m%d_%H%M%S_%f')
        path = self._path(Path('evaluations') / f'{stamp}_{label}_{uuid4().hex[:8]}')
        path.mkdir()
        return path
