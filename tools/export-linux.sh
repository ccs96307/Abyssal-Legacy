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
python3 "$ROOT/art-v3/creatures/rebuild_goblins.py" --check
python3 "$ROOT/art-v3/creatures/bats-authored/build_bats.py" --check
export DOTNET_ROOT="$ROOT/tools/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
export XDG_DATA_HOME="$ROOT/tools/godot-user-data"
GODOT="$ROOT/tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64"
OUT="$ROOT/release/linux/AbyssalLegacy.x86_64"
mkdir -p "$(dirname "$OUT")"
"$ROOT/tools/dotnet/dotnet" build "$ROOT/godot/AbyssalLegacy.sln" -v:minimal
"$GODOT" --headless --editor --path "$ROOT/godot" --export-release "Linux/X11" "$OUT"
NOTICE_DIR="$(dirname "$OUT")/Licenses"
mkdir -p "$NOTICE_DIR"
cp "$ROOT/docs/licenses/Godot-and-components.txt" "$NOTICE_DIR/"
cp "$ROOT/godot/Assets/Audio/source/README.txt" "$NOTICE_DIR/Sword-Swings-CC0.txt"
cp "$ROOT/godot/Assets/Fonts/OFL-NotoSansCJK.txt" "$NOTICE_DIR/"
cp "$ROOT/godot/Assets/Fonts/OFL-Cubic11.txt" "$NOTICE_DIR/"
cp "$DOTNET_ROOT/LICENSE.txt" "$NOTICE_DIR/Dotnet-LICENSE.txt"
cp "$DOTNET_ROOT/ThirdPartyNotices.txt" "$NOTICE_DIR/Dotnet-ThirdPartyNotices.txt"
install -m 755 "$ROOT/tools/play-campaign.sh" "$(dirname "$OUT")/PlayCampaign.sh"
install -m 755 "$ROOT/tools/play-town-lab.sh" "$(dirname "$OUT")/PlayTownLab.sh"
install -m 755 "$ROOT/tools/play-town-ruins.sh" "$(dirname "$OUT")/PlayTownRuins.sh"
install -m 755 "$ROOT/tools/play-architecture-study.sh" "$(dirname "$OUT")/PlayArchitectureStudy.sh"
install -m 755 "$ROOT/tools/visit-camp.sh" "$(dirname "$OUT")/VisitCamp.sh"
install -m 755 "$ROOT/tools/try-sword-reference.sh" "$(dirname "$OUT")/TrySwordReference.sh"
cp "$ROOT/godot/Assets/Art/SwordReference/CREDITS.txt" "$NOTICE_DIR/Calciumtrice-Warrior.txt"
cp "$ROOT/godot/Assets/Art/SwordReference/LPC_CREDITS.txt" "$NOTICE_DIR/LPC-Slash.txt"
cp "$ROOT/art-v3/third-party/lpc-slash/source/SELECTED_CREDITS.csv" "$NOTICE_DIR/LPC-Slash-Layers.csv"
cp "$ROOT/godot/Assets/Art/WorkshopLpc/CREDITS.txt" "$NOTICE_DIR/LPC-Workshop.txt"
cp "$ROOT/art-v3/third-party/lpc-workshop/SELECTED_CREDITS.csv" "$NOTICE_DIR/LPC-Workshop-Layers.csv"
cp "$ROOT/art-v3/creatures/rpgmaker/cast/NPC_NAMED_LAYERS.csv" "$NOTICE_DIR/LPC-Named-NPC-Layers.csv"
cp "$ROOT/art-v3/creatures/rpgmaker/cast/PROFESSION_LPC_LAYERS.csv" "$NOTICE_DIR/LPC-Profession-Layers.csv"
cp "$ROOT/art-v3/sunlit-camp/KEEPER_ILYRA.md" "$NOTICE_DIR/Keeper-Ilyra.md"
rm -f "$NOTICE_DIR/LPC-Keeper-Ilyra.md" "$NOTICE_DIR/LPC-Keeper-Ilyra.png"
mkdir -p "$NOTICE_DIR/LPC-Thrust-Art"
cp "$ROOT"/godot/Assets/Art/SwordReference/lpc_thrust_*.png "$NOTICE_DIR/LPC-Thrust-Art/"
chmod +x "$OUT"
printf 'Exported playable build: %s\n' "$OUT"
