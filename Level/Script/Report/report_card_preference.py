"""Report card-level choice preference from `score_retained_decisions.py` output.

Answers one question only: do different card faces carry meaningfully different
selection weight for a given trained model?

Design notes that the numbers depend on:

* The scorer emits the checkpoint's own per-candidate logits. `softmax` only sees
  differences, so every statistic here uses within-decision centring
  `c_i = logit_i - mean(logit over legal candidates)`. Raw logits must never be
  averaged across decisions.
* Card availability is not uniform, so a raw "how often was it chosen" count is
  confounded. Both quantities are reported per face: the within-decision centred
  score (availability-free) and the argmax share (what the policy would do).
* The significance test permutes the card labels *inside each decision*. That
  keeps the within-decision dependence and the availability pattern intact and
  leaves only "is this card scored differently from its slot-mates" as the
  tested signal.
* Reliability is measured by split-half: rank faces by mean centred score using
  even-indexed episodes and odd-indexed episodes separately, then correlate.
  A preference that is real reproduces across halves; noise does not.

Usage:
    python Script/Report/report_card_preference.py --root <dir with stage subdirs> [--permutations 200]
"""
import argparse
import csv
import json
import math
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np


def read_stage(directory):
    rows = []
    with (directory / "decisions.ndjson").open(encoding="utf-8") as stream:
        for line in stream:
            rows.append(json.loads(line))
    return rows


def centred(row):
    legal = [i for i, ok in enumerate(row["mask"]) if ok]
    values = [row["logits"][i] for i in legal]
    mean = sum(values) / len(values)
    return legal, [v - mean for v in values]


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


def pearson(a, b):
    a, b = np.asarray(a, float), np.asarray(b, float)
    if a.std() == 0 or b.std() == 0:
        return float("nan")
    return float(np.corrcoef(a, b)[0, 1])


def spearman(a, b):
    return pearson(rank(list(a)), rank(list(b)))


def kendall(a, b):
    """Tau-b over paired samples; ties are handled, order is not assumed."""
    n = len(a)
    concordant = discordant = tie_a = tie_b = 0
    for i in range(n):
        for j in range(i + 1, n):
            da, db = a[i] - a[j], b[i] - b[j]
            if da == 0 and db == 0:
                tie_a += 1
                tie_b += 1
            elif da == 0:
                tie_a += 1
            elif db == 0:
                tie_b += 1
            elif da * db > 0:
                concordant += 1
            else:
                discordant += 1
    denominator = math.sqrt((concordant + discordant + tie_a) * (concordant + discordant + tie_b))
    return (concordant - discordant) / denominator if denominator else float("nan")


def splits(rows):
    """Episode keyed halves; the episode id is stable inside a run."""
    halves = {"a": [], "b": []}
    seen = {}
    for row in rows:
        key = row.get("caseId") or row.get("episode")
        if key not in seen:
            seen[key] = len(seen) % 2
        halves["a" if seen[key] == 0 else "b"].append(row)
    return halves


def face_stats(rows):
    values = defaultdict(list)
    shares = defaultdict(list)
    categories = defaultdict(Counter)
    for row in rows:
        legal, centred_values = centred(row)
        argmax = row["argmax"]
        for slot, index in enumerate(legal):
            face = row["cards"][index]["face"]
            values[face].append(centred_values[slot])
            shares[face].append(1.0 if index == argmax else 0.0)
            categories[face][row["cards"][index]["category"]] += 1
    stats = {}
    for face, series in values.items():
        array = np.asarray(series, float)
        stats[face] = dict(n=len(array), mean=float(array.mean()), sd=float(array.std(ddof=1))
                           if len(array) > 1 else 0.0,
                           se=float(array.std(ddof=1) / math.sqrt(len(array))) if len(array) > 1 else 0.0,
                           share=float(np.mean(shares[face])),
                           category=categories[face].most_common(1)[0][0])
    return stats


def between_face_ss(rows, labels=None):
    """SS_between of the centred score grouped by card face.

    `labels` optionally overrides the face of every (decision, slot) pair, which is
    how the permutation null is produced.
    """
    groups = defaultdict(list)
    position = 0
    for row in rows:
        legal, centred_values = centred(row)
        for slot, index in enumerate(legal):
            face = row["cards"][index]["face"] if labels is None else labels[position]
            groups[face].append(centred_values[slot])
            position += 1
    total = sum(len(v) for v in groups.values())
    grand = sum(sum(v) for v in groups.values()) / total
    statistic = 0.0
    for series in groups.values():
        mean = sum(series) / len(series)
        statistic += len(series) * (mean - grand) ** 2
    return statistic, groups


