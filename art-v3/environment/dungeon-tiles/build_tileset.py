from PIL import Image, ImageDraw
from pathlib import Path
import json

ROOT=Path('/home/clay/Projects/Project-Abyssal-Legacy')
SOURCE=Path('/home/clay/.codex/generated_images/01a22049-a6af-78e3-a1e2-00bdda1526ae/exec-3c515b06-bf4a-4b8b-b98e-f8bb9d481dc6.png')
OUT=ROOT/'godot/Assets/Art/DungeonTiles'
OUT.mkdir(parents=True,exist_ok=True)
# The generated 8x8 source includes thin dark separator gutters. Crop cell interiors
# explicitly, then nearest-neighbor downsample to preserve a crisp 48 px pixel-art grid.
xs=[(4,155),(161,314),(318,471),(476,630),(635,787),(792,942),(950,1103),(1108,1259)]
ys=[(2,154),(158,313),(318,473),(477,630),(634,787),(797,942),(950,1092),(1098,1242)]
src=Image.open(SOURCE).convert('RGBA')
assert src.size==(1263,1246),src.size
atlas=Image.new('RGBA',(8*48,8*48),(0,0,0,0))
for r,(y0,y1) in enumerate(ys):
 for c,(x0,x1) in enumerate(xs):
  tile=src.crop((x0,y0,x1+1,y1+1)).resize((48,48),Image.Resampling.NEAREST)
  atlas.alpha_composite(tile,(c*48,r*48))
atlas.save(OUT/'Abyssal_Dungeon_Atlas_48.png',optimize=True)
# Keep the full generated source for provenance and higher-resolution later rework.
src.save(OUT/'Abyssal_Dungeon_Atlas_Source.png',optimize=True)
# Label sheet for art review and editor reference. This is not used in game.
labels={
 '0':['slate_floor_a','slate_floor_cracked','rune_floor_circle','rune_floor_diamond','slate_floor_chips','rune_floor_border','mossy_floor','rubble_scatter'],
 '1':['mossy_floor_b','shallow_water_floor','bloodstained_floor','skull_bone_floor','rune_floor_arc','iron_grate_floor','rune_floor_square','rune_floor_cross'],
 '2':['wall_moss_top_a','wall_moss_top_cap','wall_moss_top_b','wall_top_masonry','wall_arch_double','wall_banner','wall_carved_face','wall_shrine'],
 '3':['wall_plain_moss','wall_cracked','wall_ivy','wall_rune','wall_torch_amber','wall_torch_teal','wall_shield','wall_chain'],
 '4':['wall_floor_transition','stone_stairs','arch_open_door','arch_wood_door','collapsed_arch','wall_recess','wall_pedestal','arch_iron_gate'],
 '5':['wall_edge_corner_inner','wall_edge_corner_outer','wall_edge_t','wall_edge_t_reversed','wall_edge_straight','wall_pillar_segment','wall_edge_corner_right','wall_circular_wall'],
 '6':['stone_pedestal','broken_stone_column','rubble_pile','wooden_crates','ornate_urn_tall','broken_urn','urn_pair','brazier_lit'],
 '7':['floor_grate','rune_floor_circle_alt','spike_trap','rune_floor_moon','altar_with_banner','stone_sarcophagus','horned_skull','teal_crystal']}
manifest={'asset':'Abyssal_Dungeon_Atlas_48.png','source':'Abyssal_Dungeon_Atlas_Source.png','cell_size':[48,48],'columns':8,'rows':8,'source_style':'original generated high-detail dark pixel-art; nearest-neighbor reduced for 48 px runtime cells','cells':{f'{r},{c}':labels[str(r)][c] for r in range(8) for c in range(8)}}
(OUT/'atlas_manifest.json').write_text(json.dumps(manifest,indent=2))
# Preview sample room, using actual tiles as opaque autotile-like chunks.
preview=Image.new('RGBA',(24*48,14*48),(5,7,16,255))
# floor variants arranged to form subtle patchwork while avoiding a visibly repeated grid
floor_tiles=[atlas.crop((c*48,r*48,(c+1)*48,(r+1)*48)) for r,c in [(0,0),(0,1),(0,4),(1,2),(1,4),(1,5),(3,1)]]
for y in range(2,12):
 for x in range(2,22):
  ix=(x*13+y*7+(x*y)%5)%len(floor_tiles)
  preview.alpha_composite(floor_tiles[ix],(x*48,y*48))
# room walls: moss-capped top band plus continuous masonry around bounds
for x in range(2,22): preview.alpha_composite(atlas.crop((0,2*48,48,3*48)),(x*48,1*48))
for x in range(2,22): preview.alpha_composite(atlas.crop((3*48,2*48,4*48,3*48)),(x*48,12*48))
for y in range(1,13):
 preview.alpha_composite(atlas.crop((0,3*48,48,4*48)),(1*48,y*48))
 preview.alpha_composite(atlas.crop((0,3*48,48,4*48)),(22*48,y*48))
# focal props and doorway
for c,r,x,y in [(7,6,5,5),(4,6,17,5),(0,6,10,8),(4,3,4,1),(5,3,18,1),(7,7,13,9)]:
 preview.alpha_composite(atlas.crop((c*48,r*48,(c+1)*48,(r+1)*48)),(x*48,y*48))
# doorway over floor at north wall
preview.alpha_composite(atlas.crop((2*48,4*48,3*48,5*48)),(11*48,1*48))
preview=preview.resize((1152,672),Image.Resampling.NEAREST)
preview.save(OUT/'sample_room_preview.png',optimize=True)
print('wrote',OUT)
