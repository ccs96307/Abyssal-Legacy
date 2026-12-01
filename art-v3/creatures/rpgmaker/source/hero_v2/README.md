# Adventurer redesign

The character has copper-streaked auburn hair, a teal scarf, indigo travel coat, single steel pauldron and brown boots. The turnaround and locomotion painting establishes these features for the other two paint sources.

The action planning uses Eliza Wyatt’s [LPC Revised Halfslash](https://github.com/ElizaWy/LPC/blob/main/Characters/Body/Body%2002%20-%20Masculine%2C%20Thin/Combat%201h%20-%20Halfslash.png) and [Backslash](https://github.com/ElizaWy/LPC/blob/main/Characters/Body/Body%2002%20-%20Masculine%2C%20Thin/Combat%201h%20-%20Backslash.png) as references for anticipation, weight transfer and recovery. The game uses the three original hero paintings in this directory. Down, left, right and up are independently drawn rows.

- `build_hero_v2.py` packs the standing, walking, rolling and icon textures. `walk_grips.json` stores page coordinates local to each 48-pixel cel.
- `../../build_hero_v2_swing.py` fits the 20 painted attack cels, interpolates via `swing_anatomy.json` and emits the animation and grip metadata. The two ends of each attack row use the standing art.
- Godot attaches its equipment blade and closed fist at the measured hand. The equipped armor can change the scarf’s color without changing the actor sheet.
