# Reference combat dodge animation

The two original roll paintings use the visual designs from the original weapon comparison as character references. The LPC actor is derived from the layers credited in `godot/Assets/Art/SwordReference/LPC_CREDITS.txt` under OGA-BY 3.0. The second actor is derived from Calciumtrice’s 4 Direction Animated Warrior under CC BY 4.0. These rolls are newly drawn additions.

`pack.py` packs six cels per direction, in down, left, right and up order. The standing and tucked poses share a scale within a facing. The actor starts and ends on the existing locomotion sheet’s origin. See the previously shipped author credits for the source artwork.

## Live LPC adventurer roll

The live hero uses `lpc_roll.png` in the campaign, workshop and two-weapon tryout. The 12 cels per facing include push-off, shoulder contact, inversion, heels coming through, planting and recovery. Row order is down, left, right and up. The neutral endpoints come from the live LPC idle sheet, and each pose is registered to the existing y=96 ground line.

The complete 16-cel ForwardRoll strips from all four cardinal directions in [Hormelz's Free 8-Directional Melee Character](https://hormelz.itch.io/8-directional-melee-character) were reviewed as motion references under the author's CC0 license. The comparison showed how the hips move over the shoulder and the heels pass the tucked head before recovery. [PixelFight's four-facing roll](https://pixelfight.itch.io/pixe-art-character-pack) and [Wildmark's side and head-on pose notes](https://csaf.itch.io/wildmark-actions-04) informed the four-direction approach. The game cels use the established LPC character and original ImageGen pose studies.

Run `python3 art-v3/creatures/pack_lpc_roll.py --check` to verify the packed runtime atlas.
