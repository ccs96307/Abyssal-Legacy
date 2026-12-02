# Crafted town elevations

The built-in ImageGen tool produced five original source sheets. The user's town image defined the material palette, window detail, roof variety, plants and upper-left light. The runtime uses 12 complete elevations, four civic props, and three paving materials. Selected masters and their checksums are backed up under `release/art-sources/crafted-town/`.

Run `python3 art-v3/procedural-town/pack_elevations.py` with Pillow and the five masters present to rebuild the sprites and door anchors. The packer trims detached pixels, preserves each silhouette, crops the paving sheets, and writes `elevation_manifest.json`. Portal positions measure the opening inside the frame and the sill above the upper step.

## ImageGen prompt set

All elevations use a fixed north-up three-quarter game view, muted cream limestone, weathered timber, blue-grey slate and rust clay, deep blue-green contact shadows, carved brackets and leaded windows. Use hard square pixel clusters, warm upper-left light and true transparent gutters. Show the entire roof, right return, front wall and doorway. Keep the four sprites separate in a 2×2 sheet.

- **homes.png** — Slate mansard home with a timber bay, terracotta sandstone townhouse, narrow oak gabled residence, and a two-volume corner house with roof heights offset.
- **shops.png** — Bakery with a lit oven window, tailor with a linen awning, stepped-roof inn, and an apothecary with ivy and amber-lit vials.
- **halls.png** — Council clock hall, merchant arcade, slate-roof artisan guild, and the stone watch house with a balcony and tower.
- **civic.png** — Tiered teal fountain with a brass bird finial, mature shade tree in a carved stone planter, a verdigris poet on a sandstone pedestal, and paired flower-and-fruit stalls. Keep transparent gaps between branches and below the stalls.
- **paving.png** — Three flat overhead squares of warm-grey limestone setts, worn artisan-alley cobbles and pale limestone border inlays. Use subtle stone values and small recessed joints.
