"""Render original, deterministic inventory sounds from synthetic resonances."""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUTPUT = Path(__file__).resolve().parents[1]
# Inharmonic modes, with decay rates in inverse seconds.
MODES = {
    "Jewelry": [(1920, .32, 32), (2867, .23, 43), (4241, .15, 67)],
    "Weapon": [(447, .24, 29), (1061, .27, 41), (2381, .20, 54), (3683, .12, 76)],
    "Armor": [(182, .40, 39), (399, .25, 48), (873, .18, 61), (1518, .14, 82)],
    "Cloth": [(113, .25, 63), (267, .18, 78), (516, .09, 91)],
    "Potion": [(712, .30, 32), (1289, .22, 46), (2194, .19, 61), (3267, .10, 79)],
}


def render(material, action):
    rng = random.Random(material + action)
    duration = {"Move": .095, "Place": .15, "Equip": .21}[action]
    pitch = {"Move": 1.08, "Place": .91, "Equip": 1.0}[action]
    # A second, quieter contact distinguishes fastening equipment.
    contacts = [(0, 1)]
    if action == "Equip":
        contacts.append((.068, .48))
    if action == "Place":
        contacts.append((.035, .18))
    samples = []
    low_noise = 0
    for i in range(round(RATE * duration)):
        t = i / RATE
        noise = rng.uniform(-1, 1)
        low_noise += .20 * (noise - low_noise)
        value = 0
        for start, strength in contacts:
            age = t - start
            if age < 0:
                continue
            attack = min(1, age * 2400)
            modes = sum(amplitude * math.sin(math.tau * hz * pitch * age)
                        * math.exp(-decay * age) for hz, amplitude, decay in MODES[material])
            grit = (low_noise if material == "Cloth" else noise) * math.exp(-age * 125)
            if material == "Cloth":
                grit *= 2.2
            if material == "Potion":
                modes += .12 * math.sin(math.tau * (410 * age - 410 * age * age)) * math.exp(-age * 30)
            value += strength * attack * (modes + .22 * grit)
        samples.append(value * min(1, (duration - t) * 100))
    peak = max(abs(s) for s in samples)
    with wave.open(str(OUTPUT / f"Inventory{material}{action}.wav"), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(b"".join(struct.pack("<h", round(s * 22000 / peak)) for s in samples))


if __name__ == "__main__":
    for material in MODES:
        for action in ("Move", "Place", "Equip"):
            render(material, action)
