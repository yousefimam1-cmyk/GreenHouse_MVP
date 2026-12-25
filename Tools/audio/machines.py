"""Machines, storm, new animals, building and crafting hits for Mazraa. All synthesised, no recordings.
  python3 machines.py OUT_DIR
Engine loops: every class has 7 (idle, then low / mid / high with and without load). A loop is a whole number of engine cycles
made in a ring (events and filters wrap round), so it repeats without a seam and its pitch is exactly its rpm."""
import sys, os, json
import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve
from synth import SR, bp, lp, hp
import sfx
from sfx import T, N, voice, edge, norm, put, loop, slow, grains
r = np.random.default_rng(23)

def ring_filter(x, curve):
    """Filter in a ring: curve(f) -> gain."""
    X = np.fft.rfft(x); return np.fft.irfft(X * curve(np.fft.rfftfreq(len(x), 1 / SR)), len(x))
def peaks(f, modes, floor=.05, top=5000):
    g = floor + sum(a / (1 + ((f - c) / w) ** 2) for c, w, a in modes); return g / (1 + (f / top) ** 4) * (f > 18)
def ring_noise(n, curve): x = ring_filter(r.standard_normal(n), curve); return x / x.std()

# cylinders, crank angles of firing (share of the 2-turn cycle), idle, max rpm, exhaust modes, knock (diesel clatter), roughness, top
CLASSES = {
    'tractor': dict(fire=[0, 1/3, 2/3], idle=800, top=2200, modes=[(62, 26, 1), (118, 40, .9), (240, 90, .5), (520, 200, .22)], knock=.55, rough=.16, cut=2600),
    'pickup':  dict(fire=[0, .25, .5, .75], idle=780, top=3900, modes=[(85, 35, 1), (170, 60, .8), (340, 120, .45), (800, 300, .2)], knock=.3, rough=.08, cut=3600),
    'petrol':  dict(fire=[0, .25, .5, .75], idle=820, top=5200, modes=[(95, 40, 1), (190, 70, .7), (420, 160, .4), (1100, 420, .2)], knock=.05, rough=.05, cut=4200),
    'truck':   dict(fire=[i / 6 for i in range(6)], idle=600, top=2100, modes=[(48, 20, 1.1), (96, 34, 1), (190, 70, .55), (430, 180, .25)], knock=.45, rough=.12, cut=2400),
    'small':   dict(fire=[0], idle=1400, top=5000, modes=[(130, 50, 1), (300, 110, .9), (620, 220, .6), (1500, 500, .35)], knock=.12, rough=.14, cut=5200),
    'bike':    dict(fire=[0], idle=1300, top=6500, modes=[(110, 45, 1), (240, 90, 1), (480, 170, .6), (1200, 420, .3)], knock=.08, rough=.10, cut=4600),
    'combine': dict(fire=[i / 6 for i in range(6)], idle=900, top=2100, modes=[(55, 24, 1), (125, 45, .9), (260, 100, .6), (700, 260, .35)], knock=.4, rough=.14, cut=3000),
}
POINTS = {'low': 1 / 3, 'mid': 2 / 3, 'high': 1}   # steps of equal ratio between idle and top

