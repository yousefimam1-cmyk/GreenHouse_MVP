"""Field crops, 4 growth stages each, made to be instanced: one mesh patch fills about 1 x 1 m (FarmFieldRenderer puts one per square metre),
one cut-out material per crop, LOD0 40 to 420 triangles, LOD1 (<name>_LOD1) = picture cards of 6 triangles for far chunks.
Crops/<Crop>_1..4: Wheat, Maize, Rice, Berseem, Cotton, Tomato.  python3 build_crops.py [names]"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from plantlib import *
G = "Crops"
S = sprites


# ---------------------------------------------------------------- pictures
def blades(rnd, n, h, cols, wide=.5, spread=26, gain=1.0, ears=None, c=None, stalks=0, stalk_col=None):
    """A tuft of grass blades (h = share of the cell height), stalks with ears(cell, x, y, angle, gain) on top."""
    c = c or Cell(1024); bl = S('Foliage001', min_area=1500)[:7]; todo = [('b', rnd.random()) for _ in range(n)] + [('s', rnd.random() * .6 + .4) for _ in range(stalks)]; todo.sort(key=lambda q: q[1])
    for q, (kind, _) in enumerate(todo):
        k = gain * (.58 + .42 * q / len(todo)); x = rnd.uniform(-.36, .36); a = x * spread * 1.6 + rnd.uniform(-spread, spread) * .5
        if kind == 'b': c.stamp(rnd.choice(bl), x, -.01, a, h * rnd.uniform(.55, .9), jit(rnd, rnd.choice(cols), .14), gain=k, wide=wide, tilt=(rnd.uniform(-.5, .5), .25), flip=rnd.random() < .5)
        else:
            p = curve(rnd, x, 0, a * .5, h * rnd.uniform(.74, .86), a * .5, 8, 1.5); c.stroke(p, .0042, .003, [v * k for v in jit(rnd, stalk_col, .1)])
            for t in (.35, .6): x1, y1, a1 = at(p, t); c.stamp(rnd.choice(bl), x1, y1, a1 + rnd.choice((-1, 1)) * rnd.uniform(25, 60), h * rnd.uniform(.2, .32), jit(rnd, rnd.choice(cols), .14), gain=k, wide=wide * .9)
            x1, y1, a1 = at(p, 1); ears(c, rnd, x1, y1, a1, k, h)
    return c


def wheat_ear(col, awn):
    def f(c, rnd, x, y, a, k, h):
        a += rnd.uniform(-10, 14); r = math.radians(a); dx, dy = math.sin(r), math.cos(r); L = .115 * rnd.uniform(.85, 1.1); cc = jit(rnd, col, .1)
        for j in range(12):
            t = j / 11; s = 1 if j % 2 else -1; px, py = x + dx * L * t, y + dy * L * t
            b = math.radians(a + s * rnd.uniform(4, 13)); c.stroke([(px, py), (px + math.sin(b) * .13, py + math.cos(b) * .13)], .0011, .0006, [v * k for v in awn])
        for j in range(12):
            t = j / 11; s = 1 if j % 2 else -1; w = .011 * (1 - .45 * abs(t - .4)); px, py = x + dx * L * t + dy * s * .0075, y + dy * L * t - dx * s * .0075; c.disc(px, py, w, [v * k * rnd.uniform(.88, 1.1) for v in cc], spec=.12, squash=1.55)
    return f


def rice_ear(col):
    def f(c, rnd, x, y, a, k, h):
        s = 1 if a > 0 else -1; cc = jit(rnd, col, .1)
        for b in range(6):
            p = curve(rnd, x, y, a + s * rnd.uniform(10, 40), .24 * rnd.uniform(.7, 1.1), s * rnd.uniform(70, 125), 8); c.stroke(p, .002, .001, [v * k for v in cc])
            for j in range(13): px, py, pa = at(p, .25 + .75 * j / 12); c.disc(px + rnd.uniform(-.006, .006), py, .0068, [v * k * rnd.uniform(.85, 1.12) for v in cc], spec=.1, squash=1.5)
    return f


def clover(rnd, n, h, col, flowers=0, gain=1.0):
    c = Cell(1024); lf = S('LeafSet024'); it = []
    for q in range(n):
        x = rnd.uniform(-.42, .42); y = h * (.25 + .75 * (q / n)) * rnd.uniform(.75, 1.05); k = gain * (.5 + .5 * q / n); p = [(x * .8, 0), (x * .92, y * .5), (x, y)]; c.stroke(p, .0032, .002, [v * k for v in g('86a653')]); it.append((x, y, k))
    for q, (x, y, k) in enumerate(it):
        a = rnd.uniform(-25, 25); cc = jit(rnd, col, .15)
        for b in (-78, 78, 0): c.stamp(rnd.choice(lf), x, y, a + b, .062 * rnd.uniform(.85, 1.2), cc, gain=k, wide=.72, tilt=(math.sin(math.radians(a + b)) * .4, .3), shadow=.3)
    for q in range(flowers):
        x, y = rnd.uniform(-.38, .38), h * rnd.uniform(.86, 1.12); c.stroke([(x * .95, y - .15), (x, y)], .0028, .002, g('8fae5a'))
        for j in range(26): b = rnd.uniform(0, 6.28); r = rnd.uniform(0, .024); c.stroke([(x + math.cos(b) * r * .4, y + math.sin(b) * r * .4), (x + math.cos(b) * r, y + math.sin(b) * r + .004)], .0032, .002, jit(rnd, g('ece8cf'), .1))
    return c


def cotton_twig(rnd, gain, bolls=0, flowers=0, dry=False):
    c = Cell(1024); lf = S('LeafSet010'); cols = [g('5d8238'), g('6f9240')] if not dry else [g('7d8240'), g('9a7a42'), g('6f7a3c')]; M = curve(rnd, 0, 0, 0, .8, rnd.uniform(-8, 8)); c.stroke(M, .009, .004, [v * gain for v in g('8a5a40')]); L = []
    for i in range(9): t = .15 + .82 * i / 8; x, y, a = at(M, t); s = 1 if i % 2 else -1; p = curve(rnd, x, y, a + s * rnd.uniform(45, 70), .34 * (1.05 - .6 * t), -s * 25); c.stroke(p, .0045, .002, [v * gain for v in g('94674a')]); L.append(p)
    L.append(M); N = 17 if dry else 30
    for q in range(N): x, y, a = at(L[q % len(L)], rnd.uniform(.4, 1)); c.stamp(rnd.choice(lf), x, y, a + rnd.uniform(-60, 60), rnd.uniform(.15, .22), jit(rnd, rnd.choice(cols), .13), gain=gain * (.6 + .4 * q / N), tilt=(rnd.uniform(-.4, .4), rnd.uniform(-.1, .4)))
    for q in range(flowers): x, y, a = at(L[(q * 3) % len(L)], .8); [c.disc(x + math.cos(b) * .02, y + math.sin(b) * .017, .021, g('f0e2a0') if q % 2 else g('e3a0a8'), spec=.1) for b in (0, 1.25, 2.5, 3.8, 5)]
    for q in range(bolls):
        x, y, a = at(L[q % len(L)], rnd.uniform(.72, 1.0)); [c.stroke([(x, y - .02), (x + math.sin(b) * .042, y - .02 + math.cos(b) * .036)], .007, .002, g('6e4a30')) for b in (-1.9, -1, 1, 1.9)]
        for j in range(15): b = rnd.uniform(0, 6.28); r = rnd.uniform(0, .026); c.disc(x + math.cos(b) * r, y + .008 + math.sin(b) * r, rnd.uniform(.013, .02), [v * rnd.uniform(.9, 1) for v in g('f3efe6')], spec=.04)
    return c


def tomato_twig(rnd, gain, fruit=None, n=0, flowers=0):
    """Pinnate, toothed tomato leaves on a hairy green shoot, trusses of fruit."""
    c = Cell(1024); lf = S('LeafSet014'); M = curve(rnd, 0, 0, 0, .82, rnd.uniform(-10, 10)); c.stroke(M, .010, .005, [v * gain for v in g('7c9a4c')]); lay = []
    for i in range(8):
        t = .1 + .88 * i / 7; x, y, a = at(M, t); s = 1 if i % 2 else -1; p = curve(rnd, x, y, a + s * rnd.uniform(45, 75), .36 * (1.1 - .5 * t), s * 35); c.stroke(p, .0045, .002, [v * gain for v in g('86a552')])
        for u, sz in ((.35, .085), (.55, .11), (.78, .12)): lay += [(rnd.random(), p, u, q * rnd.uniform(50, 75), sz) for q in (-1, 1)]
        lay.append((rnd.random() + .2, p, 1, 0, .15))
    lay.sort(key=lambda q: q[0])
    for q, (_, p, u, b, sz) in enumerate(lay):
        x, y, a = at(p, u); c.stamp(rnd.choice(lf), x, y, a + b, sz * rnd.uniform(.85, 1.15), jit(rnd, g('557a35'), .14), gain=gain * (.6 + .4 * q / len(lay)), wide=.85, tilt=(rnd.uniform(-.45, .45), rnd.uniform(-.2, .4)))
    for q in range(flowers): x, y, a = at(M, .3 + .6 * q / max(1, flowers)); [c.stamp(S('LeafSet007', 'left')[0], x + .05, y, b, .035, g('ecc531'), gain=1, wide=.6, shadow=0) for b in range(0, 360, 72)]
    for q in range(n):
        x, y, a = at(M, .15 + .7 * (q // 3) / max(1, (n - 1) // 3 + .001)); s = 1 if (q // 3) % 2 else -1; j = q % 3; x += s * (.07 + .045 * (j % 2)); y -= .035 + .062 * j; cc = fruit(rnd); c.disc(x, y, rnd.uniform(.042, .052), [v * gain for v in cc], spec=.5, squash=.92); [c.stroke([(x, y + .042), (x + math.sin(b) * .024, y + .042 - abs(math.cos(b)) * .008)], .004, .001, g('5d8a34')) for b in (-1.6, -.8, 0, .8, 1.6)]
    return c


def maize_sheet(rnd):
    """Own layout: 3 green blades, 1 dry blade, stalk, cob, tassel (fractions of the sheet; see MAIZE)."""
    bl = S('Foliage005', 'left', min_area=2500); out = []
    for i, col in enumerate((g('5d8a35'), g('6f9a3e'), g('4f7c30'), g('b59a5c'))):
        c = Cell(256, 1024); c.stamp(bl[min(i, 2)] if i < 3 else bl[2], 0, 0, 0, 3.95, col, keep=.75, wide=[7.5, 7.0, 6.6, 6.6][i], shadow=0); yy, xx = np.mgrid[0:1024, 0:256].astype(np.float32); m = np.exp(-((xx - 128) / 7) ** 2)[..., None]; c.rgb = c.rgb * (1 - m * .55) + np.array(g('c3d08a') if i < 3 else g('d8c48c'), np.float32) * m * .55; out.append((c, i * 150, 0, 150, 1024))
    c = Cell(128, 1024); yy, xx = np.mgrid[0:1024, 0:128].astype(np.float32); v = yy / 1024; nz = cv2.resize(np.random.RandomState(1).rand(40, 40).astype(np.float32), (128, 1024), interpolation=cv2.INTER_CUBIC); c.a[:] = 1; c.rgb[:] = np.array(g('7f9a48'), np.float32) * (.7 + .4 * nz[..., None]); c.rgb *= np.where((v * 7) % 1 < .045, .6, np.where((v * 7) % 1 < .1, 1.25, 1))[..., None]; out.append((c, 600, 0, 64, 1024))
    c = Cell(320, 640)                                                                                    # cob in its husk with silk
    for a, l, k in ((-13, 1.5, .7), (13, 1.5, .75), (-5, 1.7, .9), (6, 1.65, 1.0)): c.stamp(S('LeafSet018')[0], a * .004, .02, a, l, jit(rnd, g('9db45c'), .06), gain=k, wide=.6)
    for j in range(60): c.stroke(curve(rnd, rnd.uniform(-.05, .05), 1.55, rnd.uniform(-50, 50), rnd.uniform(.2, .4), rnd.uniform(-120, 120), 6), .006, .003, jit(rnd, g('8c5630'), .25))
    out.append((c, 668, 560, 180, 464)); c = Cell(512, 512); M = curve(rnd, 0, 0, 0, .9, 5); L = [M] + [curve(rnd, *at(M, .1 + .05 * i)[:2], (1 if i % 2 else -1) * rnd.uniform(18, 48), rnd.uniform(.5, .72), (1 if i % 2 else -1) * 30) for i in range(10)]
    for p in L:
        c.stroke(p, .006, .003, g('b59c58'))
        for j in range(26): x, y, a = at(p, .15 + .85 * j / 25); s = 1 if j % 2 else -1; c.stroke([(x, y), (x + s * .018, y + .022)], .009, .003, jit(rnd, g('c2a45e'), .15))
    out.append((c, 668, 0, 356, 540)); return out


MAIZE = dict(b=[(i * 150 / 1024 + .003, .003, (i * 150 + 150) / 1024 - .003, .997) for i in range(4)], stalk=(604 / 1024, .003, 660 / 1024, .997), cob=(671 / 1024, .003, 845 / 1024, .45), tassel=(671 / 1024, 1 - 537 / 1024, 1021 / 1024, .997))


# ---------------------------------------------------------------- meshes
def patch(seed, n, h, cells, width, half=.5, segs=2, lean=.16, hv=.12, rows=0):
    """Cards standing in a 1 m square (rows > 0: in that many drill rows), turned every way, bending out a little."""
    rnd = random.Random(seed); K = Kit(); m = int(math.ceil(math.sqrt(n)))
    for i in range(n):
        a, b = i % m, i // m; x, y = [((q + .5 + rnd.uniform(-.25, .25)) / m - .5) * 2 * (half - width * .22) for q in (a, b)]; yaw = i * 2.39996 + rnd.uniform(-.3, .3)
        if rows: y = ((i % rows + .5) / rows - .5) * 2 * half; x = ((i // rows + rnd.uniform(.2, .8)) / math.ceil(n / rows) - .5) * 2 * (half - width * .2); yaw = rnd.uniform(-.7, .7) + (math.pi / 2 if i % 3 == 0 else 0)
        s = Vector((math.cos(yaw), math.sin(yaw), 0)); f = Vector((-s.y, s.x, 0)) * rnd.choice((-1, 1)); H = h * rnd.uniform(1 - hv, 1 + hv); w = width * rnd.uniform(.9, 1.1); ph = rnd.random(); p = Vector((x, y, -.02)); l = lean * rnd.uniform(.4, 1.3)
        pts = [p + Vector((0, 0, H * (k / segs) * (1 - .06 * l * k))) + f * (l * H * (k / segs) ** 2) for k in range(segs + 1)]; ns = [(Vector((0, 0, .9)) + f * .35 + s * 0).normalized()] * (segs + 1)
        c = rnd.choice(cells); c = (c[2], c[1], c[0], c[3]) if rnd.random() < .5 else c
        K.strip(pts, [s] * (segs + 1), [w] * (segs + 1), c, ns, [((k / segs) ** 1.4, k / segs, ph, .5 + .5 * k / segs) for k in range(segs + 1)], 0)
    return K


def maize(stage):
    rnd = random.Random(40 + stage); K = Kit(); H, nl, L, W = ((.16, 4, .26, .045), (.75, 7, .62, .085), (1.75, 10, .92, .125), (2.15, 11, .92, .12))[stage]; seg = (2, 3, 5, 5)[stage]
    spots = [(-.27, -.27), (-.22, .24), (.26, -.2), (.24, .3)]
    for (x, y) in spots:
        o = Vector((x + rnd.uniform(-.04, .04), y + rnd.uniform(-.04, .04), -.02)); h = H * rnd.uniform(.9, 1.08); ln = Vector((rnd.uniform(-.05, .05), rnd.uniform(-.05, .05), 0)) * h; yw = rnd.uniform(0, math.pi); ph = rnd.random()
        if stage: K.tube([o, o + Vector((0, 0, h * .55)) + ln * .3, o + Vector((0, 0, h)) + ln], [.016 + .004 * stage, .013 + .003 * stage, .006], 4, 1, 0, [(0, 0, ph, .5), (.25, 0, ph, .8), (.6, 0, ph, 1)], uvrect=MAIZE['stalk'])
        for i in range(nl):
            t = (i + .6) / nl; yaw = yw + (math.pi if i % 2 else 0) + rnd.uniform(-.4, .4); d = Vector((math.cos(yaw), math.sin(yaw), 0)); s = Vector((-d.y, d.x, 0)); p = o + ln * t * t + Vector((0, 0, h * (t * .93 if stage else .1 + .3 * t))); l = L * rnd.uniform(.85, 1.1) * (1 - .55 * abs(t - .5) ** 1.3 * 1.6); pitch = math.radians(66 + 12 * t); dry = stage == 3 and (t < .4 or rnd.random() < .35); drp = math.radians((95 if not dry else 125) + rnd.uniform(-15, 15)); pts = []; ns = []; cs = []; ws = []; fo = []
            for k in range(seg + 1):
                u = k / seg; a = pitch - drp * u ** 1.25; dr = d * math.cos(a) + Vector((0, 0, math.sin(a))); un = d * -math.sin(a) + Vector((0, 0, math.cos(a)))
                if k: p = p + dr * l / seg
                pts.append(p.copy()); ns.append((un * .6 + Vector((0, 0, .6)) + d * .15).normalized()); cs.append((.15 + .6 * t + .25 * u, u, ph, .45 + .55 * t)); ws.append(W * 1.15); fo.append(un * -.18 * W)
            K.strip(pts, [s] * (seg + 1), ws, MAIZE['b'][3 if dry else rnd.randrange(3)], ns, cs, 0, fold=fo if stage >= 2 and False else None)
        top = o + ln + Vector((0, 0, h - .03))
        if stage >= 2:
            for q in range(2): a = yw + q * math.pi / 2; s = Vector((math.cos(a), math.sin(a), 0)); K.strip([top, top + Vector((0, 0, .36))], [s, s], [.26, .26], MAIZE['tassel'], [Vector((0, 0, 1))] * 2, [(.6, .2, ph, 1), (1, .7, ph, 1)], 0)
            for q in range(2 if rnd.random() < .5 else 1): a = yw + math.pi / 2 + q * math.pi; d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0)); b = o + Vector((0, 0, h * (.42 + .1 * q))) + d * .012; K.strip([b, b + d * .09 + Vector((0, 0, .27))], [s, s], [.1, .1], MAIZE['cob'], [(d + Vector((0, 0, .5))).normalized()] * 2, [(.3, 0, ph, .8), (.35, 0, ph, .9)], 0); K.strip([b, b + d * .06 + Vector((0, 0, .27))], [d, d], [.09, .09], MAIZE['cob'], [(s + Vector((0, 0, .6))).normalized()] * 2, [(.3, 0, ph, .8), (.35, 0, ph, .9)], 0)
    return K


def bushes(seed, spots, h, n, size, cells, stake=None, stemrect=None, droop=.14, low=.09):
    """Leafy plants of twig cards round a stem (cotton, tomato)."""
    rnd = random.Random(seed); K = Kit()
    for (x, y) in spots:
        o = Vector((x, y, -.02)); H = h * rnd.uniform(.9, 1.1); ph = rnd.random()
        if stake: K.tube([o + Vector((.03, 0, 0)), o + Vector((.03, 0, stake))], [.012, .011], 3, 1, 0, [(0, 0, 0, 1)] * 2, uvrect=stemrect)
        for i in range(n):
            t = (i + .5) / n; yaw = i * 2.39996 + rnd.uniform(-.3, .3); d = Vector((math.cos(yaw), math.sin(yaw), 0)); s = Vector((-d.y, d.x, 0)); e = math.radians(30 + 55 * t ** 1.3); dr = d * math.cos(e) + Vector((0, 0, math.sin(e))); un = d * -math.sin(e) + Vector((0, 0, math.cos(e))); l = size * rnd.uniform(.85, 1.15) * (1 - .3 * t); p = o + Vector((0, 0, max(low, H * t * .88 - l * .25 * t)))
            if p.z + l * math.sin(e) > H * 1.08: l = max(.12, (H * 1.08 - p.z) / math.sin(e))
            pts = [p + dr * l * u - Vector((0, 0, droop * l * u * u * (1 - t))) for u in (0, .5, 1)]; c = rnd.choice(cells); c = (c[2], c[1], c[0], c[3]) if rnd.random() < .5 else c
            K.strip(pts, [s] * 3, [l * 1.0] * 3, c, [(un * .5 + d * .45 * u + Vector((0, 0, .5))).normalized() for u in (0, .5, 1)], [((.1 + .7 * t) * (.4 + .6 * u), u, ph, .45 + .55 * max(t, u)) for u in (0, .5, 1)], 0)
    return K


R4 = RECT4
def grid4(cells): return [(c, i % 2 * 512, i // 2 * 512, 512, 512) for i, c in enumerate(cells)]


def stem_patch(rgb, a, n, col): a[0:32, 0:32] = 1; n[0:32, 0:32] = 0; rgb[0:32, 0:32] = col                 # a bit of plain wood in the top left corner
T4 = [(0, .5, .5, 1 - 36 / 1024)] + R4[1:]
STEM = (6 / 1024, 1 - 26 / 1024, 26 / 1024, 1 - 6 / 1024)


def wheat(rnd):
    gr = [g('5f8f35'), g('78a344'), g('6b9a3c')]; ye = [g('c9a657'), g('b8934a'), g('d6b86c')]
    return grid4([blades(rnd, 46, .62, gr, .42), blades(rnd, 40, .95, gr, .4), blades(rnd, 30, .72, gr + [g('8fae50')], .36, 16, 1, wheat_ear(g('8fae58'), g('a9bf6c')), None, 17, g('7fa04a')), blades(rnd, 20, .66, ye, .34, 14, 1, wheat_ear(g('d9b25f'), g('e4c884')), None, 25, g('d0ad60'))]), \
        [lambda: patch(1, 10, .16, [R4[0]], .3, .5, 1), lambda: patch(2, 13, .42, [R4[1]], .42), lambda: patch(3, 16, .92, [R4[2]], .56, lean=.1), lambda: patch(4, 17, .95, [R4[3]], .58, lean=.14)]


def rice(rnd):
    gr = [g('6f9c38'), g('86b048'), g('7aa640')]; ye = [g('b3a04c'), g('c4ae58'), g('94a048')]
    return grid4([blades(rnd, 30, .75, gr, .3, 16), blades(rnd, 54, .92, gr, .34, 24), blades(rnd, 38, .86, gr, .33, 24, 1, rice_ear(g('a3b35c')), None, 12, g('8aa850')), blades(rnd, 32, .78, ye, .33, 26, 1, rice_ear(g('d6b052')), None, 18, g('c0a855'))]), \
        [lambda: patch(1, 9, .2, [R4[0]], .22, .48, 1, rows=3), lambda: patch(2, 14, .5, [R4[1]], .48), lambda: patch(3, 16, .85, [R4[2]], .6, lean=.18), lambda: patch(4, 17, .82, [R4[3]], .62, lean=.24)]


def berseem(rnd):
    return grid4([clover(rnd, 26, .5, g('6c9c3c')), clover(rnd, 74, .8, g('5c9036')), clover(rnd, 86, .86, g('538630')), clover(rnd, 80, .84, g('5a8c34'), 9)]), \
        [lambda: patch(1, 9, .13, [R4[0]], .34, .5, 1), lambda: patch(2, 14, .28, [R4[1]], .46, lean=.3), lambda: patch(3, 17, .45, [R4[2], R4[1]], .56, lean=.34), lambda: patch(4, 18, .55, [R4[3], R4[3], R4[2]], .6, lean=.34)]


def cotton(rnd):
    sp = [(-.25, -.3), (-.22, .08), (.24, -.12), (.26, .28), (-.2, .4)]
    return grid4([cotton_twig(rnd, 1), cotton_twig(rnd, 1, 0, 4), cotton_twig(rnd, 1, 11, 0, True), cotton_twig(rnd, .72, 5, 0, True)]), \
        [lambda: bushes(1, sp, .16, 4, .15, [R4[0]]), lambda: bushes(2, sp, .5, 8, .36, [R4[0]]), lambda: bushes(3, sp, .9, 12, .48, [R4[1], R4[0]]), lambda: bushes(4, sp, 1.05, 13, .5, [R4[2], R4[2], R4[2], R4[3]])]


def tomato(rnd):
    red = lambda r: jit(r, g('cf2f1e') if r.random() < .75 else g('dd7a26'), .06); grn = lambda r: jit(r, g('8fae4a'), .08); one = [(0, 0)]
    cells = grid4([tomato_twig(rnd, 1), tomato_twig(rnd, 1, None, 0, 5), tomato_twig(rnd, 1, grn, 6), tomato_twig(rnd, 1, red, 9)]); cells[0] = (cells[0][0], 0, 36, 512, 476)
    return cells, [lambda: bushes(1, one, .2, 6, .17, [T4[0]]), lambda: bushes(2, one, .6, 13, .36, [T4[0], T4[1]], .95, STEM), lambda: bushes(3, one, 1.15, 26, .44, [T4[2], T4[1], T4[0]], 1.35, STEM), lambda: bushes(4, one, 1.3, 30, .45, [T4[3], T4[3], T4[0]], 1.4, STEM)]


CROPS = {'Wheat': wheat, 'Maize': lambda r: (maize_sheet(r), [lambda s=s: maize(s) for s in range(4)]), 'Rice': rice, 'Berseem': berseem, 'Cotton': cotton, 'Tomato': tomato}


def main(names):
    reset(); rows = []; ims = []; made = []; os.makedirs('/home/claude/prev', exist_ok=True)
    for name in names:
        rnd = random.Random(sum(map(ord, name))); cells, ms = CROPS[name](rnd); rgb, a, n = atlas(cells, 1024, 1.12)
        if name == 'Tomato': stem_patch(rgb, a, n, g('a98a5c'))
        gm, pm = save_atlas(G, "Crop" + name, rgb, a, n, smooth=.32); ims.append((rgb, a))
        for s, f in enumerate(ms):
            K = f(); nm = "%s_%d" % (name, s + 1); ob = K.obj(nm + "_LOD0", [pm]); made.append((name, nm, ob, K.tris(), gm)); lo, hi = size_of([ob]); print("CROP", nm, K.tris(), [round(v, 2) for v in hi - lo], flush=True)
    C = Image.new('RGB', (3 * 560, (len(ims) + 2) // 3 * 560))
    for i, (rgb, a) in enumerate(ims): C.paste(Image.fromarray((np.clip(rgb * a[..., None] + (1 - a[..., None]) * .75, 0, 1) * 255).astype(np.uint8)).resize((560, 560), Image.LANCZOS), (i % 3 * 560, i // 3 * 560))
    C.save('/home/claude/prev/crop_cells.jpg'); px = 2048 // 5; cells = []; far = []
    for i, m in enumerate(made): rgb, a, lo, hi = shoot([m[2]], 420, .3); x, y = i % 5 * px, i // 5 * px; cells.append((Raw(rgb, a), x, y, px, px)); far.append((lo, hi, ((x + 3) / 2048, 1 - (y + px - 3) / 2048, (x + px - 3) / 2048, 1 - (y + 3) / 2048)))
    rgb, a, n = atlas(cells, 2048); gf, fm = save_atlas(G, "CropsFar", rgb, a, n, smooth=.2, cutoff=.33)
    for (name, nm, ob, t, gm), (lo, hi, r) in zip(made, far):
        K = cross_card(lo, hi, r, 3, 1.4); l1 = K.obj(nm + "_LOD1", [fm]); fbx = os.path.join(OUT, G, nm + ".fbx"); export_fbx([ob, l1], fbx); fbx_meta(fbx, {"Crop" + name: gm, "CropsFar": gf}, lod_pct=(.06, .008)); d = hi - lo
        register("Crop_" + nm, path="%s/%s/%s" % (RES, G, nm), size=[round(d.x, 2), round(d.y, 2), round(d.z, 2)], tris=[t, K.tris()], tex=1024, use="Crop, growth stage %s of 4, one per square metre, one material, instanced" % nm[-1], place="CropVisuals (fields, beds), GroundCover (Delta strips)", kb=os.path.getsize(fbx) // 1024, sheet="docs/art/sheets/Crops.jpg")
        rows.append(("%s %d tris" % (nm, t), ob))
    shots = []
    for i in range(0, len(rows), 4):                                                                      # each crop as a strip: 4 stages, 3 x 3 patches each, beside a person
        show = []
        for s in range(4):
            for q in range(9): o = dup(rows[i + s][1], "sh", loc=((s - 1.5) * 3.5 + (q % 3 - 1) * 1.0, (q // 3 - 1) * 1.0, 0), rot_z=q * 1.3); show.append(o)
        bpy.context.view_layer.update()
        f = render_views(show, "/tmp/_cr%d" % i, ((8, 14, 1.0),), res=(1500, 420), samples=32, person_at=(-7.3, 0, 0), ground_col=(.2, .13, .08))[0]; im = Image.open(f); ImageDraw.Draw(im).text((6, 6), "   ".join(r[0] for r in rows[i:i + 4]), fill=(255, 255, 160)); im.save(f); shots.append(f); [bpy.data.objects.remove(o, do_unlink=True) for o in show]
    sheet(shots, os.path.join(SHEETS, "Crops.jpg") if len(names) == 6 else '/home/claude/prev/crops.jpg', cols=1)


main(sys.argv[1:] or list(CROPS))
