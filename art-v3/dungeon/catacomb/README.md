# Catacomb generated art

Original generated concepts are preserved in `source/`. Run `python3 art-v3/dungeon/catacomb/pack.py` from the repository root to rebuild the Godot PNGs in `godot/Assets/Art/DungeonTiles/Catacomb/`.

`Paving.png` is a 4×4 atlas of 48×48 tiles. The module sheet is cut by fixed independent cells, pixels with alpha below 96 are cleared to remove colored fringe, and each resulting sprite is cropped and scaled within its 48–96 px limits. `WallSide.png` uses a 48×96 transparent canvas with the cutout centered.

## 第一層美術預覽

在正常戰役進入第一層，即可看到這套地磚、直牆、側牆、拱門、樓梯、火把、斷柱與木桶。監牢使用同一套素材的鐵柵門。轉角圖也已切成單獨素材，可用於後續房間模板。

## 原始美術

以內建 ImageGen 製作。下方保留英文生成提示的核心描述，完整尺寸的 PNG 與 [完整生成提示](source/IMAGEGEN_PROMPTS.md) 在 `source/`。

- 地磚： “Make a seamless RGB texture of ancient medieval underground catacomb paving for an original dark gothic action RPG, in hand-pixeled late-1990s PC adventure / ARPG style.” 俯視 4×4 風化石灰岩，均勻照明、暗色石縫、無道具，保留敵人及掉落物的可讀性。
- 模組：“Create a production 2D pixel-art asset sheet on genuine transparent background for an ORIGINAL medieval gothic dungeon action-RPG.” 3×3 透明模組包含橫牆、側牆、轉角、石拱門、鐵柵門、向下樓梯、火把、斷柱和木桶，以暖灰石材、暗銅和少量苔蘚統一材質。在 Godot 以最近鄰取樣。
