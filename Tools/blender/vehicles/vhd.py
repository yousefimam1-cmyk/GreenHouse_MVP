"""Detail kit for the remade vehicles (proof: PickupClassic). Reusable for the tractor and the others: rounded tubes, treaded
wheels with real rims, lamps with depth behind glass, mirrors, wipers, pleated seats, and the scratch / grain normal map."""
import math
import numpy as np
from mathutils import Vector
from vkit import *

def tube(part, path, r, k, sides=6, closed=False, caps=True):
    """round bar along a polyline of (x,f,z)"""
    pts = [V(*p) for p in path]
    if closed and (pts[0] - pts[-1]).length < 1e-4: pts.pop()
    n = len(pts)
    if n < 2: return
    up = Vector((0, 0, 1)); rings = []; bm = part.bm; prev = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if closed or i > 0 else p
        b = pts[(i + 1) % n] if closed or i < n - 1 else p
        d = (b - a).normalized()
        if prev is None:
            u = d.cross(up)
            if u.length < 1e-3: u = d.cross(Vector((1, 0, 0)))
        else: u = prev - d * prev.dot(d)
        u.normalize(); prev = u; w = d.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * j / sides) + w * math.sin(2 * math.pi * j / sides)) * r) for j in range(sides)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(sides): part.face([a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j]], k)
    if caps and not closed:
        part.face(rings[0][::-1], k); part.face(rings[-1][:], k)

def close_holes(part, outer, inner, hole, k):
    """a two-sided strip from the outer grid to the inner one along every edge between a hole cell and a solid one"""
    ni, nj = len(outer) - 1, len(outer[0]) - 1
    for i in range(ni):
        for j in range(nj):
            if not hole(i, j): continue
            for di, dj, a, b in ((-1, 0, (i, j), (i, j + 1)), (1, 0, (i + 1, j), (i + 1, j + 1)), (0, -1, (i, j), (i + 1, j)), (0, 1, (i, j + 1), (i + 1, j + 1))):
                x, y = i + di, j + dj
                if 0 <= x < ni and 0 <= y < nj and hole(x, y): continue
                q = [[outer[a[0]][a[1]], outer[b[0]][b[1]]], [inner[a[0]][a[1]], inner[b[0]][b[1]]]]
                grid(part, q, k); grid(part, q, k, flip=True)

