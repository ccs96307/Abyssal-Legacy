#!/usr/bin/env python3
"""Join paired v5/v6 lab reports, rejecting stale, incomplete or repeated v6 plans."""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def read(directory, version, expected):
    rows = {}
    hashes = set()
    for path in directory.glob("*/validation.json"):
        batch = json.loads(path.read_text())
        if batch["generatorVersion"] != version or (version == 6 and not batch["passed"]):
            raise ValueError(f"Failed or wrong version: {path}")
        for row in batch["report"]:
            seed = row["seed"]
            if seed in rows:
                raise ValueError(f"Repeated seed {seed}")
            if version == 6:
                digest = row["layoutFingerprint"]
                if (digest in hashes or not row["deterministic"] or not row["checkedInteriors"]
                        or row["issues"] or row["reviewFlags"] or row["southDoors"] != row["buildings"]):
                    raise ValueError(f"Invalid plan {seed}")
                hashes.add(digest)
            rows[seed] = row
    if set(rows) != expected:
        raise ValueError(f"Unexpected or missing seeds: {set(rows) ^ expected}")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "current", "captures", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    seeds = set(range(1, 1025)) | set(range(-2**31, -2**31+32)) | set(range(2**31-32, 2**31))
    before = read(args.baseline, 5, seeds)
    after = read(args.current, 6, seeds)
    fails = {s for s in seeds if before[s]["issues"]}
    art = read(args.captures / "after", 6, fails | set(range(1001, 1021))
               | {155, 961, 4103, -2**31, 2**31-1})
    for s, r in art.items():
        if (not r["furniture"] or r["furniture"].get("civic_basin") != 1
                or (s in seeds and r["fingerprint"] != after[s]["fingerprint"])):
            raise ValueError(f"Incomplete or stale art audit {s}")
    out = args.output
    out.mkdir(exist_ok=True, parents=True)
    with (out / "seeds.csv").open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["seed", "before_buildings", "before_errors", "before_review_flags",
                         "buildings", "rooms", "south_doors", "layout", "shape_families", "layout_sha256"])
        for seed in sorted(seeds):
            a, b = before[seed], after[seed]
            writer.writerow([seed, a["buildings"], " | ".join(a["issues"]), " | ".join(a["reviewFlags"]),
                             b["buildings"], b["rooms"], b["southDoors"], b["layout"],
                             len(b["shapes"]), b["layoutFingerprint"]])
    (out / "walk.json").write_text(json.dumps([art[s] for s in sorted(art)], indent=2) + "\n")
    for group, data in [("before", before), ("after", after), ("art", art)]:
        print(group, len(data), sum(r["buildings"] for r in data.values()), sum(r["rooms"] for r in data.values()),
              Counter(r["layout"] for r in data.values()))
    print(sum((Counter(r["furniture"]) for r in art.values()), Counter()))
    # Same field width in both columns. Keep the outskirts visible.
    board = Image.new("RGB", (1560, 3 * 502), "#19232b")
    draw = ImageDraw.Draw(board)
    font = ImageFont.truetype("DejaVuSans.ttf", 21)
    for row, seed in enumerate((155, 871, 892)):
        for col, (label, group) in enumerate([("before", before), ("after", after)]):
            x, y = 12 + col * 774, row * 502
            with Image.open(args.captures / label / str(seed) / f"seed-{seed}.png") as image:
                image.thumbnail((760, 454), Image.Resampling.LANCZOS)
                board.paste(image, (x, y + 42))
            draw.text((x, y + 9), f"{seed}   /   {label.upper()}    ·    {group[seed]['buildings']} buildings",
                      fill="#f9deb0", font=font)
    board.save(out / "comparison.webp", quality=94)


if __name__ == "__main__":
    main()
