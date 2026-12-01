# Abyssal Legacy — development rules

## Product target
The formal target is a native Godot 4.7.2 .NET desktop game in `godot/`, written in C# on .NET 10. `MVP_SPEC.md` is the controlling product/art/QA directive. The old HTML/Canvas build at repository root and `art/` is preserved only as historical prototype material; never describe it as the MVP.

## Collaboration
Use native GPT-6 Luna subagents for specialist implementation and independent review. Keep actual work, model request, owned paths, evidence, review and integration results in `docs/development/AGENT_EXECUTION_LOG.md`. Never fabricate IDs, results, or approvals. Coordinate file ownership; inspect and integrate every deliverable.

## Development history

Every change must update both `docs/development/CHANGELOG.en.md` and `docs/development/CHANGELOG.zh-TW.md` before handoff, including fixes, gameplay, art, tooling and documentation. Use the same date and entry order in both files. Record the change, user impact and verification actually performed. For collaboration, the primary agent consolidates both entries after integration. Keep detailed specialist and test evidence in `docs/development/AGENT_EXECUTION_LOG.md`.

Commit each completed, verified change in Git before handoff and report its hash. Keep code, scenes, runtime assets, licenses and required asset build inputs together so each revision can be built. Store optional large art or audio masters and release snapshots separately. When archiving a release or a matching group of masters, record its Git commit with the archive. Keep caches, exported binaries, playtest saves and local toolchains out of Git.

## Toolchain
Project-scoped Godot/.NET tools are in ignored `tools/`. Use `tools/run-godot.sh` (to be maintained) or set `DOTNET_ROOT="$PWD/tools/dotnet"` and prepend it to PATH before running the Godot .NET binary. Do not install global packages or modify unrelated systems. Do not overwrite unknown user work.

## Code and game rules
Keep Domain/Application/Infrastructure separate from Godot presentation where practical. Persist stable world entities and item ownership; use atomic, versioned save workflows. New characters start at Floor 0, death does not reset the world, graves and bases survive regeneration, and Floor 5 completion preserves continued play. Content and assets must be original or license-cleared.

## Human character art

Use the approved adventurer image as the visual reference for every new human resident, encounter, costume and equipment variant. Follow [the cast guide](art-v3/creatures/rpgmaker/cast/ART_GUIDE_zh-TW.md). Register new NPC atlases with the cast packer and route in-world characters through the shared human renderer. Include a normal-zoom in-game comparison with the adventurer in visual review.

## Verification
Build with the local SDK, run headless scene and unit/integration checks, and perform input-driven gameplay tests. Distinguish compile, automated test, visual review and hands-on playtest evidence. Do not claim a feature complete based solely on files existing. All final visible assets require in-game inspection and independent art QA.
