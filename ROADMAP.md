# Roadmap — internal development record

The controlling acceptance criteria are in `MVP_SPEC.md`; status and task ownership are in `docs/development/`.

## Delivered / in review
- [x] Preserve the old browser prototype without presenting it as the product.
- [x] Install project-local Godot 4.7.2 .NET and .NET 10.
- [x] Seeded floor geometry and themed procedural floor rendering for Floors 0–5.
- [x] Combat vertical slice: directional melee, dodge/stamina, damage/health, enemy telegraph/state behavior and phased boss attacks.
- [x] Original art direction and deterministic generation workflow, with asset list and contact sheet.
- [ ] Integrate approved animation/tile art into normal gameplay and conduct independent art review.
- [ ] Complete title/character/floor transition/objective/loot gameplay loop.
- [ ] Integrate atomic persistence and full save/reload behavior.

## Remaining critical path
1. Complete core gameplay assembly and authored-art integration.
2. Add distinct floor content, weapons/skills/affixes, loot/resources and readable encounter design.
3. Implement death, anchored graves, new-character lineage, item ownership/theft, cleric and player revival.
4. Implement buildable base, storage/crafting, NPC recruitment/simulation and goblin raids.
5. Add complete UI, lighting, VFX, music/ambience/SFX, audio mixing and accessibility settings.
6. Run property/generation/unit/integration/E2E tests, independent gameplay QA and Art Director/reviewer checks; fix findings.
7. Export a desktop build, launch it, capture genuine in-game evidence, complete all normal-flow scenarios and prepare release notes.

No task is DONE based only on code presence. See `docs/development/TASKS.md` and `docs/development/AGENT_EXECUTION_LOG.md`.
