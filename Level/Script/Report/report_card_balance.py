"""Per-item preference tables and balance readout.

Three item levels, one measurement each:

  property   every `PropertyModify` effect of an offered card (663301 attribute stage)
  hero skill every `SEL4_*` / `SEL3_*` hero upgrade card, grouped by owner hero (662301)
  camp skill every `CSL_*` camp card (664301)

Preference is the within-decision centred logit `C` (softmax only sees
differences, so this is the availability-free part) plus the argmax share
("how often is it taken when offered"). `exp(C_a - C_b)` is the implied odds
ratio of taking a over b, which is the number a designer can argue with.

The balance section joins the measured skill-value library (203 cards, nine
metrics, BattleLab benchmarks) so "the model likes this card" can be compared
with "this card measured stronger".

Usage:
    python Script/Report/report_card_balance.py --root <dir> --out <dir>
"""
import argparse
import csv
import json
import math
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np

LIBRARY = Path("Analysis/Data/Latest/releases/20261205_133008_skill_gain_nine_rerun/skill_references.json")
KINDS = {"atk": "普攻/主动", "pasv": "被动", "fin": "终结", "unlock": "解锁", "base": "基础"}


def centred(row):
    legal = [i for i, ok in enumerate(row["mask"]) if ok]
    values = [row["logits"][i] for i in legal]
    mean = sum(values) / len(values)
    return legal, [v - mean for v in values]


def load(stage_dir):
    rows = []
    with (stage_dir / "decisions.ndjson").open(encoding="utf-8") as stream:
        for line in stream:
            rows.append(json.loads(line))
    return rows


def card_stats(rows):
    """Per card face: centred mean, argmax share, n, plus identity fields."""
    values = defaultdict(list)
    shares = defaultdict(list)
    identity = {}
    for row in rows:
        legal, centred_values = centred(row)
        winner = row["argmax"]
        for slot, index in enumerate(legal):
            card = row["cards"][index]
            face = card["face"]
            values[face].append(centred_values[slot])
            shares[face].append(1.0 if index == winner else 0.0)
            identity.setdefault(face, dict(raw=card.get("raw"), category=card.get("category"),
                                           rarity=card.get("rarity"), target=card.get("target"),
                                           effects=card.get("effects")))
    result = {}
    for face, series in values.items():
        array = np.asarray(series, float)
        result[face] = dict(face=face, n=len(array), C=float(array.mean()),
                            sd=float(array.std(ddof=1)) if len(array) > 1 else 0.0,
                            share=float(np.mean(shares[face])),
                            se=float(array.std(ddof=1) / math.sqrt(len(array))) if len(array) > 1 else 0.0,
                            **identity[face])
    return result


def property_table(stats):
    """Attribute each card's C to every PropertyModify property it carries.

    Cards carrying two properties appear in both rows, so the table answers "how
    does the model value this property" rather than "how does it value this exact
    two-property combination". A single-property-only view is reported next to it.
    """
    rows = defaultdict(lambda: dict(n=0, cards=0, Csum=0.0, sharesum=0.0, single_n=0,
                                    single_Csum=0.0, single_sharesum=0.0))
    for item in stats.values():
        properties = [effect for effect in item["effects"] or []
                      if effect.get("kind") == "PropertyModify" and effect.get("property")]
        if not properties:
            continue
        seen = set()
        for effect in properties:
            property_name = effect["property"]
            if property_name in seen:
                continue
            seen.add(property_name)
            row = rows[property_name]
            row["n"] += item["n"]
            row["cards"] += 1
            row["Csum"] += item["C"] * item["n"]
            row["sharesum"] += item["share"] * item["n"]
            if len(seen) == 1 and len(properties) == 1:
                row["single_n"] += item["n"]
                row["single_Csum"] += item["C"] * item["n"]
                row["single_sharesum"] += item["share"] * item["n"]
    table = []
    for property_name, row in rows.items():
        table.append(dict(property=property_name, offers=row["n"], cards=row["cards"],
                          C=round(row["Csum"] / row["n"], 4),
                          share=round(row["sharesum"] / row["n"], 4),
                          singleOffers=row["single_n"],
                          singleC=round(row["single_Csum"] / row["single_n"], 4) if row["single_n"] else None,
                          singleShare=round(row["single_sharesum"] / row["single_n"], 4) if row["single_n"] else None))
    table.sort(key=lambda r: -r["C"])
    return table


def card_table(stats, minimum=100):
    table = [dict(card=item["raw"] or item["face"], face=item["face"], category=item["category"],
                  rarity=item["rarity"], target=item["target"], offers=item["n"],
                  C=round(item["C"], 4), se=round(item["se"], 4),
                  share=round(item["share"], 4)) for item in stats.values() if item["n"] >= minimum]
    table.sort(key=lambda r: -r["C"])
    return table


def load_library():
    if not LIBRARY.is_file():
        return {}
    library = json.loads(LIBRARY.read_text(encoding="utf-8"))
    result = {}
    for record in library["records"]:
        ratios = record.get("gainRatios") or {}

        def pick(scope, metric):
            value = (ratios.get(scope) or {}).get(metric) or {}
            return value.get("absolute") if value.get("absoluteN") == record.get("pairedN") else None
        self_dps = pick("self", "totalDps")
        team_dps = pick("team", "totalDps")
        best = max([v for v in (self_dps, team_dps) if v is not None], default=None)
        result.setdefault(record["card"], dict(card=record["card"], owner=record["ownerKind"],
                                               subject=(record.get("subject") or {}).get("unitId"),
                                               selfDps=self_dps, teamDps=team_dps, dps=best,
                                               dpsHeal=pick("team", "nominalHeal"),
                                               armor=pick("team", "nominalArmor")))
    return result


