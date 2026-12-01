# Godot Pixel Art Rules

- All staged source textures preserve their authored pixel dimensions; only integer-scale scene rendering is used.
- `PixelArtFactory.ApplyPixelRules()` sets `CanvasItem.TextureFilterEnum.Nearest` and disables repeat on generated sprites.
- `AtlasTexture.FilterClip` is enabled for every sprite-sheet frame to prevent sampling outside the frame region.
- Texture import metadata should retain mipmaps disabled. The project's default canvas filter is nearest; per-node rules remain authoritative.
- Tile atlas cells are 16×16; animation sheet cell sizes are recorded in `Assets/Art/asset_runtime_manifest.json`.
- `PixelAnimationComponent` maps the dominant velocity axis to directional walk/idle rows. Call `SetMotion()` from an actor movement update, and `Face()` when an actor aims without moving.
