"""The building kit: doors, windows, spouts, AC units, tanks, beam ends, balconies, awnings, all on one atlas (build_buildtex.py).
Modelled with bpy and written as one small binary the game merges into its building meshes (BuildingKit.cs).
Pieces: x = viewer's right, z = up, -y = out of the wall; origin = bottom middle on the wall face."""
import os, sys, struct, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mzlib import reset, box, cyl, prism
from kitregions import REGIONS, SIZE
import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Assets/Resources/Data/buildkit.bytes')
rnd = random.Random(5)
P = []   # (object, region, fit)


def B(region, x, y, z, w, d, h, bevel=0.012, fit=False, ry=0.0):
    """Box: centre x, out distance y (centre), bottom z; width, depth, height."""
    o = box("b", (w, d, h), (x, -y, z), None, bevel=min(bevel, w * 0.3, d * 0.3, h * 0.3), rot=(0, ry, 0))
    P.append((o, region, fit)); return o


def C(region, x, y, z, r, h, segs=10, rot=(0, 0, 0), r_top=None, bevel=0.01):
    o = cyl("c", r, h, (x, -y, z), None, segs=segs, r_top=r_top, bevel=bevel, rot=rot); P.append((o, region, False)); return o


def TRI(region, x, y, z, w, h, d):
    o = prism("t", [(-w / 2, 0), (w / 2, 0), (0, h)], d, (x, -y, z), None, bevel=0.01); P.append((o, region, False)); return o


def surround(w, h, t, depth, region='gypsum', jitter=0.012):
    """Hand-laid frame of short uneven stones/plaster pieces round an opening w x h."""
    for s in (-1, 1):
        z = 0.0
        while z < h - 0.01:
            step = min(h - z, 0.28 + rnd.random() * 0.14)
            B(region, s * (w / 2 + t / 2) + rnd.uniform(-1, 1) * jitter, depth / 2, z, t, depth + rnd.uniform(-0.01, 0.015), step - 0.008, bevel=0.022)
            z += step
    n = max(2, int((w + 2 * t) / 0.42))
    for i in range(n):
        B(region, -w / 2 - t + (i + 0.5) * (w + 2 * t) / n, depth / 2 + 0.01, h, (w + 2 * t) / n - 0.008, depth + 0.02 + rnd.uniform(0, 0.015), t, bevel=0.025)


def najd_door():   # 1.2 x 2.1
    B('ndoor', 0, 0.035, 0, 1.2, 0.07, 2.1, fit=True)
    for s in (-1, 1): B('wood', s * 0.64, 0.06, 0, 0.09, 0.12, 2.13)
    B('wood', 0, 0.08, 2.1, 1.52, 0.17, 0.14, bevel=0.02)
    surround(1.38, 2.12, 0.16, 0.12)
    TRI('gypsum', 0, 0.06, 2.4, 0.9, 0.42, 0.09); TRI('black', 0, 0.115, 2.48, 0.28, 0.18, 0.02)
    B('concrete', 0, 0.2, -0.05, 1.6, 0.42, 0.13, bevel=0.035)
    for z in (0.55, 1.5):
        for x in (-0.45, -0.25, 0.25, 0.45): C('iron', x, 0.07, z, 0.022, 0.03, 8, rot=(math.pi / 2, 0, 0))
    C('iron', 0.12, 0.085, 1.05, 0.06, 0.025, 14, rot=(math.pi / 2, 0, 0))


def najd_window():   # 0.6 x 0.75
    B('nshut', 0, 0.03, 0, 0.6, 0.06, 0.75, fit=True)
    surround(0.6, 0.76, 0.1, 0.11, jitter=0.008)
    B('gypsum', 0, 0.09, -0.1, 0.88, 0.18, 0.1, bevel=0.03)
    TRI('gypsum', 0, 0.06, 0.86, 0.5, 0.24, 0.07)
    for x in (-0.18, 0.18): B('wood', x, 0.07, 0.04, 0.035, 0.03, 0.68)


def delta_door(region):   # 1.1 x 2.15
    def f():
        B(region, 0, 0.035, 0, 1.1, 0.07, 2.15, fit=True)
        surround(1.1, 2.17, 0.12, 0.12, 'concrete', 0.004)
        B('concrete', 0, 0.17, 2.32, 1.6, 0.36, 0.08, bevel=0.02)
        B('concrete', 0, 0.22, -0.06, 1.5, 0.46, 0.14, bevel=0.035)
        B('iron', 0.38, 0.1, 1.02, 0.03, 0.05, 0.17)
    return f


