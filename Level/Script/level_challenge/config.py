from pathlib import Path
import hashlib
import json

REPO = Path(__file__).resolve().parents[4]
OUT = REPO / "out/BattleLab/level_challenge"
HARNESS = REPO / "out/BattleLab/level_harness/P10Battle.Harness.dll"

def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))

def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False), encoding="utf-8")

def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=False).encode()).hexdigest()

def file_hash(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def runtime_hash(harness):
    harness = Path(harness)
    files = [harness, harness.with_name("P10Battle.Core.dll"), harness.with_name("P10Framework.dll"),
             harness.with_suffix(".runtimeconfig.json"), REPO / "Research/PVP/Script/requirements.lock.txt"]
    return digest({path.name:file_hash(path) for path in files})

def snapshot_path(path=None):
    if path:
        result = Path(path).resolve()
    else:
        library = REPO / "out/BattleLab/DataTables"
        result = (library / read_json(library / "current.json")["dir"]).resolve()
    if not (result / "manifest.json").is_file():
        raise ValueError("A frozen snapshot with manifest.json is required")
    return result

def artifact_path(path):
    result = Path(path).resolve()
    if not result.is_relative_to((REPO / "out/BattleLab").resolve()):
        raise ValueError("Artifacts must be under out/BattleLab")
    return result

def validate_config(config):
    if config.get("waveSourceMode") != "stage" or int(config.get("stageId", 0)) <= 0:
        raise ValueError("A real stage configuration is required")
    if config.get("isDuelMode") or config.get("waveCoefOverrides"):
        raise ValueError("Baseline preserves real monster coefficients and disables Duel")
    units = [u for u in config.get("playerUnits", []) if u.get("isEnabled", True)]
    if not 1 <= len(units) <= 6:
        raise ValueError("Expected 1..6 original roster members")
    slots = [(u["posRow"], u["posIndex"]) for u in units]
    if len(set(slots)) != len(slots):
        raise ValueError("Duplicate roster slot")
    if any(int(u.get("level", 1)) < 1 for u in units):
        raise ValueError("Hero levels must be positive")
    return config
