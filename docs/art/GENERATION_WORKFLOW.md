# Production art workflow

## Visual target
Use `product_owner_reference.png` as the level of finish and lighting language. `godot_quality_reference_generated.png` is an original concept variation, not runtime art. Both establish quality, composition, depth and light principles only; do not copy their scene, guardian, character or arrangement.

Target: crisp high-density pixel clusters with individual material response; a layered 3/4 top-down environment; dark architecture with readable mid-value floors; cool cyan/teal shafts and pools of light, restrained red/coral danger accents, warm torch/candle glows, contact shadows and controlled VFX. Preserve movement space and telegraph readability.

## Concept-to-runtime pipeline
1. **Design brief:** state gameplay role, silhouette/readability, materials, animation states, target dimensions, palette and biome-specific features.
2. **Concept candidates:** use a licensed or built-in image-generation workflow to explore original concepts; generate multiple variations for critical assets. Record tool/model, prompt, reference use and generation date. Concepts do not ship directly.
3. **Pixel construction:** redraw or clean each selected design as a coherent pixel sprite at the target logical resolution. Keep silhouette, shade clusters, material ramps and outline discipline intentional; remove painterly noise, stray pixels and inconsistent edges. Uncontrolled resize/quantization is not sufficient cleanup.
4. **Animation:** construct aligned state frames with consistent feet, scale, gear, palette and light direction. Verify frame-to-frame pose, weapon continuity and timing. For boss attacks, make windup, active pose, recovery, phase change, hit and death visibly distinct.
5. **Environment sets:** author distinct walkable floor, walls/corners/occluders, props and landmarks per biome. A recolor alone does not create a new floor. Review seams and collision/occlusion in a real room.
6. **Technical validation:** verify transparent alpha, integer cell dimensions, atlas boundaries, intended filters, no external fonts/assets without clearance, stable manifest and deterministic export.
7. **Godot integration:** import to intended filtering, build actual floor/actor scenes, use correct light layers/shadows and real UI scale.
8. **In-game review:** capture actual play at intended display scale, with actors, collisions, particles and UI present. Review multiple animation frames and combat timing, not only an asset sheet.
9. **Independent review:** compare evidence to the Product Owner benchmark. Fix defects before acceptance; update manifest and screenshots after each revision.

## Rejected shortcuts for production assets
- Do not use basic code-drawn rectangles/circles or randomized pixel noise as production art.
- Do not accept only a palette swap when the biome needs unique material and architecture.
- Do not ship raw image-generation outputs with painterly blur, broken forms, pseudo-text or unstable frames.
- Do not call a contact sheet, presentation board, or concept image a gameplay screenshot.
- Do not describe an animation as integrated until it plays in the actual scene.