def delta_window(shut, opened):   # 1.0 x 1.25
    def f():
        B('glass', 0, 0.01, 0, 1.0, 0.02, 1.25)
        for x in (-0.52, 0, 0.52): B('wood', x, 0.05, 0, 0.07, 0.09, 1.25)
        for z in (-0.02, 0.8, 1.22): B('wood', 0, 0.05, z, 1.1, 0.09, 0.07)
        for s in (-1, 1):
            if opened:
                B(shut, s * 0.82, 0.08 + 0.01 * s, 0.0, 0.5, 0.06, 1.25, fit=True, ry=s * rnd.uniform(0.0, 0.025))
                for z in (0.2, 1.0): B('iron', s * 0.58, 0.07, z, 0.08, 0.04, 0.05)
            else:
                B(shut, s * 0.26, 0.12, 0.0, 0.5, 0.05, 1.25, fit=True)
        B('concrete', 0, 0.11, -0.12, 1.3, 0.24, 0.1, bevel=0.025)
        B('concrete', 0, 0.08, 1.3, 1.34, 0.18, 0.12, bevel=0.025)
        if opened:
            for i in range(6): C('iron', -0.4 + i * 0.16, 0.13, 0.0, 0.011, 0.5, 6, bevel=0)
            B('iron', 0, 0.13, 0.48, 0.98, 0.025, 0.025, bevel=0)
    return f


def spout():
    B('wood', 0, 0.32, 0, 0.16, 0.64, 0.035)
    for s in (-1, 1): B('wood', s * 0.085, 0.32, 0.01, 0.035, 0.64, 0.11)


def beam():
    C('wood', 0, -0.05, 0, 0.065, 0.42, 9, rot=(math.pi / 2, 0, 0), r_top=0.058)


def ac():
    B('white', 0, 0.16, 0, 0.9, 0.3, 0.56, bevel=0.035); B('grille', -0.14, 0.315, 0.06, 0.52, 0.012, 0.44, fit=True)
    for s in (-1, 1): B('iron', s * 0.32, 0.14, -0.05, 0.05, 0.32, 0.05)
    C('black', 0.38, 0.03, -0.55, 0.018, 0.6, 6, bevel=0)


def tank():
    for x in (-0.4, 0.4):
        for y in (-0.4, 0.4): B('iron', x, y, 0, 0.07, 0.07, 0.45)
    B('iron', 0, 0, 0.42, 0.95, 0.95, 0.05)
    C('white', 0, 0, 0.47, 0.52, 1.0, 20, bevel=0.06)
    for z in (0.72, 1.0, 1.26): C('white', 0, 0, z, 0.54, 0.05, 20)
    C('white', 0, 0, 1.47, 0.5, 0.14, 20, r_top=0.2); C('black', 0, 0, 1.59, 0.17, 0.08, 12)
    C('black', 0.5, 0.18, 0.0, 0.022, 0.62, 6, bevel=0)


def balcony():   # 2.2 wide, 1.1 deep, floor at z = 0
    B('concrete', 0, 0.58, -0.14, 2.24, 1.16, 0.14, bevel=0.02)
    for s in (-1, 1):
        for i in range(3): B('concrete', s * 0.85, 0.16 + i * 0.14, -0.42 + i * 0.09, 0.14, 0.3, 0.14)
    for i in range(15): B('iron', -1.05 + i * 0.15, 1.1, 0, 0.022, 0.022, 0.9, bevel=0)
    for s in (-1, 1):
        for i in range(6): B('iron', s * 1.07, 0.15 + i * 0.16, 0, 0.022, 0.022, 0.9, bevel=0)
        B('wood', s * 1.07, 0.56, 0.9, 0.08, 1.16, 0.06)
    B('wood', 0, 1.1, 0.9, 2.24, 0.09, 0.06)
    B('cloth', 0.45, 1.135, 0.25, 0.8, 0.025, 0.72, fit=True)


