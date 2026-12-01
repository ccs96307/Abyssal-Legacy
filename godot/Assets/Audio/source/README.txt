Sword Swing source recording

"Sword Swings" by SamsterBirdies (Freesound sound 353708)
https://freesound.org/people/SamsterBirdies/sounds/353708/
Creative Commons Zero (CC0 1.0), confirmed on the source page.

The checked-in MP3 is the HQ preview served by Freesound's public CDN. The
packer extracts the first clean blade pass (0.286–0.481 seconds), downmixes it
to mono PCM16 at 44.1 kHz, applies a 2 ms fade-in, 50 ms fade-out, and 9 kHz
low-pass filter. The later fabric strike is excluded.

Rebuild with:
  python3 godot/Assets/Audio/tools/build_slash.py

Requires ffmpeg for the recorded sword pass. GrassCut.wav is synthesized by
the same packer from its fixed-seed Foley recipe.
