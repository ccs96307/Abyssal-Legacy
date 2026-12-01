# Studio task board

Status vocabulary: BACKLOG, READY, IN_PROGRESS, BLOCKED, IN_REVIEW, TESTING, DONE.

| ID | Owner | Task | Status | Acceptance evidence |
|---|---|---|---|---|
| E1 | `/root/godot_foundation` | Godot 4.7.2 .NET project, seeded connected chambers and movement | IN_REVIEW | 1,000-map stress and six-floor backplate layout checks pass; campaign QA pending |
| E3 | `/root/combat_vertical_slice` | C# combat, action/dodge feedback, enemy telegraphs and phase boss | TESTING | Combat smoke passes; full campaign boss victory still needs playthrough |
| A0/A4/A5 | `/root/art_direction_gpu` | Art Bible, asset pipeline, DGX inspection and initial asset integration | IN_REVIEW | Benchmark bible and original concepts recorded; no DGX job due checkpoint licensing uncertainty |
| E2 | `/root/persistence` | Atomic versioned save, recovery, Main adapter/bridge and restart tests | TESTING | 17 DTO assertions and separate-process restore pass, including base/raid/revival fields |
| E10 | `/root/gameplay_loop` | Title, character entry, five-floor flow, HUD, combat and goal interactions | TESTING | Floor 0→2 smoke; full Floor 0→5 campaign review pending |
| E5 | root + `/root/scene_art_integration` | Dungeon layout, themed scene art and connectivity | TESTING | 1,000 deterministic maps and per-floor backplate smoke pass |
| E6/E9 | `/root/gameplay_loop` | Inventory, graves, legacy switching and revival | TESTING | Base/raid/revival smoke passes; actual player-death playthrough pending |
| E7/E8 | `/root/gameplay_loop` | Recruitment, settlement, building, raid and camp repair | TESTING | Construction UI, raid integrity/reward, persistence and repair paths covered by smoke |
| A2/A3 | `/root/creature_artist` + `/root/creature_runtime_pipeline` | Enemy/Guardian pixel art and runtime action sheets | TESTING | Eight source sheets, directional action loader, gameplay hooks and smoke test pass; independent art review pending |
| A6 | `/root/environment_artist` + `/root/scene_art_integration` | Six biome scene plates and playable room integration | TESTING | Six generated-concept pixel backplates integrated; runtime capture exists |
| A1 | `/root/hero_cleric_art` | Wanderer, Keeper and cleric action art | IN_PROGRESS | Original concepts and runtime frame sheets in production |
| A7/A8/A9 | READY | VFX review, UI art and audio | BACKLOG | Current combat VFX/HUD are functional; needs benchmark review and audio implementation |
| Q3 | `/root/art_qa_review` | Independent source/in-engine Art QA | COMPLETE | v1/v2 review complete; repeat review required on v3 integrated scenes |
| Q1/Q2/Q4 | `/root/independent_runtime_qa` | Independent code, gameplay and build QA | IN_PROGRESS | Full tests pass; five-floor playthrough and actual combat path are under review |

## Dependencies
Foundation/importable scene → combat and persistence → game-loop orchestration → legacy/NPC/base systems → UI and content integration → independent QA/art review → desktop release build and full playthrough. Art proceeds in parallel with engineering. The browser build is preserved as legacy only and is not the formal product.
