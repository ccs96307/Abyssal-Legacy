# Abyssal Legacy — Game Design

This summary is subordinate to the full accepted directive in [`MVP_SPEC.md`](MVP_SPEC.md).

## Pillars

1. **The character may die. The world remembers.** Death carries persistent, recoverable consequences across new characters.
2. **Explore dangerous, distinct places.** Six themed floors (the entrance plus five labyrinth floors) contain memorable landmarks, secrets, enemy encounters, resources, and reachable exits.
3. **Combat rewards timing and preparation.** Read enemy tells, choose direction and weapon, evade at the right moment, manage stamina, and exploit recovery windows.
4. **Build safety and community.** Establish a functional base, store and craft, recruit survivors, defend residents, and create a place to return to.
5. **Pixel art is part of the product.** A coherent dark-fantasy identity, hand-tuned pixel clusters, animation, lighting, atmosphere, readable combat and strong UI are core acceptance requirements.

## World and floor plan

- Floor 0 — Labyrinth entrance: safe starting hub, carved gateway, guide, tutorial and first descent.
- Floor 1 — Abandoned dungeon: cells, stores, wet stone and weak slimes/rats/goblins. Teach combat, loot and first camp.
- Floor 2 — Goblin occupation: barricades and a lived-in camp; warriors, archers, leaders, stolen equipment and raid threat.
- Floor 3 — Gloom cave: irregular caverns, fungal light, water and webs; spiders, poison/slow, rare resources, settlers and clerics.
- Floor 4 — Necropolis: tombs and sanctuaries; armed skeletons, physical resistances, holy vulnerability, revival knowledge and ancient portals.
- Floor 5 — Abyssal sanctum: sealed arena and elite encounters. The Abyssal Guardian has readable melee, area and directional attacks plus multiple phases. Defeating it records the first milestone and keeps the world playable.

Maps are seeded and connected. Floor objectives differ. Unfixed maps regenerate on departure while stable floors and spatially anchored graves, bases and unique world objects persist. Players must physically reach deeper floors before using discovered portal links.

## Character and combat

New characters start at Floor 0 and receive randomized attributes and a distinct talent. Death does not transfer those stats to the next character. Action combat uses directional attacks with windup/recovery, hurt/attack areas, dodge, block, health/stamina/mana, status effects, distinct weapons, enemy behaviors, affixes and loot. The boss communicates attacks before impact and changes its pattern in later phases.

## Persistence and legacy loop

The world owns stable IDs for characters, items, enemies, NPCs, graves, structures, floors, portals and chronicle events. Automatic saves are atomic, versioned, validated and recoverable. Inventory ownership is canonical; an item can occupy exactly one location. Death stops input, records cause/killer, processes carried items and enemy theft, anchors a recoverable grave, updates history and saves once. A new character begins at the entrance. At a safe base, a cleric or learned player ability can resurrect a recovered character with materials obtainable before the boss. Restored characters retain identity and abilities but do not duplicate lost gear.

## Settlement

Players place beds, doors, walls, chests, workbenches, lights and a revival altar on walkable tiles. A flood-fill/closure rule validates a habitable base. NPCs have health, roles, needs/states, inventory and equipment; they can follow, settle, defend, flee and die. Goblin raids warn, arrive as enemies, damage buildings and threaten residents; defenses and repairs operate in the same world rather than resolving as a text-only event.

## Art and audio

Original assets follow [`docs/art/ART_BIBLE.md`](docs/art/ART_BIBLE.md). Tiles are 16 px at consistent nearest-neighbor scale; characters are animation sheets with cardinal movement, attack, hurt, death and role-appropriate actions. Materials, palette, outlines, lighting and silhouettes stay coherent across floor-specific palettes. VFX and audio communicate movement, hits, danger, portals, death, revival and boss phases. Generated images require cleanup, technical validation, integration, actual in-game inspection and independent review.

## Scope boundary

The first release targets Floors 0–5 and the complete legacy/base/revival/boss loop. Multiplayer, endless floors, full diplomacy/economy simulation, generational simulation, mod SDK and broad environmental destruction remain outside this phase.