def engine(c, rpm, load, seconds=3.0):
    cyc = 120.0 / rpm; k = max(4, int(round(seconds / cyc))); n = int(round(k * cyc * SR)); per = n / k; y = np.zeros(n); clat = np.zeros(n)
    strength = 1 + c['rough'] * r.standard_normal(len(c['fire']))              # each cylinder has its own character, the same every turn
    w = int(SR * (.0028 if load else .0040) * (1200 / max(rpm, 1200)) ** .3); pulse = np.exp(-np.arange(w * 5) / w) * np.sin(np.pi * np.minimum(1, np.arange(w * 5) / (w * .5)) / 2)
    tick = np.exp(-np.arange(int(.004 * SR)) / (.0007 * SR))
    for j in range(k):
        for i, a in enumerate(c['fire']):
            at = (j + a) * per + r.normal(0, per * .0016); s = strength[i] * (1 + c['rough'] * .5 * r.standard_normal()) * (1 if load else .55)
            idx = (int(at) + np.arange(len(pulse))) % n; y[idx] += pulse * s
            idx = (int(at) + np.arange(len(tick))) % n; clat[idx] += tick * r.standard_normal(len(tick)) * s
    y -= y.mean(); y = ring_filter(y, lambda f: peaks(f, c['modes'], .06, c['cut'] * (1 if load else .6))); y /= y.std()
    clat = ring_filter(clat, lambda f: np.exp(-((f - 1900) / 1100) ** 2) + .4 * np.exp(-((f - 3600) / 900) ** 2)); clat /= clat.std()
    f = np.arange(n) * k / n; hum = np.sin(2 * np.pi * f * 5) * .06 + np.sin(2 * np.pi * f * 13 + 1) * .03        # belts, gears: whole turns, so they close too
    air = ring_noise(n, lambda q: np.exp(-((q - (500 + rpm * .12)) / 500) ** 2)) * (.10 + .10 * (rpm / c['top'])) * (1.5 if load else .8)
    v = y + clat * c['knock'] * (.55 if load else .3) + hum + air
    v = v / v.std() * (.17 if load else .11); m = np.abs(v).max(); return v if m < .8 else np.tanh(v / m * 1.5) / np.tanh(1.5) * .8

def layer(curve, s=4.0, rms=.12, am=None):
    n = int(s * SR); x = ring_noise(n, curve); u = np.arange(n) / n
    if am: x = x * (1 + sum(a * np.sin(2 * np.pi * k * u + p) for k, a, p in am))
    return x / x.std() * rms
def tones(parts, s=2.0, rms=.12):    # (frequency, level): rounded to whole turns of the ring
    n = int(s * SR); u = np.arange(n) / n; x = sum(a * np.sin(2 * np.pi * round(f * s) * u + i * 1.3) for i, (f, a) in enumerate(parts)); return x / x.std() * rms
def hits(rate, s, lo, hi, dec, rms):  # scattered knocks in a ring
    n = int(s * SR); y = np.zeros(n)
    for _ in range(int(rate * s)):
        d = int(r.uniform(.008, .03) * SR); p = r.integers(n); y[(p + np.arange(d)) % n] += r.standard_normal(d) * np.exp(-np.arange(d) / (dec * SR)) * r.uniform(.2, 1)
    y = ring_filter(y, lambda f: np.exp(-((f - (lo + hi) / 2) / (hi - lo)) ** 2)); return y / y.std() * rms
G = lambda c, w: (lambda f: np.exp(-((f - c) / w) ** 2))
def beat(rate, s, x, depth):   # rhythmic loading (knives, straw walkers)
    n = len(x); u = np.arange(n) / n; return x * (1 - depth + depth * np.abs(np.sin(np.pi * round(rate * s) * u)) ** 2)

def thunder(k):
    d = 7.5; n = int(d * SR); t = T(d); x = lp(N(d), 130) * 9 + lp(N(d), 60) * 10; e = np.zeros(n)
    for q in np.sort(r.uniform(0, 3.8, 9 + k)): e += r.uniform(.3, 1) * np.exp(-np.maximum(0, t - q) / r.uniform(.4, 1.3)) * (t > q) * np.minimum(1, np.maximum(0, t - q) / .12)
    return edge(norm(x * e, peak=.75), .3, 2.0)
def starter(small):
    d = 1.0 if not small else .7; t = T(d); w = 11 if not small else 16; y = (np.sin(2 * np.pi * 95 * t + 2 * np.sin(2 * np.pi * w * t)) * .5 + bp(N(d), 500, 2600) * .6) * (.55 + .45 * np.sin(2 * np.pi * w * t)); return edge(norm(y * (t < d - .02), peak=.5), .02, .25)
