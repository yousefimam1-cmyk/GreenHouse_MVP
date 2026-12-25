"""carsb_kit: surface-panel vehicle builder used by the everyday vehicles (cars-b).

Every body is a set of smooth mathematical surfaces (a Band that wraps round the car, a Cap that closes it).
Panels (doors, wings, glass, lamps, grille bars...) are 2D outlines drawn in side, front or rear view, mapped on the
surface, triangulated and given real gaps, bevelled edges and exact normals. All shapes are our own.

Car space: x right, y forward, z up, metres, origin on the ground midway between the axles.
Blender space: front is -Y (rotated 180 degrees about Z on output).
"""
import math, zlib
import numpy as np
import shapely
from shapely.geometry import Polygon, MultiPolygon, LineString, Point, box as sbox
from shapely.ops import unary_union
import bpy  # gives mathutils
from mathutils.geometry import delaunay_2d_cdt
from mathutils import Vector

# ------------------------------------------------------------------ 2D outlines
def fpoly(pts):
    """Polygon with a fillet radius per corner: [(a, b[, r]), ...]"""
    n = len(pts); out = []
    for i in range(n):
        p = np.array(pts[i][:2], float); r = pts[i][2] if len(pts[i]) > 2 else 0
        a = np.array(pts[i - 1][:2], float); b = np.array(pts[(i + 1) % n][:2], float)
        if r <= 0: out.append(tuple(p)); continue
        u = a - p; v = b - p; lu, lv = np.linalg.norm(u), np.linalg.norm(v)
        if lu < 1e-9 or lv < 1e-9: out.append(tuple(p)); continue
        u /= lu; v /= lv
        ang = math.acos(max(-1, min(1, float(u @ v))))
        if ang > math.pi - 0.03: out.append(tuple(p)); continue
        d = min(r / math.tan(ang / 2), lu * 0.49, lv * 0.49); rr = d * math.tan(ang / 2)
        c = p + (u + v) / np.linalg.norm(u + v) * (rr / math.sin(ang / 2))
        s = p + u * d - c; e = p + v * d - c
        sweep = math.pi - ang
        k = max(1, int(math.ceil(sweep / math.radians(26 if rr > .05 else 34 if rr > .02 else 48))))
        sg = 1 if s[0] * e[1] - s[1] * e[0] > 0 else -1
        for j in range(k + 1):
            t = sg * sweep * j / k
            out.append((c[0] + s[0] * math.cos(t) - s[1] * math.sin(t), c[1] + s[0] * math.sin(t) + s[1] * math.cos(t)))
    p = Polygon(out)
    return p if p.is_valid else p.buffer(0)

def rrect(cx, cy, w, h, r=0.0):
    return fpoly([(cx - w/2, cy - h/2, r), (cx + w/2, cy - h/2, r), (cx + w/2, cy + h/2, r), (cx - w/2, cy + h/2, r)])
