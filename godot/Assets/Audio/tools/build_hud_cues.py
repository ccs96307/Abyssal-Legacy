"""Render the original coin, guard and level-up cues without external samples."""
import random
import math
import struct
import wave
from pathlib import Path

RATE = 44_100
OUTPUT = Path(__file__).resolve().parents[1]


def strike(t, start, partials):
    age = t - start
    if age < 0:
        return 0
    attack = min(1, age * 2100)
    return attack * sum(volume * math.sin(math.tau * hz * age) * math.exp(-decay * age)
                        for hz, volume, decay in partials)


def render(name, duration, note):
    generator = random.Random(name)
    data = [note(i / RATE, generator.uniform(-1, 1)) for i in range(round(RATE * duration))]
    peak = max(abs(value) for value in data)
    with wave.open(str(OUTPUT / (name + ".wav")), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(b"".join(struct.pack("<h", round(sample * 24_000 / peak)) for sample in data))


def coins(t, noise):
    return (strike(t, 0, [(2486, .36, 48), (3733, .38, 58), (5391, .19, 122)])
            + strike(t, .046, [(2819, .34, 36), (4211, .23, 66), (6110, .12, 94)])
            + noise * .18 * (math.exp(-1800 * t) + (math.exp(-1200 * (t - .046)) if t > .046 else 0)))


def shield(t, noise):
    return (strike(t, 0, [(181, .59, 34), (387, .30, 45), (1127, .16, 31), (1991, .21, 43)])
            + noise * .44 * math.exp(-96 * t))


def level_up(t, _):
    events = ((0, 523.25), (.075, 659.25), (.152, 783.99), (.236, 1046.5))
    return sum(strike(t, at, [(hz, .25, 8), (hz * 2.01, .09, 14), (hz * 3, .055, 24)])
               for at, hz in events)


if __name__ == "__main__":
    render("Coins", .24, coins)
    render("ShieldBlock", .24, shield)
    render("LevelUp", .76, level_up)
