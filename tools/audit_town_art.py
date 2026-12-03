#!/usr/bin/env python3
"""Audit intact Town Lab --art batches and print a reproducible CSV."""
import csv
import hashlib
import json
import sys
from pathlib import Path


def audit(root, expected):
    seeds, layouts, rows = set(), set(), []
    for report in sorted(root.rglob("validation.json")):
        batch = json.loads(report.read_text())
        if not batch["passed"]:
            raise ValueError(f"Failed batch {report}")
        for town in batch["report"]:
            seed, layout = town["seed"], town["layoutFingerprint"]
            count, views = town["buildings"], town["visibility"]
            if (seed in seeds or layout in layouts or town["condition"] != "intact"
                    or town["issues"] or town["reviewFlags"]
                    or not all(town[k] for k in ("deterministic", "checkedPaving", "checkedInteriors"))
                    or count == 0 or town["southDoors"] != count
                    or len(views) != count or len({v["Id"] for v in views}) != count
                    or any(min(v["Door"], v["Pixels"]) <= 0 or v["HiddenDoor"] or v["Hidden"] for v in views)):
                raise ValueError(f"Review seed {seed} in {report}")
            seeds.add(seed)
            layouts.add(layout)
            png = report.parent / f"seed-{seed}.png"
            rows.append((seed, town["layout"], count, town["rooms"], len(town["docks"]),
                         layout, hashlib.sha256(png.read_bytes()).hexdigest()))
    if len(rows) != expected or expected <= 0:
        raise ValueError(f"Expected {expected} towns, found {len(rows)}")
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(("seed", "layout", "buildings", "rooms", "docks", "layout_sha256", "png_sha256"))
    writer.writerows(sorted(rows))


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("Usage: audit_town_art.py BATCH_DIRECTORY EXPECTED_SEED_COUNT")
    audit(Path(sys.argv[1]), int(sys.argv[2]))
