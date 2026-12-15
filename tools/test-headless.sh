#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_cast.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_merchant.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_lpc_humans.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/cast/pack_lpc_jobs.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/source/sword_action/prepare_keys.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/source/sword_action/prepare_vertical_keys.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/build_sword_motion.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/source/hero_v2/build_hero_v2.py" --check
python3 "$ROOT/art-v3/creatures/rpgmaker/build_hero_v2_swing.py" --check
python3 "$ROOT/art-v3/third-party/calciumtrice/pack_warrior.py" --check
python3 "$ROOT/art-v3/third-party/lpc-slash/extract.py" --check
python3 "$ROOT/art-v3/third-party/lpc-slash/pack_weapon_variants.py" --check
python3 "$ROOT/art-v3/hero-gear/pack_hero_gear.py" --check
python3 "$ROOT/art-v3/third-party/lpc-slash/build_thrust.py" --check
python3 "$ROOT/art-v3/third-party/lpc-workshop/pack_workshop_lpc.py" --check
python3 "$ROOT/art-v3/reference-rolls/pack.py" --check
python3 "$ROOT/art-v3/creatures/pack_lpc_roll.py" --check
python3 "$ROOT/godot/Art/tools/create_pixel_gear_icons.py" --check
python3 "$ROOT/tools/prepare_sunlit_camp_native.py" --check
python3 "$ROOT/art-v3/sunlit-camp/pack_ilyra.py" --check
python3 "$ROOT/art-v3/dungeon/chests/pack.py" --check
python3 "$ROOT/art-v3/dungeon/catacomb/pack.py" --check
python3 "$ROOT/art-v3/creative-town/prepare_woodland.py" --check
python3 "$ROOT/art-v3/creative-town/pack_building_tiles.py" --check
python3 "$ROOT/art-v3/creative-town/pack_furniture.py" --check
python3 "$ROOT/art-v3/creative-town/pack_profession_furniture.py" --check
python3 "$ROOT/art-v3/creative-town/pack_outdoor.py" --check
python3 "$ROOT/art-v3/overworld/pack_world_map.py" --check
python3 "$ROOT/art-v3/overworld/pack_region_art.py" --check
export DOTNET_ROOT="$ROOT/tools/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
GODOT="$ROOT/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64"
TEST_XDG="$(mktemp -d "${TMPDIR:-/tmp}/abyssal-legacy-headless-xdg.XXXXXX")"
trap 'rm -rf "$TEST_XDG"' EXIT
export XDG_DATA_HOME="$TEST_XDG"
"$ROOT/tools/dotnet/dotnet" build "$ROOT/godot/AbyssalLegacy.csproj" -v:minimal
"$ROOT/tools/dotnet/dotnet" run --project "$ROOT/godot-tests/Persistence/PersistenceSmoke.csproj"
"$GODOT" --headless --editor --path "$ROOT/godot" --quit
"$GODOT" --headless --path "$ROOT/godot" --script res://tests/qa_opening_input_playthrough.gd
for TEST in combat_scene_smoke.gd combat_mechanics_smoke.gd dungeon_enemy_variety_smoke.gd dungeon_ecology_smoke.gd combat_feedback_smoke.gd creature_animation_smoke.gd hero_cleric_animation_smoke.gd rpgmaker_charset_smoke.gd hero_equipment_visual_smoke.gd hero_loadout_live_smoke.gd dungeon_generation_stress.gd dungeon_growth_smoke.gd dungeon_growth_scene_smoke.gd dungeon_expanded_layout_smoke.gd dungeon_recall_smoke.gd dungeon_reentry_smoke.gd dungeon_topology_minimap_smoke.gd dungeon_wall_joins_smoke.gd environment_backplate_smoke.gd camp_atmosphere_smoke.gd camp_visit_smoke.gd shared_adventure_hud_smoke.gd game_loop_smoke.gd pickup_inventory_localization_smoke.gd inventory_camp_roundtrip_smoke.gd inventory_drop_quantity_smoke.gd qa_five_floor_progression.gd qa_live_melee_playthrough.gd base_raid_resurrection_smoke.gd death_save_restore_smoke.gd persistence_runtime_smoke.gd persistence_bridge_process_smoke.gd; do
  "$GODOT" --headless --path "$ROOT/godot" --script "res://tests/$TEST"
