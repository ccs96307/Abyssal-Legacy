# Procedural town artwork

The built-in ImageGen tool produced five original raster sheets. The game uses 33 cropped textures and props in [the runtime art folder](../../godot/Assets/Art/ProceduralTown). The selected masters are backed up locally under `release/art-sources/procedural-town/` alongside their hashes. To re-create the runtime files with Pillow installed, run `python3 art-v3/procedural-town/pack.py --source /path/to/masters`. A normal game build reads the checked-in game-scale PNGs.

Three style variants are authored from the native modules by `python3 art-v3/procedural-town/pack_weathered.py`: `lime_worn.png` adds aged limewash, `roof_worn_slate.png` adds restrained lichen and chipped slate edges, and `casement_leaded.png` adds lead cames to the indigo casement. These PNGs live beside the other modular runtime textures and are tracked directly so the game does not need the source sheets at build time.

The original transparent four-piece fitting master is [modular-front-fittings-final.png](modular-front-fittings-final.png); its generation and final-fit prompts are recorded in [modular-front-fittings.prompt.txt](modular-front-fittings.prompt.txt). Run `python3 art-v3/procedural-town/pack_front_fittings.py` to repack it into four isolated game-scale PNG modules: a leaded market bay with linen canopy, carved oak portal, workshop double door, and ornamental timber gable. The packer thresholds alpha, crops to each silhouette, and downsizes with premultiplied RGBA to avoid edge fringes.

## Daylight town modules

Six original ImageGen source sheets and their prompts are in [source](source/). The material packer produces three roof finishes, three walls and two floors. Slate, clay and cedar retain the artist’s tile courses at a maximum of six colors per tile. Each wall and floor uses at most eight. The fitting packer produces the glazed market window, shuttered casement, oak entrance, workshop double doors, chimney and gable vent. These fittings have hard alpha and palettes of up to fourteen colors. The game shades each roof plane and places fittings from the building footprint.

```sh
python3 art-v3/procedural-town/pack_clean_materials.py
python3 art-v3/procedural-town/pack_clean_fittings.py
```

The [in-game comparison](../../docs/art/town-daylight/README.md) includes the same buildings, adventurer and zoom across releases.

## ImageGen prompt set

The attached town served as the visual reference for materials, palette, lighting and camera. Each prompt requested original sprites or materials for the game's 32-pixel construction grid.

- **architecture.png** — Generate precisely six edge-to-edge material swatches in three columns and two rows. Top row is overlapping petrol-blue slate, burnt sienna barrel clay and dark walnut cedar shake. Bottom row is old oak and lime plaster, warm gray ashlar and brick, and buff plaster with walnut framing. Make each material square-on with crisp pixel clusters, upper-left warmth, distinct material joints and weathering. No props, margins or text.
- **ground.png** — Generate six equally sized overhead tile materials for an old town. Top row is moss-olive meadow with sparse clover, darker ivy and woodland leaf litter, and deep blue-green water with calm discrete waves. Bottom row is warm gray staggered ashlar, rounded gray-brown cobble and alternating limestone/ochre civic setts. Use matte, hand-clustered pixels, matched scale and no borders or text.
- **details.png** — Isolate eight transparent, evenly spaced trim sprites. Top row is a carved arched oak door, blue leaded twin arch window, stone chimney and unlettered copper tree crest. Bottom row is a striped shop awning, amber flower-window, carved gable and trailing olive ivy. Use a north-up elevated view, carved limestone, dark timber and warm upper-left light.
- **street-props.png** — Isolate a round mature oak, a broader smaller tree, a tiered blue-water fountain, a round flower planter, a grocer's striped stall, barrels and a crate, a wrought iron amber street lamp, and a stone-edged flowerbed. Keep these in a four-by-two sheet with transparent gutters. The selected result came from a second ImageGen pass that removed the translucent backdrop and retained transparent gaps between branches and beneath the stall.
- **roof-forms.png** — Isolate four larger relief modules in a two-by-two sheet. Draw a double slate dormer, a copper-capped octagonal corner tower, a terracotta cross-gabled wing, and a timber shop bay with a burgundy awning. Use an elevated south-facing camera, close upper-left light, weathered roof facets, strong occlusion, no matte and no ground plane.

## Civic streets and fronts

The three original ImageGen sheets and their prompts are in `source/civic-*`. Run `python3 art-v3/procedural-town/pack_civic.py` from the repository root to reproduce fourteen game modules, or add `--check` to compare each native pixel. The two ground swatches use 16 colors each. Fixtures use up to 40 colors and hard silhouette masks. Window units and door surrounds are projected onto the wall during assembly. Garden sprites have their own elevated view and use the projected ground position at their feet. The roof, wall, door and attic remain separate modules.
