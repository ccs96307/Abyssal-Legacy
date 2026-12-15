#!/usr/bin/env python3
"""Original procedural fantasy score. Requires numpy and ffmpeg (libvorbis).
Run: python compose.py [Title Camp Wilderness Town Coast Night Workshop]
All notes and synthesized instruments are original. Audio tails wrap at loop end.
"""
from pathlib import Path
import math
import subprocess
import sys
import wave
import tempfile
import numpy as np

HERE = Path(__file__).resolve().parent
SR = 44100
# Scale degrees are MIDI semitone intervals relative to the tonic.
MAJOR = [0,2,4,5,7,9,11]
DORIAN = [0,2,3,5,7,9,10]
MINOR = [0,2,3,5,7,8,10]
# tempo, tonic, mode, chord roots, lead, accompaniment, percussion, seed
SCORES = {
    'Title': (84, 62, MAJOR, [0,5,3,4, 0,2,3,4, 5,3,0,4, 3,1,4,0], 'flute','harp', .35, 12),
    'Camp': (76, 60, MAJOR, [0,3,0,4, 5,3,1,4, 0,5,3,0, 1,3,4,0], 'reed','guitar', .12, 23),
    'Wilderness': (91, 57, DORIAN, [0,3,0,4, 0,5,3,4, 3,0,6,4, 0,3,4,0], 'flute','harp', .42, 34),
    'Town': (104, 62, MAJOR, [0,4,5,3, 0,3,1,4, 5,2,3,0, 1,3,4,0], 'reed','guitar', .5, 45),
    'Coast': (82, 65, MAJOR, [0,3,5,4, 0,1,3,4, 5,3,0,4, 1,3,4,0], 'flute','harp', .23, 56),
    'Night': (68, 55, MINOR, [0,5,2,6, 0,3,5,6, 2,5,0,6, 3,2,6,0], 'bell','harp', .08, 67),
    'Workshop': (96, 59, DORIAN, [0,3,0,4, 5,3,1,4, 0,6,3,4, 0,3,4,0], 'reed','guitar', .55, 78),
}

