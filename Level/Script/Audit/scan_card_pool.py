"""Read-only audit: how many decisions, phases and distinct cards a stage's retained
protocol.ndjson actually contains.

This is a *feasibility* measurement for the card-score experiment, not a policy
result. It reads only `protocol.ndjson` lines of type "decision" and never starts a
battle, writes nothing but stdout.

Usage:
    python Script/Audit/scan_card_pool.py <run-dir> [max-protocol-files]

`<run-dir>` may be a single experiment directory or any ancestor; every
`protocol.ndjson` below it is scanned in sorted order.

Card identity has two levels, because one property card appears with many rolled
values:

* ``face``  : (category, actionKind, targetKind, targetType, directionType,
              rarity, targets, effect kinds/properties/operations/levels/references)
              -- value/duration dropped, i.e. "what the card does"
* ``roll``  : the same plus value/duration/parameters, i.e. one concrete instance

Both are reported. The score experiment works on ``face``; ``roll`` is what the
model literally sees, so a face-level analysis must average over the roll spread.
"""
import hashlib
import json
import sys
from collections import Counter
from pathlib import Path

IDENTITY = ("actionKind", "category", "targetKind", "directionType", "targetType", "rarity")
EFFECT_IDENTITY = ("kind", "slot", "timing", "condition", "scope", "property",
                   "operation", "level", "reference")


def digest(payload):
    raw = json.dumps(payload, sort_keys=True, ensure_ascii=False, allow_nan=False)
    return hashlib.sha256(raw.encode()).hexdigest()[:16]


def card_keys(card):
    """Return (face, roll) identity strings for one semantic candidate."""
    base = {key: card.get(key) for key in IDENTITY}
    face_effects = []
    roll_effects = []
    for effect in card.get("effects") or []:
        identity = tuple(effect.get(key) for key in EFFECT_IDENTITY)
        face_effects.append(identity)
        roll_effects.append(identity + (effect.get("value"), effect.get("duration"),
                                        tuple(sorted((effect.get("parameters") or {}).items()))))
    face = digest(dict(base, targets=sorted(card.get("targets") or []),
                       effects=sorted(face_effects, key=repr)))
    roll = digest(dict(base, targets=sorted(card.get("targets") or []),
                       effects=sorted(roll_effects, key=repr)))
    return face, roll


def main():
    root = Path(sys.argv[1])
    limit = int(sys.argv[2]) if len(sys.argv) > 2 else 200
    files = sorted(root.rglob("protocol.ndjson"))[:limit]
    phases, waves, categories = Counter(), Counter(), Counter()
    faces, rolls, faces_by_phase = Counter(), Counter(), {}
    tercile_by_phase = {}
    decisions = episodes = 0
    per_episode = []
    total_waves = Counter()
    for path in files:
        count = 0
        with path.open(encoding="utf-8") as stream:
            for line in stream:
                if '"type":"decision"' not in line:
                    continue
                try:
                    message = json.loads(line)
                except ValueError:
                    continue
                data = message.get("data") or {}
                semantic = data.get("semantic") or {}
                progress = data.get("progress") or {}
                phase = semantic.get("eventPhase")
                wave = progress.get("waveIndex")
                total = progress.get("totalWaves")
                count += 1
                decisions += 1
                phases[phase] += 1
                waves[wave] += 1
                total_waves[total] += 1
                bucket = tercile_by_phase.setdefault(phase, Counter())
                if wave is not None and total:
                    bucket[min(2, int(3 * wave / total))] += 1
                seen_faces = faces_by_phase.setdefault(phase, set())
                for card in semantic.get("candidates") or []:
                    categories[card.get("category")] += 1
                    face, roll = card_keys(card)
                    faces[face] += 1
                    rolls[roll] += 1
                    seen_faces.add(face)
        if count:
            episodes += 1
            per_episode.append(count)
    print(f"protocol files scanned : {len(files)}")
    print(f"episodes with decisions: {episodes}")
    print(f"total decisions        : {decisions}")
    if per_episode:
        print("decisions/episode      : min %d max %d mean %.2f" %
              (min(per_episode), max(per_episode), sum(per_episode) / len(per_episode)))
    print(f"phases                 : {dict(phases)}")
    print(f"totalWaves values      : {dict(total_waves)}")
    print(f"distinct waveIndex     : {len(waves)} (range {min(waves)}..{max(waves)})")
    print(f"candidate categories   : {dict(categories)}")
    print(f"distinct card faces    : {len(faces)}")
    print(f"distinct card rolls    : {len(rolls)}")
    print(f"faces per phase        : { {k: len(v) for k, v in faces_by_phase.items()} }")
    print(f"tercile(wave/total)    : { {k: dict(sorted(v.items())) for k, v in tercile_by_phase.items()} }")
    print(f"top10 rolls            : {rolls.most_common(10)}")


if __name__ == "__main__":
    main()