def rank(values):
    order = sorted(range(len(values)), key=lambda i: values[i])
    ranks = [0.0] * len(values)
    index = 0
    while index < len(order):
        stop = index
        while stop + 1 < len(order) and values[order[stop + 1]] == values[order[index]]:
            stop += 1
        average = (index + stop) / 2 + 1
        for position in range(index, stop + 1):
            ranks[order[position]] = average
        index = stop + 1
    return ranks


def spearman(a, b):
    if len(a) < 3:
        return None
    ra, rb = np.asarray(rank(list(a)), float), np.asarray(rank(list(b)), float)
    if ra.std() == 0 or rb.std() == 0:
        return None
    return float(np.corrcoef(ra, rb)[0, 1])


def balance(table, library, label):
    """Spread, dead options, rarity monotonicity and agreement with measured gain."""
    table = sorted(table, key=lambda r: -r["C"])
    offers = sum(r["offers"] for r in table)
    dead = [r for r in table if r["share"] == 0.0]
    dead_offers = sum(r["offers"] for r in dead)
    joined = [(r, library[r["card"]]) for r in table
              if r["card"] in library and library[r["card"]]["dps"] is not None]
    result = dict(label=label, cards=len(table), offers=offers,
                  best=table[0]["card"] if table else None, bestC=table[0]["C"] if table else None,
                  worst=table[-1]["card"] if table else None, worstC=table[-1]["C"] if table else None,
                  spread=round(table[0]["C"] - table[-1]["C"], 3) if table else None,
                  oddsRatio=round(math.exp(table[0]["C"] - table[-1]["C"]), 2) if table else None,
                  deadCards=len(dead), deadOffers=dead_offers,
                  deadShare=round(dead_offers / offers, 4) if offers else None,
                  raritySpearman=spearman([r["C"] for r in table if r["rarity"]],
                                          [r["rarity"] for r in table if r["rarity"]]),
                  measuredCards=len(joined),
                  measuredSpearman=spearman([r["C"] for r, _ in joined],
                                            [l["dps"] for _, l in joined]))
    return result, joined, dead


def write(path, rows, columns):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns)
        writer.writeheader()
        for row in rows:
            writer.writerow({key: row.get(key) for key in columns})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    library = load_library()
    args.out.mkdir(parents=True, exist_ok=True)
    summary = {}

    # --- 663301: attributes ---------------------------------------------------
    stats = card_stats(load(args.root / "663301"))
    properties = property_table(stats)
    write(args.out / "properties.csv", properties,
          ["property", "offers", "cards", "C", "share", "singleOffers", "singleC", "singleShare"])
    cards = card_table(stats, minimum=100)
    write(args.out / "cards_663301.csv", cards,
          ["card", "face", "category", "rarity", "target", "offers", "C", "se", "share"])
    summary["663301"] = dict(
        properties=properties,
        single=[r for r in properties if r["singleOffers"] >= 200],
        balance=balance([dict(card=r["face"], offers=r["n"], C=r["C"], share=r["share"],
                              rarity=r["rarity"]) for r in stats.values() if r["n"] >= 100],
                        {}, "663301")[0])

    # --- 662301: hero skills --------------------------------------------------
    stats = card_stats(load(args.root / "662301"))
    cards = card_table(stats, minimum=100)
    write(args.out / "cards_662301.csv", cards,
          ["card", "face", "category", "rarity", "target", "offers", "C", "se", "share"])
    hero = defaultdict(lambda: dict(offers=0, Csum=0.0, sharesum=0.0, cards=0))
    for item in stats.values():
        if not item["raw"] or not str(item["raw"]).startswith("SEL"):
            continue
        parts = str(item["raw"]).split("_")
        codename = parts[1] if len(parts) > 1 else "?"
        row = hero[(codename, item["target"])]
        row["offers"] += item["n"]
        row["Csum"] += item["C"] * item["n"]
        row["sharesum"] += item["share"] * item["n"]
        row["cards"] += 1
    heroes = [dict(codename=k[0], target=k[1], cards=v["cards"], offers=v["offers"],
                   C=round(v["Csum"] / v["offers"], 4),
                   share=round(v["sharesum"] / v["offers"], 4)) for k, v in hero.items()]
    heroes.sort(key=lambda r: -r["C"])
    write(args.out / "heroes_662301.csv", heroes, ["codename", "target", "cards", "offers", "C", "share"])
    summary["662301"] = dict(
        cards=cards, heroes=heroes,
        balance=balance(cards, library, "662301")[0],
        measured=balance(cards, library, "662301")[1])

    # --- 664301: camp skills --------------------------------------------------
    stats = card_stats(load(args.root / "664301"))
    cards = card_table(stats, minimum=50)
    write(args.out / "cards_664301.csv", cards,
          ["card", "face", "category", "rarity", "target", "offers", "C", "se", "share"])
    block, measured, dead = balance(cards, library, "664301")
    summary["664301"] = dict(cards=cards, balance=block, measured=measured, dead=dead)

    # --- Combo team properties (context for cross-stage drift) ----------------
    stats = card_stats(load(args.root / "665301"))
    cards = card_table(stats, minimum=100)
    write(args.out / "cards_665301.csv", cards,
          ["card", "face", "category", "rarity", "target", "offers", "C", "se", "share"])
    summary["665301"] = dict(balance=balance(cards, library, "665301")[0])

    (args.out / "balance.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: v["balance"] for k, v in summary.items()}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
