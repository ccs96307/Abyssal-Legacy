#!/usr/bin/env python3
"""Pack a recorded CC0 sword pass and synthesize the meadow leaf cut Foley."""
import math
import random
import subprocess
import struct
import wave
from pathlib import Path

RATE = 44100
ASSETS = Path(__file__).resolve().parents[1]
SWORD_SOURCE = ASSETS / "source" / "SwordSwings_SamsterBirdies_353708_HQ.mp3"


def write_wav(path: Path, duration: float, render, seed: int) -> None:
    rng = random.Random(seed)
    n = round(RATE * duration)
    # One-pole smoothing damps the white-noise edge into a compact wind rush.
    state = 0.0
    values = []
    for i in range(n):
        t = i / RATE
        state += .22 * (rng.uniform(-1, 1) - state)
        values.append(render(t, state))
    peak = max(abs(v) for v in values)
    pcm = b"".join(struct.pack("<h", round(max(-1, min(1, v / peak * .69)) * 32767)) for v in values)
    with wave.open(str(path), "wb") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(pcm)
    print(f"Wrote {path} ({duration:.3f}s, mono PCM16)")


def leaf_cut(t: float, noise: float) -> float:
    # Soft leafy snap with a papery flutter; deliberately little high-frequency energy.
    snap = math.sin(2 * math.pi * 148 * t) * math.exp(-t * 46) * .36
    flutter_env = math.exp(-((t - .046) / .027) ** 2) * .54
    rustle = noise * flutter_env
    secondary = math.sin(2 * math.pi * 310 * t) * math.exp(-((t - .075) / .035) ** 2) * .16
    return snap + rustle + secondary


def main() -> None:
    if not SWORD_SOURCE.exists():
        raise SystemExit(f"Missing licensed source recording: {SWORD_SOURCE}")
    subprocess.run([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-ss", "0.286", "-i", str(SWORD_SOURCE), "-t", "0.195",
        "-af", "afade=t=in:st=0:d=0.002,afade=t=out:st=0.145:d=0.050,lowpass=f=9000,volume=1.15",
        "-ac", "1", "-ar", str(RATE), "-c:a", "pcm_s16le", str(ASSETS / "Slash.wav")
    ], check=True)
    print(f"Wrote {ASSETS / 'Slash.wav'} from the first clean recorded pass (0.195s mono PCM16)")
    write_wav(ASSETS / "GrassCut.wav", .17, leaf_cut, 61247)


if __name__ == "__main__":
    main()
