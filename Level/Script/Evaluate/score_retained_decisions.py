"""Offline card-preference readout from retained decision payloads.

No training, no simulation. For every retained `protocol.ndjson` decision message
this re-encodes the public snapshot with the run's own frozen schema/options,
runs the *saved checkpoint* forward once, and records the per-candidate logits
(the scorer the policy actually uses) next to the card identities.

Why logits and not "what was chosen": the recorded choice in an old protocol was
made by whatever policy existed at that step, not by the checkpoint we want to
inspect. `networks_minimal_events` computes
    logits_i = score(state, card_i) + ref_branch(skill_ref_i)
so a single forward pass over the saved candidates reproduces exactly the
decision rule of the checkpoint, with no simulation and no re-selection bias.

Terms:
  face  human-readable card identity (category + property/level or raw card key)
  roll  the full semantic instance hash (values included)
  p     wave index / total waves, the same helper the R3 reward uses

Output: <out>/decisions.ndjson, one row per decision.
"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import numpy as np
import torch

from level_challenge.config import REPO, read_json, write_json
from level_challenge.contracts import encoder_for
from level_challenge.progress_potential import wave_process

BATCH = 512


def digest(payload):
    raw = json.dumps(payload, sort_keys=True, ensure_ascii=False, allow_nan=False)
    return hashlib.sha256(raw.encode()).hexdigest()[:16]


SIGNS = {0: "", 1: "+"}


def main_effect(semantic):
    """The first PropertyModify row; used for the recorded property/operation fields."""
    for effect in semantic.get("effects") or []:
        if effect.get("kind") == "PropertyModify":
            return effect
    return None


def effect_signature(semantic):
    """Readable 'what this card does' string from its effect rows.

    Values and durations are deliberately excluded: they are rolled per offer and
    scale with rarity/level, so a face describes the effect, not the roll.
    """
    parts = []
    for effect in semantic.get("effects") or []:
        kind = effect.get("kind")
        if kind == "PropertyModify":
            sign = SIGNS.get(effect.get("operation"), "?")
            parts.append(f"{effect['property']}{sign}L{int(effect['level'])}")
        elif kind == "SkillTemplate":
            parts.append(f"Tmpl{int((effect.get('parameters') or {}).get('templateType', 0))}")
        elif kind == "TicketGain":
            parts.append("Ticket")
        elif kind == "SkillGrant":
            parts.append("Grant")
        else:
            parts.append(kind or "?")
    return "&".join(parts) or "none"


def face_of(category, raw, semantic):
    """Stable, human-readable card identity.

    Camp and hero upgrade cards carry a real config key (`CSL_Crit_Mark`,
    `SEL4_green_pasv_II_r1`), which is the card face. Combo direction cards carry
    `combo:<type>:<id>:<target>`, also stable. Generated cards
    (`AutoGenSkill_*`, `ComboAutoGen_*`) embed a per-generation instance id, so
    their identity is the effect signature plus rarity. Adventures publish no key
    at all and are identified purely by their effect signature.
    """
    generated = not raw or "AutoGen" in raw or raw.startswith("combo:")
    rarity = semantic.get("rarity")
    suffix = "" if rarity is None else f"|r{int(rarity)}"
    if not generated:
        return f"{category}|{raw}"
    return f"{category}|{effect_signature(semantic)}{suffix}"


def roll_of(semantic, audit):
    payload = {k: semantic.get(k) for k in ("actionKind", "category", "targetKind",
                                            "directionType", "targetType", "rarity")}
    effects = []
    for effect in semantic.get("effects") or []:
        effects.append(tuple(effect.get(k) for k in
                             ("kind", "slot", "timing", "condition", "scope", "property",
                              "operation", "level", "value", "duration", "reference")) +
                       (tuple(sorted((effect.get("parameters") or {}).items())),))
    return digest(dict(payload, targets=sorted(semantic.get("targets") or []),
                       effects=sorted(effects, key=repr), raw=audit.get("rawCardKey")))


def build_encoder(run, checkpoint_dir):
    options = read_json(run / "config/options.json")
    schema = read_json(run / "config/schema.json")
    reference = (options.get("skillDamageInput") or {}).get("reference")
    if reference:
        path = Path(reference)
        local = checkpoint_dir / "skill_references.json"
        if not path.is_file() and local.is_file():
            print(f"skill reference fallback -> {local}", flush=True)
            options["skillDamageInput"]["reference"] = str(local)
    encoder, snapshot, contract = encoder_for(options, schema)
    if snapshot != 4:
        raise SystemExit("this reader only supports V4 snapshots")
    return encoder, contract


def stacked(batch, policy):
    tensors = {}
    for key, value in batch[0].items():
        array = np.stack([row[key] for row in batch], axis=0)
        if array.dtype == np.int64:
            tensors[key] = torch.as_tensor(array, dtype=torch.long)
        else:
            tensors[key] = torch.as_tensor(array, dtype=torch.float32)
    return tensors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run", type=Path, required=True, help="experiment directory (has config/)")
    parser.add_argument("--arm", default="C", help="arm subdirectory holding checkpoints")
    parser.add_argument("--checkpoint", help="explicit checkpoint zip; default = highest step")
    parser.add_argument("--episodes", type=int, default=400,
                        help="use the LAST n training episodes (closest to the final policy)")
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--stage", type=int, required=True)
    args = parser.parse_args()

    run = args.run.resolve()
    arm_dir = run / args.arm
    checkpoint = (Path(args.checkpoint) if args.checkpoint else
                  sorted(arm_dir.rglob("checkpoint_*.zip"))[-1])
    encoder, contract = build_encoder(run, run / "config")

    from Train.train_reference_comparison import RecordedPPO
    model = RecordedPPO.load(str(checkpoint), device="cpu")
    model.policy.set_training_mode(False)
    model.policy.eval()
    network = model.policy.network

    protocols = sorted(arm_dir.rglob("protocol.ndjson"))
    protocols = protocols[-args.episodes:] if args.episodes else protocols
    args.out.mkdir(parents=True, exist_ok=True)
    stream = (args.out / "decisions.ndjson").open("w", encoding="utf-8")

    batch, pending, rows = [], [], 0
    skipped = {"encode_error": 0, "no_candidate": 0}

    def flush():
        nonlocal batch, pending, rows
        if not batch:
            return
        tensors = stacked(batch, model.policy)
        with torch.no_grad():
            logits, _ = network(tensors)
        logits = logits.cpu().numpy()
        for row, values in zip(pending, logits):
            mask = row["mask"]
            legal = [i for i, ok in enumerate(mask) if ok]
            if not legal:
                continue
            kept = [values[i] for i in legal]
            top = max(range(len(legal)), key=lambda k: kept[k])
            shifted = np.exp(np.array(kept) - max(kept))
            probs = shifted / shifted.sum()
            row["logits"] = [round(float(values[i]), 6) for i in range(len(mask))]
            row["legalLogits"] = [round(float(values[i]), 6) for i in legal]
            row["softmax"] = [None if not mask[i] else round(float(probs[legal.index(i)]), 6)
                              for i in range(len(mask))]
            row["argmax"] = legal[top]
            row["nLegal"] = len(legal)
            row["rank"] = [None if not mask[i] else
                           sorted(range(len(kept)), key=lambda k: -kept[k]).index(legal.index(i))
                           for i in range(len(mask))]
            stream.write(json.dumps(row, ensure_ascii=False, allow_nan=False) + "\n")
            rows += 1
        batch, pending = [], []

    for index, path in enumerate(protocols, 1):
        # The game's own record supplies the action that was actually applied at
        # that time; kept only as a diagnostic, never as the model's choice.
        chosen = {}
        record = path.with_name("decisions.ndjson")
        if record.is_file():
            with record.open(encoding="utf-8") as stream_in:
                for line in stream_in:
                    if not line.strip():
                        continue
                    item = json.loads(line)
                    chosen[item["decisionId"]] = item["record"].get("chosenSlot")
        with path.open(encoding="utf-8") as stream_in:
            for line in stream_in:
                if '"type":"decision"' not in line:
                    continue
                try:
                    message = json.loads(line)
                except ValueError:
                    continue
                data = message["data"]
                try:
                    obs = encoder.encode(data)
                except Exception:
                    skipped["encode_error"] += 1
                    continue
                semantic = data["semantic"]
                audit = data["candidates"]
                progress = data.get("progress") or {}
                p, visible = wave_process(progress)
                cards = []
                for i, card in enumerate(semantic.get("candidates") or []):
                    raw = (audit[i] or {}).get("rawCardKey")
                    effects = [dict(kind=e.get("kind"), slot=e.get("slot"),
                                    property=e.get("property"), operation=e.get("operation"),
                                    level=e.get("level"), value=e.get("value"),
                                    template=(e.get("parameters") or {}).get("templateType"),
                                    reference=(e.get("reference") or "")[:24])
                               for e in card.get("effects") or []]
                    cards.append(dict(face=face_of(card["category"], raw, card),
                                      roll=roll_of(card, audit[i] or {}),
                                      raw=raw,
                                      category=card["category"],
                                      actionKind=card["actionKind"],
                                      rarity=card.get("rarity"),
                                      target=(audit[i] or {}).get("target"),
                                      effects=effects,
                                      property=(main_effect(card) or {}).get("property"),
                                      operation=(main_effect(card) or {}).get("operation"),
                                      value=(main_effect(card) or {}).get("value")))
                if not cards:
                    skipped["no_candidate"] += 1
                    continue
                batch.append(obs)
                pending.append(dict(
                    stageId=args.stage, episode=path.parts[-3] if len(path.parts) > 3 else path.parent.name,
                    caseId=message.get("episodeId"), decisionId=message.get("decisionId"),
                    phase=semantic.get("eventPhase"), waveIndex=progress.get("waveIndex"),
                    totalWaves=progress.get("totalWaves"), p=None if p is None else round(p, 6),
                    roundIndex=semantic.get("roundIndex"),
                    mask=[bool(m) for m in data["mask"]], cards=cards,
                    recordedChoice=chosen.get(message.get("decisionId")),
                    resources={k: data.get("resources", {}).get(k) for k in
                               ("level", "lucky", "exp", "tickets", "refreshCount")}))
                if len(batch) >= BATCH:
                    flush()
        if index % 100 == 0:
            print(f"{index}/{len(protocols)} episodes, {rows} decisions", flush=True)
    flush()
    stream.close()
    write_json(args.out / "meta.json", dict(
        stage=args.stage, run=str(run), arm=args.arm, checkpoint=str(checkpoint),
        protocolFiles=len(protocols), decisions=rows, skipped=skipped,
        contract=contract, encoder=encoder.describe()))
    print(json.dumps(dict(decisions=rows, skipped=skipped), ensure_ascii=False))


if __name__ == "__main__":
    main()