def hd_wheel(kit, name, x, f, R, W, side, rimk='paint2', nuts=5):
    """road-and-track tyre (two grooves, zigzag centre rib, shoulder blocks, sidewall rings) on a pressed steel rim with eight holes"""
    p = kit.part(name, (x, f, R)); rr = R * 0.60; s = side; h = W / 2; c = (x, f, R); segs = 36
    prof = [(rr, -h * 0.72), (rr + 0.014, -h * 0.88), (R * 0.80, -h * 1.02), (R * 0.93, -h * 0.97), (R * 0.975, -h * 0.87), (R, -h * 0.72), (R, -h * 0.44),
            (R - 0.016, -h * 0.40), (R - 0.016, -h * 0.28), (R, -h * 0.24), (R, 0.0), (R, h * 0.24), (R - 0.016, h * 0.28), (R - 0.016, h * 0.40), (R, h * 0.44),
            (R, h * 0.72), (R * 0.975, h * 0.87), (R * 0.93, h * 0.97), (R * 0.80, h * 1.02), (rr + 0.014, h * 0.88), (rr, h * 0.72)]
    def rmod(i, j):
        if j in (4, 5, 15, 16) and i % 4 == 0: return 1 - 0.014 / R                  # shoulder blocks
        if j in (9, 11) and i % 4 == 2: return 1 - 0.012 / R                         # sipes, staggered: a zigzag centre rib
        if j == 10 and i % 4 == 0: return 1 - 0.012 / R
        return 1.0
    revolve(p, [(r, a * s) for r, a in prof], segs, c, 'rubber', 'x', rmod, flip=(s > 0))
    o = h * 0.72
    rp = [(rr, o), (rr - 0.008, o + 0.016), (rr - 0.028, o - 0.012), (rr - 0.042, o - 0.032),
          (rr * 0.80, o - 0.050), (rr * 0.60, o - 0.044), (rr * 0.52, o - 0.022), (rr * 0.36, o - 0.012), (rr * 0.30, o + 0.022),
          (rr * 0.22, o + 0.032), (rr * 0.10, o + 0.036), (0.0, o + 0.037)]
    revolve(p, [(r, a * s) for r, a in rp], 24, c, rimk, 'x', kf=lambda j: 'steel' if j >= 7 else rimk, flip=(s > 0))
    revolve(p, [(rr, -o * s), (rr * 0.5, -o * s), (0.0, -o * s)], 12, c, 'under', 'x', flip=(s < 0))
    def at(an, r, a): return (x + a * s, f + math.cos(an) * r, R + math.sin(an) * r)
    for i in range(8):                                                               # holes with a pressed lip
        an = 2 * math.pi * (i + 0.5) / 8
        ring = [(math.cos(t) * rr * 0.075, math.sin(t) * rr * 0.105) for t in (2 * math.pi * j / 10 for j in range(6))]
        ct = (math.cos(an) * rr * 0.69, math.sin(an) * rr * 0.69); ca, sa = math.cos(an), math.sin(an)
        pts = [(x + (o - 0.043) * s, f + ct[0] + u * ca - v * sa, R + ct[1] + u * sa + v * ca) for u, v in ring]
        vs = [p.bm.verts.new(V(*q)) for q in pts]
        p.face(vs, 'under', flip=(s > 0))
        tube(p, pts, 0.006, rimk, 3, closed=True)
    for i in range(nuts):
        an = 2 * math.pi * i / nuts
        cyl(p, at(an, rr * 0.44, o - 0.016), at(an, rr * 0.44, o - 0.006), 0.019, rimk, 8)
        cyl(p, at(an, rr * 0.44, o - 0.006), at(an, rr * 0.44, o + 0.014), 0.012, 'steel', 6)
    cyl(p, at(0.4, rr * 0.90, o - 0.05), at(0.4, rr * 0.94, o + 0.004), 0.005, 'rubber', 6)   # valve stem
    return p

def headlamp(kit, node, c, r, sx):
    """a reflector bowl and bulb (the lit node) behind a fluted glass lens, in a chrome ring"""
    body = kit.part('Body'); lp = kit.part(node, c); g = kit.part('Glass'); x, f, z = c
    ring = [(r * 1.22, -0.03), (r * 1.22, 0.008), (r * 1.17, 0.022), (r * 1.08, 0.025), (r * 1.01, 0.018), (r * 0.98, 0.002), (r * 0.98, -0.03)]
    revolve(body, [(a, f + b) for a, b in ring], 20, (x, 0, z), 'chrome', 'f')
    bowl = [(r * 0.98, 0.0), (r * 0.86, -0.012), (r * 0.62, -0.024), (r * 0.34, -0.030), (r * 0.16, -0.031), (0.0, -0.031)]
    revolve(lp, [(a, f + b) for a, b in bowl], 20, (x, 0, z), 'lamp_head', 'f')
    revolve(lp, [(0.019, f - 0.031), (0.016, f - 0.012), (0.009, f - 0.005), (0.0, f - 0.003)], 12, (x, 0, z), 'lamp_head', 'f')
    lens = [(r * 0.985, 0.004), (r * 0.9, 0.018), (r * 0.65, 0.029), (r * 0.35, 0.035), (0.0, 0.037)]
    revolve(g, [(a, f + b) for a, b in lens], 20, (x, 0, z), 'glass', 'f')
    for i in range(-2, 3):                                                           # the flutes in the glass
        u = i * r * 0.24; hz = math.sqrt(max(0.0, (r * 0.92) ** 2 - u * u))
        pts = [(x + u, f + 0.037 - 0.033 * ((u * u + v * v) / (r * r)), z + v) for v in (-hz, -hz / 2, 0, hz / 2, hz)]
        tube(g, pts, 0.0016, 'glass', 3, caps=False)
    for j in (0, 1, 2):                                                              # screws of the ring
        an = math.radians(90 + 120 * j)
        cyl(body, (x + math.cos(an) * r * 1.17, f + 0.016, z + math.sin(an) * r * 1.17), (x + math.cos(an) * r * 1.17, f + 0.027, z + math.sin(an) * r * 1.17), 0.006, 'steel', 6)

