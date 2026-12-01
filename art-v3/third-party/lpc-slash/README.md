# LPC sword reference atlases

`source/` retains the original LPC layer PNGs used to compose the slash and thrust reference atlases. The thrust attack includes the same male base, bald human head, leather torso and pants used by the approved sword-reference actor. The weapon is the LPC longsword attack-thrust foreground/background pair.

The deterministic packer is `extract.py` for the original slash and shared unarmed idle and walk atlases and `build_thrust.py` for the `lpc_thrust_*.png` atlases in `godot/Assets/Art/SwordReference/`. The thrust atlas uses eight 128px cels per row in Down, Left, Right, Up order. Playback advances every 75 ms. The archived armed locomotion atlases use the original longsword walk layers. The reference camp uses the shared unarmed atlases outside attacks.

Source layer filenames, authors and license options are recorded in `source/SELECTED_CREDITS.csv`. New thrust layers are from Universal LPC Spritesheet Character Generator commit `86a3719ee4a7e2e9fb27c7c152e29a741d3e930a`; layer-level source details and attribution links are listed in that CSV. The assembled atlas is distributed under CC BY-SA 3.0, a compatible license option listed for each selected layer. License text: https://creativecommons.org/licenses/by-sa/3.0/.
