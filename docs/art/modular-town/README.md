# Modular town architecture

Launch `release/linux/PlayTownLab.sh` or open the Procedural Town Laboratory from the workshop. Enter Town opens the same seed at game scale. Use WASD to walk and E at the threshold to enter or exit. Esc returns to the map and generation controls.

- [Street capture](street.png), [same-scale threshold](threshold.png), and [the same building open](interior.png)
- [26 independent game-ready components](modules.png)
- [Four rendered town seeds](towns.jpg) and [24 layout plans](plans.jpg)
- [Geometry audit](validation.json)

The 32 px construction grid and the approximately 39 × 25 px standing adventurer define the scale. The base level is 84 px high, with 50 px upper levels. Typical building envelopes are 5–8 cells wide and 5–7 deep. The plan permits 7–12 by 6–10 for civic uses where a parcel has room. The door approach is centered on the planned threshold. A single full-size framed door module is selected per visible entrance. The usable aperture and exterior framing have different dimensions.

The roof pitch uses a distance field of the occupied footprint. The same field locates eaves, hips and ridges, and limits where dormers and chimneys can attach. Exterior wall runs, frame posts, windows, plinths, bays and awnings are separate compositions. The runtime can cache each assembled building as a texture for efficient occlusion. The original ImageGen inputs are three sheets of parts and surfaces. Runtime reads the individual packed assets from `godot/Assets/Art/ProceduralTown/Modular/`.

Enter Town uses the generated room plan to place fittings in the ground-level footprint. The player can open one building at a time. The playable floor, courtyard cutouts, door and walk collision all reference the same occupied cells. Town Lab generation version 3 is isolated from campaign settlements.

## Architectural sources

Lavenham’s jettied guildhall provided a reference for projecting upper levels and continuous timber frames. Ludlow’s Reader’s House informed the carved brackets, mullions, projecting porch and stone base. The Lattice House provided a plan reference for a long street-facing range with cross-wings and separate roof structures. [Lavenham Guildhall heritage record](https://heritagerecords.nationaltrust.org.uk/HBSMR/MonRecord.aspx?uid=MNA108464) · [Historic England, The Reader’s House](https://historicengland.org.uk/listing/heritage-gateway/results/record/2f000900-da89-446c-af1a-55ae6fb05a9d/MSA5869) · [Historic England, Lattice House](https://historicengland.org.uk/listing/the-list/list-entry/1291415)

## Packing the selected source sheets

Use the optional `release/art/modular-town/` source archive, which records the source-image hashes and associated Git revision. The checked-in runtime PNG files are sufficient to build or export the game.

```sh
python3 art-v3/procedural-town/pack_modular.py \
  release/art/modular-town/facades.png \
  release/art/modular-town/roofs.png \
  release/art/modular-town/surfaces.png
```
