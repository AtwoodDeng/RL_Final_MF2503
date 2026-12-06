"""Pairwise agreement of card preference across arms, checkpoints and stages.

Every input directory is one model scored on its own retained decisions. For each
pair, faces offered at least `--min-n` times in both are ranked by their
within-decision centred score and compared with Kendall tau-b and Spearman rho.

Reading guide:
  same stage, different arm      -> is the preference a property of the task or of one seed?
  same stage, early vs late      -> was the preference learned, or present from initialisation?
  different stage, shared faces  -> does a card keep its rank when the stage changes?
"""
import argparse
import json
import math
from collections import defaultdict
from pathlib import Path

import numpy as np


def centred(row):
    legal = [i for i, ok in enumerate(row["mask"]) if ok]
    values = [row["logits"][i] for i in legal]
    mean = sum(values) / len(values)
    return legal, [v - mean for v in values]


def face_means(directory):
    groups = defaultdict(list)
    with (directory / "decisions.ndjson").open(encoding="utf-8") as stream:
        for line in stream:
            row = json.loads(line)
            legal, values = centred(row)
            for slot, index in enumerate(legal):
                groups[row["cards"][index]["face"]].append(values[slot])
    return {face: (float(np.mean(v)), len(v)) for face, v in groups.items()}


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


def kendall(a, b):
    concordant = discordant = tie_a = tie_b = 0
    for i in range(len(a)):
        for j in range(i + 1, len(a)):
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--min-n", type=int, default=20)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()

    directories = sorted(p for p in args.root.iterdir() if (p / "decisions.ndjson").is_file())
    means = {p.name: face_means(p) for p in directories}
    rows = []
    for i, left in enumerate(directories):
        for right in directories[i + 1:]:
            shared = [face for face in means[left.name]
                      if face in means[right.name]
                      and means[left.name][face][1] >= args.min_n
                      and means[right.name][face][1] >= args.min_n]
            if len(shared) < 4:
                continue
            a = [means[left.name][face][0] for face in shared]
            b = [means[right.name][face][0] for face in shared]
            rows.append(dict(left=left.name, right=right.name, sharedFaces=len(shared),
                             kendallTau=round(kendall(a, b), 4),
                             spearman=round(pearson(rank(a), rank(b)), 4),
                             meanAbsDiff=round(float(np.mean(np.abs(np.asarray(a) - np.asarray(b)))), 4),
                             leftTop=shared[int(np.argmax(a))], rightTop=shared[int(np.argmax(b))]))
    rows.sort(key=lambda r: (r["left"], r["right"]))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("w", encoding="utf-8", newline="") as stream:
        stream.write("left,right,sharedFaces,kendallTau,spearman,meanAbsDiff,leftTop,rightTop\n")
        for row in rows:
            stream.write(",".join(str(row[k]) for k in
                                  ("left", "right", "sharedFaces", "kendallTau", "spearman",
                                   "meanAbsDiff", "leftTop", "rightTop")) + "\n")
    for row in rows:
        print(json.dumps(row, ensure_ascii=False))


if __name__ == "__main__":
    main()
