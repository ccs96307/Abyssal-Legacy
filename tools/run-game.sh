#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
export DOTNET_ROOT="$ROOT/tools/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
exec "$ROOT/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64" --path "$ROOT/godot" "$@"
