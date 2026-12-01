# Godot combat integration contract

Namespace: `AbyssalLegacy.Combat`.

## Scene nodes
- Player movement/combat script attaches to a `CharacterBody2D` root. It owns velocity and calls `MoveAndSlide()` in its physics tick.
- Add a child `Node2D` named `WeaponPivot` (or set `WeaponPivotPath`) for the direction marker / slash animation hook.
- Add `HealthComponent` as a child node (or assign its path) to player, enemies, and boss.
- Enemy scripts attach to `CharacterBody2D`; target a `Node2D` group `player` by default.
- Visual code listens to the typed telegraph/attack/hit/death signals. Slash and hit-flash visuals are intentionally surfaced as hooks rather than tied to one sprite implementation.

## InputMap
Expected actions, configurable via exports:
`move_left`, `move_right`, `move_up`, `move_down`, `attack`, `dodge`.

## Damage semantics
`DamageInfo` identifies source, raw amount, and damage kind. `HealthComponent` clamps the applied amount, emits before/after HP in `Damaged`, and emits `Died` once. Targets can add `DamageTakenMultiplier` or armor mitigation in one place before extending the contract.

## Combat rhythm
Player melee is a single target sweep per attack with a short windup and recovery. Enemy attack flow is telegraph -> hit check -> recovery; damage is only dealt if the target remains in the indicated zone when the telegraph completes. Dodge grants short invulnerability through the player controller's `IsInvulnerable` signal/state. Boss changes cadence and attack pattern below half HP and emits phase/VFX hooks.

The current project does not yet expose a shared combat entity contract from the foundation task. These scripts remain decoupled and can be wired to its scene/data layer without editing core files.