def shutdown(): d = 1.2; t = T(d); f = 34 * np.exp(-t * 1.6); y = np.sin(2 * np.pi * np.cumsum(f) / SR) ** 9 * np.exp(-t * 2.4); return edge(norm(lp(y + bp(N(d), 200, 900) * np.exp(-t * 6) * .3, 900), peak=.5), .01, .4)
def metal(fs, dec, noise, d=.6, peak=.6): t = T(d); return edge(norm(sum(np.sin(2 * np.pi * f * t + i) * np.exp(-t * dec * (1 + .4 * i)) / (1 + .4 * i) for i, f in enumerate(fs)) + bp(N(d), 900, 5200) * np.exp(-t * 60) * noise, peak=peak), .001, .15)
def hydraulic(): d = 1.1; t = T(d); e = np.sin(np.pi * t / d) ** .5; f = 310 + 60 * t; return edge(norm((np.sin(2 * np.pi * np.cumsum(f) / SR) * .4 + np.sin(4 * np.pi * np.cumsum(f) / SR) * .2 + bp(N(d), 900, 3200) * .5) * e, peak=.4), .05, .15)
def air(): d = .7; t = T(d); return edge(norm(hp(N(d), 1800) * np.exp(-t * 6.5), peak=.45), .003, .2)
def door(): d = .35; t = T(d); return edge(norm(np.sin(2 * np.pi * 88 * t) * np.exp(-t * 28) + bp(N(d), 300, 2200) * np.exp(-t * 55) + .5 * np.roll(bp(N(d), 1200, 3500) * np.exp(-t * 90), int(.05 * SR)), peak=.6), .001, .08)
def hammer(): y = np.zeros(int(.75 * SR)); [put(y, hit('wood') * g, q) for q, g in ((0, .8), (.2, 1), (.42, .9))]; return edge(norm(y, peak=.65))
def craft_done(): y = np.zeros(int(1.3 * SR)); put(y, hit('metal') * .35, 0); put(y, sfx.strum([293.66, 440], .07, .4)[:int(1.1 * SR)], .12); return edge(norm(y, peak=.45), .001, .3)
def hit(k):
    modes, dec, nz, lo, hi, d = {'wood': ([168, 402, 735, 1180], 30, .5, 500, 3200, .28), 'stone': ([1480, 2630, 4070], 60, .9, 1200, 6500, .22), 'metal': ([612, 1540, 2710, 4180], 8, .35, 1500, 7000, .7), 'earth': ([72, 118], 34, 1.2, 150, 1500, .3), 'plant': ([240], 80, 1.4, 1600, 7500, .24)}[k]
    t = T(d); y = sum(np.sin(2 * np.pi * f * r.uniform(.99, 1.01) * t) * np.exp(-t * dec * (1 + .5 * i)) / (i + 1) for i, f in enumerate(modes)); y += bp(N(d), lo, hi) * np.exp(-t * (24 if k in ('earth', 'plant') else 90)) * nz * 1.6; return edge(norm(y, peak=.65), .0008, .05)

def horse():
    d = 1.7; n = int(d * SR); t = T(d); f = 900 * np.exp(-t * .75) * (1 + .05 * np.sin(2 * np.pi * 11.5 * t)); ph = 2 * np.pi * np.cumsum(f) / SR; y = sum(np.sin(h * ph) / h ** .9 for h in range(1, 8)); y = bp(y, 500, 4200) * (.6 + .4 * np.sin(2 * np.pi * 11.5 * t)) + bp(N(d), 900, 4000) * .3
    return edge(norm(y * np.sin(np.pi * np.clip(t / d * 1.05, 0, 1)) ** .6, peak=.5), .03, .4)
def cat(): return voice(.75, 520, 470, [(1000, 260, 1), (2200, 420, .8), (3600, 600, .3)], breath=.03, rough=.4) * .7
def pigeon():
    y = np.zeros(int(1.9 * SR))
    for q in (0, .62, 1.2): d = .5; t = T(d); f = 330 + 70 * np.sin(np.pi * t / d); put(y, np.sin(2 * np.pi * np.cumsum(f) / SR) * (.6 + .4 * np.sin(2 * np.pi * 26 * t)) * np.sin(np.pi * t / d), q)
    return edge(norm(y, peak=.35))
