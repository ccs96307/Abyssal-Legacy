# Environment art

## Room backdrops

`backgrounds/*_pixel.png` are the current concept-derived runtime candidates: six distinct full-screen environment compositions at **960×540**. Each source is an original generated concept kept in `concepts/raw/`. The source concepts are not shipped as runtime art. The deliverable images are deterministically cropped to 16:9, reduced to a 480×270 logical canvas, quantized to 64 colors without dithering, and enlarged 2× with nearest-neighbour sampling. This retains the concepts' layered materials and lighting while giving them a deliberate pixel grid.

Each composition leaves a broad central camera/play lane for actors and combat. Use the image as a static backplate below characters, enemies, and any interactive prop sprites. At a 960×540 Godot viewport, a `Sprite2D` at `(0, 0)` with centering disabled can display it at 1:1. Set the texture filter to nearest (project setting or `CanvasItem.TEXTURE_FILTER_NEAREST`) so scaling stays crisp. These images have no collision data and should not determine walkability.

`backgrounds/room_contact_sheet.png` and `tools/build_room_backdrops.py` are earlier procedural blockout plates, retained for layout comparison only. They are not the pixel-art backdrop candidates.

## Modular environment atlases

`atlases/*_environment.png` are authored 16×16 modular structural/prop atlases. See `asset_manifest.json` for sheet size and usage notes. They are intended for individually placed terrain accents and foreground props; they do not replace the room compositions.

## Rebuild

From the repository root, with Python 3 and Pillow installed:

```bash
python3 art-v3/tools/clean_room_concepts.py
python3 art-v3/tools/build_environment_atlases.py
python3 art-v3/tools/build_room_backdrops.py  # optional blockout comparison only
```

`backgrounds/pixel_room_manifest.json` records each runtime image, its raw concept source, dimensions, and content hashes. Cleanup is deterministic for a fixed Pillow version and fixed concept inputs. Image generation itself is not seeded or reproduced by these scripts.

## Provenance and limits

The six raw concepts were generated specifically for this project using the project owner's style reference for lighting and pixel-art direction. They do not reproduce its scene layout or assets. No third-party art is embedded. The final candidates are concept-derived raster pixels, not hand-retouched pixel clusters, and have not been integrated into or reviewed in a running game scene. The original 16px sheets are separate authored assets, not chopped from the room concepts.
