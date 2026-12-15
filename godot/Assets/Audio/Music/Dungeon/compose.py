#!/usr/bin/env python3
"""Original Abyssal Legacy dungeon scores. Requires Python 3, NumPy and ffmpeg.
Run: python compose.py [Catacombs|Stronghold|Caves|Necropolis|Threshold|Guardian]
Circular mixing and delay tails make each score loop without a fade at the seam.
"""
import math
import pathlib
import subprocess
import sys
import numpy as np

SR = 44100
# Scale offsets, chord roots in scale degrees, and short melodic cells in scale degrees.
SCORES = {
    "Catacombs": dict(bpm=72, root=50, scale=[0,2,3,5,7,8,10], chords=[0,5,3,4,0,2,5,4],
        motif=[(0,4,1.4),(1.75,3,.5),(2.5,2,1.1),(4,0,1.6),(6,2,.65),(7,1,.65)],
        lead="flute", pluck="lute", pulse=.0, density=.72),
    "Stronghold": dict(bpm=84, root=48, scale=[0,2,3,5,7,9,10], chords=[0,3,1,4,0,5,3,4],
        motif=[(0,0,.7),(1,2,.7),(2,4,1.2),(3.5,3,.5),(4,2,.8),(5,1,.7),(6,0,1.4)],
        lead="horn", pluck="lute", pulse=.65, density=.9),
    "Caves": dict(bpm=66, root=45, scale=[0,1,3,5,7,8,10], chords=[0,0,3,1,0,5,1,0],
        motif=[(0,4,1.6),(2,5,.8),(3,3,1.4),(5,1,.8),(6,0,1.7)],
        lead="bell", pluck="glass", pulse=.1, density=.55),
    "Necropolis": dict(bpm=70, root=47, scale=[0,2,3,5,7,8,11], chords=[0,3,5,4,0,2,3,4],
        motif=[(0,0,1.7),(2,2,1.2),(3.5,1,.5),(4,0,1.1),(5.5,-1,.65),(6.5,0,1.3)],
        lead="choir", pluck="bell", pulse=.25, density=.65),
    "Threshold": dict(bpm=76, root=53, scale=[0,2,3,5,7,9,10], chords=[0,3,5,2,0,1,3,4],
        motif=[(0,4,1.1),(1.5,5,.6),(2.5,4,1),(4,2,.9),(5.25,3,.6),(6,1,1.5)],
        lead="flute", pluck="glass", pulse=.2, density=.72),
    "Guardian": dict(bpm=104, root=43, scale=[0,1,3,5,7,8,10], chords=[0,0,5,4,0,3,1,4],
        motif=[(0,0,.6),(.75,0,.35),(1.5,4,.65),(2.5,3,.6),(3.25,1,.5),(4,0,.7),(5,2,.6),(6,1,.6),(7,0,.7)],
        lead="horn", pluck="lute", pulse=1.0, density=1.0),
}

