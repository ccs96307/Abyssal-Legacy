# Abyssal Legacy — Original MVP Pixel Art

These assets are original, hand-authored pixel graphics created for the Project Abyssal Legacy MVP. They contain no third-party artwork, fonts, or copied game assets. They are free to use and modify within this project.

## Contents

- `sprites/wanderer.png`: player character, 32×32 RGBA
- `sprites/slime.png`: slime enemy, 32×32 RGBA
- `sprites/goblin.png`: goblin enemy, 32×32 RGBA
- `sprites/abyss_guardian.png`: floor-five boss, 60×48 RGBA
- `tiles/dungeon_atlas.png`: 128×64 atlas arranged as 8 columns × 4 rows of 16×16 tiles
- `icons/`: potion, sword, and relic icons, each 32×32 RGBA

## Atlas notes

Atlas cells are row-major. The first three rows contain dungeon floor variations and cracked stone floor. Column five is a block/wall treatment; the lower right cells include a teleport rune, settlement/altar marker, and abyss floor treatment. Use nearest-neighbor filtering and 16×16 source cells to preserve the pixel edges.

Character sprites are drawn on a transparent background. They can be scaled 2× or 3× with nearest-neighbor filtering for a crisp 64px/96px game presentation. The tiles are intended to be drawn at native 16px scale.

## Color direction

Muted blue-gray stone and deep violet shadows establish the dungeon; teal and warm gold mark interactable or restorative objects. Enemy silhouettes use brighter greens and reds for visibility against the floor.