def mirror_pod(D, sx, w, fa, belt):
    """a tall farm mirror on a two-arm tube stalk"""
    cx, cf, cz = sx * (w + 0.17), fa - 0.10, belt + 0.19
    tube(D, [(sx * (w - 0.03), fa - 0.04, belt + 0.02), (sx * (w + 0.09), fa - 0.07, belt + 0.03), (cx, cf + 0.012, cz - 0.10)], 0.009, 'chrome', 7)
    tube(D, [(sx * (w - 0.04), fa - 0.08, belt + 0.28), (sx * (w + 0.09), fa - 0.085, belt + 0.31), (cx, cf + 0.012, cz + 0.10)], 0.008, 'chrome', 7)
    box(D, (cx, cf + 0.008, cz), (0.14, 0.05, 0.22), 'plastic', 0.022, seg=2)
    box(D, (cx, cf - 0.02, cz), (0.115, 0.008, 0.195), 'chrome', 0.003, seg=1)
    for q in (cz - 0.10, cz + 0.10): cyl(D, (cx, cf + 0.01, q - 0.012), (cx, cf + 0.01, q + 0.012), 0.013, 'steel', 8)

def wiper(B, glass, x0, x1, z0, z1):
    """glass(x, z) -> (x, f, z) just off the windscreen; arm from the pivot low at x0, blade lying towards x1"""
    px = glass(x0, z0 - 0.012)
    cyl(B, (px[0], px[1] - 0.03, px[2]), (px[0], px[1] + 0.012, px[2]), 0.016, 'plastic', 8)
    mid = glass(x0 + (x1 - x0) * 0.62, z1)
    tube(B, [(px[0], px[1] + 0.012, px[2]), glass(x0 + (x1 - x0) * 0.3, z0 + (z1 - z0) * 0.7), mid], 0.0055, 'plastic', 5)
    blade = [glass(x0 + (x1 - x0) * t, z1 - (z1 - z0) * 0.65 * (t - 0.62)) for t in (0.22, 0.45, 0.62, 0.8, 1.0)]
    tube(B, blade, 0.0075, 'rubber', 5)
    tube(B, [(a, b + 0.009, c) for a, b, c in blade[1:4]], 0.004, 'steel', 4)

def seat_bench(B, w, sf, sz):
    """a pleated bench: rolled channels, side bolsters and piping"""
    box(B, (0, sf, sz - 0.10), (2 * w - 0.06, 0.50, 0.11), 'seat', 0.035, seg=2)
    box(B, (0, sf - 0.285, sz + 0.245), (2 * w - 0.06, 0.10, 0.56), 'seat', 0.035, rot=(-14, 0, 0))
    n = 9; cw = (2 * w - 0.24) / n
    for i in range(n):
        x = -(w - 0.12) + cw * (i + 0.5)
        box(B, (x, sf + 0.02, sz - 0.04), (cw - 0.008, 0.43, 0.07), 'seat', 0.028)
        box(B, (x, sf - 0.23, sz + 0.25), (cw - 0.008, 0.075, 0.45), 'seat', 0.028, rot=(-14, 0, 0))
    for sx in (1, -1):
        box(B, (sx * (w - 0.085), sf + 0.01, sz - 0.02), (0.10, 0.50, 0.10), 'seat', 0.042, seg=2)
        box(B, (sx * (w - 0.085), sf - 0.235, sz + 0.25), (0.10, 0.12, 0.54), 'seat', 0.045, rot=(-14, 0, 0))
    tube(B, [(-(w - 0.05), sf + 0.255, sz - 0.052), (w - 0.05, sf + 0.255, sz - 0.052)], 0.008, 'plastic', 6)
    tube(B, [(-(w - 0.05), sf - 0.325, sz + 0.535), (w - 0.05, sf - 0.325, sz + 0.535)], 0.012, 'seat', 6)

