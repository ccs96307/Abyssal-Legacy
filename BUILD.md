# Local build, run and test

This repo keeps its toolchain project-scoped (ignored by Git): Godot 4.7.2 .NET x86_64 and .NET 10. The scripts below are Linux-specific for the current development machine.

```sh
# Build C# project and import Godot resources
./tools/build.sh

# Open the desktop game window
./tools/run-game.sh

# Run build, persistence and Godot gameplay/art smoke checks
./tools/test-headless.sh

# Export a Linux x86_64 desktop build (requires the project-local export templates)
./tools/export-linux.sh
./release/linux/PlayCampaign.sh
```

The headless suite and Linux export use Python 3 with Pillow to verify the human sprite atlases against their retained artwork and versioned palette. See [the character art guide](art-v3/creatures/rpgmaker/cast/ART_GUIDE_zh-TW.md).

The local build, headless suite, and Linux export check LPC character atlases and credits against their editable recipes and source layers. Open the recipe roster from the game title or launch it directly with `./tools/run-game.sh -- --lpc-trials`. The Linux build accepts the same game argument through `./release/linux/PlayCampaign.sh -- --lpc-trials`. [LPC authoring workflow](art-v3/third-party/lpc-workshop/README.md)

The desktop window starts from `godot/project.godot`; `./tools/run-game.sh` launches the native game. Move with WASD, hold Shift to sprint, attack with the left mouse button, dodge with Space and interact with E. Use I for attributes, B for the draggable backpack and equipment, C to place camp, Q to drink a healing draught, and N to advance six hours. The top-right Settings gear has language and camera zoom controls. Walk over ground items to pick them up, or drag a backpack item onto the scene to drop it. M opens the world atlas on the surface and the floor chart in the dungeon. Automated checks cover RPG Maker cardinal walk/attack sheets, tile dungeon topology and fog minimap, item pickup and bag layout, enemy HP/aggro/archetypes/knockback, combat, Floor 0→2 exploration, deterministic Floors 1–5 objectives and Guardian victory, base construction, raid recovery, resurrection, and persistence in a fresh Godot process. The five-floor acceptance harness uses controlled fixtures for progression, not a complete hands-on campaign.

To recreate the ignored tools on another Linux x86_64 machine, obtain the official Godot .NET archive for the pinned version 4.7.2 and install the .NET 10 SDK using Microsoft's supported non-admin install method, then place them in the same paths as `tools/run-game.sh`. The checked-in game sources do not need network access at runtime.
