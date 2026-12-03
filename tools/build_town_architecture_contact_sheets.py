#!/usr/bin/env python3
"""Build offline review boards from captured procedural-town PNGs only."""
from __future__ import annotations

import argparse
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_TOWNS = ROOT / "release/linux/town-study/towns"
DEFAULT_REFERENCE = ROOT / "release/linux/town-study/reference"
DEFAULT_OUTPUT = ROOT / "docs/art/town-architecture-study"

BG = (22, 27, 29)
CARD = (35, 43, 43)
RULE = (82, 94, 86)
TEXT = (230, 224, 202)
MUTED = (170, 178, 158)
ACCENT = (199, 154, 92)

# Normalized crop windows for the 1536×1024 game viewport. They keep the
# requested building and its entry/courtyard large while trimming most HUD,
# unused field, and neighboring blocks. Coordinates scale with the source.
REFERENCE_CROPS = {
    "shop": (0.065, 0.145, 0.495, 0.79),
    "inn": (0.325, 0.145, 0.695, 0.80),
    "workshop": (0.315, 0.12, 0.715, 0.83),
}
ROLES = ("shop", "inn", "workshop")
STATES = ("massing", "textured", "interior")


def font(size: int, bold: bool = False):
    candidates = (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf" if bold
        else "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation2/LiberationSans-Bold.ttf" if bold
        else "/usr/share/fonts/truetype/liberation2/LiberationSans-Regular.ttf",
    )
    for candidate in candidates:
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, size)
    return ImageFont.load_default()


def fit_capture(path: Path, size: tuple[int, int]) -> Image.Image:
    with Image.open(path) as source:
        return ImageOps.pad(source.convert("RGB"), size, method=Image.Resampling.LANCZOS, color=CARD)


def load_json(path: Path):
    with path.open(encoding="utf-8") as stream:
        return json.load(stream)


def validate_seed_sources(town_dir: Path) -> None:
    report_path = town_dir / "validation.json"
    if not report_path.is_file():
        raise ValueError(f"Missing town validation report: {report_path}")
    report = load_json(report_path)
    entries = report.get("report")
    if report.get("passed") is not True or not isinstance(entries, list):
        raise ValueError(f"Town validation report did not pass: {report_path}")
    by_seed = {entry.get("seed"): entry for entry in entries if isinstance(entry, dict)}
    expected = set(range(1001, 1021))
    if set(by_seed) != expected:
        raise ValueError(f"Expected validation for seeds 1001–1020; got {sorted(by_seed)}")
    for seed, entry in by_seed.items():
        if entry.get("deterministic") is not True or entry.get("unique") is not True or entry.get("issues"):
            raise ValueError(f"Town seed {seed} failed validation in {report_path}")
        capture = town_dir / f"seed-{seed}.png"
        if not capture.is_file():
            raise ValueError(f"Missing town capture: {capture}")
        try:
            with Image.open(capture) as opened:
                opened.verify()
        except Exception as exception:
            raise ValueError(f"Invalid town PNG {capture}: {exception}") from exception


def validate_reference_sources(reference_dir: Path) -> None:
    report_path = reference_dir / "study.json"
    if not report_path.is_file():
        raise ValueError(f"Missing reference study report: {report_path}")
    report = load_json(report_path)
    captures = report.get("captures")
    if report.get("passed") is not True or report.get("errors") or not isinstance(captures, list):
        raise ValueError(f"Reference study report did not pass: {report_path}")
    by_role = {entry.get("model"): entry for entry in captures if isinstance(entry, dict)}
    if set(by_role) != set(ROLES):
        raise ValueError(f"Expected reference captures for {ROLES}; got {sorted(by_role)}")
    for role, states in ((role, by_role[role]) for role in ROLES):
        expected = {
            "massing": f"{role}-01-massing.png",
            "textured": f"{role}-02-textured.png",
            "interior": f"{role}-03-interior.png",
        }
        for state, filename in expected.items():
            if states.get(state) != filename:
                raise ValueError(f"Reference report has incorrect {role} {state} filename")
            capture = reference_dir / filename
            if not capture.is_file():
                raise ValueError(f"Missing reference capture: {capture}")
            try:
                with Image.open(capture) as opened:
                    opened.verify()
            except Exception as exception:
                raise ValueError(f"Invalid reference PNG {capture}: {exception}") from exception