def awning():   # 1 m wide unit (scaled), back edge at z = 0, falls to the front
    n = 6
    for i in range(n):
        x = -0.5 + (i + 0.5) / n
        o = B('cloth', x, 0.5, -0.17 - 0.012 * (i % 2), 1.0 / n + 0.004, 1.02, 0.025, bevel=0)
        o.rotation_euler[0] = 0.28
        B('cloth', x, 1.0, -0.47 - 0.05 * (i % 2), 1.0 / n - 0.012, 0.015, 0.17, bevel=0)
    for s in (-1, 1): B('wood', s * 0.49, 0.99, -0.34, 0.025, 0.025, 0.03)


PIECES = [('najd_door', najd_door), ('najd_window', najd_window), ('delta_door', delta_door('ddoor')), ('delta_door2', delta_door('ddoor2')),
          ('delta_window', delta_window('dshut', True)), ('delta_window2', delta_window('dshut2', True)), ('delta_window_shut', delta_window('dshut2', False)),
          ('spout', spout), ('beam', beam), ('ac', ac), ('tank', tank), ('balcony', balcony), ('awning', awning)]


def export(fh, name, fn):
    reset(); P.clear(); fn()
    bpy.context.view_layer.update()
    verts, idx, seen = [], [], {}
    for ob, region, fit in P:
        me = ob.data
        me.calc_loop_triangles()
        M, N = ob.matrix_world, ob.matrix_world.to_3x3()
        co = [M @ v.co for v in me.vertices]
        lo = [min(c[i] for c in co) for i in range(3)]; hi = [max(c[i] for c in co) for i in range(3)]
        x0, y0, x1, y1 = REGIONS[region]
        pad = 3
        ru0, ru1, rv0, rv1 = (x0 + pad) / SIZE, (x1 - pad) / SIZE, 1 - (y1 - pad) / SIZE, 1 - (y0 + pad) / SIZE
        off = (rnd.random(), rnd.random())
        cn = me.corner_normals
        for t in me.loop_triangles:
            fnorm = (N @ t.normal).normalized()
            ax = max(range(3), key=lambda i: abs(fnorm[i]))
            ia, ib = ((1, 2), (0, 2), (0, 1))[ax]
            tri = []
            for li in t.loops:
                c = co[me.loops[li].vertex_index]
                n = (N @ cn[li].vector).normalized()
                if fit:
                    u, v = (c[0] - lo[0]) / max(hi[0] - lo[0], 1e-5), (c[2] - lo[2]) / max(hi[2] - lo[2], 1e-5)
                else:   # metres inside the region (2.6 m across), long sides along the grain, a different patch per part
                    span = 2.6 if region == 'wood' else 1.6
                    a, b = c[ia] - lo[ia], c[ib] - lo[ib]
                    if region == 'wood' and hi[ia] - lo[ia] > hi[ib] - lo[ib]: a, b = b, a
                    u = (a / span + off[0] * max(0, 1 - (min(hi[ia] - lo[ia], hi[ib] - lo[ib])) / span)) % 1.0001
                    v = min(1.0, b / span + off[1] * max(0, 1 - max(hi[ia] - lo[ia], hi[ib] - lo[ib]) / span))
                    u, v = min(u, 1.0), max(0.0, v)
                rec = (-c[0], c[2], -c[1], -n[0], n[2], -n[1], ru0 + u * (ru1 - ru0), rv0 + v * (rv1 - rv0))   # to Unity (front = +z)
                key = tuple(round(q, 4) for q in rec)
                if key not in seen: seen[key] = len(verts); verts.append(rec)
                tri.append(seen[key])
            idx += [tri[0], tri[2], tri[1]]
    fh.write(struct.pack('<B', len(name)) + name.encode() + struct.pack('<ii', len(verts), len(idx)))
    for v in verts: fh.write(struct.pack('<8f', *v))
    fh.write(struct.pack('<%dH' % len(idx), *idx))
    print(name, len(verts), 'v', len(idx) // 3, 'tris')


with open(OUT, 'wb') as fh:
    fh.write(struct.pack('<i', len(PIECES)))
    for n, f in PIECES: export(fh, n, f)
open(OUT + '.meta', 'w', newline='\n').write('fileFormatVersion: 2\nguid: 7f3c1b9a4d2e4f7c9a5b1e0d6c8a2b41\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
