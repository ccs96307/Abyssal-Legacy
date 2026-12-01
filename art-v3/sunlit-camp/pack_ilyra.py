#!/usr/bin/env python3
"""Fit the authored Ilyra poses to the camp's renderer and common pixel grid."""
from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "source/Ilyra_directional.png"
OUTPUT = ROOT.parents[1] / "godot/Assets/Art/CharactersRpgMaker/keeper_ilyra.png"
CELL = 128
BASELINE = 94
FIT_HEIGHT = 48
HEAD_ROWS = 19
FITTED_HEAD_ROWS = 22
WIDTH_RATIO = 8 / 7


def fit_proportions(pose: Image.Image, width: int) -> Image.Image:
    # Match the hero's compact build. The upper section includes the full
    # face and hairline, so the eyes are scaled with the rest of the head.
    cropped = Image.new("RGBA", (width, FIT_HEIGHT))
    top = pose.crop((0, 0, pose.width, HEAD_ROWS))
    bottom = pose.crop((0, HEAD_ROWS, pose.width, FIT_HEIGHT))
    cropped.paste(top.resize((width, FITTED_HEAD_ROWS), Image.Resampling.NEAREST))
    cropped.paste(bottom.resize((width, FIT_HEIGHT - FITTED_HEAD_ROWS), Image.Resampling.NEAREST),
                  (0, FITTED_HEAD_ROWS))
    return cropped


def fit_pose(source: Image.Image, col: int, row: int) -> Image.Image:
    width, height = source.width // 3, source.height // 4
    pose = source.crop((col * width, row * height, (col + 1) * width, (row + 1) * height))
    alpha = pose.getchannel("A").point(lambda value: 255 if value >= 160 else 0)
    bounds = alpha.getbbox()
    if not bounds:
        raise ValueError(f"Missing pose at row {row}, column {col}")
    pose = pose.crop(bounds)
    width = pose.width * FIT_HEIGHT / pose.height
    target = (round(width), FIT_HEIGHT)
    pose = pose.resize(target, Image.Resampling.NEAREST)
    mask = alpha.crop(bounds).resize(target, Image.Resampling.BOX)
    pose.putalpha(mask.point(lambda value: 255 if value >= 145 else 0))
    # Resample directly from the fitted rows so highlights and the outline
    # move together without any independent layer transforms during play.
    return fit_proportions(pose, round(width * WIDTH_RATIO))


def shared_palette(poses: list[Image.Image]) -> Image.Image:
    sample = []
    for pose in poses:
        for y in range(pose.height):
            for x in range(pose.width):
                color = pose.getpixel((x, y))
                if color[3]:
                    sample.append(color[:3])
    strip = Image.new("RGB", (len(sample), 1))
    strip.putdata(sample)
    return strip.quantize(colors=48, method=Image.Quantize.MEDIANCUT)


def breathing_pose(standing: Image.Image) -> Image.Image:
    # Shift a few cape highlight colors by one shade. Ground contact, eyes,
    # hair contour and the bell stay registered to the rest cel.
    breathing = standing.copy()
    for y in range(18, 29):
        for x in range(standing.width):
            red, green, blue, alpha = standing.getpixel((x, y))
            if alpha and green >= red + 7 and blue >= red + 7:
                breathing.putpixel((x, y), (red + 3, green + 5, blue + 5, alpha))
    return breathing


def make_atlas() -> Image.Image:
    with Image.open(SOURCE) as original:
        source = original.convert("RGBA")
    if source.width % 3 or source.height % 4:
        raise ValueError("Expected a 3×4 source with equal cells")
    rows = [(fit_pose(source, 1, row), fit_pose(source, 0, row)) for row in range(4)]
    palette = shared_palette([pose for poses in rows for pose in poses])
    atlas = Image.new("RGBA", (3 * CELL, 4 * CELL))
    for row, poses in enumerate(rows):
        standing, walking = poses
        for col, pose in enumerate((standing, standing, walking)):
            sprite = pose.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")
            sprite.putalpha(pose.getchannel("A"))
            if col == 1:
                sprite = breathing_pose(sprite)
            bounds = sprite.getbbox()
            if not bounds:
                raise ValueError(f"Empty fitted pose in row {row}, column {col}")
            sprite = sprite.crop(bounds)
            atlas.alpha_composite(sprite, (col * CELL + (CELL - sprite.width) // 2,
                                           row * CELL + BASELINE - sprite.height))
    return atlas


def validate_atlas(atlas: Image.Image) -> None:
    rows = []
    for row in range(4):
        poses = []
        for col in range(3):
            cel = atlas.crop((col * CELL, row * CELL, (col + 1) * CELL, (row + 1) * CELL))
            bounds = cel.getbbox()
            if not bounds or bounds[3] != BASELINE:
                raise ValueError(f"Row {row}, column {col}: incorrect foot baseline")
            poses.append(cel)
        if poses[0].getchannel("A").tobytes() != poses[1].getchannel("A").tobytes():
            raise ValueError(f"Row {row}: idle silhouettes shifted")
        pixels = tuple(pose.tobytes() for pose in poses)
        if len(set(pixels)) != 3:
            raise ValueError(f"Row {row}: idle and walk poses must be distinct")
        rows.append(pixels)
    if len(set(rows)) != 4:
        raise ValueError("Each direction must be distinct")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    atlas = make_atlas()
    validate_atlas(atlas)
    if args.check:
        with Image.open(OUTPUT) as existing:
            if existing.size != atlas.size or existing.convert("RGBA").tobytes() != atlas.tobytes():
                raise SystemExit(f"Stale atlas: {OUTPUT}")
    else:
        atlas.save(OUTPUT, optimize=True)
    print(f"Keeper Ilyra atlas: 384×512 RGBA, four directions, stable idle silhouette and baseline y={BASELINE}.")


if __name__ == "__main__":
    main()