def hoopoe():
    y = np.zeros(int(1.1 * SR))
    for q in (0, .22, .44): t = T(.13); put(y, np.sin(2 * np.pi * (505 * t)) * np.sin(np.pi * t / .13) ** .8, q)
    return edge(norm(y, peak=.4))
def egret(): return voice(.42, 210, 170, [(900, 300, 1), (1900, 500, .7)], 34, .7, .3, 3) * .55
def eagle():
    y = np.zeros(int(1.7 * SR))
    for q, d in ((0, .55), (.62, .4), (1.1, .5)): t = T(d); f = 2700 - 900 * (t / d); put(y, (np.sin(2 * np.pi * np.cumsum(f) / SR) + .3 * np.sin(4 * np.pi * np.cumsum(f) / SR)) * np.sin(np.pi * t / d) ** .7, q)
    return edge(norm(y, peak=.35), .01, .3)
def fox(): return voice(.45, 640, 480, [(1200, 350, 1), (2500, 600, .7)], breath=.4, rough=3) * .6
buffalo = lambda: voice(1.7, 98, 78, [(280, 130, 1), (600, 170, .6), (1500, 350, .15)], breath=.08, rough=1)

def everything():
    m = {}; loops = set(); meta = {}
    def L(k, x):
        pk = np.abs(x).max(); m[k] = x if pk < .8 else np.tanh(x / .5) * .5 / np.tanh(max(1, pk / .5)); m[k] = m[k] - m[k].mean(); m[k] = m[k] * min(1, .8 / np.abs(m[k]).max()); loops.add(k)   # no DC: it would thump when a loop starts
    for name, c in CLASSES.items():
        L(f'eng_{name}_idle', engine(c, c['idle'], False)); meta[f'eng_{name}_idle'] = c['idle'] / 120
        for p, u in POINTS.items():
            for on in (True, False):
                rpm = c['idle'] * (c['top'] / c['idle']) ** u; k = f"eng_{name}_{p}_{'on' if on else 'off'}"; L(k, engine(c, rpm, on)); meta[k] = rpm / 120
    pump = dict(CLASSES['small'], fire=[0], modes=[(95, 40, 1), (210, 80, .8), (480, 180, .4)], knock=.35, cut=2600)
    L('pump', norm(engine(pump, 1500, True, 4) + np.resize(hits(9, 4, 500, 1800, .006, .02), len(engine(pump, 1500, True, 4))), .14)); meta['pump'] = 1500 / 120
    L('gear_whine', tones([(420, 1), (426, .5), (843, .5), (1262, .22)])); L('cooling_fan', layer(G(420, 380), 3, .12, [(27, .25, 0), (54, .1, 1)])); L('cab_hum', tones([(58, 1), (116, .5), (174, .25), (61, .35)], 3, .13)); L('cab_rattle', hits(38, 4, 1500, 3800, .004, .08))
    L('panel_rattle', hits(60, 4, 1900, 5200, .005, .10)); L('wind_rush', layer(lambda f: 1 / (1 + (f / 420) ** 1.6) * (f > 60), 5, .12, [(2, .15, 0), (5, .1, 2)]))
    L('tyre_asphalt', layer(lambda f: np.exp(-((f - 750) / 420) ** 2) + .4 * np.exp(-((f - 180) / 120) ** 2), 4, .11)); L('tyre_gravel', layer(G(900, 800), 4, .06) + hits(140, 4, 1500, 5500, .003, .10))
    L('tyre_soil', layer(G(170, 160), 4, .11, [(6, .3, 0), (11, .2, 1)]) + hits(18, 4, 300, 1200, .012, .04)); L('tyre_sand', layer(lambda f: np.exp(-((f - 2600) / 1900) ** 2) + .35 * np.exp(-((f - 260) / 200) ** 2), 4, .09)); L('tyre_skid', norm(tones([(880, 1), (905, .7), (1320, .35)], 2, .1) + layer(G(1100, 300), 2, .06), .10))
    L('work_soil', layer(G(260, 240), 5, .11, [(4, .25, 0), (9, .25, 2), (15, .15, 1)]) + hits(16, 5, 900, 3200, .006, .06)); L('work_mow', beat(24, 4, layer(G(2100, 1400), 4, .13), .6) + tones([(196, 1), (392, .5)], 4, .04)); L('work_seed', layer(G(1500, 900), 4, .06, [(20, .5, 0)]) + hits(90, 4, 2500, 6000, .002, .05))
    L('work_spray', layer(lambda f: np.exp(-((f - 5200) / 2600) ** 2), 4, .08)); L('work_bale', beat(1.5, 4, layer(G(420, 380), 4, .13), .7) + beat(9, 4, layer(G(1500, 900), 4, .06), .5)); L('work_thresh', beat(13, 4, layer(G(520, 460), 4, .14), .45) + tones([(148, 1), (297, .5), (446, .3)], 4, .05) + hits(50, 4, 1800, 5000, .003, .04)); L('grain_flow', layer(lambda f: np.exp(-((f - 3800) / 1900) ** 2), 4, .10, [(3, .2, 0)]))
    n = SR; t = np.arange(n) / SR; L('reverse_beep', np.where(t < .5, np.sin(2 * np.pi * 1240 * t) * np.minimum(1, np.minimum(t, .5 - t).clip(0) / .008), 0) * .22)
    L('storm_wind', norm(loop(sum(bp(sfx.pink(19), a, b) * (.25 + slow(int(19 * SR), h) ** 1.5) * g for a, b, h, g in ((40, 260, .35, 1.2), (260, 700, .5, 1.2), (700, 1500, .8, .6))), 2.5), .13)); L('sand_hiss', norm(loop(hp(N(12), 2600) * (.25 + slow(int(12 * SR), .8) ** 2), 1.5), .07))
    for k in range(3): m[f'thunder{k}'] = thunder(k)
    m.update(start_diesel=starter(False), start_small=starter(True), engine_stop=shutdown(), hydraulic=hydraulic(), hitch_clank=metal([310, 742, 1390, 2280], 14, .9), gear_click=metal([920, 1710], 60, .8, .2, .3), air_release=air(), door=door(), build_place=hammer(), craft_done=craft_done(),
             buffalo=buffalo(), horse=horse(), cat=cat(), pigeon=pigeon(), hoopoe=hoopoe(), egret=egret(), eagle=eagle(), fox=fox(), **{'hit_' + k: hit(k) for k in ('wood', 'stone', 'metal', 'earth', 'plant')})
    return m, loops, meta

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); m, loops, meta = everything(); bad = 0; worst = 0
    for k, y in m.items():
        assert np.isfinite(y).all(), k; pk = np.abs(y).max(); ok = pk < .96; note = ''
        if k in loops:
            seam = abs(y[0] - y[-1]); ok &= seam <= np.abs(np.diff(y)).max() * 1.01
        else: ok &= max(abs(y[0]), abs(y[-1])) < .01
        if k in meta:    # engine order check: energy must sit on multiples of the cycle rate that belongs to the rpm
            n = len(y); Y = np.abs(np.fft.rfft(y)); cycles = round(n / SR * meta[k]); err = 1200 * abs(np.log2(cycles / (n / SR) / meta[k])); worst = max(worst, err); on = sum((Y[cycles * i] ** 2) for i in range(1, 60) if cycles * i < len(Y)) / (Y[1:cycles * 60] ** 2).sum(); ok &= on > .4; note = f' on engine orders {on:.0%}'
        bad += not ok
        if not ok or '-v' in sys.argv: print('ok ' if ok else 'BAD', f'{k:22}{len(y)/SR:5.2f}s peak {pk:.2f} rms {y.std():.3f}{note}')
        wavfile.write(f'{out}/{k}.wav', SR, y.astype(np.float32))
    json.dump(sorted(loops), open(out + '/loops.json', 'w')); print(len(m), 'sounds,', bad, 'bad, rpm error at most', round(worst, 2), 'cents'); sys.exit(bad > 0)
