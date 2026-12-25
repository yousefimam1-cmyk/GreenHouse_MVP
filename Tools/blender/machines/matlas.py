"""Shared atlas of all farm machines: 4 x 4 cells, painted from periodic noise. No photo and no outside source.
Cell = 1.7 m of surface. "_low" cells carry ground height in v (mud and dust at the bottom), clean cells continue above."""
import numpy as np, os, sys
from PIL import Image, ImageDraw
CELL = 1.7
CELLS = {n: (i % 4, i // 4) for i, n in enumerate(['clay', 'clay_low', 'teal', 'teal_low', 'cream', 'cream_low', 'frame', 'frame_low', 'steel', 'soil', 'galv', 'rubber', 'poly', 'grain', 'straw', 'PAL'])}
PAL = {n: (i % 4, i // 4) for i, n in enumerate(['plastic', 'under', 'seat', 'hose', 'wood', 'chrome', 'hazard', 'badge', 'dial', 'red', 'belt', 'net', 'rope', 'green'])}
RGB = dict(clay=(.50, .13, .055), teal=(.045, .21, .23), cream=(.70, .64, .50), frame=(.075, .075, .08))
DUST = np.array((.60, .49, .35), np.float32); MUD = np.array((.17, .12, .075), np.float32)

def noise(n, fu, fv, seed, octs=4):
    """periodic value noise n x n, values about 0..1; [row, col] with row 0 at the bottom"""
    a = np.zeros((n, n), np.float32); w = 0; amp = 1.
    for o in range(octs):
        gu, gv = int(fu * 2 ** o), int(fv * 2 ** o)
        if gu > n // 2 or gv > n // 2: break
        L = np.random.default_rng(seed + 31 * o).random((gv, gu)).astype(np.float32)
        u = np.arange(n) * gu / n; v = np.arange(n) * gv / n; iu, iv = u.astype(int), v.astype(int); s = lambda t: t * t * (3 - 2 * t); tu, tv = s(u - iu).astype(np.float32), s(v - iv).astype(np.float32)[:, None]
        g = lambda dv, du: L[np.ix_((iv + dv) % gv, (iu + du) % gu)]
        a += amp * ((g(0, 0) * (1 - tu) + g(0, 1) * tu) * (1 - tv) + (g(1, 0) * (1 - tu) + g(1, 1) * tu) * tv); w += amp; amp *= .55
    return a / w
def st(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return a + (np.asarray(b, np.float32) - a) * t[..., None]

def cell(name, n):
    """albedo (linear), metal, smooth, ao, tint, dirt, rust, mud, height"""
    low = name.endswith('_low'); k = name.replace('_low', ''); sd = {'clay': 1, 'teal': 2, 'cream': 3, 'frame': 4}.get(k, 5 + len(k)) * 100
    v = (np.arange(n, dtype=np.float32)[:, None] + .5) / n * np.ones((1, n), np.float32)
    n1, n2, n3 = noise(n, 3, 3, sd + 1), noise(n, 10, 10, sd + 2), noise(n, 50, 50, sd + 3, 3); fine = noise(n, 128, 128, sd + 4, 2); streak = noise(n, 70, 3, sd + 5, 3)
    Z = np.zeros((n, n), np.float32); metal, tint, dirt, rust, mud = Z.copy(), Z.copy(), Z.copy(), Z.copy(), Z.copy(); ao = Z + 1; h = Z.copy()
    rc = np.stack([.27 + .16 * n3, .105 + .07 * n3, .04 + .03 * n3], -1)
    if k in RGB:
        col = np.ones((n, n, 3), np.float32) * np.array(RGB[k], np.float32) * (.86 + .28 * n1)[..., None]; col = mix(col, (.74, .70, .62), .10 * st(.45, .75, n1)); sm = .50 - .16 * n2; tint = Z + 1
        zc = .10 * st(.62, .38, n1); q_ = n2 * .45 + n3 * .55 - zc; chip = st(.655, .70, q_); prim = st(.635, .665, q_); col = mix(col, (.42, .39, .34), prim * .8); col = mix(col, rc, chip); rust = chip.copy(); h -= chip * .5
        run = st(.60, .80, streak) * st(.50, .68, n1) * .40; col = mix(col, rc, run); rust = np.maximum(rust, run)
        sc = noise(n, 5, 200, sd + 7, 2); sc = st(.80, .86, sc) * st(.45, .6, n2) * .5; col = mix(col, (.5, .48, .44), sc)
        sm = sm * (1 - .8 * np.maximum(chip, run)); dirt = .10 + .30 * st(.4, .8, n1) * st(.3, .7, n2)
    elif k in ('steel', 'galv', 'soil'):
        g = dict(steel=.40, galv=.52, soil=.60)[k]; col = np.ones((n, n, 3), np.float32) * (g * (.80 + .4 * n1))[..., None]; metal = Z + .95; sm = dict(steel=.45, galv=.42, soil=.66)[k] + .2 * (n3 - .5)
        if k == 'galv': sp = noise(n, 40, 40, 77, 1); col *= (.88 + .24 * np.round(sp * 5) / 5)[..., None]
        if k == 'soil': br = noise(n, 4, 150, 78, 3); col *= (.80 + .4 * br)[..., None]; sm = sm + .15 * (br - .5)
        rr = st({'steel': .52, 'galv': .66, 'soil': .60}[k], .74, n1 * .45 + n2 * .35 + n3 * .2); col = mix(col, rc, rr); rust = rr; metal = metal * (1 - .8 * rr); sm = sm * (1 - .65 * rr); dirt = .25 * st(.4, .7, n2)
    elif k == 'rubber':
        col = np.ones((n, n, 3), np.float32) * (.030 + .02 * n3)[..., None]; sm = .20 + .1 * n2; dirt = .34 + .22 * st(.3, .8, n1) + .10 * (n3 - .5); h = fine * .2
    elif k == 'poly':
        col = np.ones((n, n, 3), np.float32) * np.array((.68, .69, .62), np.float32) * (.92 + .16 * n1)[..., None]; sm = .55 - .2 * n2; dirt = .12 + .25 * st(.4, .8, n1)
    elif k in ('grain', 'straw'):
        if k == 'grain':
            d = noise(n, 120, 170, 80, 1); col = np.stack([.42 + .34 * d, .27 + .25 * d, .09 + .12 * d], -1) * (.85 + .3 * n1)[..., None]; h = d * 1.6; ao = .55 + .45 * d
        else:
            im = Image.new('L', (n * 2, n * 2), 60); dr = ImageDraw.Draw(im); rg = np.random.default_rng(9)
            for i in range(9000):
                x, y, a, L = rg.random() * n * 2, rg.random() * n * 2, rg.normal(0, .45), rg.uniform(30, 130); dx, dy = np.cos(a) * L, np.sin(a) * L; c = int(rg.uniform(40, 255) * min(1, .45 + i / 9000 * .6))
                for ox in (-2 * n, 0, 2 * n):
                    for oy in (-2 * n, 0, 2 * n): dr.line((x + ox, y + oy, x + ox + dx, y + oy + dy), fill=c, width=3)
            d = np.asarray(im.resize((n, n), Image.LANCZOS), np.float32) / 255; col = np.stack([.24 + .56 * d, .16 + .44 * d, .06 + .22 * d], -1) * (.85 + .3 * n1)[..., None]; h = d * 2.2; ao = .45 + .55 * d
        sm = Z + .16
    if k not in ('grain', 'straw'):
        if low:   # v is the height above the ground
            e = v + .35 * (n1 - .5) + .30 * (n2 - .5); dirt = np.maximum(dirt, st(.62, .12, e) * .80); mud = st(.30, .10, e + .25 * (n3 - .5)) * .92
            sp = st(.70, .74, noise(n, 60, 45, sd + 9, 2)) * st(.55, .15, v) * .85; mud = np.maximum(mud, sp); dirt = dirt * st(1.0, .72, v) + (.10 + .30 * st(.4, .8, n1) * st(.3, .7, n2)) * st(.72, 1.0, v)
            rr = st(.52, .66, n2 * .5 + n3 * .5) * st(.6, .1, v) * .7; col = mix(col, rc, rr); rust = np.maximum(rust, rr); sm = sm * (1 - .6 * rr)
        col = mix(col, DUST * (.85 + .3 * n3[..., None]), dirt * .78); sm = sm * (1 - .75 * dirt); metal = metal * (1 - .8 * dirt); col = mix(col, MUD * (.7 + .7 * n3[..., None]), mud); sm = sm * (1 - mud) + .14 * mud; metal = metal * (1 - mud); h += mud * (.6 + .9 * n3)
    return dict(alb=np.clip(col, .012, .88), metal=metal, smooth=np.clip(sm, .03, .9), ao=ao, tint=tint * (1 - rust) * (1 - mud), dirt=np.clip(dirt, 0, 1), rust=rust, mud=mud, h=h)

def sprig(d, M, fill=255):
    """a bent stem with four leaves of different size, left and right by turns"""
    import math
    P = lambda t: (M * (.36 + .26 * t + .10 * math.sin(t * 2.6)), M * (.80 - .46 * t)); pts = [P(i / 24) for i in range(25)]; d.line(pts, fill=fill, width=max(2, int(M * .035)), joint='curve')
    for t, ang, L in ((.22, 18, .24), (.42, 172, .26), (.64, 6, .21), (.98, 74, .19)):
        x0, y0 = P(t); a = math.radians(ang); ca, sa = math.cos(a), math.sin(a); L *= M; out = []
        for k in range(32):
            f = k * math.pi / 16; u = L * .5 * (1 - math.cos(f)); v = L * .23 * math.sin(f) * (1.25 - .5 * u / L); out.append((x0 + ca * u - sa * v, y0 - sa * u - ca * v))
        d.polygon(out, fill=fill)

def palette(n):
    m = n // 4; out = {k: np.zeros((n, n, 3) if k == 'alb' else (n, n), np.float32) for k in ('alb', 'metal', 'smooth', 'ao', 'tint', 'dirt', 'rust', 'mud', 'h')}; out['ao'][:] = 1
    flat = dict(plastic=(.045, .045, .05, 0, .34), under=(.02, .02, .021, 0, .1), seat=(.27, .21, .145, 0, .14), hose=(.035, .035, .037, 0, .4), wood=(.36, .25, .15, 0, .14), chrome=(.72, .72, .72, 1, .82),
                dial=(.62, .6, .53, 0, .4), red=(.46, .045, .03, 0, .5), belt=(.13, .115, .10, 0, .2), net=(.40, .52, .46, 0, .3), rope=(.46, .38, .25, 0, .1), green=(.10, .30, .085, 0, .2), hazard=(.75, .72, .64, 0, .5), badge=(.70, .64, .50, 0, .45))
    for k, (cx, cy) in PAL.items():
        s = (slice(cy * m, cy * m + m), slice(cx * m, cx * m + m)); a = noise(m, 6, 6, len(k) * 7 + cx, 4); c = np.array(flat[k][:3], np.float32) * (.80 + .4 * a)[..., None]
        if k == 'wood': c = c * (.7 + .6 * noise(m, 3, 60, 5, 2))[..., None]
        if k == 'hazard':   # diagonal clay and cream stripes
            yy, xx = np.mgrid[0:m, 0:m]; on = ((xx + yy) // (m // 4)) % 2 == 0; c = np.where(on[..., None], np.array((.50, .10, .03), np.float32), c)
        if k == 'badge':    # a clover sprig in a rounded square (Barseem, invented; never three equal shapes round a point)
            im = Image.new('L', (m * 4, m * 4), 0); d = ImageDraw.Draw(im); M = m * 4; d.rounded_rectangle((M * .06, M * .06, M * .94, M * .94), M * .2, outline=255, width=M // 18)
            sprig(d, M)
            t = np.asarray(im.resize((m, m), Image.LANCZOS), np.float32)[::-1] / 255; c = mix(c, (.045, .21, .23), t)
        dr = .12 + .35 * st(.45, .8, a); c = mix(c, DUST, dr * .6); out['alb'][s] = np.clip(c, .012, .88); out['metal'][s] = flat[k][3] * (1 - dr); out['smooth'][s] = flat[k][4] * (1 - .6 * dr); out['dirt'][s] = dr
    return out

def build(outdir, S=2048):
    n = S // 4; A = {k: np.zeros((S, S, 3) if k == 'alb' else (S, S), np.float32) for k in ('alb', 'metal', 'smooth', 'ao', 'tint', 'dirt', 'rust', 'mud')}; N = np.zeros((S, S, 3), np.float32)
    for name, (cx, cy) in CELLS.items():
        c = palette(n) if name == 'PAL' else cell(name, n); s = (slice(cy * n, cy * n + n), slice(cx * n, cx * n + n))
        for k in A: A[k][s] = c[k]
        h = c['h']; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .9; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .9; v = np.stack([-gx, -gy, np.ones_like(gx)], -1); N[s] = v / np.linalg.norm(v, axis=-1, keepdims=True)
    srgb = np.where(A['alb'] <= .0031308, A['alb'] * 12.92, 1.055 * np.power(np.maximum(A['alb'], 1e-6), 1 / 2.4) - .055); q = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)[::-1]
    im = dict(Albedo=Image.fromarray(q(srgb), 'RGB'), Mask=Image.fromarray(q(np.stack([A['metal'], A['ao'], A['metal'] * 0, A['smooth']], -1)), 'RGBA'), Tint=Image.fromarray(q(np.stack([A['tint'], A['dirt'], A['rust'], A['mud']], -1)), 'RGBA'), Normal=Image.fromarray(q(N * .5 + .5), 'RGB'))
    os.makedirs(outdir, exist_ok=True)
    for k, i in im.items(): i.save(f'{outdir}/Machines_{k}_2K.png'); i.resize((S // 2, S // 2), Image.BOX).save(f'{outdir}/Machines_{k}.png')
if __name__ == '__main__': build(sys.argv[1])
