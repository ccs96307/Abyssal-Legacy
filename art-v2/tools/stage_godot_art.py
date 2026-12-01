#!/usr/bin/env python3
"""Copy authored v2 art into the Godot project without resampling any pixel assets."""
from pathlib import Path
import json, shutil, hashlib
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
GODOT=ROOT/'godot'
ASSET=ROOT/'art-v2'/'asset_manifest.json'
manifest=json.loads(ASSET.read_text())
mapping=manifest.get('godot_runtime_mapping',{})
if not mapping: raise SystemExit('No godot_runtime_mapping in art-v2/asset_manifest.json')
lookup={item['path']:item for item in manifest['files']}
staged=[]
for source, target in sorted(mapping.items()):
    src=ROOT/'art-v2'/source
    item=lookup[source]
    if not src.is_file(): raise SystemExit(f'Missing art source: {src}')
    if hashlib.sha256(src.read_bytes()).hexdigest()!=item['sha256']:
        raise SystemExit(f'Source hash differs from asset manifest: {source}')
    dst=GODOT/target
    dst.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(src,dst)
    staged.append({'source':source,'runtime_path':target,'size_px':item['size_px'],'sha256':item['sha256']})
# Pack the small icons and equal-cell effect strips for efficient Sprite2D/TileMap access.
icon_names=['sword','potion','grave','portal','armor','relic','heart']
icon_atlas=Image.new('RGBA',(4*24,2*24),(0,0,0,0))
for i,name in enumerate(icon_names):
    icon_atlas.alpha_composite(Image.open(ROOT/'art-v2'/'icons'/f'{name}.png').convert('RGBA'),((i%4)*24,(i//4)*24))
icon_atlas.save(GODOT/'Assets'/'Art'/'Icons'/'items_atlas.png',optimize=True)

fx_layout={'slash':{'row':0,'frames':5},'impact':{'row':1,'frames':4},'dodge':{'row':2,'frames':4}}
fx_atlas=Image.new('RGBA',(5*32,3*32),(0,0,0,0))
for name,layout in fx_layout.items():
    sheet=Image.open(ROOT/'art-v2'/'fx'/f'{name}_sheet.png').convert('RGBA')
    for col in range(layout['frames']):
        frame=sheet.crop((col*32,0,(col+1)*32,32))
        fx_atlas.alpha_composite(frame,(col*32,layout['row']*32))
fx_atlas.save(GODOT/'Assets'/'Art'/'FX'/'effects_atlas.png',optimize=True)

(GODOT/'Assets'/'Art'/'asset_runtime_manifest.json').write_text(json.dumps({
    'source_manifest':'../../art-v2/asset_manifest.json',
    'source_kind':manifest['source_kind'],
    'runtime_filter':'nearest; mipmaps disabled',
    'assets':staged,
    'generated_atlases':{
      'Assets/Art/Icons/items_atlas.png':{'cell_px':[24,24],'columns':4,'rows':2,'frames':icon_names},
      'Assets/Art/FX/effects_atlas.png':{'cell_px':[32,32],'columns':5,'rows':3,'animations':fx_layout}
    }
},ensure_ascii=False,indent=2)+'\n')
print(f'Staged {len(staged)} original, hash-verified pixel assets into godot/Assets/Art')
