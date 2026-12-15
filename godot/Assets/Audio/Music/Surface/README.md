# Surface music

Original instrumental compositions and synthesized instruments created for Abyssal Legacy. No external recordings or sample libraries are used.

| Track | Character |
| --- | --- |
| Title | Broad, lyrical fantasy theme |
| Camp | Gentle guitar-like arpeggios and a quiet reed melody |
| Wilderness | Dorian melody and moving plucked accompaniment |
| Town | Three-beat dance with a light bass pulse |
| Coast | Rolling triplets and sustained melodic phrases |
| Night | Sparse bells over soft sustained harmony |
| Workshop | Syncopated plucks and restrained percussion |

The Ogg files are stereo 44.1 kHz Vorbis. The renderer wraps note releases and reverberation across the loop boundary. Enable looping in the Godot audio stream import settings or on the loaded AudioStreamOggVorbis resource.

To regenerate, install Python 3, NumPy and FFmpeg with libvorbis, then run `python compose.py`. Pass one or more track names to render a subset, for example `python compose.py Town Coast`.