done
mkdir -p "$TEST_XDG/hero-legacy-style"
XDG_DATA_HOME="$TEST_XDG/hero-legacy-style" "$GODOT" --headless --path "$ROOT/godot" --script res://tests/hero_legacy_style_settings_smoke.gd
# These probes compare movement and contact at individual 60 Hz frames.
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/human_cast_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/enemy_redraw_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/enemy_pursuit_contact_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/dungeon_pressure_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/skeleton_archer_elite_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/enemy_body_separation_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/hero_attributes_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/potion_belt_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/gear_affixes_live_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/elite_affix_live_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/settings_database_smoke.gd
mkdir -p "$TEST_XDG/camera"
XDG_DATA_HOME="$TEST_XDG/camera" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/camera_zoom_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/workshop_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/workshop_armory_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/workshop_lpc_trials_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/creative_town_build_smoke.gd
# The outdoor input smoke starts from an empty town, separate from the furnished-room save.
mkdir -p "$TEST_XDG/creative-outdoors"
XDG_DATA_HOME="$TEST_XDG/creative-outdoors" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/creative_town_outdoor_smoke.gd
mkdir -p "$TEST_XDG/keys"
XDG_DATA_HOME="$TEST_XDG/keys" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/gameplay_keybindings_smoke.gd
mkdir -p "$TEST_XDG/music"
XDG_DATA_HOME="$TEST_XDG/music" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/expedition_music_smoke.gd
mkdir -p "$TEST_XDG/creative-residents"
XDG_DATA_HOME="$TEST_XDG/creative-residents" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/creative_town_residence_smoke.gd
mkdir -p "$TEST_XDG/profession-furniture"
XDG_DATA_HOME="$TEST_XDG/profession-furniture" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/creative_town_profession_furniture_smoke.gd
mkdir -p "$TEST_XDG/creative-editor"
XDG_DATA_HOME="$TEST_XDG/creative-editor" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/creative_town_editing_smoke.gd
mkdir -p "$TEST_XDG/overworld"
XDG_DATA_HOME="$TEST_XDG/overworld" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/overworld_campaign_smoke.gd
XDG_DATA_HOME="$TEST_XDG/surface-stockade" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/surface_streaming_stockade_smoke.gd
mkdir -p "$TEST_XDG/surface-geography"
XDG_DATA_HOME="$TEST_XDG/surface-geography" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/surface_geography_smoke.gd
XDG_DATA_HOME="$TEST_XDG/large-world" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/large_surface_world_smoke.gd
XDG_DATA_HOME="$TEST_XDG/climate-world" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/large_surface_world_smoke.gd -- --test-coupled-surface
ABYSSAL_AUTOSAVE_SMOKE=1 XDG_DATA_HOME="$TEST_XDG/surface-reroll" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/campaign_surface_reroll_smoke.gd
mkdir -p "$TEST_XDG/overworld-houses"
XDG_DATA_HOME="$TEST_XDG/overworld-houses" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/overworld_house_entry_smoke.gd
XDG_DATA_HOME="$TEST_XDG/current-world-houses" "$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/overworld_house_entry_smoke.gd -- --test-current-village
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/wood_prop_collision_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/dungeon_entry_from_title_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/settled_floor_repopulation_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/dungeon_loot_affixes_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/treasure_chest_live_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/dungeon_movement_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/floor_transition_view_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/hero_articulation_probe.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/hero_stroke_contact_smoke.gd
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/butterfly_flee_smoke.gd -- --camp
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/sword_reference_smoke.gd -- --sword-reference
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/expedition_hud_guard_smoke.gd
# Run the input-driven duel at fixed physics cadence without waiting on wall-clock rendering.
"$GODOT" --headless --fixed-fps 60 --path "$ROOT/godot" --script res://tests/qa_guardian_duel.gd