def icc(rows):
    """Share of total logit variance explained by card identity.

    Var(logit) = Var(face means) + E[within-face variance]. Under state-blind
    scoring the within part vanishes; under state-dominated scoring the between
    part does.
    """
    groups = defaultdict(list)
    for row in rows:
        legal, centred_values = centred(row)
        for slot, index in enumerate(legal):
            groups[row["cards"][index]["face"]].append(centred_values[slot])
    all_values = np.concatenate([np.asarray(v, float) for v in groups.values()])
    grand = all_values.mean()
    between = sum(len(v) * (np.mean(v) - grand) ** 2 for v in groups.values()) / len(all_values)
    within = sum((len(v) - 1) * np.var(v, ddof=1) for v in groups.values() if len(v) > 1) / len(all_values)
    return float(between), float(within), float(between / (between + within)) if between + within else float("nan")


def category_contrast(rows):
    """Within-decision preference between card categories, only where they co-occur."""
    pairs = defaultdict(list)
    for row in rows:
        legal, centred_values = centred(row)
        by_category = defaultdict(list)
        for slot, index in enumerate(legal):
            by_category[row["cards"][index]["category"]].append(centred_values[slot])
        # Only decisions that offer at least two distinct categories can inform
        # a within-decision category contrast.
        keys = sorted(by_category)
        for i in range(len(keys)):
            for j in range(i + 1, len(keys)):
                pairs[(keys[i], keys[j])].append(
                    float(np.mean(by_category[keys[i]]) - np.mean(by_category[keys[j]])))
    return dict(sorted(pairs.items(), key=lambda kv: -len(kv[1])))


def terciles(rows):
    """Phase cut using the same p the reward uses; None when not published."""
    buckets = defaultdict(list)
    for row in rows:
        p = row.get("p")
        if p is None:
            continue
        key = "early" if p < 1 / 3 else ("mid" if p < 2 / 3 else "late")
        legal, centred_values = centred(row)
        for slot, index in enumerate(legal):
            buckets[(row["cards"][index]["face"], key)].append(centred_values[slot])
    per_face = defaultdict(dict)
    for (face, key), series in buckets.items():
        per_face[face][key] = (len(series), float(np.mean(series)))
    return per_face


def bootstrap_mean_ci(series, rounds=2000, seed=17):
    array = np.asarray(series, float)
    if len(array) < 3:
        return None, None
    rng = np.random.default_rng(seed)
    means = [array[rng.integers(0, len(array), len(array))].mean() for _ in range(rounds)]
    return float(np.percentile(means, 2.5)), float(np.percentile(means, 97.5))


def analyse(directory, permutations):
    rows = read_stage(directory)
    faces = face_stats(rows)
    observed, _ = between_face_ss(rows)
    rng = np.random.default_rng(20261206)
    labels = []
    for row in rows:
        legal = [i for i, ok in enumerate(row["mask"]) if ok]
        labels.extend(row["cards"][index]["face"] for index in legal)
    labels = np.asarray(labels)
    null = []
    for _ in range(permutations):
        shuffled = labels.copy()
        # Permute inside each decision, never across decisions.
        position = 0
        for row in rows:
            legal = [i for i, ok in enumerate(row["mask"]) if ok]
            span = len(legal)
            block = shuffled[position:position + span]
            rng.shuffle(block)
            shuffled[position:position + span] = block
            position += span
        statistic, _ = between_face_ss(rows, labels=shuffled)
        null.append(statistic)
    null = np.asarray(null)
    p_value = float((1 + (null >= observed).sum()) / (1 + len(null)))

    halves = splits(rows)
    left, right = face_stats(halves["a"]), face_stats(halves["b"])
    common = sorted(set(left) & set(right), key=lambda f: -min(left[f]["n"], right[f]["n"]))
    common = [f for f in common if left[f]["n"] >= 5 and right[f]["n"] >= 5]
    split_half = spearman([left[f]["mean"] for f in common], [right[f]["mean"] for f in common]) if len(common) > 2 else float("nan")
    minimum = min(left[f]["n"] for f in common) if common else 0
    minimum = min(minimum, min(right[f]["n"] for f in common)) if common else 0

    between, within, ratio = icc(rows)
    spreads = []
    for row in rows:
        legal = [i for i, ok in enumerate(row["mask"]) if ok]
        if len(legal) >= 2:
            values = [row["logits"][i] for i in legal]
            spreads.append(max(values) - min(values))
    shares = [v["share"] for v in faces.values()]
    chosen = Counter()
    for row in rows:
        chosen[row["cards"][row["argmax"]]["face"]] += 1
    top = chosen.most_common(10)
    return dict(
        directory=str(directory), decisions=len(rows), faces=len(faces),
        offerings=sum(v["n"] for v in faces.values()),
        players=len({row.get("caseId") for row in rows}),
        betweenFaceSS=observed, permutationP=p_value, permutationNullMedian=float(np.median(null)),
        icc=ratio, betweenVariance=between, withinVariance=within,
        splitHalfSpearman=split_half, splitHalfFaces=len(common), splitHalfMinN=minimum,
        medianSpread=float(np.median(spreads)) if spreads else None,
        meanSpread=float(np.mean(spreads)) if spreads else None,
        meanShare=float(np.mean(shares)) if shares else None,
        faceMeanSd=float(np.std([v["mean"] for v in faces.values()])),
        faceMeanRange=[float(min(v["mean"] for v in faces.values())),
                       float(max(v["mean"] for v in faces.values()))],
        topArgmax=[(face, count, round(count / len(rows), 4)) for face, count in top],
        faces_stats=faces, rows=rows)


