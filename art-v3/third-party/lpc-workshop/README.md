# Universal LPC workshop cast

新增角色時，可複製 `roles.json` 裡相近的角色，換成新的 `id`、中英文名稱和 `outfit` 圖層。用下方的 `--role ID` 產圖，再執行 `./tools/build.sh` 匯入 Godot。從標題畫面的「LPC 角色試玩室」試玩。搭配現有零件時，逐圖層署名會自動沿用。 [角色配方表](../../../godot/Assets/Art/WorkshopLpc/roles.json)

The PNG inputs in `source/` are the original art layers from the [pinned Universal LPC revision](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator/tree/86a3719ee4a7e2e9fb27c7c152e29a741d3e930a). [Per-layer attribution](SELECTED_CREDITS.csv) records the exact source paths, hashes, authors, original publications and selected licenses. [The in-game notice](../../../godot/Assets/Art/WorkshopLpc/CREDITS.txt) records the composite art licenses.

The packer places the source cel pixels at native size on 192 × 192 transparent cells. Each atlas uses the game’s Down, Left, Right, Up direction order and the standard hero’s foot plane at (96, 128). The attack and tool recipes use the original LPC action cells and custom frame sequences. Idle weapons and some accessories use the neutral walk frame, aligned to both breathing cels. The shield stance uses integer placement of the original shield layers. Smith hair, archer cloth and the miner’s bandana use exact swatches from the upstream LPC palette definitions.

Rebuild or check the runtime atlases from the repository root with Python and Pillow.

```sh
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py --check
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py --list
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py --role skeleton_guard
```

## Editable role recipes

`godot/Assets/Art/WorkshopLpc/roles.json` is the editable roster used by the
packer and the workshop registry. Each entry has stable `id`, localized name
and action labels, a `behavior` (`SwordShield`, `Bow`, `Hammer`, `Pickaxe`,
`Hoe`, or `FishingRod`), and an ordered `outfit` array. Outfit pieces specify
`z`, an LPC source `directory`, and optional `variant` / `has_idle` values.
Keep the `z` values consistent with the upstream layer order: lower values are
drawn first. Animation timing and attack frames are shared recipes selected by
`behavior`; new source layers must already exist beneath `source/` and must
have a complete row in `SELECTED_CREDITS.csv`.

When a role is added or its outfit changes, run the packer once to rebuild its
atlases and refresh the per-role in-game credits. The packer derives source
usage and role membership from the recipes, checks every used file against its
license/author/hash row, and updates the CSV's `workshop_roles` column as
needed. `--check` checks all atlases and credits without writing. `--role ID`
limits atlas packing/checking to one role while still validating the complete
roster and its credits.

Run `./tools/build.sh` to import the rebuilt PNGs, then open **LPC Character Trials** from the title or the first row in Settings.
The gallery adds rows as recipes are added. Press E at a display to exercise
the selected action set with the standard player controls.
