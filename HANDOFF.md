# Handoff — current native rewrite

## Current milestone
Build and integrate the native Godot 4.7.2 .NET vertical slice, then implement the complete persistent five-floor gameplay loop with approved art.

## Project location and toolchain
- Project root: `~/Projects/Abyssal Legacy/`
- Godot .NET binary: ignored `tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64`
- .NET SDK: ignored `tools/dotnet/` (10.0.404)
- Build: `DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/dotnet/dotnet build godot/AbyssalLegacy.csproj`
- Headless run: `DOTNET_ROOT="$PWD/tools/dotnet" PATH="$PWD/tools/dotnet:$PATH" tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --path godot --quit-after 180`
- Smoke tests: same Godot binary with `--headless --path godot --script res://tests/combat_scene_smoke.gd` and `...combat_mechanics_smoke.gd`.

## Completed and rechecked
Godot foundation builds and starts headlessly. Combat includes movement, directional melee, stamina dodge, enemy telegraph/chase/strike/recovery/stagger, boss phase and attack pattern hooks, and signal-driven VFX. Three scene loads and simple mechanics smoke pass. Art direction has produced a reproducible deterministic original pixel-art set and manifest.

## Active agents
See `docs/development/AGENT_EXECUTION_LOG.md` for actual active GPT-6 Luna tasks and exact owned paths. Current active areas include persistence, game-loop integration, and Godot art integration.

## Important constraints
`MVP_SPEC.md` controls. Browser prototype is not the target. Never overwrite unknown work, claim unrun tests, claim final art approval before independent review, or label an incomplete build as MVP. Keep toolchain local to the repo and avoid the unlicensed DGX model cache.

## Remaining critical path
Integrate art into playable scenes; complete title/start, floor transitions, combat encounters, objectives and loot; add versioned persistence plus graves/resurrection/item ownership; implement NPC recruitment/base/buildings/raid/settlements; build content and UX; then run independent code/gameplay/art QA, fix defects, export and launch desktop build, capture actual screenshots, and complete full scenarios A–D from the directive.
