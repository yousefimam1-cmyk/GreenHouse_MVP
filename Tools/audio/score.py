"""The Mazraa score: twelve original pieces and three stingers, written note by note in maqam degrees.
  python3 score.py OUT_DIR [piece ...]     writes 44.1 kHz wav + <piece>.notes.json (every note, for verify.py)
Phrase text: "degree:beats" separated by spaces. 0 = tonic, 7 = octave, r = rest; suffix ' grace from above, ^ grace from
below, ~ soft tremolo. Quarter tones: the half-flat steps are 150 / 350 / 1050 cents (24-tone Arab reference tuning)."""
import sys, json, os
import numpy as np
from scipy.io import wavfile
import synth as S
SR = S.SR

MAQAM = {
    'rast':     [0, 200, 350, 500, 700, 900, 1050],
    'bayati':   [0, 150, 300, 500, 700, 800, 1000],
    'hijaz':    [0, 100, 400, 500, 700, 800, 1000],
    'nahawand': [0, 200, 300, 500, 700, 800, 1000],
    'ajam':     [0, 200, 400, 500, 700, 900, 1100],
    'kurd':     [0, 100, 300, 500, 700, 800, 1000],
}
TONIC = {'C': 60, 'D': 62, 'F': 65, 'G': 67, 'A': 69, 'Bb': 70, 'E': 64}
SEND = {'oud': .30, 'qanun': .42, 'simsim': .28, 'ney': .55, 'rababa': .5, 'pad': .35, 'drum': .22, 'riqq': .3}
PAN = {'oud': -.18, 'qanun': .28, 'simsim': .2, 'ney': .08, 'rababa': -.25, 'drum': 0, 'riqq': .35}

