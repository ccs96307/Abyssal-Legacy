# Adventurer character assets

`$Wanderer.png` and `$Wanderer_Attack.png` are the active RPG Maker MV/MZ single-character sheets. Each is 144×192 RGBA with 48×48 cells, three patterns across and four direction rows (Down, Left, Right, Up). Walk patterns alternate left step, standing and right step. Attack patterns show wind-up, committed swing and recovery. The directions are independently authored, including rigid sword poses.

`godot/Assets/Art/CharactersRpgMaker/AdventurerPortrait.png` is the matching inventory portrait. The original generated source images are retained in `source/`. The walk and attack production sheets are packed by `build_adventurer_sheets.py`, which removes the bright generated preview backdrop and scales each individual pose into transparent cells. It writes both the source-of-truth images here and runtime copies in `godot/Assets/Art/CharactersRpgMaker/`.

Rebuild the two charset sheets with:

```sh
python3 art-v3/creatures/rpgmaker/build_adventurer_sheets.py
```

The legacy `build_rpgmaker_charset.py` script is retained as historical art tooling; it does not build these generated hero sheets.
