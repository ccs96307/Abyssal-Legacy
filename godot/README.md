# Abyssal Legacy · Godot .NET desktop game

This is the native desktop game target requested by the v4 directive. The previous browser prototype remains preserved at the repository root; the Godot project under `godot/` is the new target.

## Local toolchain
The project-scoped Godot 4.7.2 .NET binary and .NET 10 SDK are stored in `../tools/` and do not require global installation.

From this directory, build with:

```sh
DOTNET_ROOT="$(realpath ../tools/dotnet)" PATH="$(realpath ../tools/dotnet):$PATH" ../tools/dotnet/dotnet build AbyssalLegacy.csproj
```

Run the desktop game with:

```sh
DOTNET_ROOT="$(realpath ../tools/dotnet)" PATH="$(realpath ../tools/dotnet):$PATH" ../tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --path .
```

## Current game structure
- `Scripts/Main.cs`: character/world composition, five themed floors, objectives, inventory, camps, raids, graves, resurrection, HUD and snapshot hooks.
- `Scripts/DungeonWorld.cs`: three connected seeded chambers per floor, collision, spawn/exit and the imported 960×540 scene backplate.
- `Combat/`: player melee/dodge, enemy telegraphs, health and Guardian encounters.
- `Art/CreatureAnimationComponent.cs`: manifest-driven four-direction runtime action sheets.
- `Persistence/`: world-record store, Main snapshot adapter and autosave bridge.
- `Scenes/Main.tscn`: app entry scene and `user://saves/abyssal-legacy/autosave/world.json` bridge.
- `Assets/Art/Environment/`: six original, palette-limited pixel biome backplates.
- `Assets/Art/CreaturesV3/`: action sheets used by floors, raids and the boss.

Build/run/test/export from the project root with `./tools/build.sh`, `./tools/run-game.sh`, `./tools/test-headless.sh`, and `./tools/export-linux.sh`. The full-floor progression check uses controlled fixtures; a complete hands-on fresh-save campaign has not been independently played. See `../docs/development/STATUS.md` for evidence and visual limits.