def circ(cx, cy, r, n=24): return Point(cx, cy).buffer(r, quad_segs=max(2, n // 4))
def ell(cx, cy, a, b, n=24): return shapely.affinity.scale(circ(cx, cy, 1, n), a, b, origin=(cx, cy))
def polys(g):
    if g.is_empty: return []
    if g.geom_type == 'Polygon': return [g] if g.area > 1e-6 else []
    return [x for q in g.geoms for x in polys(q)] if hasattr(g, 'geoms') else []
def dens(poly, seg):
    return shapely.segmentize(poly, seg)

def pch(xs, ys):
    from scipy.interpolate import PchipInterpolator
    f = PchipInterpolator(np.array(xs, float), np.array(ys, float), extrapolate=False)
    lo, hi, a, b = xs[0], xs[-1], ys[0], ys[-1]
    return lambda t: np.where(np.asarray(t) <= lo, a, np.where(np.asarray(t) >= hi, b, np.nan_to_num(f(np.clip(t, lo, hi)))))
def sstep(a, b, t):
    u = np.clip((np.asarray(t, float) - a) / (b - a), 0, 1); return u * u * (3 - 2 * u)

# ------------------------------------------------------------------ surfaces
class Surf:
    sym = True      # built for x >= 0 and mirrored
    def N(s, q, p):
        e = 1.5e-3
        q = np.asarray(q, float); p = np.asarray(p, float)
        q0 = np.maximum(q - e, 0) if s.sym else q - e
        du = s.P(q + e, p) - s.P(q0, p); dv = s.P(q, p + e) - s.P(q, p - e)
        n = np.cross(du, dv); l = np.linalg.norm(n, axis=1, keepdims=True); l[l < 1e-12] = 1
        n = n / l * s.sgn
        if s.sym:
            m = q < 1e-6; n[m, 0] = 0; n[m] /= np.maximum(np.linalg.norm(n[m], axis=1, keepdims=True), 1e-9)
        return n
    sgn = 1.0
    def lines(s, a, b, others, axis, tol, ang):
        """adaptive grid lines between a and b"""
        def at(t):
            t = np.full(len(others), t); return (t, others) if axis == 0 else (others, t)
        out = [a]
        def rec(t0, t1, d):
            m = (t0 + t1) / 2
            P0, P1, Pm = s.P(*at(t0)), s.P(*at(t1)), s.P(*at(m))
            dev = np.linalg.norm((P0 + P1) / 2 - Pm, axis=1).max()
            n0, n1 = s.N(*at(t0)), s.N(*at(t1))
            c = np.clip((n0 * n1).sum(1), -1, 1).min()
            if d < 6 and (d < 1 or dev > tol or c < math.cos(ang)) and t1 - t0 > 0.012:
                rec(t0, m, d + 1); rec(m, t1, d + 1)
            else: out.append(t1)
        rec(a, b, 0)
        return np.array(out)

class Band(Surf):
    """Wraps front centre -> corner -> side -> rear corner -> rear centre. q = distance along, p = height (then over the shoulder)."""
    sgn = -1.0
    def __init__(s, w, front, rear, yB, yR, xA, xR, top, r=0.08, zref=0.6, end=78, kF=1.0, kR=1.0, disp=None, bot=0.0):
        F = lambda v: v if callable(v) else (lambda z, v=v: np.full_like(np.asarray(z, float), v))
        s.w, s.front, s.rear = w, front, rear
        s.yB, s.yR, s.xA, s.xR = F(yB), F(yR), F(xA), F(xR)
        s.top = top if callable(top) else (lambda x, y, v=top: np.full_like(np.asarray(x, float), v))
        s.r, s.end, s.kF, s.kR, s.disp, s.zref, s.bot = r, math.radians(end), kF, kR, disp, zref, bot
        z = np.array([zref])
        A = np.array([s.xA(z)[0], front(s.xA(z), z)[0]]); B = np.array([w(s.yB(z), z)[0], s.yB(z)[0]])
        C = np.array([w(s.yR(z), z)[0], s.yR(z)[0]]); D = np.array([s.xR(z)[0], rear(s.xR(z), z)[0]])
        L1 = np.linalg.norm(A - B) * 1.11; L2 = np.linalg.norm(C - D) * 1.11
        s.k = np.cumsum([0, s.xA(z)[0], L1, B[1] - C[1], L2, s.xR(z)[0]])
        s.Q = s.k[-1]
    def _herm(s, A, B, TA, TB, t):
        t = t[:, None]; t2, t3 = t * t, t * t * t
        return A * (2*t3 - 3*t2 + 1) + TA * (t3 - 2*t2 + t) + B * (3*t2 - 2*t3) + TB * (t3 - t2)
    def C0(s, q, z):
        q = np.asarray(q, float); z = np.asarray(z, float); k = s.k
        o = np.zeros((len(q), 2)); e = 1e-3
        m = q <= k[1]
        if m.any():
            t = q[m] / k[1]; x = t * s.xA(z[m]); o[m] = np.c_[x, s.front(x, z[m])]
        m = (q > k[1]) & (q < k[2])
        if m.any():
            zz = z[m]; xa = s.xA(zz); yb = s.yB(zz); A = np.c_[xa, s.front(xa, zz)]; B = np.c_[s.w(yb, zz), yb]
            fx = (A[:, 1] - s.front(xa - e, zz)) / e; wy = (s.w(yb + e, zz) - s.w(yb, zz)) / e
            dx, dy = B[:, 0] - A[:, 0], A[:, 1] - B[:, 1]
            o[m] = s._herm(A, B, np.c_[np.ones_like(fx), fx] * (1.657 * s.kF * dx)[:, None],
                           np.c_[-wy, -np.ones_like(wy)] * (1.657 * s.kF * dy)[:, None], (q[m] - k[1]) / (k[2] - k[1]))
        m = (q >= k[2]) & (q <= k[3])
        if m.any():
            zz = z[m]; t = (q[m] - k[2]) / (k[3] - k[2]); y = s.yB(zz) + t * (s.yR(zz) - s.yB(zz)); o[m] = np.c_[s.w(y, zz), y]
        m = (q > k[3]) & (q < k[4])
        if m.any():
            zz = z[m]; xa = s.xR(zz); yb = s.yR(zz); A = np.c_[s.w(yb, zz), yb]; B = np.c_[xa, s.rear(xa, zz)]
            fx = (B[:, 1] - s.rear(xa - e, zz)) / e; wy = (s.w(yb + e, zz) - s.w(yb, zz)) / e
            dx, dy = A[:, 0] - B[:, 0], A[:, 1] - B[:, 1]
            o[m] = s._herm(A, B, np.c_[-wy, -np.ones_like(wy)] * (1.657 * s.kR * dy)[:, None],
                           np.c_[-np.ones_like(fx), -fx] * (1.657 * s.kR * dx)[:, None], (q[m] - k[3]) / (k[4] - k[3]))
        m = q >= k[4]
        if m.any():
            t = (q[m] - k[4]) / (k[5] - k[4]); x = (1 - t) * s.xR(z[m]); o[m] = np.c_[x, s.rear(x, z[m])]
        return o
    def n2(s, q, z):
        e = 2e-3; a = s.C0(np.maximum(q - e, 0), z); b = s.C0(np.minimum(q + e, s.Q), z)
        d = b - a; n = np.c_[-d[:, 1], d[:, 0]]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    def T(s, q):
        c = s.C0(q, np.full(len(q), s.zref)); return s.top(c[:, 0], c[:, 1])
    def P(s, q, p):
        q = np.clip(np.atleast_1d(np.asarray(q, float)), 0, s.Q); p = np.atleast_1d(np.asarray(p, float))
        q, p = np.broadcast_arrays(q, p); T = s.T(q); r = s.r
        a = np.clip((p - (T - r)) / r, 0, math.pi / 2)
        z = np.where(a > 0, T - r + r * np.sin(a), p); ins = np.where(a > 0, r * (1 - np.cos(a)), 0)
        c = s.C0(q, z); n = s.n2(q, z)
        if s.disp is not None: ins = ins - s.disp(c[:, 0], c[:, 1], z) * np.cos(a)
        c = c - n * ins[:, None]
        return np.c_[c, z]
    def ptop(s, q): return s.T(np.atleast_1d(np.asarray(q, float))) - s.r + s.r * s.end
    def zp(s, q, z):
        T = s.T(q); r = s.r; u = np.clip((z - (T - r)) / r, 0, math.sin(s.end))
        return np.where(z <= T - r, z, T - r + r * np.arcsin(u))
    def _map(s, g, fq):
        def f(ring):
            c = np.array(ring.coords)[:-1]; q = fq(c[:, 0], c[:, 1]); return np.c_[q, s.zp(q, c[:, 1])]
        out = []
        for g1 in polys(g):
            g1 = dens(g1, 0.03); o = Polygon(f(g1.exterior), [f(h) for h in g1.interiors])
            out.append((o if o.is_valid else o.buffer(0)).simplify(0.0005))
        return unary_union(out)
    def side(s, g):
        """outline in side view (y, z)"""
        def fq(y, z):
            zc = np.minimum(z, s.T(np.full(len(z), (s.k[2] + s.k[3]) / 2)))
            yb, yr = s.yB(zc), s.yR(zc); k = s.k
            q = k[2] + (yb - y) / (yb - yr) * (k[3] - k[2])
            for lo, hi, m in ((k[1], k[2], y > yb), (k[3], k[4], y < yr)):
                if m.any(): q[m] = s._inv(lo, hi, zc[m], y[m], 1)
            return q
        return s._map(g, fq)
    def _inv(s, lo, hi, z, v, ax):
        ts = np.linspace(lo, hi, 41); tab = np.stack([s.C0(np.full(len(z), t), z)[:, ax] for t in ts], 1)
        return np.array([np.interp(v[i], tab[i], ts) if tab[i, -1] > tab[i, 0] else np.interp(-v[i], -tab[i], ts) for i in range(len(v))])
    def frontv(s, g):
        """outline in front view (x, z), x >= 0"""
        def fq(x, z):
            xa = s.xA(z); q = np.maximum(x, 0) / xa * s.k[1]; m = x > xa
            if m.any(): q[m] = s._inv(s.k[1], s.k[2], z[m], x[m], 0)
            return q
        return s._map(g.intersection(sbox(0, -9, 9, 9)), fq)
    def rearv(s, g):
        def fq(x, z):
            xa = s.xR(z); q = s.Q - np.maximum(x, 0) / xa * (s.k[5] - s.k[4]); m = x > xa
            if m.any(): q[m] = s._inv(s.k[3], s.k[4], z[m], x[m], 0)
            return q
        return s._map(g.intersection(sbox(0, -9, 9, 9)), fq)
    def strip(s, q0, q1, z0, z1=None):
        """whole band between two q values and two heights; z may be a number or a function of q; z1 None = to the top"""
        qs = np.linspace(q0, q1, max(2, int((q1 - q0) / 0.03)))
        f = lambda v: (np.full(len(qs), v) if not callable(v) else v(qs))
        lo = s.zp(qs, f(z0)); hi = s.ptop(qs) if z1 is None else s.zp(qs, f(z1))
        return Polygon(np.r_[np.c_[qs, lo], np.c_[qs, hi][::-1]]).simplify(0.0004)
    def feature(s, rows=(), arches=(), dq=.15, radii=(.0, .04, .10), tops=()):
        """rows: heights of creases on the side; arches: (y, z, r)"""
        F = [np.zeros((0, 2))]; q = np.arange(s.k[1] * .5, s.k[5] - s.k[1] * .5, dq); s.rowp = list(rows); s.flines = [np.c_[q, s.zp(q, np.full(len(q), z))] for z in rows] + [np.c_[q, s.T(q) - s.r + o] for o in tops]
        for y, z, r in arches:
            for d in radii[1:]:
                a = np.radians(np.linspace(-20, 200, 12)); g = np.c_[y + (r + d) * np.cos(a), z + (r + d) * np.sin(a)]; m = g[:, 1] > .3
                for zz in rows: m &= np.abs(g[:, 1] - zz) > .045
                zc = g[m, 1]; yy = g[m, 0]; yb, yr = s.yB(zc), s.yR(zc); ok = (yy < yb) & (yy > yr); F.append(np.c_[s.k[2] + (yb - yy) / (yb - yr) * (s.k[3] - s.k[2]), s.zp(np.full(len(zc), s.k[2]), zc)][ok])
        s.feat = np.concatenate(F)
    def all(s, z0, z1=None): return s.strip(0, s.Q, z0, z1)
    def edge(s, n=140):
        q = np.linspace(0, s.Q, n); p = s.ptop(q); return s.P(q, p), s.P(q, p) - s.P(q, p - 0.004)

class Cap(Surf):
    """Smooth lid through the top edge of a band (and optional control points). q = x, p = y."""
    sgn = 1.0
    def __init__(s, band=None, ctrl=(), pts=None, n=90, follow=0.05):
        from scipy.interpolate import RBFInterpolator
        XY, Z = [], []
        if band is not None:
            E, T = band.edge(n); s.foot = Polygon(np.r_[E[:, :2], (E[:, :2] * [-1, 1])[::-1]]).buffer(0)
            T = T / np.linalg.norm(T, axis=1, keepdims=True)
            for k in ((0, follow) if follow else (0,)):
                q = E + T * k
                for sx in (1, -1): XY.append(q[:, :2] * [sx, 1]); Z.append(q[:, 2])
        base = None
        if any(len(c) == 4 for c in ctrl):       # (x, y, dz, 'rel'): above the natural lid
            X0 = np.concatenate([np.array(a, float) for a in XY]); Z0 = np.concatenate([np.array(a, float) for a in Z]); _, i = np.unique(np.round(X0, 4), axis=0, return_index=True)
            base = RBFInterpolator(X0[i], Z0[i], kernel='thin_plate_spline', smoothing=1e-6)
        for c in ctrl:
            if len(c) == 4: c = (c[0], c[1], float(base(np.array([[c[0], c[1]]]))[0]) + c[2])
            XY.append([[c[0], c[1]], [-c[0], c[1]]] if abs(c[0]) > 1e-6 else [[0, c[1]]]); Z.append([c[2]] * (2 if abs(c[0]) > 1e-6 else 1))
        XY = np.concatenate([np.array(a, float) for a in XY]); Z = np.concatenate([np.array(a, float) for a in Z])
        _, i = np.unique(np.round(XY, 4), axis=0, return_index=True)
        s.f = RBFInterpolator(XY[i], Z[i], kernel='thin_plate_spline', smoothing=1e-6)
        s.bump = None
    def P(s, q, p):
        q = np.atleast_1d(np.asarray(q, float)); p = np.atleast_1d(np.asarray(p, float)); q, p = np.broadcast_arrays(q, p)
        z = s.f(np.c_[q, p])
        if s.bump is not None: z = z + s.bump(q, p)
        return np.c_[q, p, z]

class Plane(Surf):
    """flat or curved sheet: origin o, axes u, v, optional height h(q, p) along u x v"""
    def __init__(s, o, u, v, h=None, sym=False):
        s.o, s.u, s.v = (np.array(a, float) for a in (o, u, v)); s.w3 = np.cross(s.u, s.v); s.h = h; s.sym = sym
    def P(s, q, p):
        q = np.atleast_1d(np.asarray(q, float)); p = np.atleast_1d(np.asarray(p, float)); q, p = np.broadcast_arrays(q, p)
        o = s.o + q[:, None] * s.u + p[:, None] * s.v
        return o + s.h(q, p)[:, None] * s.w3 if s.h is not None else o

# ------------------------------------------------------------------ looks: FBX material, colour (sRGB), metallic, smoothness, tintable
LOOKS = {
    'paint':   ('VPaint', (0.86, 0.85, 0.81), 0.0, 0.52, 1), 'paint2': ('VPaint', (0.75, 0.70, 0.58), 0.0, 0.5, 0),
    'paint3':  ('VPaint', (0.55, 0.12, 0.10), 0.0, 0.5, 0), 'paint4': ('VPaint', (0.9, 0.7, 0.15), 0.0, 0.5, 0),
    'black':   ('VTrim', (0.030, 0.030, 0.032), 0.0, 0.18, 0), 'plastic': ('VTrim', (0.13, 0.13, 0.135), 0.0, 0.32, 0),
    'rubber':  ('VTrim', (0.085, 0.083, 0.08), 0.0, 0.16, 0), 'seal': ('VTrim', (0.06, 0.06, 0.062), 0.0, 0.30, 0),
    'chassis': ('VTrim', (0.10, 0.095, 0.09), 0.1, 0.18, 0), 'liner': ('VTrim', (0.055, 0.053, 0.05), 0.0, 0.1, 0),
    'inner':   ('VTrim', (0.42, 0.39, 0.34), 0.0, 0.2, 0), 'dash': ('VTrim', (0.17, 0.165, 0.16), 0.0, 0.25, 0),
    'seat':    ('VTrim', (0.33, 0.29, 0.24), 0.0, 0.14, 0), 'seat2': ('VTrim', (0.20, 0.18, 0.165), 0.0, 0.14, 0),
    'carpet':  ('VTrim', (0.13, 0.12, 0.11), 0.0, 0.05, 0),
    'chrome':  ('VMetal', (0.78, 0.78, 0.77), 1.0, 0.82, 0), 'steel': ('VMetal', (0.52, 0.52, 0.51), 0.9, 0.5, 0),
    'alloy':   ('VMetal', (0.62, 0.62, 0.62), 0.85, 0.62, 0), 'iron': ('VMetal', (0.20, 0.19, 0.18), 0.7, 0.35, 0),
    'reflector': ('VMetal', (0.85, 0.85, 0.85), 1.0, 0.9, 0),
    'wheelpaint': ('VMetal', (0.60, 0.60, 0.58), 0.25, 0.45, 0),
    'wood':    ('VTrim', (0.42, 0.29, 0.17), 0.0, 0.14, 0), 'cloth': ('VTrim', (0.60, 0.16, 0.12), 0.0, 0.1, 0),
    'cloth2':  ('VTrim', (0.80, 0.68, 0.36), 0.0, 0.1, 0), 'cloth3': ('VTrim', (0.10, 0.32, 0.36), 0.0, 0.1, 0),
    'darkglass': ('VTrim', (0.05, 0.06, 0.065), 0.0, 0.8, 0),
    'glass':   ('VGlass', None, 0, 0, 0), 'head': ('VLampHead', None, 0, 0, 0), 'tail': ('VLampTail', None, 0, 0, 0),
    'amber':   ('VLampAmber', None, 0, 0, 0), 'white': ('VLampWhite', None, 0, 0, 0), 'plate': ('VPlate', None, 0, 0, 0),
}
ATLAS = {'VPaint', 'VTrim', 'VMetal'}

class Chunk:
    __slots__ = 'obj look V N F UV E name den lod key'.split()
    def __init__(s, **k):
        for a, b in k.items(): setattr(s, a, b)

class Car:
    """collects chunks for one level of detail"""
    def __init__(s, id, lod=0):
        s.id, s.lod, s.chunks, s.pivots = id, lod, [], {}
        s.tol = (0.0030, 0.010, 0.030)[lod]; s.ang = math.radians((20, 34, 60)[lod])
        s.looks = dict(LOOKS); s.gap = 0.008; s.count = {}
    def look(s, name, rgb=None, metal=None, smooth=None, base=None, tint=None):
        b = s.looks[base or name]; s.looks[name] = (b[0], rgb or b[1], b[2] if metal is None else metal, b[3] if smooth is None else smooth, b[4] if tint is None else tint)
    def add(s, obj, look, V, N, F, UV, name=None, lod=1, den=1.0, E=None, share=False):
        """lod = highest level that still has this chunk"""
        name = f'{name or look}:{look}'; i = s.count.get(name, 0); s.count[name] = i + 1
        if s.lod > lod or len(F) == 0: return
        V, N, F, UV = np.asarray(V, float), np.asarray(N, float), np.asarray(F, int), np.asarray(UV, float)
        g = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); a = np.linalg.norm(g, axis=1)
        F = F[a > 1e-10]; g = g[a > 1e-10]
        fl = (g * N[F].mean(1)).sum(1) < 0; F = F.copy(); F[fl] = F[fl][:, ::-1]
        s.chunks.append(Chunk(obj=obj, look=look, V=V, N=N, F=F, UV=UV, E=np.zeros(len(V)) if E is None else E, name=name,
                              den=den, lod=lod, key=name if share else f'{name}#{i}'))
    # -------------------------------------------------------------- panels
    def panel(s, S, g, look='paint', obj='Body', name=None, off=0.0, gap=None, thick=0.018, bevel=0.0035, lod=2, den=1.0,
              flip=False, mirror=True, sides=None, tol=1.0, share=False, edge=True, both=False):
        """a panel cut from surface S. g: outline in chart space. sides: '+' right only, '-' left only."""
        if s.lod > lod: return
        gap = s.gap if gap is None else gap
        if gap or bevel:
            QQ = getattr(S, 'Q', None)
            if S.sym and gap:                       # do not shrink at the centre lines
                parts = [g, shapely.affinity.scale(g, -1, 1, origin=(0, 0))] + ([shapely.affinity.scale(g, -1, 1, origin=(QQ, 0))] if QQ else [])
                g = unary_union([x.buffer(1e-5, join_style='mitre') for x in parts])
            if gap: g = g.buffer(-gap / 2, join_style='mitre')
        if S.sym: g = g.intersection(sbox(0, -9, getattr(S, 'Q', 99), 99))
        for k, g1 in enumerate(polys(g)):
            nm = f'{name or look}.{k}'
            V, N, F, UV, E = s._panel(S, g1, off, thick if edge and s.lod < 2 else 0, bevel, flip, tol)
            for sd in ('+', '-') if ((S.sym or getattr(S, 'mir', False)) and mirror) else ('+',):
                if sides and sd not in sides: continue
                m = np.array([1, 1, 1]) if sd == '+' else np.array([-1, 1, 1])
                o = obj.replace('?', 'R' if sd == '+' else 'L')
                s.add(o, look, V * m, N * m, F, UV * ([1, 1] if sd == '+' or share else [-1, 1]), nm + ('' if share else sd), lod, den, E, share)
    def _panel(s, S, g, off, thick, bevel, flip, tolk):
        tol = s.tol * tolk; ang0 = s.ang; s.ang = min(s.ang * max(1, tolk ** .5), 1.2)
        try: return s._panel2(S, g, off, thick, bevel, flip, tol)
        finally: s.ang = ang0
    def _panel2(s, S, g, off, thick, bevel, flip, tol):
        g = shapely.geometry.polygon.orient(g.simplify([0.0006, 0.003, 0.012][s.lod]), 1.0)
        def ring(c):
            c = np.array(c.coords)[:-1]
            for _ in range(5):
                d = np.roll(c, -1, 0); mid = (c + d) / 2
                dev = np.linalg.norm((S.P(*c.T) + S.P(*d.T)) / 2 - S.P(*mid.T), axis=1)
                nn = (S.N(*c.T) * S.N(*d.T)).sum(1); L = np.linalg.norm(c - d, axis=1)
                sp = ((dev > tol) | (nn < math.cos(s.ang * 1.3))) & (L > 0.01)
                if not sp.any(): break
                o = []
                for i in range(len(c)):
                    o.append(c[i])
                    if sp[i]: o.append(mid[i])
                c = np.array(o)
            return c
        if s.lod == 0 and getattr(S, 'feat', None) is not None and tol < .004: g = shapely.segmentize(g, .13)
        rings = [ring(g.exterior)] + [ring(h) for h in g.interiors]
        x0, y0, x1, y1 = g.bounds
        ql = S.lines(x0, x1, np.linspace(y0, y1, 5), 0, tol, s.ang); pl = S.lines(y0, y1, np.linspace(x0, x1, 7), 1, tol, s.ang)
        Q, Pp = np.meshgrid(ql, pl); gp = np.c_[Q.ravel(), Pp.ravel()]
        sq, sp = np.median(np.diff(ql)), np.median(np.diff(pl))
        ft = getattr(S, 'feat', None)
        if ft is not None and s.lod < 2:            # extra rows where the form bends sharply (creases, arch flares)
            fi = g.buffer(-.007); ft = ft[::1 + s.lod]; ft = ft[shapely.contains_xy(fi, ft[:, 0], ft[:, 1])] if not fi.is_empty else ft[:0]
            if len(ft) and tol < (.004, .012)[s.lod]:
                from scipy.spatial import cKDTree
                ok = cKDTree(ft).query(gp)[0] > .03
                for z in getattr(S, 'rowp', ()): ok &= np.abs(gp[:, 1] - z) > .03
                gp = np.r_[gp[ok], ft]
        ins = g.buffer(-0.3 * min(sq, sp))
        gp = gp[shapely.contains_xy(ins, gp[:, 0], gp[:, 1])] if not ins.is_empty else gp[:0]
        pts, ed = [], []
        for r in rings:
            b = len(pts); pts += [tuple(x) for x in r]; ed += [(b + i, b + (i + 1) % len(r)) for i in range(len(r))]
        if getattr(S, 'flines', None) and s.lod < 2 and tol < (.004, .012)[s.lod]:   # crease lines are real mesh edges
            fi = g.buffer(-.006); base = LineString
            for fl in S.flines:
                L = base(fl).intersection(fi) if not fi.is_empty else base()
                for seg in ([L] if L.geom_type == 'LineString' else list(getattr(L, 'geoms', []))):
                    if seg.geom_type != 'LineString' or seg.length < .02: continue
                    cs = np.array(seg.coords); b = len(pts); pts += [tuple(x) for x in cs]; ed += [(b + i, b + i + 1) for i in range(len(cs) - 1)]
                    if len(gp): gp = gp[~((gp[:, 0] > cs[:, 0].min() - .05) & (gp[:, 0] < cs[:, 0].max() + .05) & (np.abs(gp[:, 1] - np.interp(gp[:, 0], cs[:, 0], cs[:, 1])) < .022))]
        pts += [tuple(x) for x in gp]
        R = delaunay_2d_cdt([Vector(p) for p in pts], ed, [], 0, 1e-7)
        uv = np.array([tuple(v) for v in R[0]]); F = np.array([f for f in R[2]], int)
        c = uv[F].mean(1); F = F[shapely.contains_xy(g, c[:, 0], c[:, 1])]
        N0 = S.N(*uv.T); V = S.P(*uv.T) + N0 * off; sg = -1.0 if flip else 1.0
        VV, NN, FF, UU, EE = [V], [N0 * sg], [F], [uv], [np.zeros(len(uv))]
        base = len(V)
        if thick:
            for r in rings:
                nx = np.roll(r, -1, 0); pv = np.roll(r, 1, 0)
                d1 = r - pv; d2 = nx - r; o1 = np.c_[d1[:, 1], -d1[:, 0]]; o2 = np.c_[d2[:, 1], -d2[:, 0]]
                o1 /= np.maximum(np.linalg.norm(o1, axis=1, keepdims=True), 1e-9); o2 /= np.maximum(np.linalg.norm(o2, axis=1, keepdims=True), 1e-9)
                o = o1 + o2; l = np.linalg.norm(o, axis=1, keepdims=True); o = o / np.maximum(l, 0.4); mit = np.minimum(1 / np.maximum(l / 2, 0.5), 1.6)
                n = S.N(*r.T); A = S.P(*r.T) + n * off
                oo = o.copy()
                if S.sym: oo[(r[:, 0] < 1e-6) | (r[:, 0] > getattr(S, 'Q', 1e9) - 1e-6), 0] = 0
                rr = r + oo * mit * bevel; B = S.P(*rr.T) + n * (off - bevel); t = B + n * bevel - A
                t = t / np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
                D = B - n * (thick - bevel); k = len(r); i = np.arange(k); j = (i + 1) % k
                QQ = getattr(S, 'Q', 1e9); keep = ~(((r[i, 0] < 1e-6) & (r[j, 0] < 1e-6)) | ((r[i, 0] > QQ - 1e-6) & (r[j, 0] > QQ - 1e-6))) if S.sym else np.ones(k, bool); i, j = i[keep], j[keep]
                if s.lod == 0 and bevel > 0:
                    VV += [A, B, D]; NN += [n * sg, (n * 0.6 * sg + t), t]; m = 3
                    FF += [np.r_[np.c_[i, j, j + k], np.c_[i, j + k, i + k], np.c_[i + k, j + k, j + 2*k], np.c_[i + k, j + 2*k, i + 2*k]] + base]
                    UU += [r, r + oo * 0.004, r + oo * 0.007]; EE += [np.zeros(k), np.ones(k), np.full(k, 0.3)]
                else:
                    VV += [A, D]; NN += [t, t]; m = 2; FF += [np.r_[np.c_[i, j, j + k], np.c_[i, j + k, i + k]] + base]
                    UU += [r, r + oo * 0.007]; EE += [np.zeros(k), np.zeros(k)]
                base += m * k
        N = np.concatenate(NN); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        return np.concatenate(VV), N, np.concatenate(FF), np.concatenate(UU), np.concatenate(EE)
    # -------------------------------------------------------------- solids
    def _xf(s, V, N, rot, at, m=None):
        if rot is not None: V, N = V @ rot.T, N @ rot.T
        V = V + np.asarray(at, float)
        if m is not None: V, N = V * m, N * m
        return V, N
    def put(s, obj, look, geo, at=(0, 0, 0), rot=None, mirror=False, **kw):
        V, N, F, UV = geo; nm = kw.pop('name', None) or look
        for sd in ('+', '-') if mirror else ('+',):
            v, n = s._xf(V, N, rot, at, None if sd == '+' else np.array([-1, 1, 1])); o = obj.replace('?', 'R' if sd == '+' else 'L')
            s.add(o, look, v, n, F, UV, name=nm, share=kw.get('share', True), lod=kw.get('lod', 0), den=kw.get('den', 0.6))
    def geo_box(s, sx, sy, sz, r=0.0, fn=None, seg=None):
        """box with rounded edges (r); fn(V) can bend it"""
        seg = seg if seg is not None else 1; h = np.array([sx, sy, sz]) / 2
        if r <= 0:
            V, N, F, UV = [], [], [], []
            for a in range(3):
                b, c = (a + 1) % 3, (a + 2) % 3
                for sg in (1, -1):
                    k = len(V)
                    for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                        p = np.zeros(3); p[a], p[b], p[c] = sg * h[a], i * h[b], j * h[c]; n = np.zeros(3); n[a] = sg
                        V.append(p); N.append(n); UV.append([p[b], p[c], a * 2 + (sg > 0)])
                    F += [[k, k+1, k+2], [k, k+2, k+3]]
            V, N = np.array(V), np.array(N)
        else:
            r = min(r, h.min() * 0.98); g = np.array(sorted({*np.round(np.tan(np.linspace(0, math.pi/4, seg + 1)), 6)}))
            V, N, F, UV = [], [], [], []
            ln = np.r_[-(g[::-1]), g]                       # -1..0 | 0..1 : corner cells either side of the flat
            for a in range(3):
                b, c = (a + 1) % 3, (a + 2) % 3
                for sg in (1, -1):
                    k = len(V); m = len(ln)
                    for ii, i in enumerate(ln):
                        for jj, j in enumerate(ln):
                            d = np.zeros(3); d[a] = sg; d[b] = i; d[c] = j; n = d / np.linalg.norm(d)
                            cn = np.zeros(3); cn[a] = sg * (h[a] - r); cn[b] = (1 if ii >= m // 2 else -1) * (h[b] - r); cn[c] = (1 if jj >= m // 2 else -1) * (h[c] - r)
                            p = cn + n * r; V.append(p); N.append(n); UV.append([p[b], p[c], a * 2 + (sg > 0)])
                    for x in range(m - 1):
                        for y in range(m - 1): q = k + x * m + y; F += [[q, q + m, q + m + 1], [q, q + m + 1, q + 1]]
            V, N = np.array(V), np.array(N)
        if fn is not None:
            e = 1e-4; V0 = V.copy(); V = fn(V0)
            J = np.stack([(fn(V0 + e * np.eye(3)[i]) - V) / e for i in range(3)], 2)
            N = np.einsum('nij,nj->ni', np.linalg.inv(J).transpose(0, 2, 1), N); N /= np.linalg.norm(N, axis=1, keepdims=True)
        return V, N, np.array(F), np.array(UV)
    def box(s, c, size, look='plastic', obj='Body', r=0.0, rot=None, fn=None, **kw):
        s.put(obj, look, s.geo_box(*size, r=r, fn=fn), at=c, rot=rot, **kw)
    def geo_tube(s, path, r, n=8, closed=False, cap=True, r2=None):
        n = max(3, n if s.lod == 0 else (n * 2 // 3 if s.lod == 1 else 3))
        P = np.array(path, float); k = len(P); rr = np.broadcast_to(np.asarray(r, float), (k,))
        T = np.roll(P, -1, 0) - np.roll(P, 1, 0) if closed else np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
        up = np.array([0, 0, 1.]) if abs(T[0, 2]) < 0.9 else np.array([1., 0, 0]); u = np.cross(T[0], up); u /= np.linalg.norm(u)
        V, N, UV = [], [], []; L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
        rows = k + (1 if closed else 0)
        if closed: L = np.r_[L, L[-1] + np.linalg.norm(P[0] - P[-1])]
        for ii in range(rows):
            i = ii % k; u = u - T[i] * (u @ T[i]); u /= np.linalg.norm(u); v = np.cross(T[i], u)
            for j in range(n + 1):
                a = 2 * math.pi * j / n; d = u * math.cos(a) + v * math.sin(a); V.append(P[i] + d * rr[i]); N.append(d); UV.append([L[ii], j / n * 2 * math.pi * rr.max()])
        F = [[a, b, c] for i in range(rows - 1) for j in range(n) for a, b, c in
             ((i*(n+1)+j, i*(n+1)+j+1, (i+1)*(n+1)+j+1), (i*(n+1)+j, (i+1)*(n+1)+j+1, (i+1)*(n+1)+j))]
        if cap and not closed:
            for i, sg in ((0, -1), (k - 1, 1)):
                b = len(V)
                for j in range(n): V.append(V[i*(n+1)+j]); N.append(T[i] * sg); UV.append([L[i] + sg * (0.01 + rr.max()) + math.cos(2*math.pi*j/n) * rr[i], 0.02 + math.sin(2*math.pi*j/n) * rr[i]])
                F += [[b, b + j, b + j + 1] for j in range(1, n - 1)]
        return np.array(V), np.array(N), np.array(F), np.array(UV)
    def tube(s, path, r, look='plastic', obj='Body', n=8, closed=False, cap=True, **kw):
        s.put(obj, look, s.geo_tube(path, r, n, closed, cap), **kw)
    def geo_lathe(s, prof, n=24, crease=32, a0=0, a1=360):
        """profile [(radius, x), ...] turned about X. Sharp corners split."""
        n = n if s.lod == 0 else (min(n, 16) if s.lod == 1 else min(n, 8)); pr = np.array(prof, float); d = np.diff(pr, axis=0); d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
        nr = np.c_[-d[:, 1], d[:, 0]] * -1; V, N, F, UV = [], [], [], []; L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pr, axis=0), axis=1))]
        full = a1 - a0 >= 360; an = np.radians(np.linspace(a0, a1, n + 1)); rm = pr[:, 0].max()
        for i in range(len(pr) - 1):
            na = nr[i]; nb = nr[i]
            if i > 0 and nr[i - 1] @ nr[i] > math.cos(math.radians(crease)): na = nr[i - 1] + nr[i]
            if i < len(pr) - 2 and nr[i + 1] @ nr[i] > math.cos(math.radians(crease)): nb = nr[i + 1] + nr[i]
            b = len(V)
            for q, nn, l in ((pr[i], na / np.linalg.norm(na), L[i]), (pr[i + 1], nb / np.linalg.norm(nb), L[i + 1])):
                for a in an: V.append([q[1], q[0] * math.cos(a), q[0] * math.sin(a)]); N.append([nn[1], nn[0] * math.cos(a), nn[0] * math.sin(a)]); UV.append([a * rm, l])
            for j in range(n): F += [[b + j, b + j + 1, b + n + 2 + j], [b + j, b + n + 2 + j, b + n + 1 + j]]
        return np.array(V), np.array(N), np.array(F), np.array(UV)
    def lathe(s, prof, look='steel', obj='Body', n=24, crease=32, **kw):
        s.put(obj, look, s.geo_lathe(prof, n, crease), **kw)
    def tris(s): return sum(len(c.F) for c in s.chunks)

def rotx(d): c, k = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[1, 0, 0], [0, c, -k], [0, k, c]])
def roty(d): c, k = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, 0, k], [0, 1, 0], [-k, 0, c]])
def rotz(d): c, k = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, -k, 0], [k, c, 0], [0, 0, 1]])

def wheel_obj(chunks, name, pos):
    """which chunk object a wheel node uses: WheelF / WheelB (front / back) when present, else WheelR / WheelL by side"""
    have = {c.obj for c in chunks}; k = 'WheelF' if name.startswith('Front') else 'WheelB'
    return k if k in have else ('WheelR' if pos[0] >= 0 else 'WheelL')

def inset(S, g, w):
    """shrink an outline, but not at the centre lines (where the mirrored half continues)"""
    if not S.sym: return g.buffer(-w)
    Q = getattr(S, 'Q', None); p = [g, shapely.affinity.scale(g, -1, 1, origin=(0, 0))] + ([shapely.affinity.scale(g, -1, 1, origin=(Q, 0))] if Q else [])
    return unary_union([x.buffer(1e-5, join_style='mitre') for x in p]).buffer(-w).intersection(sbox(0, -9, Q or 99, 99))