def pitch(root, scale, degree):
    return root + scale[degree % 7] + 12 * (degree // 7)

def render(name):
    tempo, root, scale, progression, lead, pluck, perc, seed = SCORES[name]
    rng = np.random.default_rng(seed)
    beat = 60 / tempo
    # 24 bars with a contrasting reprise
    meter = 3 if name in ("Town", "Coast") else 4
    n = round(24 * meter * beat * SR)
    mix = np.zeros((n,2), dtype=np.float32)

    def add(start, midi, duration, instrument, volume, pan):
        if duration <= 0: return
        release = {'flute':.19,'reed':.15,'harp':.65,'guitar':.38,'bell':1.15,'pad':.42,'bass':.18}[instrument]
        t = np.arange(max(1, round((duration+release)*SR)), dtype=np.float64)/SR
        f = 440 * 2**((midi-69)/12)
        p = 2*np.pi*f*t
        if instrument == 'flute':
            phase = p + .045*np.sin(2*np.pi*5.0*t)*(1-np.exp(-t*5))
            s = np.sin(phase) + .19*np.sin(2*phase) + .065*np.sin(3*phase)
            attack = .085
        elif instrument == 'reed':
            s = np.sin(p) + .36*np.sin(2*p) + .18*np.sin(3*p) + .075*np.sin(4*p) + .035*np.sin(5*p)
            attack = .045
        elif instrument in ('harp','guitar'):
            decay = 2.5 if instrument == 'harp' else 3.5
            s = np.zeros_like(t)
            for k in range(1,8):
                s += np.sin(p*k*(1+.00016*k*k)) * np.exp(-t*decay*(1+.25*k)) / k**1.35
            attack = .005
        elif instrument == 'bell':
            s = (np.sin(p)*np.exp(-2*t) + .45*np.sin(p*2.01)*np.exp(-3*t)
                 + .22*np.sin(p*3.97)*np.exp(-4*t) + .12*np.sin(p*6.1)*np.exp(-6*t))
            attack = .008
        elif instrument == 'pad':
            s = .52*np.sin(p) + .24*np.sin(p*1.0013) + .17*np.sin(p*.9987) + .09*np.sin(2*p)
            attack = .34
        else:
            s = np.sin(p) + .26*np.sin(2*p)*np.exp(-2*t) + .12*np.sin(3*p)*np.exp(-3*t)
            attack = .035
        env = np.minimum(1,t/attack)
        end = np.maximum(0,t-duration)
        env *= np.maximum(0,1-end/release)**2
        s *= env * volume
        idx = (np.arange(len(t)) + round(start*SR)) % n
        angle = (pan+1)*np.pi/4
        np.add.at(mix[:,0], idx, (s*np.cos(angle)).astype(np.float32))
        np.add.at(mix[:,1], idx, (s*np.sin(angle)).astype(np.float32))

    def drum(start, kind, level, pan):
        dur = .24 if kind == 'low' else .085
        t = np.arange(round(dur*SR))/SR
        noise = rng.standard_normal(len(t))
        if kind == 'low':
            s = np.sin(2*np.pi*(72*t + 26*(1-np.exp(-t*22))/22)) * np.exp(-t*18)
            s += .07*noise*np.exp(-t*35)
        else:
            s = (noise - np.roll(noise,1))*.22*np.exp(-t*52)
        s *= np.minimum(1,t/.002) * np.minimum(1,(dur-t)/.02) * level
        idx = (np.arange(len(t))+round(start*SR)) % n
        a = (pan+1)*np.pi/4
        np.add.at(mix[:,0],idx,(s*np.cos(a)).astype(np.float32))
        np.add.at(mix[:,1],idx,(s*np.sin(a)).astype(np.float32))

    # Each entry is (beat within two bars, scale degree, duration in beats).
    # Different meters and rhythmic shapes give the environments their own character.
    themes = {
      'Title': [
        [(0,4,1.2),(1.5,3,.4),(2,2,1),(3.2,4,.6),(4,5,1.4),(5.7,4,.4),(6.2,2,1.5)],
        [(0,2,.9),(1,4,.8),(2,5,1.5),(4,4,1),(5.5,2,.5),(6,1,1.6)],
        [(0,4,1.1),(1.5,5,.4),(2,7,1),(3,5,.8),(4,4,1.4),(5.8,2,.4),(6.3,3,1.3)],
        [(0,2,.8),(1,1,.8),(2,0,1.4),(4,1,.8),(5,0,2.5)]],
      'Camp': [
        [(0,2,1.6),(2,1,.8),(3,0,1),(4,2,2),(6.5,1,.6),(7,0,.7)],
        [(0,4,1.4),(2,3,1),(4,2,2.5),(7,1,.7)],
        [(0,2,1.6),(2,4,1),(3.5,5,.5),(4,4,2),(6,2,1.3)],
        [(0,1,1.5),(2,2,.8),(3,1,.8),(4,0,3)]],
      'Wilderness': [
        [(0,0,.8),(1,4,.6),(2,3,1),(3.5,2,.4),(4,0,1.5),(6,2,.6),(7,4,.7)],
        [(0,5,1),(1,4,.5),(1.75,3,.5),(2.5,2,1),(4,4,1.3),(6,1,1.5)],
        [(0,7,1.3),(1.5,5,.5),(2,4,.7),(3,3,.7),(4,2,1),(5,3,.5),(6,4,1.4)],
        [(0,3,1),(1.5,2,.5),(2,1,1),(4,0,2.8)]],
      'Town': [
        [(0,4,.65),(1,2,.6),(2,4,.7),(3,5,1.4),(5,4,.7)],
        [(0,2,.65),(1,4,.65),(2,6,.65),(3,5,1),(4.5,4,1.1)],
        [(0,7,1),(1.5,6,.45),(2,5,.7),(3,4,.7),(4,2,.7),(5,4,.7)],
        [(0,3,1),(1,2,.7),(2,1,.7),(3,0,2.4)]],
      'Coast': [
        [(0,4,2.1),(2.7,3,.5),(3.3,2,1.5),(5,4,.8)],
        [(0,5,1.8),(2,4,.8),(3,2,2.4)],
        [(0,7,2.4),(2.7,5,.5),(3.3,4,1.6),(5,2,.8)],
        [(0,3,1.3),(1.7,2,.6),(2.5,1,.5),(3,0,2.7)]],
      'Night': [
        [(0,0,2.6),(4,4,2.7)],
        [(0,3,2),(3,2,1.1),(5,1,2.4)],
        [(0,7,2.8),(4,5,1.4),(6,4,1.4)],
        [(0,2,2),(3,1,1),(4,0,3.2)]],
      'Workshop': [
        [(0,0,.45),(.75,2,.45),(1.5,4,.65),(3,2,.5),(4,0,.5),(4.75,2,.5),(6,4,1)],
        [(0,3,.5),(1,5,.5),(2.25,4,.5),(3,2,.6),(4,1,1),(6,4,1)],
        [(0,4,.5),(.75,6,.5),(1.5,7,.7),(3,5,.5),(4,4,.5),(5,2,.5),(6,3,1)],
        [(0,2,.6),(1,1,.5),(2,4,.7),(3,1,.5),(4,0,2.7)]]
    }
    for bar in range(24):
        r = progression[bar % 16]
        at = bar * meter * beat
        chord = [r, r+2, r+4]
        for j,d in enumerate(chord):
            add(at, pitch(root-12,scale,d+7), (meter-.32)*beat, 'pad',
                .016 if name != 'Night' else .022, [-.6,0,.6][j])
        add(at, pitch(root-24,scale,r), 1.45*beat,'bass',.13,-.05)
        if name in ('Town','Coast'):
            add(at+1.9*beat,pitch(root-24,scale,r+4),.65*beat,'bass',.065,.05)
        elif name not in ('Night','Camp'):
            add(at+2.5*beat,pitch(root-24,scale,r+4),.8*beat,'bass',.075,.05)
        if name == 'Town':
            pattern = [(0,0),(1,1),(1,2),(2,1),(2,2)]
        elif name == 'Coast':
            pattern = [(0,0),(.33,1),(.67,2),(1,1),(1.33,2),(1.67,1),(2,0),(2.33,1),(2.67,2)]
        elif name == 'Night':
            pattern = [(0,0),(1.5,2),(3,1)]
        elif name == 'Camp':
            pattern = [(0,0),(.75,1),(1.5,2),(2.5,1),(3.25,2)]
        elif name == 'Workshop':
            pattern = [(0,0),(.75,2),(1.5,1),(2,0),(2.75,2),(3.5,1)]
        else:
            pattern = list(zip([k*.5 for k in range(8)], [0,2,1,2,0,1,2,1]))
        for k,(off,j) in enumerate(pattern):
            add(at+off*beat, pitch(root,scale,chord[j]), .28*beat,pluck,
                .045 if name=='Night' else .067, -.65 if k%2==0 else .48)
        if bar % 2 == 0:
            phrase = themes[name][(bar//2) % 4]
            for off,d,dur in phrase:
                add(at+off*beat, pitch(root+12,scale,d),dur*beat,lead,
                    .09 if lead!='bell' else .095,.12)
        if perc:
            hits = [(0,'low',.13,0),(2,'low',.085,0),(1,'tick',.055,.55),(3,'tick',.07,-.55),(3.5,'tick',.035,.5)]
            if name == 'Town': hits = [(0,'low',.13,0),(1,'tick',.06,.55),(2,'tick',.06,-.55)]
            if name == 'Coast': hits = [(0,'low',.09,0),(1,'tick',.04,.55),(2,'tick',.04,-.55)]
            if name == 'Workshop': hits = [(0,'low',.12,0),(.75,'tick',.065,.55),(2,'low',.09,0),(2.75,'tick',.07,-.55),(3.5,'tick',.04,.5)]
            for off,kind,vol,pan in hits:
                drum(at+off*beat,kind,vol*perc,pan)
    # Circular early reflections preserve the loop boundary.
    dry = mix.copy()
    for delay,gain in [(0.071,.13),(.113,.10),(.173,.07),(.239,.045),(.331,.03)]:
        mix[:,0] += np.roll(dry[:,1],round(delay*SR))*gain
        mix[:,1] += np.roll(dry[:,0],round(delay*SR))*gain
    # Keep headroom while targeting comfortable background loudness.
    rms = float(np.sqrt(np.mean(mix.astype(np.float64)**2)))
    gain = min(.0754 / max(rms,1e-8), .54 / max(float(np.max(np.abs(mix))),1e-8))
    mix *= gain
    with tempfile.NamedTemporaryFile(suffix='.wav') as f:
        with wave.open(f.name,'wb') as w:
            w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes((np.clip(mix,-1,1)*32767).astype('<i2').tobytes())
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-i',f.name,'-c:a','libvorbis','-q:a','5',str(HERE/(name+'.ogg'))],check=True)
    print(name, round(n/SR,2), 's', 'peak', round(float(np.max(np.abs(mix))),3), flush=True)

if __name__ == '__main__':
    for name in sys.argv[1:] or SCORES:
        render(name)
