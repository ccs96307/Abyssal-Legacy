#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_lpc_humans.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_lpc_jobs.py" --check
python3 "$ROOT/art-v3/third-party/lpc-workshop/pack_workshop_lpc.py" --check
python3 "$ROOT/art-v3/creatures/rebuild_goblins.py" --check
python3 "$ROOT/art-v3/creatures/bats-authored/build_bats.py" --check
python3 "$ROOT/art-v3/dungeon/walls/pack_wall_atlas.py" --check
export DOTNET_ROOT="$ROOT/tools/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
"$ROOT/tools/dotnet/dotnet" build "$ROOT/godot/AbyssalLegacy.csproj" -v:minimal
"$ROOT/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --headless --editor --path "$ROOT/godot" --import
