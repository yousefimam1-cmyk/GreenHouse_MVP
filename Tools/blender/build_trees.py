"""Trees and shrubs that really grow there, 2 variants each, 4 LODs (the last = picture cards in one shared atlas).
Species from REALISM.md. Najd: Acacia (talh / samr), Sidr, Athel, Tarfa, Ghada, Arfaj, Rimth. Delta: Casuarina, Eucalyptus, Willow (safsaf),
Mulberry, Sycamore (fig), Mango, Citrus, Banana, Tarfa, Reed, Typha.  python3 build_trees.py [names]  (the far atlas is shared: run it whole for the final)"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from plantlib import *
G = "Trees"


def ell(cz, rx, rz, hollow=0.45, flat=0.0, lumps=0, seed=0):
    """Crown made of a few overlapping ellipsoids (lumps) so the outline is uneven."""
    r0 = random.Random(seed); L = [(0, 0, cz, rx, rz)]
    for i in range(lumps):
        a = 2.4 * i + r0.uniform(-.4, .4); k = r0.uniform(0.42, 0.6); zz = (i + .5) / lumps * 2 - 1; o = math.sqrt(max(0.05, 1 - zz * zz * .8)) * .7
        L.append((math.cos(a) * rx * o, math.sin(a) * rx * o, cz + zz * .62 * rz, rx * k, max(rz * k * .8, rx * k * .7)))
    if lumps: L[0] = (0, 0, cz, rx * 0.62, rz * 0.85)
    def f(rnd):
        x, y, z, a, b = L[rnd.randrange(len(L))]; v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized() * rnd.uniform(hollow, 1) ** 0.6
        return None if v.z < -1 + flat else (x + v.x * a, y + v.y * a, z + v.z * b)
    return f


def cone(z0, z1, r, seed=0):
    """Tall narrow crown (casuarina)."""
    def f(rnd):
        t = rnd.random() ** 1.25; q = r * (1 - t) ** 0.6 * math.sqrt(rnd.uniform(.1, 1)); a = rnd.uniform(0, 2 * math.pi); return (math.cos(a) * q, math.sin(a) * q, z0 + (z1 - z0) * t)
    return f


def umbrella(r, z, thick, seed):
    r0 = random.Random(seed); pads = [(0, 0, 0.35, 0.5 * r)] + [(math.cos(a) * r * 0.62, math.sin(a) * r * 0.62, r0.uniform(-.45, .3), r0.uniform(0.36, 0.5) * r) for a in [i * 2 * math.pi / 5 + r0.uniform(-.35, .35) for i in range(5)]]
    def f(rnd):
        x, y, dz, pr = pads[rnd.randrange(len(pads))]; a = rnd.uniform(0, 2 * math.pi); q = pr * math.sqrt(rnd.random())
        return (x + math.cos(a) * q, y + math.sin(a) * q, z + dz + thick * (1 - (q / pr) ** 2) * rnd.uniform(0.2, 1))
    return f


LOW = (0.22, 0.09, 0.035, 0.008)
S = sprites
SPECIES = {
    # leaves: function(rnd, gain, cell number) -> Cell; v: the two variants
    'Acacia': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet002'), g('74823f'), 0.13, n_side=13, per=9, side_len=0.40, spread=62, leaf_ang=62, gain=k, wide=0.72, main=0.9, wood=g('5e4a38'), young=g('93a052')),
                   v=[dict(limbs=5, limb_r=2.0, limb_z=3.9, fork=1.25, crown=umbrella(3.9, 4.3, 0.75, 1), r0=0.21, points=420, cards=330, size=1.25, trop=(0, 0, 0.12), droop=0.12, lean=0.5, power=0.5, centre=-0.6, out=0.7, lift=0.05, flute=.12),
                      dict(limbs=4, limb_r=1.7, limb_z=3.3, fork=0.8, crown=umbrella(3.3, 3.7, 0.7, 5), r0=0.17, points=380, cards=300, size=1.2, trop=(0, 0, 0.12), droop=0.12, lean=0.4, power=0.5, centre=-0.6, out=0.7, lift=0.05)]),
    'Sidr': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet024'), g('5f7a35'), 0.095, n_side=11, per=10, side_len=0.42, spread=58, gain=k, wood=g('6a5542'), hang=0.15, young=g('86a04a')),
                 v=[dict(limbs=4, limb_r=1.3, limb_z=3.2, fork=1.2, crown=ell(3.6, 2.9, 1.9, 0.5, 0.2, 7, 3), r0=0.2, points=420, cards=400, size=1.15, droop=0.4, centre=0.2, flute=.12),
                    dict(fork=0.9, stems=3, stem_out=0.5, crown=ell(2.9, 2.4, 1.8, 0.5, 0.2, 6, 8), r0=0.13, points=380, cards=350, size=1.1, droop=0.4, centre=0.2)]),
    'Athel': dict(bark='BarkRough', leaves=lambda r, k, i: needles(r, g('8a9678'), k, n_side=13, per=34, length=0.17, r=0.0028, hang=0.35, spread=42, wood=g('6e4f3e')),
                  v=[dict(fork=1.3, stems=2, stem_out=0.5, crown=ell(4.4, 3.0, 3.0, 0.45, 0.1, 8, 3), r0=0.24, points=420, cards=420, size=1.6, droop=0.5, trop=(0, 0, 0.15), centre=0.2, flute=.15),
                     dict(fork=0.8, stems=4, stem_out=0.7, crown=ell(2.9, 2.3, 2.0, 0.45, 0.1, 6, 7), r0=0.11, points=340, cards=340, size=1.35, droop=0.5, trop=(0, 0, 0.12), centre=0.15)]),
    'Tarfa': dict(bark='BarkRough', lod=(0.28, 0.11, 0.04, 0.008), leaves=lambda r, k, i: needles(r, g('8d9a72'), k, n_side=13, per=32, length=0.17, r=0.003, hang=0.25, spread=42, wood=g('7a4a38'), dots=(g('d0a8a0'), .25 if i < 2 else 0, .008)),
                  v=[dict(fork=0.4, stems=6, stem_out=0.55, crown=ell(1.5, 1.5, 1.15, 0.45, 0.1, 6, 3), r0=0.05, points=260, cards=270, size=0.95, step=0.18, reach=1.0, kill=0.3, droop=0.4, trop=(0, 0, 0.1), centre=0.0, tile=.5, leaf_from=.25),
                     dict(fork=0.3, stems=5, stem_out=0.45, crown=ell(1.0, 1.15, 0.8, 0.45, 0.1, 5, 7), r0=0.036, points=210, cards=210, size=0.75, step=0.15, reach=0.8, kill=0.25, droop=0.4, trop=(0, 0, 0.1), centre=0.0, tile=.5, leaf_from=.2)]),
    'Ghada': dict(bark='BarkEuc', lod=(0.28, 0.11, 0.04, 0.008), leaves=lambda r, k, i: needles(r, g('93a06a'), k, n_side=11, per=24, length=0.24, r=0.0034, hang=0.3, spread=40, wood=g('cdbfa6')),
                  v=[dict(fork=0.5, stems=3, stem_out=0.5, crown=ell(1.9, 1.5, 1.1, 0.4, 0.1, 6, 4), r0=0.09, points=240, cards=220, size=0.95, step=0.2, reach=1.1, kill=0.34, droop=0.45, centre=0.0, tile=.6, leaf_from=.4, lean=.4, wob=.12),
                     dict(fork=0.35, stems=4, stem_out=0.45, crown=ell(1.25, 1.15, 0.75, 0.4, 0.1, 5, 8), r0=0.06, points=200, cards=170, size=0.8, step=0.16, reach=0.9, kill=0.28, droop=0.45, centre=0.0, tile=.6, leaf_from=.3, lean=.3, wob=.12)]),
    'Mulberry': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet023', 'left'), g('6a9438'), 0.15, n_side=9, per=7, side_len=0.42, spread=52, gain=k, wood=g('7c6a50'), hang=0.3, young=g('8fb04c'), keep=.5),
                     v=[dict(limbs=5, limb_r=1.7, limb_z=3.7, fork=1.5, crown=ell(4.1, 3.2, 2.2, 0.55, 0.1, 8, 5), r0=0.24, points=430, cards=440, size=1.4, droop=0.45, centre=0.2, flute=.15),
                        dict(limbs=4, limb_r=1.4, limb_z=3.1, fork=1.2, crown=ell(3.4, 2.6, 1.9, 0.55, 0.1, 7, 10), r0=0.18, points=380, cards=370, size=1.3, droop=0.45, centre=0.2)]),
    'Arfaj': dict(bark='BarkRough', lod=LOW, leaves=lambda r, k, i: twig(r, S('LeafSet003'), g('8a9468'), 0.075, n_side=13, per=9, side_len=0.42, spread=42, gain=k, wood=g('a08c6c'), young=g('a8ad7c'), wide=.7, fruit=(g('e2b92c'), 0.018, 6 if i < 2 else 2)),
                  v=[dict(fork=0.13, stems=7, stem_out=0.24, crown=ell(0.42, 0.62, 0.38, 0.4, 0.2, 5, 3), r0=0.02, points=170, cards=170, size=0.42, step=0.1, reach=0.6, kill=0.18, droop=0.1, leaf_from=0.06, centre=-0.2, tile=0.4, lean=0.08, rmin=0.008),
                     dict(fork=0.1, stems=6, stem_out=0.2, crown=ell(0.3, 0.46, 0.27, 0.4, 0.2, 5, 9), r0=0.016, points=140, cards=130, size=0.35, step=0.08, reach=0.5, kill=0.15, droop=0.1, leaf_from=0.05, centre=-0.2, tile=0.4, lean=0.08, rmin=0.007)]),
    'Rimth': dict(bark='BarkRough', lod=LOW, leaves=lambda r, k, i: needles(r, g('9aa07a') if i % 2 == 0 else g('a89c74'), k, n_side=11, per=18, length=0.24, r=0.0045, hang=0.0, spread=36, wood=g('b09c80'), dots=(g('c9b48c'), .12, .008)),
                  v=[dict(fork=0.1, stems=8, stem_out=0.3, crown=ell(0.4, 0.72, 0.36, 0.35, 0.25, 6, 3), r0=0.022, points=170, cards=165, size=0.46, step=0.1, reach=0.6, kill=0.18, droop=0.0, leaf_from=0.05, centre=-0.35, tile=0.4, lean=0.1, rmin=0.008, lift=.15),
                     dict(fork=0.08, stems=6, stem_out=0.22, crown=ell(0.27, 0.5, 0.25, 0.35, 0.25, 5, 7), r0=0.016, points=130, cards=120, size=0.36, step=0.08, reach=0.5, kill=0.15, droop=0.0, leaf_from=0.04, centre=-0.35, tile=0.4, lean=0.1, rmin=0.007, lift=.15)]),
    'Sycamore': dict(bark='BarkSycamore', leaves=lambda r, k, i: twig(r, S('LeafSet024'), g('4f7030'), 0.15, n_side=9, per=7, side_len=0.42, spread=55, gain=k, wood=g('8a7350'), hang=0.1, wide=1.05, young=g('7b9a45')),
                     v=[dict(limbs=6, limb_r=2.9, limb_z=5.0, fork=1.7, crown=ell(5.7, 5.2, 3.3, 0.55, 0.2, 10, 2), r0=0.52, points=620, cards=640, size=1.6, step=0.42, reach=2.6, kill=0.75, droop=0.3, centre=0.15, flute=.2, tile=1.4, power=0.5, flare=1.5),
                        dict(limbs=5, limb_r=2.6, limb_z=4.3, fork=1.4, crown=ell(4.9, 4.6, 3.0, 0.55, 0.2, 9, 7), r0=0.38, points=560, cards=580, size=1.55, step=0.42, reach=2.6, kill=0.75, droop=0.3, centre=0.15, flute=.2, tile=1.4, power=0.5, flare=1.4)]),
    'Eucalyptus': dict(bark='BarkEuc', leaves=lambda r, k, i: twig(r, S('LeafSet013'), g('6c8262'), 0.23, n_side=9, per=7, side_len=0.40, spread=40, gain=k, wood=g('8c7460'), hang=0.62, wide=0.85, keep=0.35, young=g('93a878')),
                       v=[dict(fork=4.2, crown=ell(9.3, 2.6, 4.4, 0.4, 0.05, 9, 6), r0=0.26, points=430, cards=460, size=1.6, step=0.36, reach=2.4, kill=0.7, droop=0.6, trop=(0, 0, 0.3), centre=0.35, tile=1.3, power=0.45, lean=0.3),
                          dict(fork=3.2, crown=ell(7.8, 2.3, 3.9, 0.4, 0.05, 8, 12), r0=0.21, points=390, cards=410, size=1.5, step=0.36, reach=2.4, kill=0.7, droop=0.6, trop=(0, 0, 0.3), centre=0.35, tile=1.3, power=0.45, lean=0.5)]),
    'Willow': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet013'), g('7f9a4c'), 0.17, n_side=9, per=11, side_len=0.46, spread=34, leaf_ang=32, gain=k, wood=g('8a7a4c'), hang=0.45, wide=0.8, keep=0.35, young=g('a3b862')),
                   v=[dict(limbs=4, limb_r=1.5, limb_z=4.3, fork=1.4, crown=ell(4.5, 3.1, 2.4, 0.5, 0.1, 8, 4), r0=0.24, points=420, cards=460, size=1.7, droop=1.0, centre=0.4, flute=.15, lean=0.6),
                      dict(fork=1.2, stems=2, stem_out=0.4, crown=ell(3.8, 2.6, 2.1, 0.5, 0.1, 7, 9), r0=0.17, points=380, cards=400, size=1.55, droop=1.0, centre=0.4, lean=0.6)]),
    'Casuarina': dict(bark='BarkRough', leaves=lambda r, k, i: needles(r, g('5f7350'), k, n_side=11, per=26, length=0.34, r=0.0021, hang=0.55, spread=38, wood=g('6a5848'), dots=(g('6e5636'), .03, .009)),
                      v=[dict(fork=2.2, crown=cone(2.4, 12.0, 2.5, 1), r0=0.2, points=620, cards=560, size=1.45, step=0.32, reach=2.2, kill=0.6, droop=0.45, trop=(0, 0, 0.18), centre=0.3, tile=0.9, lean=0.15, lift=.1),
                         dict(fork=1.8, crown=cone(2.0, 9.8, 2.1, 4), r0=0.16, points=520, cards=470, size=1.35, step=0.3, reach=2.2, kill=0.6, droop=0.45, trop=(0, 0, 0.18), centre=0.3, tile=0.9, lean=0.2, lift=.1)]),
    'Mango': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet018'), g('3f6530'), 0.27, n_side=7, per=6, side_len=0.36, spread=52, gain=k, wood=g('5e5240'), hang=0.35, wide=0.62, fruit=(g('d9a13a'), 0.04, 2 if i % 2 == 0 else 0, 1.35), young=g('5f8038')),
                  v=[dict(limbs=4, limb_r=1.2, limb_z=3.0, fork=1.1, crown=ell(3.5, 2.7, 2.3, 0.6, 0.12, 8, 3), r0=0.19, points=400, cards=420, size=1.25, droop=0.4, centre=0.25),
                     dict(limbs=4, limb_r=1.0, limb_z=2.6, fork=0.9, crown=ell(3.0, 2.3, 2.0, 0.6, 0.12, 7, 5), r0=0.16, points=360, cards=370, size=1.2, droop=0.4, centre=0.25)]),
    'Citrus': dict(bark='BarkRough', leaves=lambda r, k, i: twig(r, S('LeafSet022')[1:], g('3f6a2a'), 0.135, n_side=9, per=8, side_len=0.42, spread=58, gain=k, wood=g('6a6048'), fruit=(g('e58a1c'), 0.042, 3 if i % 2 == 0 else 1), young=g('7da042')),
                   v=[dict(fork=0.7, crown=ell(2.0, 1.55, 1.35, 0.6, 0.1, 7, 2), r0=0.1, points=300, cards=310, size=0.85, step=0.2, reach=1.1, kill=0.35, droop=0.3, centre=0.3, tile=0.6),
                      dict(fork=0.6, crown=ell(1.75, 1.3, 1.2, 0.6, 0.1, 6, 6), r0=0.085, points=260, cards=270, size=0.8, step=0.2, reach=1.1, kill=0.35, droop=0.3, centre=0.3, tile=0.6)]),
}


# ---------------------------------------------------------------- water plants and banana: no branches
def reed_cell(rnd, gain, dry):
    c = Cell(1024); bl = S('Foliage001', min_area=1500)[:8]; pl = S('Foliage002', close=5); st = []
    for i in range(9): x = rnd.uniform(-.3, .3); st.append(curve(rnd, x, 0, x * 25 + rnd.uniform(-5, 5), rnd.uniform(0.72, 0.9), x * 20 + rnd.uniform(-8, 8)))
    for q, p in enumerate(st):
        k = gain * (0.6 + 0.4 * q / 8); c.stroke(p, 0.006, 0.003, [v * k for v in (g('b0a468') if dry else g('8b9a52'))])
        for j in range(7):
            x, y, a = at(p, 0.15 + 0.78 * j / 6); s = 1 if j % 2 else -1
            c.stamp(rnd.choice(bl), x, y, a + s * rnd.uniform(18, 48), rnd.uniform(0.24, 0.4), jit(rnd, g('b5a468') if dry and rnd.random() < .7 else g('6f8a3c')), gain=k, wide=0.8, tilt=(s * .4, .2))
        if rnd.random() < 0.7: x, y, a = at(p, 0.95); c.stamp(rnd.choice(pl), x, y - .02, a + rnd.uniform(-12, 12), 0.2, jit(rnd, g('a58a68')), gain=k * 1.1, wide=1.5)
    return c


def typha_cell(rnd, gain, dry):
    """Cattail: long upright blades, brown heads."""
    c = Cell(1024); bl = S('Foliage001', min_area=1500)[:7]; N = 26
    for q in range(N):
        x = rnd.uniform(-.26, .26); k = gain * (.6 + .4 * q / N)
        if q % 4 == 3:
            p = curve(rnd, x, 0, x * 20, rnd.uniform(.66, .84), x * 14); c.stroke(p, .005, .003, [v * k for v in g('93a05a')]); x1, y1, _ = at(p, .98); x0, y0, _ = at(p, .8); c.stroke([(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2), (x1, y1)], .0125, .0125, [v * k for v in jit(rnd, g('6e4426'))]); continue
        c.stamp(rnd.choice(bl), x, -.01, x * 38 + rnd.uniform(-9, 9), rnd.uniform(.6, .95), jit(rnd, g('b0a062') if dry and rnd.random() < .5 else g('6c8f42')), gain=k, wide=.42, tilt=(rnd.uniform(-.4, .4), .2))
    return c


def tufts(seed, n, r, h, wide=0.62):
    out = []
    for lod, (fr, segs, gr) in enumerate(((1, 2, 1), (0.5, 1, 1.35), (0.25, 1, 1.8))):
        rnd = random.Random(seed); K = Kit()
        for i in range(max(3, int(n * fr))):
            a = i * 2.39996; q = r * math.sqrt((i + 0.5) / n / fr); p = Vector((math.cos(a) * q, math.sin(a) * q, -0.05)); yaw = rnd.uniform(0, math.pi); s = Vector((math.cos(yaw), math.sin(yaw), 0)); H = h * rnd.uniform(0.75, 1.1); ph = rnd.random()
            o = Vector((math.cos(a), math.sin(a), 0)) * 0.16 * q / r * H; nn = Vector((math.cos(a) * .5, math.sin(a) * .5, 0.8)).normalized()
            K.strip([p + Vector((0, 0, H * k / segs)) + o * (k / segs) ** 2 for k in range(segs + 1)], [s] * (segs + 1), [H * wide * gr] * (segs + 1), RECT4[rnd.randrange(4) if q < r * .7 else rnd.randrange(2)], [nn] * (segs + 1), [((k / segs) ** 1.5, k / segs, ph, 0.6 + 0.4 * k / segs) for k in range(segs + 1)], 1)
        out.append(K)
    return out


def banana_cells(rnd):
    lf = S('LeafSet018')[2]; cells = []
    for i, col in enumerate((g('6f9a3a'), g('5f8a34'), g('a88a52'))):
        c = Cell(1024); c.stamp(lf, 0, 0.0, 0, 0.97, col, keep=.8, wide=1.15 if i < 2 else .8, shadow=0); c.stroke([(0, 0), (0, .95)], .012, .003, [v * 1.25 for v in col]); lum = c.rgb.copy()
        yy, xx = np.mgrid[0:1024, 0:1024].astype(np.float32); u = (xx - 512) / 512; v = 1 - yy / 1024
        c.rgb *= (0.9 + 0.16 * np.sin((v - np.abs(u) * .35) * 170))[..., None]                       # side veins
        for j in range((9, 22, 34)[i]):                                                              # wind tears along the veins
            s = rnd.choice((-1, 1)); y0 = rnd.uniform(.12, .9); d = rnd.uniform(.02, .12); pts = np.array([[512 + s * 512 * d, 1024 * (1 - y0)], [512 + s * 512, 1024 * (1 - y0 - (1 - d) * .35 - .012)], [512 + s * 512, 1024 * (1 - y0 - (1 - d) * .35 + rnd.uniform(.006, .03))]], np.int32); cv2.fillPoly(c.a, [pts], 0.0, cv2.LINE_AA)
        cells.append(c)
    c = Cell(1024); yy, xx = np.mgrid[0:1024, 0:1024].astype(np.float32); u = xx / 1024; nz = cv2.resize(np.random.RandomState(3).rand(12, 160).astype(np.float32), (1024, 1024), interpolation=cv2.INTER_CUBIC)
    c.a[:] = 1; c.rgb[:] = (np.array(g('8d9a58'), np.float32) * (1 - (yy / 1024)[..., None]) + np.array(g('7a6542'), np.float32) * (yy / 1024)[..., None]) * (0.6 + .7 * nz[..., None])
    for j in range(5): x = j * 205 + 20; c.rgb[:, x:x + 14] *= .55
    return cells + [c]


def banana(seed, stems, h):
    out = []
    for lod, (nl, segs, fold, sd) in enumerate(((9, 6, True, 8), (8, 3, False, 5), (6, 2, False, 3))):
        rnd = random.Random(seed); K = Kit()
        for s in range(stems):
            a0 = s * 2.4 + .5; o = Vector((math.cos(a0), math.sin(a0), 0)) * (0.42 * math.sqrt(s)); H = h * (1 - .22 * s / max(1, stems - 1) * rnd.uniform(.6, 1.6) if s else 1); ln = Vector((rnd.uniform(-.15, .15), rnd.uniform(-.15, .15), 0)); r = .12 * H / 2.4
            K.tube([o - Vector((0, 0, .1)), o + Vector((0, 0, H * .5)) + ln * .4, o + Vector((0, 0, H)) + ln], [r * 1.25, r, r * .55], sd, 1, 1, [(0, 0, 0, .7), (.1, 0, 0, .9), (.25, 0, 0, 1)], uvrect=(.505, .005, .995, .495))
            for i in range(nl + (2 if lod < 2 else 0)):
                dry = i >= nl; yaw = i * 2.39996 + s; t = i / nl; pitch = math.radians(-62 if dry else 80 - 62 * (1 - t) + rnd.uniform(-6, 6)); L = (1.1 if dry else rnd.uniform(1.75, 2.25)) * H / 2.4; d = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-d.y, d.x, 0)); p = o + ln + Vector((0, 0, H - (.35 if dry else .12 * (1 - t)))); pts = []; nn = []; cs = []; fo = []; ph = rnd.random()
                for k in range(segs + 1):
                    u = k / segs; an = pitch - (0.1 if dry else math.radians(75 + 25 * (1 - t))) * u ** 1.6
                    dr = d * math.cos(an) + Vector((0, 0, math.sin(an))); up = d * -math.sin(an) + Vector((0, 0, math.cos(an)))
                    if k: p = p + dr * (L / segs)
                    pts.append(p.copy()); nn.append((up * .7 + d * .2 + Vector((0, 0, .4))).normalized()); cs.append((.2 + .8 * u * u, u, ph, .65 + .35 * u)); fo.append(up * -.09 * L * (.35 if dry else 1))
                w = .62 * L * .62; c = (0, 0, .5, .5) if dry else RECT4[rnd.randrange(2)]; m = (c[0] + c[2]) / 2; q = (m - .115, c[1] + .004, m + .115, c[3] - .004)
                K.strip(pts, [side] * (segs + 1), [w] * (segs + 1), q, nn, cs, 1, fold=fo if fold else None)
        out.append(K)
    return out


def main(names):
    reset(); made = []; far = []; ims = []
    barks = {'BarkRough': bark_material(G, 'BarkRough', 'bark_willow_02', g('7d6650'), 1.15), 'BarkEuc': bark_material(G, 'BarkEuc', 'bark_bluegum', g('b3a48e'), 0.75), 'BarkSycamore': bark_material(G, 'BarkSycamore', 'bark_platanus', g('a18a62'), 0.9)}
    PLAIN = {'Reed': (lambda r: [reed_cell(r, 1.0, False), reed_cell(r, 1.0, True), reed_cell(r, .7, False), reed_cell(r, .7, True)], [lambda: tufts(3, 26, 0.75, 2.9), lambda: tufts(8, 18, 0.55, 2.2)]),
             'Typha': (lambda r: [typha_cell(r, 1.0, False), typha_cell(r, 1.0, True), typha_cell(r, .7, False), typha_cell(r, .7, True)], [lambda: tufts(4, 22, 0.6, 2.2, .8), lambda: tufts(9, 14, 0.42, 1.7, .8)]),
             'Banana': (banana_cells, [lambda: banana(3, 4, 2.7), lambda: banana(8, 2, 2.1)])}
    for name in names:
        rnd = random.Random(sum(map(ord, name)))
        if name in PLAIN: f, vs = PLAIN[name]; cells = f(rnd); sp = dict(lod=(0.28, 0.12, 0.045, 0.01), bark=None)
        else: sp = SPECIES[name]; cells = [sp['leaves'](rnd, k, i) for i, k in enumerate((1.0, 0.95, 0.68, 0.62))]; vs = [lambda v=v, i=i: tree(17 * i + 5 + len(name), v) for i, v in enumerate(sp['v'])]
        rgb, a, n = atlas([(c, i % 2 * 512, i // 2 * 512, 512, 512) for i, c in enumerate(cells)], 1024, 1.22)
        gm, pm = save_atlas(G, "Leaves" + name, rgb, a, n, smooth=.42 if name in ('Citrus', 'Mango', 'Banana') else .3); ims.append((name, rgb, a)); mats = {"Leaves" + name: gm}; pms = [pm]
        if sp['bark']: mats[sp['bark']] = barks[sp['bark']][0]; pms = [barks[sp['bark']][1], pm]
        for vi, f in enumerate(vs):
            nm = "%s_%d" % (name, vi + 1); ks = f(); obs = [k.obj("%s_LOD%d" % (nm, i), pms) for i, k in enumerate(ks)]; made.append((nm, obs, [k.tris() for k in ks], mats, sp.get('lod', (0.32, 0.13, 0.05, 0.008))))
            lo, hi = size_of([obs[0]]); print("TREE", nm, made[-1][2], [round(q, 1) for q in hi - lo], flush=True)
    os.makedirs('/home/claude/prev', exist_ok=True); W = min(8, len(ims)); C = Image.new('RGB', (W * 420, (len(ims) + W - 1) // W * 420))
    for i, (nme, rgb, a) in enumerate(ims): C.paste(Image.fromarray((np.clip(rgb * a[..., None] + (1 - a[..., None]) * .75, 0, 1) * 255).astype(np.uint8)).resize((420, 420), Image.LANCZOS), (i % W * 420, i // W * 420))
    C.save('/home/claude/prev/cells.jpg'); cells = []; side = 6; px = 2048 // side
    for i, (nm, obs, t, mats, lp) in enumerate(made):
        rgb, a, lo, hi = shoot([obs[0]], 640, 0.4); x, y = i % side * px, i // side * px; cells.append((Raw(rgb, a), x, y, px, px)); far.append((lo, hi, ((x + 3) / 2048, 1 - (y + px - 3) / 2048, (x + px - 3) / 2048, 1 - (y + 3) / 2048)))
    rgb, a, n = atlas(cells, 2048); gf, fm = save_atlas(G, "TreesFar", rgb, a, n, smooth=0.15, cutoff=0.33); rows = []; extra = []
    for (nm, obs, t, mats, lp), (lo, hi, r) in zip(made, far):
        K = cross_card(lo, hi, r); obs.append(K.obj(nm + "_LOD3", [fm])); fbx = os.path.join(OUT, G, nm + ".fbx"); export_fbx(obs, fbx); fbx_meta(fbx, dict(mats, TreesFar=gf), lod_pct=lp, readable=True); a, b = size_of([obs[0]]); d = b - a; t = t + [K.tris()]
        register(nm, path="%s/%s/%s" % (RES, G, nm), size=[round(d.x, 2), round(d.y, 2), round(d.z, 2)], tris=t, tex=1024, use="Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion", place="TreeModels puts it in by map and species", kb=os.path.getsize(fbx) // 1024, sheet="docs/art/sheets/Trees.jpg")
        rows.append((nm + " " + "/".join(map(str, t)), [obs[0]], b.x * 0.8)); extra += [(nm + " LOD%d" % i, [obs[i]], b.x * .8) for i in (1, 2, 3)]
    full = len(names) > 9
    preview(rows if len(names) > 2 else rows + extra, os.path.join(SHEETS, "Trees.jpg") if full else "/home/claude/prev/trees.jpg", samples=int(os.environ.get('MZ_S', 24)), cols=6 if full else 4, res=(420, 420) if full else (520, 520))


main(sys.argv[1:] or list(SPECIES) + ['Reed', 'Typha', 'Banana'])
