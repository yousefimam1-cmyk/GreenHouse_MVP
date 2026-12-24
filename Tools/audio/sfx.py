"""World sound, foley and menu ticks for Mazraa, synthesised (no recordings, so no licence and no recognisable voices).
  python3 sfx.py OUT_DIR      loops are mono and seamless (the tail is cross-faded into the head)"""
import sys, os
import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve, lfilter
from synth import SR, bp, lp, hp, string, SIM
import synth as S
r = np.random.default_rng(7)
N = lambda s: r.standard_normal(int(s * SR))
def T(s): return np.arange(int(s * SR)) / SR
def loop(x, fade=1.0):
    k = int(fade * SR); n = len(x) - k; u = np.linspace(0, np.pi / 2, k); y = x[:n].copy(); y[:k] = x[:k] * np.sin(u) + x[n:n + k] * np.cos(u); return y
def slow(n, hz):   # smooth random curve 0..1
    k = max(4, int(n / SR * hz) + 4); from_ = np.linspace(0, n, k); c = np.interp(np.arange(n), from_, r.random(k)); w = max(3, int(SR / hz / 2)); return np.clip(fftconvolve(np.pad(c, (w // 2, w - w // 2 - 1), 'edge'), np.ones(w) / w, 'valid')[:n], 0, 1)
def norm(x, rms=None, peak=.8):
    x = x - x.mean()
    if rms: x = x * rms / np.sqrt((x ** 2).mean()); m = np.abs(x).max(); return x if m < peak else np.tanh(x / m * 1.2) / np.tanh(1.2) * peak
    return x * peak / np.abs(x).max()
def pink(s):
    return lfilter([.049922, -.095993, .050612, -.004408], [1, -2.494956, 2.017265, -.522189], N(s + .5))[int(.5 * SR):]
def edge(x, a=.002, b=.01):
    a, b = max(2, int(a * SR)), max(2, int(b * SR)); x = x.copy(); x[:a] *= np.linspace(0, 1, a); x[-b:] *= np.linspace(1, 0, b); return x
def put(y, x, t, g=1.):
    i = int(t * SR); m = min(len(x), len(y) - i)
    if m > 0 and i >= 0: y[i:i + m] += x[:m] * g

# ---------------------------------------------------------------- beds
def wind():
    s = 17; p = pink(s); a = slow(len(p), .28); b = slow(len(p), .5)
    y = lp(p, 380) * (.45 + a) * 1.2 + bp(p, 380, 1100) * (.15 + a ** 2) * .9 + bp(N(s), 520, 640) * a * b * .10
    return norm(loop(y, 2), .10)
def palms():   # dry fronds: many small rattles riding on gusts
    s = 14; n = int(s * SR); g = slow(n, .45) ** 1.6; y = bp(N(s), 1800, 7000) * g * .22
    for t in np.cumsum(r.exponential(.018, 900)):
        if t > s - .1: break
        k = int(t * SR); d = T(r.uniform(.01, .04)); put(y, bp(r.standard_normal(len(d) + 60), r.uniform(1500, 3500), r.uniform(4500, 8500))[:len(d)] * np.exp(-d * 160), t, g[k] * r.uniform(.3, 1.2))
    return norm(loop(y, 1.5), .07)
def crickets():
    s = 12.6; n = int(s * SR); t = T(s); y = np.zeros(n)
    for f, per, off, g, k in ((4180, .62, .1, 1, 3), (4620, .47, .33, .6, 4), (3890, .81, .5, .5, 3), (5050, .55, .2, .25, 2)):
        q = off
        while q < s - .2:
            for j in range(k): d = T(.026); put(y, np.sin(np.pi * d / .026) ** 2 * np.sin(2 * np.pi * f * d * (1 + .004 * np.sin(q))), q + j * .042, g * r.uniform(.75, 1))
            q += per * r.uniform(.96, 1.06) + (r.uniform(.5, 1.6) if r.random() < .06 else 0)
    y += np.sin(2 * np.pi * 6100 * t) * (np.sin(2 * np.pi * 38 * t) > 0) * .02 * slow(n, .3)
    return norm(loop(lp(y, 9000), .6), .05)
def croak(f, d, rate):
    t = T(d); ph = 2 * np.pi * f * t; pulse = np.clip(np.sin(2 * np.pi * rate * t), 0, 1) ** 2
    y = sum(np.sin(h * ph + h) * np.exp(-((f * h - 900) / 700) ** 2) for h in range(1, 14)); return y * pulse * np.sin(np.pi * t / d) ** .6
def frogs():
    s = 13; y = np.zeros(int(s * SR))
    for f, rate, per, g in ((165, 32, 1.45, 1), (212, 41, 1.9, .7), (142, 26, 2.6, .8), (258, 52, 2.2, .35)):
        q = r.uniform(0, 1)
        while q < s - .8: put(y, croak(f * r.uniform(.97, 1.03), r.uniform(.28, .5), rate), q, g * r.uniform(.6, 1)); q += per * r.uniform(.7, 1.4)
    return norm(loop(y, .8), .055)
def water():
    s = 13; n = int(s * SR); y = bp(N(s), 350, 2600) * (.16 + .06 * slow(n, 2)); 
    for q in np.cumsum(r.exponential(.028, 700)):
        if q > s - .15: break
        d = r.uniform(.02, .09); t = T(d); f = r.uniform(380, 1500); put(y, np.sin(2 * np.pi * (f * t + f * 1.6 * t * t)) * np.sin(np.pi * t / d) ** 2, q, r.uniform(.05, .4) * (600 / f) ** .5)
    return norm(loop(lp(y, 5200), 1.2), .07)
def rain():
    s = 15; n = int(s * SR); y = bp(N(s), 700, 9000) * (.2 + .05 * slow(n, .4)) + bp(N(s), 200, 700) * .10
    for q in r.uniform(0, s - .1, 1500):
        t = T(r.uniform(.004, .02)); put(y, np.sin(2 * np.pi * r.uniform(900, 4200) * t) * np.exp(-t * 260), q, r.uniform(.1, .7))
    return norm(loop(lp(y, 7500), 1.5), .08)
def murmur():   # a market far away: many formant babbles at once, no syllable of any language
    s = 16; n = int(s * SR); y = np.zeros(n); t = T(s)
    for v in range(22):
        f0 = r.uniform(95, 230); lg = f0 * 2 ** ((slow(n, 2.2) - .5) * .7); ph = 2 * np.pi * np.cumsum(lg) / SR; src = sum(np.sin(h * ph + h) / h for h in range(1, 12)) + .15 * r.standard_normal(n)
        env = np.clip(slow(n, 4.5) * 2 - .8, 0, 1) * (slow(n, .35) > .42); env = lp(env, 9); k = slow(n, 3.2); f1 = r.uniform(380, 640); a = bp(src, f1 * .75, f1 * 1.3); b = bp(src, f1 * 2, f1 * 2.9)
        y += (a * k + b * (1 - k) * .7) * env * r.uniform(.4, 1)
    ir = r.standard_normal(int(.9 * SR)) * np.exp(-T(.9) * 7); y = y / y.std() + fftconvolve(y, ir)[:n] / fftconvolve(y, ir)[:n].std() * .8
    return norm(loop(bp(y, 160, 2300), 2), .06)
def engine(rate, cyl_rough, lo, s=3.0):
    """Idle loop: whole number of firings, so it loops exactly. Pitch follows the revs in the game."""
    n = int(s * SR); t = np.arange(n + SR // 10) / SR; ph = t * rate; k = np.floor(ph).astype(int); amp = 1 + cyl_rough * np.array([.0, -.5, .35, -.2])[k % 4]; u = (ph % 1) / rate
    pulse = np.exp(-u * 95) * np.sin(2 * np.pi * lo * u) * amp; y = pulse + .35 * np.exp(-u * 45) * np.sin(2 * np.pi * lo * .52 * u) * amp
    y += bp(r.standard_normal(len(t)), 700, 3200) * (.03 + .10 * np.exp(-u * 60)) + .10 * np.sin(2 * np.pi * rate * 2 * t + .4) + .05 * np.sin(2 * np.pi * rate * 5 * t)
    k = SR // 10; u2 = np.linspace(0, 1, k); z = y[:n].copy(); z[:k] = y[:k] * u2 + y[n:n + k] * (1 - u2); return norm(lp(z, 4200), .16)
def engine_tractor(): return engine(24, .55, 92)
def engine_truck(): return engine(34, .25, 128)

# ---------------------------------------------------------------- creatures (short, soft, not comic)
def bird(kind):
    if kind == 'bulbul': segs = [(0, .11, 2100, 2650), (.14, .10, 2650, 2200), (.27, .16, 2050, 2900), (.47, .12, 2500, 2100)]
    elif kind == 'sparrow': segs = [(i * .17 + r.uniform(0, .02), .06, 3900, 3300) for i in range(5)]
    elif kind == 'lark': segs = [(i * .075, .05, 3000 + 900 * np.sin(i * 1.3), 3300 + 900 * np.sin(i * 1.3 + .7)) for i in range(16)]
    else: segs = [(0, .32, 520, 560), (.42, .22, 610, 570), (.70, .5, 560, 500)]      # dove
    y = np.zeros(int((segs[-1][0] + segs[-1][1] + .5) * SR))
    for a, d, f0, f1 in segs:
        t = T(d); f = f0 + (f1 - f0) * (t / d) + (18 if kind == 'dove' else 60) * np.sin(2 * np.pi * (9 if kind == 'dove' else 24) * t); ph = 2 * np.pi * np.cumsum(f) / SR
        put(y, (np.sin(ph) + (.25 if kind == 'dove' else .12) * np.sin(2 * ph)) * np.sin(np.pi * t / d) ** 1.2, a, r.uniform(.8, 1))
    ir = r.standard_normal(int(.45 * SR)) * np.exp(-T(.45) * 12); w = fftconvolve(y, ir)[:len(y)]; return edge(norm(y + w / np.abs(w).max() * .22, peak=.5), .002, .2)
def voice(d, f0, f1, forms, trem=0, tdepth=0, breath=.05, rough=0):
    n = int(d * SR); t = np.arange(n) / SR; u = t / d; f = (f0 + (f1 - f0) * u ** 1.3 + (f0 * .10) * np.sin(np.pi * np.clip(u * 1.6, 0, 1))) * (1 + .010 * np.sin(2 * np.pi * 5.3 * t) + rough * .02 * lp(r.standard_normal(n), 60) * 10); ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.zeros(n); open_ = np.sin(np.pi * np.clip(u * 1.1, 0, 1)) ** .5
    for h in range(1, 40):
        fh = f * h; g = sum(a * np.exp(-((fh - fo * (.82 + .18 * open_)) / (bw)) ** 2) for fo, bw, a in forms) + .02; y += g / h ** .35 * np.sin(h * ph + h * h * .2) * (fh < 7000)
    y += breath * bp(r.standard_normal(n), 500, 3800) * y.std() * 3; y *= 1 - tdepth * (.5 + .5 * np.sin(2 * np.pi * trem * t + .5 * np.sin(2 * np.pi * 1.7 * t)))
    e = np.minimum(1, t / .10) * np.clip((d - t) / (d * .35), 0, 1) ** 1.2; return edge(norm(lp(y * e, 5200), peak=.7))
cow = lambda: voice(1.9, 128, 96, [(330, 150, 1), (720, 170, .7), (1900, 400, .2)], breath=.04, rough=.5)
sheep = lambda: voice(.95, 262, 230, [(640, 170, 1), (1420, 260, .8), (2600, 420, .4)], 8.5, .6, .08, 1)
goat = lambda: voice(.8, 345, 300, [(780, 190, 1), (1700, 300, .9), (3000, 450, .4)], 11, .6, .08, 1)
camel = lambda: voice(2.1, 82, 66, [(300, 140, 1), (640, 200, .8), (1300, 300, .35)], 13, .55, .12, 2)
def donkey():
    a = voice(.62, 420, 380, [(900, 260, 1), (1900, 400, .6)], breath=.2, rough=2); b = voice(.55, 190, 160, [(520, 200, 1), (1200, 300, .7)], breath=.15, rough=2); y = np.zeros(int(3.4 * SR))
    for i in range(3): put(y, a, i * 1.12, .7 - .1 * i); put(y, b, i * 1.12 + .56, .9 - .12 * i)
    return edge(y)
def chicken():
    y = np.zeros(int(1.5 * SR))
    for q, d, a, b in ((0, .07, 520, 430), (.2, .07, 540, 430), (.38, .08, 530, 410), (.62, .32, 760, 560), (1.1, .07, 500, 420)): put(y, voice(d, a, b, [(1000, 300, 1), (2100, 500, .5)], breath=.15, rough=1), q)
    return edge(norm(y, peak=.6))
def rooster():
    y = np.zeros(int(2.4 * SR))
    for q, d, a, b in ((0, .22, 480, 620), (.27, .2, 700, 760), (.52, .3, 820, 900), (.86, 1.2, 880, 560)): put(y, voice(d, a, b, [(1300, 420, 1), (2700, 600, .6)], breath=.1, rough=1), q)
    return edge(norm(y, peak=.55))
def dog():
    y = np.zeros(int(1.1 * SR))
    for q in (0, .38): put(y, voice(.2, 330, 210, [(650, 220, 1), (1400, 350, .7)], breath=.35, rough=2), q)
    return edge(norm(y, peak=.55))

# ---------------------------------------------------------------- feet, by ground. Four each, so they never machine-gun.
def grains(d, rate, lo, hi, decay, spread=.0008):
    n = int(d * SR); y = np.zeros(n)
    for q in np.cumsum(r.exponential(1 / rate, int(rate * d * 1.5))):
        if q > d - .006: break
        t = T(r.uniform(.001, .005)); put(y, r.standard_normal(len(t)) * np.exp(-t / spread), q, np.exp(-q * decay) * r.uniform(.2, 1))
    return bp(y, lo, hi)
def step(ground):
    d = .30; t = T(d); heel = lambda f, k: np.sin(2 * np.pi * (f * t - f * .6 * t * t)) * np.exp(-t * k) * np.minimum(1, t / .003); toe = np.zeros(len(t))
    a = {'sand': lambda: heel(62, 40) * .45 + grains(d, 2600, 900, 6500, 18) * 3 + bp(N(d), 500, 3500) * np.exp(-((t - .045) / .03) ** 2) * .35,
         'soil': lambda: heel(74, 34) * .8 + grains(d, 700, 300, 2400, 22, .002) * 2.2 + lp(N(d), 500) * np.exp(-t * 38) * .8,
         'straw': lambda: heel(80, 50) * .25 + grains(d, 900, 1500, 8500, 11, .0006) * 5,
         'gravel': lambda: heel(90, 50) * .4 + grains(d, 420, 900, 7000, 15, .0014) * 4,
         'stone': lambda: heel(128, 60) * .7 + bp(N(d), 900, 4200) * np.exp(-t * 130) * .9 + bp(N(d), 1200, 5000) * np.exp(-((t - .075) / .008) ** 2) * .16,
         'grass': lambda: heel(66, 42) * .4 + bp(N(d), 1200, 6000) * np.exp(-((t - .05) / .045) ** 2) * .5 + grains(d, 500, 2000, 7000, 14) * 1.5}[ground]()
    return edge(norm(a, peak=.6), .001, .05)

# ---------------------------------------------------------------- tools and hands
def dig(): t = T(.5); return edge(norm(np.sin(2 * np.pi * 92 * t) * np.exp(-t * 32) + grains(.5, 900, 400, 3500, 9, .002) * 3 + bp(N(.5), 1500, 5200) * np.exp(-t * 90) * .5, peak=.7), .001, .1)
def pour():
    y = np.zeros(int(1.5 * SR)); y += bp(N(1.5), 600, 4200) * .2 * np.sin(np.pi * T(1.5) / 1.5) ** .6
    for q in r.uniform(.05, 1.35, 90): d = r.uniform(.02, .06); t = T(d); f = r.uniform(500, 1700); put(y, np.sin(2 * np.pi * (f * t + f * 1.5 * t * t)) * np.sin(np.pi * t / d) ** 2, q, r.uniform(.1, .5))
    return edge(norm(y, peak=.55), .05, .3)
def brush():
    t = T(.8); return edge(norm(bp(N(.8), 1400, 6500) * (np.exp(-((t - .18) / .08) ** 2) + .8 * np.exp(-((t - .52) / .09) ** 2)), peak=.4), .02, .1)
def cut(): t = T(.4); return edge(norm(bp(N(.4), 2200, 8000) * np.exp(-((t - .06) / .03) ** 2) + grains(.4, 500, 1200, 7000, 14) * 2.5 + np.sin(2 * np.pi * 70 * t) * np.exp(-t * 30) * .25, peak=.6), .002, .1)
def thump(): t = T(.5); return edge(norm(np.sin(2 * np.pi * (52 * t + 6 * (1 - np.exp(-t * 18)))) * np.exp(-t * 11) + lp(N(.5), 900) * np.exp(-t * 50) * .8, peak=.75), .002, .1)
def coins():
    y = np.zeros(int(.9 * SR)); t = T(.35)
    for q in (0, .055, .13, .19): f = r.uniform(3000, 4400); put(y, sum(np.sin(2 * np.pi * f * m * t + m) * np.exp(-t * k) * a for m, k, a in ((1, 16, 1), (1.52, 22, .6), (2.31, 34, .35))), q, r.uniform(.5, 1))
    return edge(norm(y, peak=.35), .001, .2)
# ---------------------------------------------------------------- menu: small wooden and string sounds in the score's own key (D rast)
def wood(f, k=70): t = T(.12); return np.sin(2 * np.pi * f * t) * np.exp(-t * k) + .4 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t * k * 1.8) + bp(N(.12), 1500, 5000) * np.exp(-t * 400) * .15
def ui_move(): return edge(norm(wood(880, 95), peak=.16), .001, .03)
def ui_click(): return edge(norm(wood(587.3, 60), peak=.32), .001, .03)
def ui_back(): return edge(norm(wood(392, 55), peak=.28), .001, .03)
def strum(fs, gap, peak):
    S.seed(3); y = np.zeros(int(1.5 * SR))
    for i, f in enumerate(fs): put(y, string(f, 1.3, .9, .3, .2, 3800, .5, .1), i * gap)
    return edge(norm(y + fftconvolve(y, SIM)[:len(y)] * .4, peak=peak), .001, .5)
def ui_open(): return strum([293.66, 440], .05, .26)
def ui_error(): t = T(.22); return edge(norm(np.sin(2 * np.pi * 147 * t) * np.exp(-t * 22) + .4 * np.sin(2 * np.pi * 155 * t) * np.exp(-t * 26), peak=.32), .002, .06)
def interact(): return edge(norm(wood(440, 45) , peak=.4), .001, .04)
def harvest(): return strum([293.66, 440, 587.33], .06, .42)

LOOPS = [wind, palms, crickets, frogs, water, rain, murmur, engine_tractor, engine_truck]
SHOTS = [cow, sheep, goat, camel, donkey, chicken, rooster, dog, dig, pour, brush, cut, thump, coins, ui_move, ui_click, ui_back, ui_open, ui_error, interact, harvest]
GROUNDS = ['sand', 'soil', 'straw', 'gravel', 'stone', 'grass']
NAMES = {f: n for f, n in zip((cow, sheep, goat, camel), ('cow', 'sheep', 'goat', 'camel'))}
if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); made = {}
    for f in LOOPS + SHOTS: made[NAMES.get(f, f.__name__)] = f()
    for k in ('bulbul', 'sparrow', 'lark', 'dove'): made['bird_' + k] = bird(k)
    for g in GROUNDS:
        for i in range(4): made[f'step_{g}{i}'] = step(g)
    bad = 0; loops = {f.__name__ for f in LOOPS}
    for k, y in made.items():
        assert np.isfinite(y).all(), k
        pk = np.abs(y).max(); j = abs(y[0] - y[-1]); typ = np.abs(np.diff(y)).max(); ok = pk < .95 and (j <= typ * 1.01 if k in loops else max(abs(y[0]), abs(y[-1])) < .01); bad += not ok
        print(f"{'ok ' if ok else 'BAD'} {k:16} {len(y)/SR:5.2f}s peak {pk:.2f} rms {np.sqrt((y**2).mean()):.3f}" + (f" seam {j:.4f} (biggest step inside {typ:.4f})" if k in loops else ''))
        wavfile.write(f'{out}/{k}.wav', SR, y.astype(np.float32))
    sys.exit(bad > 0)
