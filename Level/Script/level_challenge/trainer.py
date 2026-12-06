"""Compatibility import for the shared training implementation in Train/trainer.py."""
from pathlib import Path as _EntryPath

__file__ = str(_EntryPath(__file__).resolve().parents[1] / "Train" / "trainer.py")
exec(compile(_EntryPath(__file__).read_text(encoding="utf-8"), __file__, "exec"))