def write_csv(path, rows, columns):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns)
        writer.writeheader()
        for row in rows:
            writer.writerow({key: row.get(key) for key in columns})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--permutations", type=int, default=200)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()

    reports, lines = {}, []
    lines.append("# 卡面选择权重核查\n")
    lines.append("> 全部数字来自已训练 checkpoint 的一次前向读取；不做训练、不启动战斗。")
    lines.append("> `centred` = 决策内中心化 logit（softmax 只依赖差），因此可跨决策平均；`share` = argmax 命中率。\n")
    for directory in sorted(p for p in args.root.iterdir() if (p / "decisions.ndjson").is_file()):
        stage = directory.name
        report = analyse(directory, args.permutations)
        reports[stage] = report
        faces = report.pop("faces_stats")
        rows = report.pop("rows")
        print(json.dumps({k: v for k, v in report.items() if k not in ("topArgmax",)}, ensure_ascii=False))
        (args.out / stage).mkdir(parents=True, exist_ok=True)
        table = []
        for face, values in faces.items():
            table.append(dict(stage=stage, face=face, category=values["category"], n=values["n"],
                              centredMean=round(values["mean"], 5), sd=round(values["sd"], 5),
                              se=round(values["se"], 5), argmaxShare=round(values["share"], 5)))
        table.sort(key=lambda r: -r["centredMean"])
        write_csv(args.out / stage / "per_face.csv", table,
                  ["stage", "face", "category", "n", "centredMean", "sd", "se", "argmaxShare"])
        contrast = category_contrast(rows)
        write_csv(args.out / stage / "category_contrast.csv",
                  [dict(a=a, b=b, n=len(v), meanDiff=round(float(np.mean(v)), 5),
                        medianDiff=round(float(np.median(v)), 5)) for (a, b), v in contrast.items()],
                  ["a", "b", "n", "meanDiff", "medianDiff"])
        phase = terciles(rows)
        write_csv(args.out / stage / "phase.csv",
                  [dict(face=face, earlyN=v.get("early", (0, None))[0], earlyMean=v.get("early", (0, None))[1],
                        midN=v.get("mid", (0, None))[0], midMean=v.get("mid", (0, None))[1],
                        lateN=v.get("late", (0, None))[0], lateMean=v.get("late", (0, None))[1]) for face, v in phase.items()],
                  ["face", "earlyN", "earlyMean", "midN", "midMean", "lateN", "lateMean"])
        report["contrast"] = {f"{a} - {b}": (len(v), round(float(np.mean(v)), 4)) for (a, b), v in
                              list(contrast.items())[:5]}
        lines.append(json.dumps(report, ensure_ascii=False, indent=1))
        lines.append("\n## %s 前 8 / 后 8 卡面\n" % stage)
        lines.append("| 卡面 | n | centred | argmax share |")
        lines.append("|---|---:|---:|---:|")
        for row in table[:8]:
            lines.append(f"| {row['face']} | {row['n']} | {row['centredMean']:+.3f} | {row['argmaxShare']:.1%} |")
        lines.append("| … | | | |")
        for row in table[-8:]:
            lines.append(f"| {row['face']} | {row['n']} | {row['centredMean']:+.3f} | {row['argmaxShare']:.1%} |")
        lines.append("")
    (args.out / "summary.md").write_text("\n".join(lines), encoding="utf-8")
    (args.out / "summary.json").write_text(json.dumps(
        {k: {kk: vv for kk, vv in v.items()} for k, v in reports.items()}, ensure_ascii=False, indent=1),
        encoding="utf-8")
    print("written", args.out)


if __name__ == "__main__":
    main()