class Piece:
    def __init__(s, name, maqam, tonic, bpm, bars, beats=4, tail=7, seed=1, t60=2.6):
        s.name, s.maqam, s.tonic, s.beat, s.bars, s.beats, s.t60 = name, maqam, TONIC[tonic], 60 / bpm, bars, beats, t60
        s.n = int((bars * beats * s.beat + tail) * SR); s.dry = np.zeros((s.n, 2)); s.wet = np.zeros((s.n, 2)); s.notes = []
        S.seed(seed); s.r = np.random.default_rng(seed + 500)
    def cents(s, deg, mq=None):
        q = MAQAM[mq or s.maqam]; return q[deg % 7] + 1200 * (deg // 7)
    def freq(s, deg, oct=0, mq=None): return 440 * 2 ** ((s.tonic - 69) / 12 + s.cents(deg, mq) / 1200 + oct)
    def at(s, bar, beat=0): return (bar * s.beats + beat) * s.beat
    def mix(s, y, t, inst, pan=None):
        i = max(0, int(t * SR)); m = min(len(y), s.n - i)
        if m <= 0: return
        if y.ndim == 1:
            p = PAN.get(inst, 0) if pan is None else pan; a = (p + 1) * np.pi / 4
            y = np.stack([y * np.cos(a), y * np.sin(a)], 1) * 1.2
        s.dry[i:i + m] += y[:m]; s.wet[i:i + m] += y[:m] * SEND[inst]
    def log(s, inst, f, t, d, mq): s.notes.append(dict(i=inst, f=round(float(f), 3), t=round(float(t), 3), d=round(float(d), 3), m=mq or s.maqam))
    def parse(s, text):
        out = []
        for tok in text.replace('|', ' ').split():
            d, b = tok.split(':'); orn = ''
            while b[-1] in "'^~": orn += b[-1]; b = b[:-1]
            out.append((None if d == 'r' else int(d), float(b), orn))
        return out
    def line(s, inst, bar, text, vel=.5, oct=0, beat=0, mq=None, pan=None, loose=.016, double=0):
        """A melodic phrase. Plucked instruments: one attack per note; ney / rababa: rests split it into breaths."""
        ev = s.parse(text); tot = sum(b for _, b, _ in ev); t = s.at(bar, beat); run = []; done = 0
        blow = S.ney if inst == 'ney' else S.rababa if inst == 'rababa' else None
        def flush():
            if run:
                t0 = run[0][0]; s.mix(blow([(a - t0, f, d) for a, f, d in run], vel * s.r.uniform(.92, 1.05)), t0, inst, pan); run.clear()
        for d, b, orn in ev:
            u = done / tot; arc = .78 + .3 * np.sin(np.pi * (u * .8 + .12))
            dur = b * s.beat * (1 + (.05 if u > .75 else 0) * 0)
            if d is None: flush()
            elif blow:
                f = s.freq(d, oct, mq)
                if "'" in orn or '^' in orn:
                    g = min(.11, dur * .2); f2 = s.freq(d + (1 if "'" in orn else -1), oct, mq); run.append((t, f2, g)); run.append((t + g, f, dur - g)); s.log(inst, f2, t, g, mq)
                else: run.append((t, f, dur))
                s.log(inst, f, t, dur, mq)
            else:
                fn = getattr(S, inst); f = s.freq(d, oct, mq); v = vel * arc * s.r.uniform(.88, 1.08); tt = t + s.r.normal(0, loose)
                if "'" in orn or '^' in orn:
                    f2 = s.freq(d + (1 if "'" in orn else -1), oct, mq); s.mix(fn(f2, .1, v * .5), tt - .085, inst, pan); s.log(inst, f2, tt - .085, .1, mq)
                if '~' in orn:
                    k = max(3, int(dur / .125)); 
                    for j in range(k):
                        s.mix(fn(f, .2, v * (.35 + .4 * np.sin(np.pi * (j + .5) / k)) * s.r.uniform(.85, 1.1)), tt + j * dur / k + s.r.normal(0, .006), inst, pan)
                    s.log(inst, f, tt, dur, mq)
                else:
                    s.mix(fn(f, dur, v), tt, inst, pan); s.log(inst, f, tt, dur, mq)
                    if double: s.mix(fn(f * 2 ** double, dur, v * .4), tt + .012, inst, pan); s.log(inst, f * 2 ** double, tt, dur, mq)
            t += b * s.beat; done += b
        flush()
    def pad(s, bar, bars, degs, vel=.12, oct=-1, mq=None, cut=900, attack=3., release=4.):
        fs = [s.freq(d, oct, mq) for d in degs]; t = s.at(bar); d = bars * s.beats * s.beat
        s.mix(S.pad(fs, d, vel, attack, release, cut), t, 'pad')
        for f in fs: s.log('pad', f, t, d, mq)
    def groove(s, bar, bars, pat, vel=.2, skip=.0, inst='drum'):
        """pat: one character per eighth: D T k . (and * riqq)."""
        for b in range(bars):
            for i, c in enumerate(pat):
                if c == '.' or (c != 'D' and s.r.random() < skip): continue
                t = s.at(bar + b, i * s.beats / len(pat)) + s.r.normal(0, .008); v = vel * s.r.uniform(.8, 1.1)
                if c == '*': s.mix(S.riqq(v * .5), t, 'riqq')
                else: s.mix(S.drum(c, v * (1 if c == 'D' else .45)), t, 'drum')
    def arp(s, inst, bar, bars, degs, vel=.25, oct=-1, mq=None, step=None, skip=.12):
        """Quiet broken accompaniment."""
        k = len(degs); step = step or s.beats / k
        for b in range(bars):
            for i, d in enumerate(degs):
                if d is None or (i and s.r.random() < skip): continue
                f = s.freq(d, oct, mq); t = s.at(bar + b, i * step) + s.r.normal(0, .014)
                s.mix(getattr(S, inst)(f, step * s.beat * 1.6, vel * (1.1 if i == 0 else .8) * s.r.uniform(.85, 1.1)), t, inst); s.log(inst, f, t, step * s.beat, mq)
    def render(s):
        w = S.reverb(s.wet, s.t60)[:s.n]; y = s.dry + w * 1.0
        y = S.hp(y, 32); y = y - .18 * S.hp(y, 5000)                                  # a little less edge
        k = int(.02 * SR); y[:k] *= np.linspace(0, 1, k)[:, None]
        f = int(4.5 * SR); y[-f:] *= (np.cos(np.linspace(0, np.pi / 2, f)) ** 2)[:, None]   # always ends in silence
        return y

# ------------------------------------------------------------------ the pieces. The farm's own tune (THEME) comes back in several of them.
THEME_A = "4:1.5 3:.5 2:1 3:1 | 1:1^ 0:3"
THEME_B = "0:1 2:1 4:1.5 5:.5 | 4:2.5' 3:.5 2:1 | 1:1 2:.5 1:.5 0:2"
THEME_C = "7:1.5 6:.5 5:1 4:1 | 5:1 4:.5 3:.5 4:2 | 3:1 2:1 1:1 2:1 | 0:4"

def title():
    p = Piece('title', 'rast', 'D', 66, 35, seed=11)
    p.pad(0, 6, [0, 4, 7], .13); p.line('oud', 0, "0:2 4:2 | 7:4", .42, -1, beat=2)
    p.line('oud', 3, THEME_A, .55); p.line('oud', 5, "r:1 0:1 1:.5 2:.5 1:1 | 0:4", .4, -1)
    p.pad(6, 6, [0, 4, 9], .12); p.arp('oud', 7, 5, [0, 4, 7, 4], .24)
    p.line('ney', 7, THEME_B + " r:1", .34); p.groove(7, 5, 'D..k.T..', .16)
    p.line('ney', 10, THEME_A, .32); p.pad(12, 4, [3, 7, 9], .12)
    p.line('qanun', 12, THEME_C, .36, double=0); p.arp('oud', 12, 3, [3, 7, 9, 7], .22); p.arp('oud', 15, 1, [0, 4, 7, 4], .22); p.groove(12, 4, 'D..k.T.k', .17)
    p.pad(16, 4, [0, 4, 7], .13); p.line('oud', 16, "r:2 4:.5 5:.5 4:1 | 3:1 2:1 3:2' | 2:.5 1:.5 0:3", .42); p.line('qanun', 18, "r:2 7:1 9:1 | 11:4~", .16)
    p.pad(20, 4, [4, 8, 11], .10); p.arp('oud', 20, 4, [4, 8, 11, 8], .2, -2 + 1); p.line('ney', 20, "8:2 7:1 6:1 | 7:1.5 5:.5 4:2 | 4:1 5:1 6:1 5:1 | 4:3 r:1", .33); p.groove(20, 8, 'D..k.T..', .16)
    p.pad(24, 5, [0, 4, 7], .13); p.line('oud', 24, THEME_B, .5, double=1); p.line('qanun', 24, "7:4 | 9:4 | 11:2 9:2 | 7:4", .13); p.arp('oud', 24, 4, [0, 4, 7, 4], .2)
    p.line('ney', 27, "r:2 4:1 5:1 | 4:2 2:2 | 1:1 0:3", .28)
    p.pad(29, 5, [0, 4, 7], .12, release=6); p.line('oud', 30, "4:1.5 3:.5 2:1 1:1 | 0:4", .42); p.line('oud', 32, "0:1 4:1 7:2 | 7:4", .3, -1); p.line('qanun', 33, "7:.5 9:.5 11:3", .15)
    return p

# ---- Najd: open, sparse, one voice at a time
def najd_dawn():
    p = Piece('najd_dawn', 'bayati', 'D', 54, 26, seed=21, t60=3.4)
    p.pad(0, 9, [0, 4], .13, cut=700); p.line('ney', 1, "0:3 2:1 | 3:3' r:1 | 2:1 1:1 0:2", .34)
    p.line('oud', 5, "0:1 3:1 4:2 | 3:4", .34, -1); p.line('ney', 7, "4:2 5:1 4:1 | 3:2 2:1^ 3:1 | 2:.5 1:.5 0:3", .33)
    p.pad(10, 7, [3, 7], .12, cut=700); p.line('oud', 11, "3:1 4:.5 5:.5 6:2 | 5:1 4:1 3:2", .4)
    p.line('ney', 13, "7:3 6:1 | 5:1 6:.5 5:.5 4:2 | 3:4", .32); p.line('oud', 16, "3:.5 2:.5 1:1 0:2", .32)
    p.pad(17, 8, [0, 4, 7], .12, release=6, cut=700); p.line('oud', 18, "4:1.5 3:.5 2:1 3:1 | 1:1^ 0:3", .42); p.line('ney', 21, "2:1 3:2 2:1 | 1:1.5 2:.5 0:2", .3)
    p.line('oud', 24, "0:1 4:1 7:2", .28, -1)
    return p

def najd_day():
    p = Piece('najd_day', 'bayati', 'G', 72, 38, seed=22)
    o = -1
    p.line('oud', 0, "0:1 0:.5 3:.5 4:2 | 3:.5 2:.5 1:1 0:2", .5, o); p.pad(2, 7, [0, 4], .09, -2 + 1 + 0, cut=650)
    p.groove(3, 6, 'D...T..k', .15, .2); p.line('oud', 3, "3:1 4:.5 3:.5 2:1 3:1 | 2:.5 1:.5 0:3", .48, o); p.line('oud', 6, "4:1 5:.5 4:.5 3:1.5 2:.5 | 3:2' 1:1 2:1 | 0:4", .48, o)
    p.line('ney', 10, "4:2 3:.5 4:.5 5:1 | 4:3 r:1 | 3:1 2:.5 3:.5 1:1 2:1 | 0:3 r:1", .26); p.pad(10, 5, [0, 4], .09, cut=650); p.arp('oud', 10, 4, [0, None, 4, 3], .26, o)
    p.groove(15, 8, 'D...T..k', .16, .2); p.line('oud', 15, "7:1.5 6:.5 5:.5 4:.5 5:1 | 4:3 r:1 | 5:.5 4:.5 3:1 4:.5 3:.5 2:1 | 3:4", .5, o); p.pad(15, 5, [3, 7], .08, cut=650)
    p.line('oud', 20, THEME_A, .48, o); p.line('oud', 22, "r:2 0:.5 1:.5 2:1 | 3:2~ 2:1 1:1 | 0:4", .42, o)
    p.line('rababa', 26, "0:2 1:.5 2:.5 3:1 | 4:3 r:1 | 3:1 2:1 1:1 2:1 | 0:3.5 r:.5", .17); p.pad(26, 5, [0, 4], .09, cut=650); p.arp('oud', 26, 4, [0, None, 4, None], .24, o)
    p.groove(31, 4, 'D...T...', .14, .1); p.line('oud', 31, "4:1 3:.5 2:.5 3:2 | 2:.5 3:.5 2:.5 1:.5 0:2 | 0:1 4:1 7:2 | r:1 4:1 0:2", .44, o); p.line('oud', 36, "0:4", .32, o - 0)
    return p

def najd_sunset():
    p = Piece('najd_sunset', 'hijaz', 'D', 58, 28, seed=23, t60=3.0)
    p.pad(0, 8, [0, 4], .13, cut=750); p.line('oud', 1, "0:1.5 1:.5 2:2 | 3:1 2:.5 1:.5 0:2", .44); p.line('rababa', 4, "4:3 3:1 | 2:1.5 3:.5 1:2 | 0:3.5 r:.5", .2)
    p.pad(8, 5, [3, 7], .12, cut=750); p.line('oud', 8, "3:.5 4:.5 5:1 4:2' | 3:1 4:1 2:2", .42); p.line('ney', 10, "4:1 5:.5 6:.5 7:2 | 6:1 5:1 4:2 | r:1", .3)
    p.pad(13, 6, [0, 4, 7], .12, cut=750); p.groove(13, 6, 'D.......', .13); p.line('oud', 13, THEME_B, .45); p.line('rababa', 16, "7:2 5:1 4:1 | 3:1 4:.5 3:.5 2:2 | 1:1 0:3", .19)
    p.pad(20, 7, [0, 4], .12, release=7, cut=700); p.line('ney', 20, "2:1.5 3:.5 4:2 | 3:1 2:1 1:2", .28); p.line('oud', 22, "2:1 1:1 0:2 | r:2 0:1 4:1 | 3:1 2:.5 1:.5 0:2", .38); p.line('oud', 26, "0:4", .3, -1)
    return p

def najd_night():
    p = Piece('najd_night', 'kurd', 'D', 50, 25, seed=24, t60=3.8)
    p.pad(0, 7, [0, 4, 7], .12, cut=550, attack=4); p.line('qanun', 1, "7:1 9:1 11:2 | r:4 | 10:1 9:1 7:2", .22, 0)
    p.line('oud', 5, "0:2 4:2 | 3:1 2:1 0:2", .34, -1); p.pad(8, 5, [3, 7, 9], .11, cut=550); p.line('ney', 8, "4:3 3:1 | 2:2 3:1 1:1 | 0:3 r:1", .24, 0)
    p.line('qanun', 11, "11:1 10:.5 9:.5 7:2 | r:2 9:2", .2); p.pad(13, 5, [5, 9, 11], .10, cut=550, oct=-2 + 1); p.line('oud', 13, "5:1.5 4:.5 3:2 | 4:4", .34, -1); p.line('qanun', 15, "9:1 8:1 7:2 | 6:2 7:2", .2)
    p.pad(18, 6, [0, 4, 7], .12, release=7, cut=550); p.line('ney', 18, "0:2 2:1 3:1 | 2:1 1:1 0:2", .23); p.line('oud', 20, "4:1.5 3:.5 2:1 3:1 | 1:1 0:3", .3, 0); p.line('qanun', 23, "7:1 11:1 14:2", .15)
    return p

# ---- The Delta: greener, warmer, more company
def delta_dawn():
    p = Piece('delta_dawn', 'rast', 'C', 58, 27, seed=31, t60=3.0)
    p.pad(0, 7, [0, 4, 7], .13); p.line('ney', 1, "0:1 1:1 2:2 | 3:1 2:1 1:2 | 0:3 r:1", .34); p.line('qanun', 4, "7:.5 9:.5 11:1 9:2 | r:1 8:1 7:2", .26)
    p.pad(7, 5, [3, 7, 10], .11); p.line('ney', 7, "4:2 5:1 4:1 | 3:1.5 4:.5 2:2", .33); p.line('qanun', 9, "4:.5 5:.5 6:.5 7:.5 9:2 | 8:1 7:3", .28)
    p.pad(12, 6, [0, 4, 7], .13); p.arp('qanun', 12, 5, [0, 4, 7, 9], .16, 0); p.line('oud', 12, THEME_B, .42, 0); p.line('ney', 15, "7:2 6:1 5:1 | 4:3 r:1", .32)
    p.pad(18, 4, [4, 8, 11], .10); p.line('qanun', 18, "8:1 9:.5 8:.5 7:1 6:1 | 5:1 6:1 4:2", .28); p.line('ney', 20, "4:1 3:1 2:1.5 1:.5 | 0:3.5 r:.5", .32)
    p.pad(22, 4, [0, 4, 7], .12, release=6); p.line('oud', 23, "0:1 2:1 4:2 | 2:1 0:3", .34); p.line('qanun', 25, "7:1 9:1 11:2", .2)
    return p

def delta_day():
    p = Piece('delta_day', 'rast', 'C', 80, 42, seed=32, t60=2.0)
    g = 'D..kT.k.'
    p.arp('simsim', 0, 4, [0, 4, 7, 4, 9, 7, 4, 7], .34, 0); p.pad(2, 6, [0, 4, 7], .09); p.groove(2, 6, g, .16, .15)
    p.line('simsim', 4, "2:.5 3:.5 4:1 3:.5 2:.5 1:1 | 2:1 1:.5 0:.5 0:2 | 4:.5 5:.5 4:1 3:.5 4:.5 2:1 | 1:1 2:.5 1:.5 0:2", .5, 1)
    p.arp('oud', 4, 4, [0, 4, 0, 4], .3, -1); p.pad(9, 8, [0, 4, 7], .09); p.line('ney', 9, "4:1.5 5:.5 6:1 5:1 | 4:3 r:1 | 3:1 4:.5 3:.5 2:1 3:1 | 1:3 r:1", .28); p.arp('simsim', 9, 8, [0, 4, 7, 4], .26, 0); p.groove(9, 8, g, .15, .2)
    p.line('ney', 13, "2:1 3:1 4:2 | 5:.5 4:.5 3:1 2:2 | 1:1 2:.5 1:.5 0:2 | r:4", .28)
    p.pad(18, 4, [3, 7, 9], .09); p.arp('oud', 18, 4, [3, 7, 3, 7], .28, -1); p.line('simsim', 18, "7:1 6:.5 5:.5 4:1 5:1 | 4:.5 3:.5 4:1 3:2 | 5:.5 4:.5 3:.5 2:.5 3:1 4:1 | 3:4", .46, 1); p.groove(18, 4, g, .16, .15)
    p.pad(22, 5, [0, 4, 7], .09); p.line('oud', 22, THEME_B, .5, 0); p.arp('simsim', 22, 4, [0, 4, 7, 4], .22, 0); p.line('oud', 25, "r:1 4:.5 3:.5 2:1 1:1 | 0:4", .42)
    p.line('qanun', 28, "7:1 8:.5 9:.5 8:1 7:1 | 6:.5 7:.5 5:1 4:2 | 4:.5 5:.5 6:1 7:1 5:1 | 4:4", .3); p.arp('oud', 28, 4, [0, 4, 7, 4], .26, -1); p.pad(28, 5, [0, 4, 7], .08)
    p.groove(33, 5, g, .15, .2); p.pad(33, 6, [0, 4, 7], .09, release=5); p.arp('oud', 33, 4, [0, 4, 0, 4], .28, -1); p.line('simsim', 33, "2:.5 3:.5 4:1 3:.5 2:.5 1:1 | 2:1 1:.5 0:.5 0:2 | 4:.5 5:.5 4:1 3:1 2:1 | 1:1 0:3", .46, 1)
    p.line('simsim', 38, "0:.5 4:.5 7:1 4:1 2:1 | 0:4", .36, 0); p.line('oud', 40, "0:4", .3, -1)
    return p

def delta_sunset():
    p = Piece('delta_sunset', 'bayati', 'D', 62, 30, seed=33, t60=2.8)
    p.pad(0, 7, [0, 4, 7], .13); p.line('ney', 1, "4:2 3:1 2:1 | 3:1.5 2:.5 1:1 0:1 | 0:3 r:1", .33); p.line('oud', 4, "0:1 2:.5 3:.5 4:2 | 3:1 2:1 0:2", .42)
    p.pad(7, 5, [3, 7, 9], .11); p.line('ney', 7, "5:1 6:1 7:2 | 6:.5 5:.5 4:1 5:2 | 4:3 r:1", .32); p.line('qanun', 10, "7:1 6:.5 5:.5 4:2 | 3:4", .28)
    p.pad(13, 8, [0, 4, 7], .12); p.groove(13, 8, 'D..k..T.', .13, .1); p.arp('oud', 13, 7, [0, 4, 7, 4], .22, -1); p.line('oud', 13, "7:1 6:1 5:1 4:1 | 5:.5 4:.5 3:3 | 4:1 3:.5 2:.5 3:1 1:1 | 0:4", .46)
    p.line('ney', 17, "0:1 2:1 3:2 | 4:1 3:.5 4:.5 5:1 4:1 | 3:1 2:1 1:1 2:1 | 0:3 r:1", .31)
    p.pad(22, 7, [0, 4], .12, release=6); p.line('qanun', 22, "4:1.5 3:.5 2:1 3:1 | 1:1 0:3", .28, 1); p.line('oud', 25, "3:1 2:1 1:1 2:1 | 0:4", .36); p.line('ney', 27, "0:2 2:1 1:1 | 0:3 r:1", .24)
    return p

def delta_night():
    p = Piece('delta_night', 'nahawand', 'C', 52, 25, seed=34, t60=3.4)
    p.pad(0, 6, [0, 4, 9], .12, cut=600, attack=4); p.arp('qanun', 1, 5, [0, 4, 7, 9], .15, 0); p.line('ney', 2, "4:3 3:1 | 2:1.5 1:.5 2:2 | 0:3 r:1", .27)
    p.pad(6, 4, [5, 9, 7], .11, cut=600); p.arp('qanun', 6, 4, [5, 7, 9, 7], .15, -1 + 0); p.line('oud', 7, "2:1 3:.5 4:.5 5:2 | 4:1 3:1 4:2", .34)
    p.pad(10, 4, [3, 7, 9], .11, cut=600); p.arp('qanun', 10, 4, [3, 7, 9, 7], .14, -1 + 0); p.line('ney', 10, "7:2 6:1 5:1 | 4:1 5:1 3:2 | 3:3 r:1", .26)
    p.pad(14, 6, [0, 4, 9], .12, cut=600); p.arp('qanun', 14, 5, [0, 4, 7, 9], .15, 0); p.line('oud', 15, THEME_B, .34)
    p.pad(20, 4, [0, 4, 7], .12, release=7, cut=550); p.line('ney', 20, "4:1.5 3:.5 2:1 1:1 | 0:3 r:1", .24); p.line('qanun', 22, "7:1 9:1 11:2 | 14:4", .16)
    return p

# ---- Both maps
def rain():
    p = Piece('rain', 'ajam', 'F', 60, 30, seed=41, t60=3.6)
    drop = [[7, 11, 9, 14], [5, 9, 12, 9], [3, 7, 10, 7], [4, 8, 11, 8]]
    chords = [[0, 4, 9], [5, 7, 9], [3, 5, 7], [4, 6, 8]]
    for k in range(7):
        c = k % 4; b = k * 4
        p.pad(b, 4, chords[c], .11, -1, cut=650); p.arp('qanun', b, 4 if k < 6 else 2, drop[c], .17, 0, skip=.3)
    p.line('ney', 5, "4:2 2:1 1:1 | 2:3 r:1", .24, 0); p.line('oud', 9, "7:1 6:.5 5:.5 4:2 | 3:1 2:1 3:2", .32, -1); p.line('ney', 13, "4:1 5:1 6:2 | 4:3 r:1", .24, 0)
    p.line('oud', 17, "4:1.5 3:.5 2:1 1:1 | 2:2 0:2", .34, -1); p.line('ney', 21, "9:2 8:1 7:1 | 8:1 7:.5 5:.5 4:2", .2, 0); p.line('oud', 26, "0:1 2:1 4:2 | 7:4", .28, -1)
    return p

def village():
    p = Piece('village', 'rast', 'G', 84, 44, seed=42, t60=1.8)
    g = 'D.*T..k*'; o = -1
    p.groove(0, 2, g, .15); p.arp('oud', 0, 2, [0, 4, 7, 4], .34, o)
    A = "4:.5 3:.5 2:.5 3:.5 4:1 2:1 | 3:.5 2:.5 1:1 2:2 | 2:.5 1:.5 0:1 1:.5 2:.5 1:1 | 0:4"; B = "7:1 6:.5 5:.5 6:1 4:1 | 5:.5 4:.5 3:1 4:2 | 3:.5 4:.5 3:.5 2:.5 1:1 2:1 | 0:4"
    for b, inst, ph, oc, v in ((2, 'oud', A, o, .5), (6, 'qanun', A, 0, .3), (11, 'oud', B, o, .48), (15, 'ney', B, 0, .26), (24, 'simsim', A, 0, .46), (28, 'qanun', B, 0, .3), (33, 'oud', A, o, .48), (37, 'ney', A, 0, .24)):
        p.line(inst, b, ph, v, oc)
    for b in (2, 6, 11, 15, 24, 28, 33, 37):
        p.groove(b, 4, g, .15, .15); p.pad(b, 4, [0, 4, 7] if b not in (11, 28) else [3, 7, 9], .08, -1); p.arp('oud', b, 4, [0, 4, 0, 4] if b not in (11, 28) else [3, 7, 3, 7], .2, o)
    p.line('oud', 20, "0:1 1:.5 2:.5 3:1 4:1 | 5:1 4:.5 3:.5 2:2 | 1:1 0:3", .42, o); p.pad(19, 5, [0, 4], .09); p.line('oud', 41, "4:.5 3:.5 2:1 1:1 | 0:4", .4, o); p.line('qanun', 42, "r:1 7:.5 9:.5 11:2", .2, -1 + 1)
    return p

def fields():
    p = Piece('fields', 'ajam', 'D', 68, 34, seed=43)
    p.arp('oud', 0, 3, [0, 4, 7, 9], .34, -1); p.pad(1, 6, [0, 4, 7], .11); p.line('qanun', 3, "9:1 8:.5 7:.5 8:2 | 7:1 5:1 4:2", .3); p.arp('oud', 3, 4, [0, 4, 7, 4], .24, -1)
    p.line('ney', 5, "2:1 4:1 5:2 | 4:3 r:1", .28); p.pad(8, 4, [5, 9, 7], .10); p.arp('oud', 8, 4, [5, 9, 7, 9], .24, -2 + 1); p.line('qanun', 8, "7:1.5 8:.5 9:2 | 8:1 7:1 5:2", .28); p.line('ney', 10, "4:1 5:.5 4:.5 2:2 | 1:3 r:1", .28)
    p.pad(13, 4, [3, 7, 9], .10); p.arp('oud', 13, 4, [3, 7, 9, 7], .24, -1); p.line('ney', 13, "5:2 4:1 3:1 | 4:1.5 3:.5 2:2 | 3:1 2:1 1:1 2:1 | 1:3 r:1", .28); p.groove(13, 4, 'D..k..T.', .13, .1)
    p.pad(18, 6, [0, 4, 7], .11); p.line('oud', 18, THEME_B, .46); p.line('qanun', 21, "7:.5 8:.5 9:1 11:2 | 9:4", .22); p.arp('oud', 18, 5, [0, 4, 7, 4], .2, -1); p.groove(18, 5, 'D..k..T.', .13, .1)
    p.pad(25, 7, [0, 4, 7], .11, release=6); p.line('ney', 25, "4:2 2:1 1:1 | 2:1.5 1:.5 0:2 | r:4", .26); p.line('oud', 28, "0:1 2:1 4:1 5:1 | 4:2 2:2 | 1:1 0:3", .36); p.line('qanun', 32, "7:1 9:1 11:2", .2)
    return p

# ---- stingers (tonic D Rast, the theme's first notes: they sit on top of silence or a ducked piece)
def sting_goal():
    p = Piece('sting_goal', 'rast', 'D', 96, 2, tail=3.2, seed=51, t60=1.8)
    p.line('oud', 0, "0:.5 2:.5 4:.5 7:2", .5, loose=.006); p.line('qanun', 0, "r:1.5 7:.25 9:.25 11:2", .28, loose=.006); p.pad(0, 1.4, [0, 4, 7], .12, attack=.5, release=2.5); return p
def sting_harvest():
    p = Piece('sting_harvest', 'rast', 'D', 92, 4, tail=3.6, seed=52, t60=2.2)
    p.line('oud', 0, "4:.75 3:.25 2:.5 3:.5 | 4:1 7:1 | 9:3", .52, loose=.006, double=1); p.line('ney', 1, "4:1 5:.5 6:.5 | 7:3 r:.5", .3); p.line('qanun', 2, "7:.25 9:.25 11:.25 9:.25 11:.25 14:2", .24, loose=.006)
    p.groove(0, 2, 'D.kTD.T*', .2); p.pad(0, 3, [0, 4, 7], .13, attack=.6, release=3); return p
def sting_day():
    p = Piece('sting_day', 'rast', 'D', 72, 2, tail=3.4, seed=53, t60=2.4)
    p.line('qanun', 0, "4:.5 7:.5 9:3", .26, loose=.006); p.pad(0, 1.5, [0, 4], .10, attack=.8, release=3); return p

PIECES = [title, najd_dawn, najd_day, najd_sunset, najd_night, delta_dawn, delta_day, delta_sunset, delta_night, rain, village, fields]
STINGERS = [sting_goal, sting_harvest, sting_day]

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); want = sys.argv[2:]
    for fn in PIECES + STINGERS:
        if want and fn.__name__ not in want: continue
        p = fn(); y = p.render()
        wavfile.write(f'{out}/{p.name}.wav', SR, (y * .5).astype(np.float32))
        json.dump(dict(name=p.name, maqam=p.maqam, tonic=p.tonic, seconds=round(len(y) / SR, 2), notes=p.notes), open(f'{out}/{p.name}.notes.json', 'w'))
        print(p.name, round(len(y) / SR, 1), 's', len(p.notes), 'notes', 'peak', round(float(np.abs(y).max()), 3), flush=True)
