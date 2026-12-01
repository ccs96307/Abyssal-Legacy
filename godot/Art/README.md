# Godot Art Runtime

Original authored art comes from `../../art-v2/`. Do not hand-edit files in `godot/Assets/Art/`; regenerate the art sources and stage them instead:

```sh
python3 art-v2/tools/build_pixel_art.py
python3 art-v2/tools/stage_godot_art.py
```

The staging tool checks source SHA-256 values against `art-v2/asset_manifest.json`, copies 22 source assets without resampling, and builds two deterministic pack atlases: `Icons/items_atlas.png` (24px cells) and `FX/effects_atlas.png` (32px cells). `Assets/Art/asset_runtime_manifest.json` records source→runtime mapping, dimensions, hashes and generated atlas rows.

`PixelArtFactory` builds `SpriteFrames` from horizontal strips or four directional rows, clips atlas sampling to frame bounds, and enforces nearest filtering. `PixelAnimationComponent` can be added as a child of the target `AnimatedSprite2D`; call `SetMotion(velocity)` from its actor and `Face(direction)` for aim facing. This helpers layer is reusable but not yet wired into the player controller.

`Scenes/ArtPreview.tscn` is a standalone review board: six floor tile atlases, animated character/creature sheets, FX and item atlas. Run it with:

```sh
DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" \
  tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 \
  --path godot --scene res://Scenes/ArtPreview.tscn
```

Use actual in-game scenes to review combat/lighting/context. This board is not final visual acceptance.
