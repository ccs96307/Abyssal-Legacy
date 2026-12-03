# 城鎮工坊 · 瓦面破損

[1010 同一位置的前後對照](compare.webp) · [魔物破城實景](walk.webp) · [重建實景](repairs.webp)

在獨立包內執行下列指令。Esc 返回工坊，可以切換受襲或施工情境。全城廢墟的倒塌建築沿用原來的外觀。

```sh
./PlayTownLab.sh -- --state=siege --seed=1010 --plaza
```

## Roof damage and repairs

The pitched surface supplies the tile coordinates and plane identifier. The renderer excludes ridges, valleys and pixels covered by other architectural details. Seeded impact sites expand as damage increases, drawing missing courses, broken laths, underboards and split rafters. Temporary boarding follows the original breach during recovery. No per-frame generation or changes to street layout, building condition or saved worlds.

For a shape comparison run Godot .NET with `--headless --path godot --script res://tests/town_roof_breach.gd`. The test fixes damage at 56 for 69 houses across seeds 1001, 1007, 1010 and 1018, compares cropped binary masks and checks that repair at 31 stays inside the original damage. Distinct pixel masks can still look similar. The montage uses native-size crops from standing roofs in seed 1010, before and after the change. Some narrow pitches produce nearly straight splits.