# ---------------------------------------------------------------- the small relief: scratches, dents, weave, grain
def _lines(P, sc, stretch, seed, width):
    from vfin import vnoise, sstep
    q = P * np.array(stretch, np.float32)
    n = vnoise(q, sc, seed)
    return (1 - sstep(0.0, width, np.abs(n - 0.5))) * sstep(0.60, 0.74, vnoise(P, 0.22, seed + 5))

def scratches(P):
    """0..1: short fine scratches in three directions, in patches"""
    return np.maximum.reduce([_lines(P, 0.035, (0.14, 1.0, 1.0), 41, 0.06), _lines(P, 0.030, (1.0, 0.15, 0.8), 43, 0.05), _lines(P, 0.028, (1.0, 0.9, 0.16), 47, 0.045)])

def height(P, wc):
    """height in metres at car-space points P; wc: wear class of each point (see vfin.compose)"""
    from vfin import vnoise
    h = np.zeros(len(P), np.float32)
    paint = (wc == 1) | (wc == 9)
    h[paint] = (vnoise(P[paint], 0.13, 51) - 0.5) * 0.0011 - scratches(P[paint]) * 0.0009 + (vnoise(P[paint], 0.006, 52) - 0.5) * 0.00012
    m = wc == 5; Q = P[m]                                                            # cloth: weave and stitch dimples
    h[m] = (np.sin(Q[:, 0] * 900) * np.sin((Q[:, 1] + Q[:, 2]) * 900)) * 0.00045 + (vnoise(Q, 0.05, 53) - 0.5) * 0.004
    m = wc == 4; h[m] = (vnoise(P[m], 0.007, 54) - 0.5) * 0.0012                      # rubber grain
    m = (wc == 10) | (wc == 2) | (wc == 3); h[m] = (vnoise(P[m], 0.05, 55) - 0.5) * 0.004 - scratches(P[m]) * 0.001
    m = wc == 0; h[m] = (vnoise(P[m], 0.005, 56) - 0.5) * 0.0004                      # moulded plastic
    m = (wc == 6) | (wc == 7); h[m] = (vnoise(P[m], 0.012, 57) - 0.5) * 0.0005
    return h

def normal_map(maps):
    """tangent-space normal map (uint8, top row first) from height() sampled along each texel's own UV directions"""
    from vkit import KINDS
    K = maps['kind']; S = K.shape[0]; cov = K >= 0; pos = maps['pos']
    WC = ['plain', 'paint', 'under', 'chassis', 'rubber', 'cloth', 'chrome', 'steel', 'wood', 'boards', 'bed']
    wcl = np.full(S * S, -1, np.int8).reshape(S, S)
    for kd in KINDS.values(): wcl[K == kd['id']] = WC.index(kd['wear'])
    def deriv(axis):
        d = np.zeros_like(pos)
        for shift in (1, -1):                                                        # forward, then backward where forward is off the chart
            q = np.roll(pos, -shift, axis); ok = np.roll(cov, -shift, axis) & cov
            e = (q - pos) * shift
            ok &= (np.linalg.norm(e, axis=2) < 0.03) & (np.abs(d).sum(2) == 0)
            d[ok] = e[ok]
        return d
    du, dv = deriv(1), deriv(0)
    idx = np.nonzero(cov); P = pos[idx]; wc = wcl[idx]; eps = 0.0025
    out = np.zeros((len(P), 3), np.float32); out[:, 2] = 1
    for c, d in ((0, du[idx]), (1, dv[idx])):
        L = np.linalg.norm(d, axis=1, keepdims=True); T = (d / np.maximum(L, 1e-9)).astype(np.float32)
        g = (height(P + T * eps, wc) - height(P - T * eps, wc)) / (2 * eps)
        out[:, c] = -np.clip(g, -0.8, 0.8) * (L[:, 0] > 1e-9)
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    img = np.zeros((S, S, 3), np.float32); img[..., 2] = 1; img[idx] = out
    return ((img * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)[::-1]
