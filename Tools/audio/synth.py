"""Instruments for the Mazraa score, written from scratch: no samples, no third-party audio, no paid service.
Plucks (oud, qanun, simsimiyya) are tuned Karplus-Strong strings with a wooden body; the ney is a breath + harmonics model;
the rababa is a bowed string; pads, frame drum, riqq and the reverb are synthesised too. 44.1 kHz float."""
import numpy as np
from scipy.signal import lfilter, butter, sosfilt, fftconvolve

SR = 44100
rng = np.random.default_rng(1407)

def seed(n):
    global rng
    rng = np.random.default_rng(n)

def bp(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, min(hi, SR * .45)], 'band', fs=SR, output='sos'), x)
def lp(x, f, order=2): return sosfilt(butter(order, f, 'low', fs=SR, output='sos'), x, axis=0)
def hp(x, f, order=2): return sosfilt(butter(order, f, 'high', fs=SR, output='sos'), x, axis=0)

def _lagrange(d):   # 4 taps, delay d in 1..2
    k = np.arange(4); h = np.ones(4)
    for i in range(4):
        for j in range(4):
            if i != j: h[i] *= (d - j) / (i - j)
    return h

def string(f0, dur, t60, t60_hi, pick, bright, vel, noise=.2):
    """One plucked string. t60 / t60_hi: decay (s) at the fundamental and at 4 kHz. The loop delay is exact, so it is in tune."""
    n = int(dur * SR); per = SR / f0
    M = int(per - 2); d = per - 1 - M              # M + 1 (low-pass) + d (fraction) = one period, d in 1..2
    r0 = 10 ** (-3 / (f0 * t60)); rh = 10 ** (-3 / (f0 * t60_hi)); wh = 2 * np.pi * 4000 / SR; w0 = 2 * np.pi * f0 / SR
    b = np.clip((1 - rh / r0) / (1 - np.cos(wh)), .002, .5)
    fir = np.convolve(_lagrange(d), [b / 2, 1 - b, b / 2])
    g = r0 / (1 - b + b * np.cos(w0))
    a = np.zeros(M + 6); a[0] = 1; a[M:M + 6] = -min(g, .99995) * fir
    wpl = max(3, int(SR / bright / 2))
    pulse = np.sin(np.pi * np.arange(wpl) / wpl) ** 2
    P = int(per); x = np.zeros(n)
    ex = np.zeros(P + wpl + 1); ex[:wpl] += pulse
    k = max(1, int(pick * per)); ex[k:k + wpl] -= pulse
    nz = lfilter([1], [1, -np.exp(-2 * np.pi * bright / SR)], rng.standard_normal(P)); nz -= nz.mean()
    ex[:P] += noise * nz / (np.abs(nz).max() + 1e-9) * np.hanning(P)
    m = min(n, len(ex)); x[:m] = ex[:m]
    y = lfilter([1], a, x)
    y /= np.abs(y[:int(SR * .05)]).max() + 1e-9
    e = np.ones(n); r = min(n // 3, int(.25 * SR)); e[-r:] = np.cos(np.linspace(0, np.pi / 2, r)) ** 2
    return y * e * vel

def _body(modes, length=.25):
    t = np.arange(int(length * SR)) / SR
    h = sum(a * np.exp(-t * bw * np.pi) * np.sin(2 * np.pi * f * t) for f, bw, a in modes)
    return h / np.sqrt((h ** 2).sum())
OUD = _body([(102, 14, 1), (176, 18, .8), (231, 22, .7), (344, 30, .6), (498, 45, .5), (760, 70, .35), (1180, 110, .25), (1900, 200, .12)])
QAN = _body([(210, 30, .5), (390, 40, .6), (640, 60, .6), (1050, 90, .5), (1750, 160, .4), (2900, 300, .25)])
SIM = _body([(160, 24, .8), (290, 30, .8), (460, 40, .6), (820, 80, .5), (1500, 150, .3)])

def _pluck(f, dur, vel, strings, detune, t60, t60_hi, pick, bright, body, wet, tick, noise):
    n = int(dur * SR); y = np.zeros(n)
    for i in range(strings):
        c = 0 if strings == 1 else (i / (strings - 1) - .5) * detune
        o = int(i * SR * .0011)
        s = string(f * 2 ** (c / 1200), dur, t60 * rng.uniform(.93, 1.07), t60_hi, pick, bright, 1, noise)
        y[o:] += s[:n - o] / strings
    tk = int(.012 * SR); y[:tk] += bp(rng.standard_normal(tk), 1200, 5200) * np.exp(-np.arange(tk) / (.0025 * SR)) * tick
    w = fftconvolve(y, body)[:n]; w *= np.abs(y).max() / (np.abs(w).max() + 1e-9)
    y = y * (1 - wet) + w * wet
    y[:32] *= np.linspace(0, 1, 32)
    return y / (np.abs(y).max() + 1e-9) * vel

def oud(f, dur, vel):
    d = max(dur, 1.2) + 1.6
    return _pluck(f, d, vel, 2, 3.0, np.clip(5.2 * (110 / f) ** .5, 1.6, 5), .28 + .25 * vel, .17, 1500 + 2100 * vel, OUD, .5, .05, .14)
def qanun(f, dur, vel):
    d = max(dur, 1.4) + 1.9
    return _pluck(f, d, vel, 3, 2.6, np.clip(4.6 * (220 / f) ** .4, 1.8, 4.6), .8 + .3 * vel, .11, 3000 + 3200 * vel, QAN, .4, .035, .1)
def simsim(f, dur, vel):
    d = max(dur, .8) + 1.1
    return _pluck(f, d, vel, 1, 0, np.clip(2.6 * (220 / f) ** .4, 1.0, 2.6), .42, .24, 2200 + 2400 * vel, SIM, .5, .05, .16)

def _curve(notes, glide):
    """notes: (start s, freq, dur s) back to back -> pitch curve with short slides."""
    tot = max(s + d for s, _, d in notes); n = int(tot * SR); c = np.zeros(n)
    for i, (s, f, d) in enumerate(notes):
        a = int(s * SR); b = int(notes[i + 1][0] * SR) if i + 1 < len(notes) else n
        c[a:b] = np.log2(f)
    k = max(3, int(glide * SR)); w = np.hanning(k); w /= w.sum()
    return fftconvolve(np.pad(c, (k // 2, k - k // 2 - 1), mode='edge'), w, 'valid')[:n]

def _slow(n, hz):
    k = max(2, int(n / SR * hz) + 2)
    return np.interp(np.arange(n), np.linspace(0, n, k), rng.standard_normal(k))

def ney(notes, vel):
    """A whole breath (list of notes) in one line."""
    lg = _curve(notes, .07); n = len(lg); t = np.arange(n) / SR
    vib = np.zeros(n); amp = np.zeros(n)
    for s, f, d in notes:
        a, b = int(s * SR), min(n, int((s + d) * SR)); u = np.arange(b - a) / SR
        vib[a:b] = np.clip((u - .45) / .8, 0, 1) * np.sin(2 * np.pi * 4.7 * u) * 8 / 1200
        amp[a:b] = .82 + .18 * np.sin(np.pi * np.clip(u / d, 0, 1))
        dip = min(int(.03 * SR), b - a); amp[a:a + dip] *= np.linspace(.6, 1, dip)
    k = int(.03 * SR); amp = fftconvolve(amp, np.ones(k) / k, 'same')
    A, R = min(int(.16 * SR), n // 3), min(int(.38 * SR), n // 3)
    env = np.ones(n); env[:A] = np.sin(np.linspace(0, np.pi / 2, A)) ** 2; env[-R:] *= np.cos(np.linspace(0, np.pi / 2, R)) ** 2
    ph = 2 * np.pi * np.cumsum(2 ** (lg + vib + _slow(n, 3) * 1.6 / 1200)) / SR
    e = env * amp * (1 + .05 * _slow(n, 5))
    tone = np.sin(ph) + .34 * e * np.sin(2 * ph + .4) + .17 * e ** 2 * np.sin(3 * ph + 1) + .06 * e ** 2 * np.sin(4 * ph) + .03 * np.sin(5 * ph)
    nz = lp(rng.standard_normal(n), 170); nz /= nz.std()
    nz2 = lp(rng.standard_normal(n), 420); nz2 /= nz2.std()
    breath = .10 * nz * np.sin(ph + 1) + .05 * nz2 * np.sin(2 * ph) + .045 * bp(rng.standard_normal(n), 700, 4200)
    puff = np.exp(-t / .07) * .10 * bp(rng.standard_normal(n), 400, 2500)
    return (tone * .55 + breath * (.7 + .3 * env) ) * e * vel * .8 + puff * vel * env

def rababa(notes, vel):
    lg = _curve(notes, .09); n = len(lg); vib = np.zeros(n); amp = np.ones(n) * .8
    for s, f, d in notes:
        a, b = int(s * SR), min(n, int((s + d) * SR)); u = np.arange(b - a) / SR
        vib[a:b] = np.clip((u - .3) / .6, 0, 1) * np.sin(2 * np.pi * 5.1 * u) * 10 / 1200
        amp[a:b] = .7 + .3 * np.sin(np.pi * np.clip(u / d, 0, 1)) ** .7
    k = int(.05 * SR); amp = fftconvolve(amp, np.ones(k) / k, 'same')
    A, R = min(int(.22 * SR), n // 3), min(int(.4 * SR), n // 3)
    env = np.ones(n); env[:A] = np.sin(np.linspace(0, np.pi / 2, A)) ** 2; env[-R:] *= np.cos(np.linspace(0, np.pi / 2, R)) ** 2
    f = 2 ** (lg + vib + _slow(n, 6) * 2 / 1200); ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.zeros(n)
    for h in range(1, 15):
        fh = f * h
        g = (np.exp(-((fh - 420) / 260) ** 2) + .55 * np.exp(-((fh - 1050) / 330) ** 2) + .2 * np.exp(-((fh - 2300) / 600) ** 2) + .08)
        y += g / h ** .55 * np.sin(h * ph + h * h * .3) * (fh < 9000)
    y *= 1 + .06 * lp(rng.standard_normal(n), 60) / .05 * .1
    bow = bp(rng.standard_normal(n), 900, 3800) * .05
    return lp((y * .42 + bow) * env * amp, 3600) * vel

def pad(freqs, dur, vel, attack=3.0, release=4.0, cut=900):
    """Warm, slow, wide: a few partials per note, two detuned layers left and right. Returns stereo."""
    n = int((dur + release) * SR); t = np.arange(n) / SR; out = np.zeros((n, 2))
    for f in freqs:
        for ch, c in ((0, -4), (1, 4), (0, 1.2), (1, -1.2)):
            f1 = f * 2 ** (c / 1200); ph0 = rng.uniform(0, 6.28); s = np.zeros(n)
            for h in range(1, 9):
                if f1 * h > 4000: break
                g = 1 / h ** 1.5 / (1 + (f1 * h / cut) ** 2)
                s += g * np.sin(2 * np.pi * f1 * h * t + ph0 * h) * (1 + .25 * np.sin(2 * np.pi * (.07 + .023 * h) * t + ph0 + h))
            out[:, ch] += s
    a, r = int(attack * SR), int(release * SR); e = np.ones(n)
    a = min(a, n - r); e[:a] = np.sin(np.linspace(0, np.pi / 2, a)) ** 2; e[-r:] = np.cos(np.linspace(0, np.pi / 2, r)) ** 2
    return out * e[:, None] * vel / (len(freqs) ** .5) * .5

def drum(kind, vel):
    """Frame drum: 'D' dum (centre), 'T' tak (rim), 'k' ghost."""
    n = int(SR * (.9 if kind == 'D' else .28)); t = np.arange(n) / SR; y = np.zeros(n)
    base = 82 if kind == 'D' else 168
    for r, a, d in ((1, 1, 6.5), (1.593, .45, 10), (2.135, .3, 14), (2.295, .22, 16), (2.917, .12, 22)):
        f = base * r * (1 + .10 * np.exp(-t * 28)); dd = d if kind == 'D' else d * 4
        y += a * np.exp(-t * dd) * np.sin(2 * np.pi * np.cumsum(f) / SR + r)
    nz = bp(rng.standard_normal(n), 300 if kind == 'D' else 900, 2200 if kind == 'D' else 5200) * np.exp(-t * (70 if kind == 'D' else 55))
    y = y * (1 if kind == 'D' else .35) + nz * (.18 if kind == 'D' else .8)
    y[:40] *= np.linspace(0, 1, 40)
    return y / np.abs(y).max() * vel * (1 if kind != 'k' else .5)

def riqq(vel):
    n = int(SR * .22); t = np.arange(n) / SR; y = np.zeros(n)
    for f in (4100, 5230, 6420, 7710, 8900): y += np.sin(2 * np.pi * f * rng.uniform(.99, 1.01) * t + rng.uniform(0, 6)) * np.exp(-t * rng.uniform(18, 34))
    y = y * .2 + bp(rng.standard_normal(n), 4500, 11000) * np.exp(-t * 40) * .5
    y[:60] *= np.linspace(0, 1, 60)
    return y / np.abs(y).max() * vel

_ir = {}
def reverb(x, t60=2.6, pre=.028, bright=5200):
    """Stereo hall: decaying noise, highs die faster."""
    key = (t60, pre, bright)
    if key not in _ir:
        r = np.random.default_rng(99); n = int(t60 * 1.15 * SR); t = np.arange(n) / SR; ir = np.zeros((n, 2))
        for ch in range(2):
            w = r.standard_normal(n)
            for lo, hi, k in ((90, 400, 1.05), (400, 1600, 1.0), (1600, 4200, .62), (4200, 9000, .32)):
                ir[:, ch] += bp(w, lo, hi) * 10 ** (-3 * t / (t60 * k))
            ir[:, ch] = lp(ir[:, ch], bright); on = int(.02 * SR); ir[:on, ch] *= np.linspace(0, 1, on)
        ir /= np.sqrt((ir ** 2).sum(0)); _ir[key] = np.vstack([np.zeros((int(pre * SR), 2)), ir])
    ir = _ir[key]
    return np.stack([fftconvolve(x[:, c], ir[:, c]) for c in (0, 1)], 1)