def note_number(score, degree, octave=0):
    scale = score["scale"]
    return score["root"] + scale[degree % 7] + 12 * (degree // 7 + octave)

def synth(kind, midi, duration, seed):
    rng = np.random.default_rng(seed)
    length = duration + {"lute":.32,"glass":1.2,"bell":1.4,"flute":.18,"horn":.19,"choir":.35,"pad":.36,"bass":.18,"drum":.22,"tick":.09}[kind]
    n = max(8, round(length * SR))
    t = np.arange(n, dtype=np.float32) / SR
    f = 440 * 2 ** ((midi-69)/12)
    p = 2 * np.pi * f * t
    if kind == "lute":
        x = np.sin(p) + .42*np.sin(2*p)*np.exp(-t*4) + .20*np.sin(3*p)*np.exp(-t*7) + .10*np.sin(5*p)*np.exp(-t*14)
        x *= np.exp(-t*3.4)
    elif kind in ("bell","glass"):
        x = np.sin(p) + .38*np.sin(p*2.01)*np.exp(-t*2.8) + .23*np.sin(p*3.98)*np.exp(-t*5.2) + .13*np.sin(p*5.43)*np.exp(-t*8)
        x *= np.exp(-t*(2.4 if kind=="glass" else 1.65))
    elif kind == "flute":
        q = p + .12*np.sin(2*np.pi*5.1*t)*np.minimum(t*3,1)
        x = np.sin(q) + .16*np.sin(q*2) + .045*np.sin(q*3)
    elif kind == "horn":
        q = p + .07*np.sin(2*np.pi*4.2*t)
        x = .8*np.sin(q) + .38*np.sin(q*2) + .24*np.sin(q*3) + .10*np.sin(q*4) + .055*np.sin(q*5)
    elif kind in ("choir","pad"):
        q = .5*np.sin(p) + .25*np.sin(p*1.002) + .25*np.sin(p*.998)
        x = q + .24*np.sin(2*p) + .12*np.sin(3*p) + .06*np.sin(4*p)
    elif kind == "bass":
        x = np.sin(p) + .24*np.sin(2*p)*np.exp(-t*2) + .09*np.sin(3*p)*np.exp(-t*4)
    elif kind == "drum":
        q = 2*np.pi*(f*t + 48*(1-np.exp(-t*27))/27)
        x = (np.sin(q) + .16*rng.standard_normal(n)*np.exp(-t*32)) * np.exp(-t*15)
    else:
        noise = rng.standard_normal(n).astype(np.float32)
        x = (noise - np.roll(noise,1)) * np.exp(-t*55) * .35
    attack = {"pad":.17,"choir":.13,"flute":.045,"horn":.04,"drum":.003,"tick":.002}.get(kind,.007)
    env = np.minimum(t/attack,1)
    release = max(.04, length-duration)
    env *= np.clip((length-t)/release,0,1)
    # smooth note release for sustained voices
    if kind in ("flute","horn","choir","pad","bass"):
        env *= .82 + .18*np.exp(-t*3)
    return (x*env).astype(np.float32)

def render(name, score, output):
    beat = 60 / score["bpm"]
    # 16 bars: eight-bar form, then a varied reprise.
    bars = 24 if name == "Guardian" else 16
    frames = round(bars*4*beat*SR)
    mix = np.zeros((frames,2), np.float32)
    seed = list(SCORES).index(name)*100000 + 17
    rng = np.random.default_rng(seed)
    def add(at, dur, degree, octave, kind, level, pan):
        nonlocal seed
        seed += 1
        x = synth(kind, note_number(score,degree,octave), dur*beat, seed) * level
        gains = np.array([math.sqrt((1-pan)/2), math.sqrt((1+pan)/2)],np.float32)
        start = round(at*beat*SR) % frames
        # Tails that cross the end are added at the start of the loop.
        offset = 0
        while offset < len(x):
            count = min(frames-start, len(x)-offset)
            mix[start:start+count] += x[offset:offset+count,None]*gains
            offset += count
            start = 0
    chords = score["chords"]
    for bar in range(bars):
        root = chords[bar % 8]
        base = bar*4
        add(base, 3.55, root, -2, "bass", .20, -.10)
        if score["pulse"] > .5:
            add(base+2, 1.45, root+4, -2, "bass", .12, -.10)
        # Sustained chord voicings, with gently alternating inversion.
        voicing = [root+2,root+4,root+7] if bar%2==0 else [root+4,root+7,root+9]
        for degree,pan in zip(voicing,[-.58,.30,.62]):
            add(base, 3.45, degree, -1, "pad", .035 if name!="Necropolis" else .047, pan)
        subdivisions = [0,.5,1.5,2,2.75,3.5] if score["pulse"]>.5 else [0,1,2,3]
        for i,sub in enumerate(subdivisions):
            if rng.random() > score["density"]:
                continue
            degree = root + [0,4,2,7,4,2][(i+bar)%6]
            add(base+sub, .38, degree, 0, score["pluck"], .092, -.48 if i%2 else .38)
        if score["pulse"] > .2:
            for sub in ([0,1.5,2,3.5] if score["pulse"]>.8 else [0,2]):
                add(base+sub,.13, -5,-2,"drum", .13*score["pulse"], -.08)
        if name=="Guardian":
            for sub in [.5,1,1.5,2.5,3,3.5]:
                add(base+sub,.05,0,1,"tick",.034,.48)
    for phrase in range(bars//2):
        start = phrase*8
        shift = [0,0,2,0,0,1,2,-1][phrase%8]
        for at,degree,dur in score["motif"]:
            add(start+at,dur,degree+shift,1,score["lead"],.115 if name!="Guardian" else .13, .08)
        if phrase%8 in (1,3,5,7):
            for at,degree in [(5.5,4),(6.5,2),(7.25,0)]:
                add(start+at,.35,degree,0,"bell",.040,-.63)
    # Stereo early reflections, wrapped to retain a continuous tail at loop boundary.
    dry = mix.copy()
    for delay,amount in [(.083,.12),(.137,.09),(.223,.07),(.371,.045),(.527,.03)]:
        shift = round(delay*SR)
        mix += np.roll(dry[:,::-1],shift,axis=0)*amount
    del dry
    rms = float(np.sqrt(np.mean(mix*mix)))
    peak = float(np.max(np.abs(mix)))
    gain = min(.087/max(rms,1e-8), .65/max(peak,1e-8))
    gain *= 10 ** ({"Caves": 2.5, "Necropolis": 0.8}.get(name, 0) / 20)
    gain = min(gain, .65/max(peak,1e-8))
    mix *= gain
    pcm = np.asarray(np.clip(mix,-1,1)*32767,dtype="<i2")
    subprocess.run(["ffmpeg","-hide_banner","-loglevel","error","-y","-f","s16le","-ar",str(SR),"-ac","2","-i","pipe:0","-c:a","libvorbis","-q:a","6",str(output)], input=pcm.tobytes(),check=True)
    print(f"{name}: {frames/SR:.2f}s, RMS {20*math.log10(rms*gain):.1f} dBFS, peak {20*math.log10(peak*gain):.1f} dBFS",flush=True)

if __name__=="__main__":
    directory = pathlib.Path(__file__).resolve().parent
    for name in (sys.argv[1:] or SCORES):
        render(name,SCORES[name],directory / (name+".ogg"))
