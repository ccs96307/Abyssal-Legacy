# Universal LPC workshop cast

The PNG inputs in `source/` are the original art layers from the [pinned Universal LPC revision](https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator/tree/86a3719ee4a7e2e9fb27c7c152e29a741d3e930a). [Per-layer attribution](SELECTED_CREDITS.csv) records the exact source paths, hashes, authors, original publications and selected licenses. [The in-game notice](../../../godot/Assets/Art/WorkshopLpc/CREDITS.txt) records the composite art licenses.

The packer places the source cel pixels at native size on 192 × 192 transparent cells. Each atlas uses the game’s Down, Left, Right, Up direction order and the standard hero’s foot plane at (96, 128). The attack and tool recipes use the original LPC action cells and custom frame sequences. Idle weapons and some accessories use the neutral walk frame, aligned to both breathing cels. The shield stance uses integer placement of the original shield layers. Smith hair, archer cloth and the miner’s bandana use exact swatches from the upstream LPC palette definitions.

Rebuild or check the runtime atlases from the repository root with Python and Pillow.

```sh
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py
python3 art-v3/third-party/lpc-workshop/pack_workshop_lpc.py --check
```
