#!/usr/bin/env python3
"""Split and size the isolated 4x3 CreativeTown furniture sheet."""
from collections import deque
from pathlib import Path
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'art-v3/creative-town/source/interior-furniture-master.png'
OUT=ROOT/'godot/Assets/Art/CreativeTown/Furniture'
COLS,ROWS=4,3
# Exact row-major source/registration order, target max footprint in 32px cells.
ITEMS=[
 ('bed',(1,2)),('bench',(2,1)),('table',(2,1)),('chair',(1,1)),
 ('chest',(1,1)),('bookshelf',(2,1)),('cabinet',(1,1)),('workbench',(2,1)),
 ('hearth',(2,1)),('rug',(2,2)),('lantern',(1,1)),('potted_plant',(1,1)),
]
# Native pixel bounds for a 32px floor grid and a roughly 45px adventurer.
# Floor occupancy stays separate from silhouette size.
NATIVE_BOUNDS = {
    'bed': (38, 59), 'bench': (50, 26), 'table': (42, 41),
    'chair': (19, 31), 'chest': (25, 23), 'bookshelf': (53, 46),
    'cabinet': (28, 26), 'workbench': (50, 40), 'hearth': (48, 44),
    'rug': (60, 38), 'lantern': (13, 19), 'potted_plant': (21, 24),
}


def _key_opaque_background(cell):
    """When a cell is opaque, clear only background-colored pixels connected to its border."""
    rgb=cell.convert('RGB'); px=rgb.load(); w,h=rgb.size
    corners=[px[0,0],px[w-1,0],px[0,h-1],px[w-1,h-1]]
    bg=max(set(corners),key=corners.count)
    pix=cell.load(); seen=bytearray(w*h); todo=deque()
    def close(color): return sum((int(color[i])-int(bg[i]))**2 for i in range(3))<=28**2
    for x in range(w): todo.extend((x,(h-1)*w+x))
    for y in range(h): todo.extend((y*w,(y+1)*w-1))
    while todo:
        idx=todo.popleft()
        if idx<0 or idx>=w*h or seen[idx]:continue
        x=idx%w;y=idx//w;seen[idx]=1
        if not close(px[x,y]):continue
        r,g,b=pix[x,y][:3];pix[x,y]=(r,g,b,0)
        for nx,ny in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
            if 0<=nx<w and 0<=ny<h and not seen[ny*w+nx]:todo.append(ny*w+nx)
    return cell


def _cell(sheet,index):
    col=index%COLS; row=index//COLS
    x0=round(col*sheet.width/COLS);x1=round((col+1)*sheet.width/COLS)
    y0=round(row*sheet.height/ROWS);y1=round((row+1)*sheet.height/ROWS)
    cell=sheet.crop((x0,y0,x1,y1)).convert('RGBA')
    if cell.getchannel('A').getextrema()==(255,255):cell=_key_opaque_background(cell)
    alpha=cell.getchannel('A');bbox=alpha.getbbox()
    if not bbox:raise ValueError(f'empty furniture cell {index+1}')
    # The source carries isolated colored flecks and alpha fringe at cell edges.
    # Keep the dominant silhouette component and its opaque pixel clusters only.
    w,h=cell.size;src=cell.load();seen=bytearray(w*h);largest=[]
    for start in range(w*h):
        x=start%w;y=start//w
        if seen[start] or src[x,y][3]<=16:continue
        seen[start]=1;stack=[start];component=[]
        while stack:
            idx=stack.pop();component.append(idx);cx=idx%w;cy=idx//w
            for ny in range(max(0,cy-1),min(h,cy+2)):
                for nx in range(max(0,cx-1),min(w,cx+2)):
                    j=ny*w+nx
                    if not seen[j] and src[nx,ny][3]>16:seen[j]=1;stack.append(j)
        if len(component)>len(largest):largest=component
    if not largest:raise ValueError(f'no visible furniture pixels in cell {index+1}')
    keep=bytearray(w*h)
    for idx in largest:keep[idx]=1
    for y in range(h):
        for x in range(w):
            if not keep[y*w+x]:src[x,y]=(0,0,0,0)
    return cell.crop(cell.getchannel('A').getbbox())


def _fit(sprite, name):
    max_width, max_height = NATIVE_BOUNDS[name]
    if name == 'bed':
        # Lengthen the mattress to read as an adult bed over two floor cells.
        size = (max_width, max_height)
    else:
        scale = min(max_width / sprite.width, max_height / sprite.height)
        size = (round(sprite.width * scale), round(sprite.height * scale))
    return sprite.resize(size, Image.Resampling.NEAREST)


def pack(check=False):
    if not SOURCE.exists():raise FileNotFoundError(f'Furniture source not found: {SOURCE}')
    sheet=Image.open(SOURCE).convert('RGBA')
    if sheet.width%COLS or sheet.height%ROWS:
        raise ValueError(f'Expected a clean 4x3 sheet, received {sheet.size}')
    if sheet.width//COLS!=sheet.height//ROWS:
        print(f'Note: source cells are rectangular: {(sheet.width//COLS,sheet.height//ROWS)}')
    OUT.mkdir(parents=True,exist_ok=True)
    paths=[]
    for index,(name,footprint) in enumerate(ITEMS):
        source_cell=_cell(sheet,index);sprite=_fit(source_cell, name)
        path = OUT / f'{name}.png'
        if check:
            if not path.exists():
                raise ValueError(f'Missing furniture sprite: {path}')
            with Image.open(path) as saved:
                if saved.size != sprite.size or saved.convert('RGBA').tobytes() != sprite.tobytes():
                    raise ValueError(f'Furniture sprite mismatch: {path}')
        else:
            sprite.save(path, optimize=True)
        paths.append(path)
        print(f'{name}: {sprite.width}x{sprite.height}px, max footprint {footprint[0]}x{footprint[1]} cells, bottom-center anchor ({sprite.width/2:g},{sprite.height}) -> {path}')
    return paths

if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    pack(parser.parse_args().check)
