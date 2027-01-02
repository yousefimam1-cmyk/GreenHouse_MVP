"""Seamless PBR textures, made from numpy noise only.  _c colour, _n normal (OpenGL, +Y up),
_m mask: R metal, G AO, B unused, A smoothness.  usage: textures.py [name ...]"""
import os, sys, zlib
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures")
rng = np.random.default_rng(1)

def noise(n, lo, hi=None, sx=1.0, sy=1.0, beta=0.0):
    """Periodic band noise, unit std. lo/hi in cycles per image; sx,sy>1 stretch along that axis."""
    fy = np.fft.fftfreq(n, 1 / n)[:, None].astype(np.float32)
    fx = np.fft.rfftfreq(n, 1 / n)[None, :].astype(np.float32)
    f = np.hypot(fx * sx, fy * sy)
    a = np.exp(-(f / (hi or lo * 2)) ** 2) * (1 - np.exp(-(f / max(lo, 1e-3)) ** 2))
    if beta: a /= np.maximum(f, 1) ** beta
    z = np.fft.rfft2(rng.standard_normal((n, n)).astype(np.float32))
    r = np.fft.irfft2(z * a, s=(n, n)).astype(np.float32)
    return r / (r.std() + 1e-9)

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def mix(a, b, t):
    return a + (np.asarray(b, np.float32) - a) * t[..., None]

def save(name, col, height, smoothness, ao=None, metal=0.0, strength=1.0, step=2):
    n = height.shape[0]
    q = lambda a, s: np.clip(np.round(a / s) * s, 0, 255).astype(np.uint8)
    # height is in pixels of relief
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    dr = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    v = np.stack([-dx, dr, np.ones_like(dx)], -1)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    m = np.zeros((n, n, 4), np.float32)
    m[..., 0] = metal * 255
    m[..., 1] = 255 if ao is None else ao * 255
    m[..., 3] = smoothness * 255
    for suf, arr, s in (("c", col, step), ("n", v * 127.5 + 127.5, 3), ("m", m, 4)):
        Image.fromarray(q(arr, s)).save(f"{OUT}/{name}_{suf}.png", compress_level=9)

def flat(n, rgb):
    return np.ones((n, n, 3), np.float32) * np.array(rgb, np.float32)

