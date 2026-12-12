# Inventory sprite atlases

The two original atlases use built-in ImageGen with transparency enabled. Runtime resources are in `godot/Assets/Art/Interface/Gear/Unified/`. Cells are identified in row order by `InventoryArt.cs`. The build uses the intact PNG sheets, measured optical bounds and nearest-neighbor sampling. The two-tone navigation and statistic glyphs are drawn separately in `InventoryGlyphs.cs`.

## Equipment.png

```text
Use case: stylized-concept. Create ONE production sprite atlas for an original medieval pixel RPG's inventory. Square canvas, exactly FOUR columns by FOUR rows of equally sized invisible cells. One separate centered object in each cell, wide transparent gutters on all sides, no touching neighboring cells. Genuine transparent background. Do not draw visible grid, frames, backgrounds, text, numbers, cast shadows, or floating particles. Each sprite must read at 36 physical pixels. Paint deliberately consistent hand-placed 32–40 pixel motifs, enlarged with absolutely crisp square pixels, strong dark aubergine 1-pixel silhouette, stepped clusters of clean colors (4–6 values per material), top-left light, identical slightly raised 3/4 camera perspective and detail density. Muted cream steel and copper trim, tobacco brown leather, cool silver buckle, restrained warm olive fabric. Shape silhouette and one clear material highlight per item. Game feel rich and original, no pixel noise or blur.
Exact matrix, left to right, top to bottom:
Row 1: slender old steel one-handed sword angled from lower left to upper right; broad silver two-handed greatsword same direction; compact hooked steel dagger same direction; wooden wizard staff with blue-gray crystal same direction.
Row 2: curved ivory monster fang with reddish-brown root; round wooden buckler with bronze boss and steel rim; plain brown leather ranger cap with one small olive band; leaf-green heavy cloth hood, empty dark face opening.
Row 3: blue-gray linked chainmail shirt with fine bronze edging; warm oak-brown long shoulder mantle with a taupe collar, no head; two tan leather gloves together; two rugged dark brown ankle boots together.
Row 4: two metal shin guards with brass straps; two low soft brown pilgrim shoes together; simple gold-copper round signet ring; silver tear-shaped amulet with turquoise inset.
Each object occupies approx 67–75% of its cell maximum extent, sturdy enough to read immediately. Strict row order and object count. No extra items.
```

## Supplies.png

```text
Use case: stylized-concept. Create ONE production sprite atlas for an original medieval pixel RPG's inventory. Square canvas, exactly FOUR columns by FOUR rows of equally sized invisible cells. One separate centered object in each cell, wide transparent gutters on all sides, no touching neighboring cells. Genuine transparent background. Do not draw visible grid, frames, backgrounds, text, numbers, cast shadows, or floating particles. Each sprite must read at 36 physical pixels. Paint deliberately consistent hand-placed 32–40 pixel motifs, enlarged with absolutely crisp square pixels, strong dark aubergine 1-pixel silhouette, stepped clusters of clean colors (4–6 values per material), top-left light, uniform slightly raised 3/4 camera perspective and detail density. Muted cream, burnished copper, tobacco brown wood, soft verdigris and cool silver. Shape silhouette and one clear material highlight per item. Game feel rich and original, no pixel noise or blur.
Exact matrix, left to right, top to bottom:
Row 1: squat corked pink-red glass potion flask; neat stack of three cut logs; cluster of three gray building stones; small pale ash heap with a charcoal ember.
Row 2: tightly rolled cream survey parchment with tied red-brown ribbon; cluster of two broad teal mushrooms; ancient copper relic tablet with turquoise diamond; gold coin purse with one coin at its side.
Row 3: warm gray shoulder mantle with clasp; copper-red signet ring with orange gem; silver and bronze braided pendant; two brown leather adventure gloves with brass stitching.
Row 4: two mid-calf buckled trail boots; golden-wheat seed bundle with twine; cream leather trade satchel with an olive flap; stout squat carved wood travel crate with bronze bands.
Each object occupies approx 67–75% of its cell maximum extent. Strict row order and object count. No extra items.
```