def build_seed_board(town_dir: Path, destination: Path, allow_incomplete: bool) -> tuple[int, list[int]]:
    records = [(seed, town_dir / f"seed-{seed}.png") for seed in range(1001, 1021)]
    found_count = sum(path.is_file() for _, path in records)
    cols, rows = 4, 5
    image_w, image_h = 320, 256
    card_w, card_h = 356, 292
    pad, gap, header_h = 22, 16, 62
    board = Image.new("RGB", (pad * 2 + cols * card_w + (cols - 1) * gap,
                               header_h + pad * 2 + rows * card_h + (rows - 1) * gap), BG)
    draw = ImageDraw.Draw(board)
    draw.text((pad, 14), "TOWN SEEDS · 20 CAPTURED RENDERS", font=font(28, True), fill=TEXT)
    draw.text((pad, 46), f"{found_count} real PNG captures · sorted by seed", font=font(15), fill=MUTED)
    missing = []
    valid_count = 0
    for index, (seed, path) in enumerate(records):
        col, row = index % cols, index // cols
        x = pad + col * (card_w + gap)
        y = header_h + pad + row * (card_h + gap)
        draw.rounded_rectangle((x, y, x + card_w, y + card_h), radius=8, fill=CARD, outline=RULE, width=1)
        draw.text((x + 12, y + 7), f"SEED {seed}", font=font(16, True), fill=ACCENT)
        thumb = None
        if path.is_file():
            try:
                thumb = fit_capture(path, (image_w, image_h))
            except Exception:
                if not allow_incomplete:
                    raise
        if thumb is not None:
            valid_count += 1
            board.paste(thumb, (x + (card_w - image_w) // 2, y + 29))
        else:
            missing.append(seed)
            draw.rectangle((x + 18, y + 34, x + card_w - 18, y + card_h - 10), fill=(27, 32, 32))
            draw.text((x + 32, y + 122), "CAPTURE MISSING", font=font(14, True), fill=MUTED)
    destination.parent.mkdir(parents=True, exist_ok=True)
    board.save(destination, optimize=True)
    return valid_count, missing


def crop_reference(path: Path, role: str, size: tuple[int, int]) -> Image.Image:
    with Image.open(path) as source:
        source = source.convert("RGB")
        w, h = source.size
        x0, y0, x1, y1 = REFERENCE_CROPS[role]
        box = (round(w * x0), round(h * y0), round(w * x1), round(h * y1))
        crop = source.crop(box)
        return ImageOps.fit(crop, size, method=Image.Resampling.LANCZOS)


def build_reference_board(reference_dir: Path, destination: Path, label: str,
                          allow_incomplete: bool) -> tuple[int, list[str]]:
    cell_w, cell_h = 500, 640
    pad, gap, rowhead, tophead = 20, 16, 150, 108
    board_w = pad * 2 + rowhead + gap + 3 * cell_w + 2 * gap
    board_h = tophead + pad + 3 * cell_h + 2 * gap + pad
    board = Image.new("RGB", (board_w, board_h), BG)
    draw = ImageDraw.Draw(board)
    draw.text((pad, 13), f"REFERENCE FACADES · {label.upper()}", font=font(26, True), fill=TEXT)
    draw.text((pad, 48), "Real viewport captures · same scale within each role · crops include facade and entry", font=font(15), fill=MUTED)
    states_x = pad + rowhead + gap
    for col, state in enumerate(STATES):
        x = states_x + col * (cell_w + gap)
        draw.rounded_rectangle((x, 78, x + cell_w, 112), radius=6, fill=(48, 56, 51), outline=RULE)
        draw.text((x + 12, 85), state.upper(), font=font(17, True), fill=ACCENT)
    count = 0
    missing = []
    for row, role in enumerate(ROLES):
        y = tophead + pad + row * (cell_h + gap)
        draw.rounded_rectangle((pad, y, pad + rowhead, y + cell_h), radius=8, fill=CARD, outline=RULE)
        draw.text((pad + 14, y + 14), role.upper(), font=font(20, True), fill=ACCENT)
        draw.text((pad + 14, y + 45), "frontage", font=font(14), fill=MUTED)
        for col, state in enumerate(STATES):
            x = states_x + col * (cell_w + gap)
            path = reference_dir / f"{role}-{'01' if state == 'massing' else '02' if state == 'textured' else '03'}-{'interior' if state == 'interior' else state}.png"
            # Capture filenames use `role-01-massing.png`, `role-02-textured.png`,
            # and `role-03-interior.png`.
            thumb = None
            if path.exists():
                try:
                    thumb = crop_reference(path, role, (cell_w, cell_h))
                    count += 1
                except Exception:
                    if not allow_incomplete:
                        raise
                    missing.append(f"{path.name} (invalid)")
            else:
                if not allow_incomplete:
                    raise ValueError(f"Missing reference capture: {path}")
                missing.append(path.name)
            if thumb is None:
                thumb = Image.new("RGB", (cell_w, cell_h), (29, 35, 34))
                d = ImageDraw.Draw(thumb)
                d.text((24, cell_h // 2 - 18), "WAITING FOR CAPTURE", font=font(16, True), fill=MUTED)
            board.paste(thumb, (x, y))
            draw.rectangle((x, y, x + cell_w - 1, y + cell_h - 1), outline=RULE, width=1)
    destination.parent.mkdir(parents=True, exist_ok=True)
    board.save(destination, optimize=True)
    return count, missing


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--town-dir", type=Path, default=DEFAULT_TOWNS)
    parser.add_argument("--reference-dir", type=Path, default=DEFAULT_REFERENCE)
    parser.add_argument("--out-dir", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--label", default="production snapshots")
    parser.add_argument("--town-name", default="town-seeds-20.png")
    parser.add_argument("--reference-name", default="reference-facades-3x3.png")
    parser.add_argument("--allow-incomplete", action="store_true",
                        help="Allow partial dry runs; missing reports or captures are shown as placeholders")
    args = parser.parse_args()
    if not args.allow_incomplete:
        try:
            validate_seed_sources(args.town_dir)
            validate_reference_sources(args.reference_dir)
        except (OSError, ValueError, json.JSONDecodeError) as exception:
            parser.error(str(exception))
    towns, missing_seeds = build_seed_board(args.town_dir, args.out_dir / args.town_name, args.allow_incomplete)
    references, missing_refs = build_reference_board(args.reference_dir, args.out_dir / args.reference_name,
                                                       args.label, args.allow_incomplete)
    print(f"Town board: {args.out_dir / args.town_name} ({towns}/20 captures; missing seeds: {missing_seeds})")
    print(f"Reference board: {args.out_dir / args.reference_name} ({references}/9 captures; missing: {missing_refs})")


if __name__ == "__main__":
    main()