def oak():
    n, rows = 2048, 10           # ~2 m square, planks run along u
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    ph = n / rows
    row = (y // ph).astype(int)
    grain_f = noise(n, 60, 260, sx=22)      # fine long fibres
    grain_m = noise(n, 12, 55, sx=12)
    warp = noise(n, 2, 5, sx=2.5)
    pores = noise(n, 140, 420, sx=7)
    tone = noise(n, 3, 9, sx=4)
    ray = noise(n, 60, 160, sx=.25, sy=2)
    out = [np.zeros((n, n), np.float32) for _ in range(6)]
    F, M, P, R, T, E = out
    shade = np.zeros((n, n), np.float32); joint = np.full((n, n), 1e3, np.float32)
    starts = rng.permutation(rows) / rows
    for r in range(rows):
        y0, y1 = int(round(r * ph)), int(round((r + 1) * ph))
        a = int(starts[r] * n)
        cuts = [a, (a + int(n * rng.uniform(.4, .6))) % n]
        for i in range(2):
            length = (cuts[1 - i] - cuts[i]) % n
            cols = (cuts[i] + np.arange(length)) % n
            oy, ox = rng.integers(0, n, 2)
            src = np.ix_((np.arange(y0, y1) + oy) % n, (cols + ox) % n)
            dst = np.ix_(np.arange(y0, y1), cols)
            F[dst] = grain_f[src]; M[dst] = grain_m[src]; P[dst] = pores[src]; T[dst] = tone[src]; E[dst] = ray[src]
            # growth rings: tree axis slightly tilted to the board gives long arches
            v = (np.arange(y0, y1) - y0)[:, None] / ph - rng.uniform(.2, .8)
            u = np.arange(length)[None, :] / n
            depth = rng.uniform(.25, .6) + rng.uniform(-.35, .35) * (u - .25) + .07 * warp[src]
            R[dst] = np.sqrt(v * v + depth * depth) * rng.uniform(11, 16) + .25 * M[dst] * .5
            shade[dst] = rng.uniform(-1, 1)
            d = np.minimum(np.arange(length), length - 1 - np.arange(length)).astype(np.float32)
            joint[dst] = np.minimum(joint[dst], d[None, :])
    edge = np.minimum(y % ph, ph - 1 - (y % ph))
    joint = np.minimum(joint, edge)
    late = smooth(.45, .95, R % 1) * (1 - smooth(.95, 1.0, R % 1))     # dark latewood line
    porem = smooth(1.15, 2.4, P) * (.35 + .65 * smooth(.1, .7, R % 1))
    col = flat(n, (183, 142, 96))
    col += shade[..., None] * np.array((11, 10, 8), np.float32)
    col += (T * 3.5 + M * 4.0 + F * 4.5)[..., None] * np.array((1, .85, .65), np.float32)
    col = mix(col, (134, 94, 58), late * .55)
    col = mix(col, (96, 66, 42), porem * .7)
    col = mix(col, (205, 170, 125), smooth(1.9, 3.0, E) * .22)
    gap = 1 - smooth(.3, 2.0, joint)
    col = mix(col, (78, 54, 36), gap * .85)
    height = smooth(0, 4, joint) * 1.6 - porem * .7 + F * .08 + M * .08
    save("oak", col, height, .46 - porem * .2 - late * .04 - gap * .3 + F * .012,
         1 - gap * .35 - porem * .08, strength=.9, step=3)

def tile():
    n, k = 2048, 3               # 3x3 tiles of ~80 cm
    ts = n / k
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    cloud = noise(n, 3, 12, beta=.5); fine = noise(n, 250, 600); speck = noise(n, 120, 300)
    w1, w2 = noise(n, 4, 18, beta=.8), noise(n, 4, 18, beta=.8)
    col = flat(n, (222, 218, 209))
    veins = np.zeros((n, n), np.float32)
    for j in range(k):
        for i in range(k):
            ys = slice(int(round(j * ts)), int(round((j + 1) * ts)))
            xs = slice(int(round(i * ts)), int(round((i + 1) * ts)))
            X, Y = x[ys, xs] / n, y[ys, xs] / n
            off = rng.integers(0, n, 2)
            A = np.roll(w1, off, (0, 1))[ys, xs]; B = np.roll(w2, off, (0, 1))[ys, xs]
            v = 0
            for s, wide, amp in ((1.0, .0022, 1.0), (1.9, .0012, .55)):
                ang = rng.uniform(0, np.pi)
                d = (np.cos(ang) * X + np.sin(ang) * Y) * s * 3.2 + A * .11 + B * .04 + rng.random()
                d = np.abs(d - np.floor(d) - .5) / (3.2 * s)
                v = v + amp * (np.exp(-(d / wide) ** 2) + .25 * np.exp(-(d / (wide * 7)) ** 2))
            veins[ys, xs] = v * smooth(-.6, 1.4, np.roll(cloud, off[::-1], (0, 1))[ys, xs])
            col[ys, xs] += rng.uniform(-1.8, 1.8)
    col += (cloud * 2.2 + fine * 1.2)[..., None]
    col = mix(col, (170, 164, 154), np.clip(veins, 0, 1) * .38)
    col = mix(col, (188, 182, 170), smooth(2.6, 3.6, speck) * .5)
    d = np.minimum((x + .5) % ts, (y + .5) % ts); d = np.minimum(d, ts - d)
    gap = 1 - smooth(1.0, 2.4, d)
    col = mix(col, (172, 167, 157), gap)
    save("tile", col, smooth(0, 5, d) * 1.2 + cloud * .03, .74 - gap * .5 + cloud * .008,
         1 - gap * .2, strength=.8)

def plaster():
    n = 1024
    a, b, c = noise(n, 60, 130), noise(n, 160, 320), noise(n, 3, 10)
    col = flat(n, (229, 225, 216)) + (c * 1.2 + a * .9 + b * .6)[..., None]
    save("plaster", col, a * .45 + b * .2, .16 + a * .01, strength=.8)

def weave(n, count, twill):
    """height of woven threads, plus per-thread tone; count threads each way"""
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    wob = noise(n, 8, 30); wob2 = noise(n, 8, 30)
    u = x * count / n + wob * .12; v = y * count / n + wob2 * .12
    iu, iv = np.floor(u).astype(int) % count, np.floor(v).astype(int) % count
    over = ((iu + iv) % 4 < 2) if twill else ((iu + iv) % 2 == 0)
    pu, pv = np.sin(np.pi * (u % 1)), np.sin(np.pi * (v % 1))
    h = np.where(over, pu ** .6 * (.75 + .25 * pv), pv ** .6 * (.75 + .25 * pu))
    tu, tv = rng.standard_normal(count), rng.standard_normal(count)
    t = np.where(over, tu[iu], tv[iv]).astype(np.float32)
    return h.astype(np.float32), t

def fabric():
    n = 1024
    h, t = weave(n, 160, False)
    slub = noise(n, 20, 90, sx=8) + noise(n, 20, 90, sy=8)
    f = noise(n, 200, 420)
    col = flat(n, (168, 160, 147)) + ((h - .7) * 40 + t * 5 + slub * 3 + f * 4)[..., None]
    save("fabric", col, h * 2.0 + f * .15, .14 + h * .04, .72 + .28 * h, strength=.8)

def cloth():
    n = 1024
    h, t = weave(n, 256, True)
    f = noise(n, 200, 420); c = noise(n, 4, 14)
    col = flat(n, (206, 206, 204)) + ((h - .7) * 20 + t * 2.5 + f * 2 + c * 1.5)[..., None]
    save("cloth", col, h * .9, .2 + h * .05, .82 + .18 * h, strength=.7)

def brass():
    n = 1024
    a, b = noise(n, 80, 400, sx=40), noise(n, 10, 60, sx=30); c = noise(n, 3, 10)
    col = flat(n, (203, 167, 98)) + (a * 4 + b * 3 + c * 2)[..., None] * np.array((1, .88, .6), np.float32)
    save("brass", col, a * .18 + b * .1, .66 + a * .025 + c * .012, metal=1.0, strength=.6)

def skin():
    n = 1024
    # pores and fine creases: ridges between small cells
    pore = smooth(.9, 2.2, -noise(n, 90, 170))
    crease = np.exp(-(noise(n, 50, 100) / .22) ** 2)
    mott, red, fine = noise(n, 8, 30), noise(n, 5, 18), noise(n, 200, 400)
    col = flat(n, (214, 170, 145)) + (mott * 2.2 + fine * 1.6)[..., None]
    col += red[..., None] * np.array((2.5, -1.0, -.8), np.float32)
    col = mix(col, (178, 128, 106), pore * .2)
    save("skin", col, -pore * .9 - crease * .25 + fine * .08, .36 - pore * .1 + mott * .01,
         1 - pore * .1, strength=.8)

def stones(n, count):
    """periodic cellular: distance to border and random id per cell"""
    g = n / count
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    jit = rng.random((count, count, 2)).astype(np.float32) * .8 + .1
    d1 = np.full((n, n), 1e9, np.float32); d2 = d1.copy(); ident = np.zeros((n, n), np.float32)
    val = rng.random((count, count)).astype(np.float32)
    cy, cx = (y // g).astype(int), (x // g).astype(int)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            iy, ix = (cy + dy) % count, (cx + dx) % count
            d = np.hypot(x - (cx + dx + jit[iy, ix, 0]) * g, y - (cy + dy + jit[iy, ix, 1]) * g)
            near = d < d1
            d2 = np.where(near, d1, np.minimum(d2, d))
            ident = np.where(near, val[iy, ix], ident)
            d1 = np.minimum(d1, d)
    return d2 - d1, ident

def asphalt():
    n = 1024
    e, i = stones(n, 150)
    a, b, c = noise(n, 200, 400), noise(n, 3, 12, beta=.5), noise(n, 30, 90)
    chip = smooth(.5, 2.5, e) * smooth(.25, .5, i)
    col = flat(n, (62, 62, 64)) + (chip * (i - .6) * 55 + a * 5 + b * 2 + c * 2.5)[..., None]
    save("asphalt", col, chip * 1.3 + a * .35 + c * .3, .12 + chip * .1, .82 + .18 * chip, strength=.8)

def paving():
    n, cols, rows = 1024, 4, 8   # running bond blocks, ~40x20 cm
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    bw, bh = n / cols, n / rows
    r = (y // bh).astype(int)
    xs = (x + (r % 2) * bw / 2) % n
    i = (xs // bw).astype(int)
    d = np.minimum(np.minimum(xs % bw, bw - 1 - xs % bw), np.minimum(y % bh, bh - 1 - y % bh))
    wob = noise(n, 40, 120)
    d = d + wob * .7
    val = rng.uniform(-1, 1, (rows, cols)).astype(np.float32)[r, i]
    e, g = stones(n, 220)
    a, b = noise(n, 150, 350), noise(n, 5, 20, beta=.5)
    gap = 1 - smooth(1.5, 3.5, d)
    col = flat(n, (150, 144, 136)) + (val * 7 + a * 5 + b * 3 + (g - .5) * 16 * smooth(0, 2, e))[..., None]
    col = mix(col, (96, 90, 82), gap)
    save("paving", col, smooth(1, 8, d) * 2.2 + a * .3, .18 - gap * .1, 1 - gap * .35, strength=.9)

ALL = (oak, tile, plaster, fabric, brass, cloth, skin, asphalt, paving)
os.makedirs(OUT, exist_ok=True)
for f in ALL:
    if not sys.argv[1:] or f.__name__ in sys.argv[1:]:
        rng = np.random.default_rng(zlib.crc32(f.__name__.encode()))
        f(); print(f.__name__, flush=True)
