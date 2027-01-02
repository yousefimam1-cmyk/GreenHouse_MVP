"""core.py - small mesh workshop for body.py: distance shapes, surface, cloth drop, bake, file, picture. Our own code, no licence needed."""
import sys, io, struct
sys.path.append('/tmp/body/pip')
import numpy as np
from skimage.measure import marching_cubes
from scipy.spatial import cKDTree
from scipy import ndimage as ni, sparse as sp
import fast_simplification as fs
F = np.float32
V = lambda *a: np.array(a, F)
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
unit = lambda n: n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
# ---------- distance shapes ----------
def ell(c, r):
    c, r = V(*c), V(*r)
    def f(P): q = (P - c) / r; k = np.linalg.norm(q, axis=1); return k * (k - 1) / np.maximum(np.linalg.norm(q / r, axis=1), 1e-6)
    return f
def cap(a, b, ra, rb=None):
    a, b = V(*a), V(*b); rb = ra if rb is None else rb; ab = b - a; L = float(ab @ ab)
    def f(P): t = np.clip((P - a) @ ab / L, 0, 1); return np.linalg.norm(P - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)
    return f
def chain(pts, rs, k=.004): return U(*[cap(pts[i], pts[i + 1], rs[i], rs[i + 1]) for i in range(len(pts) - 1)], k=k)
def tor(c, R, r, sq=(1, 1), tilt=0):
    c = V(*c); ca, sa = np.cos(tilt), np.sin(tilt)
    def f(P): q = P - c; x, y, z = q[:, 0] / sq[0], q[:, 1] * ca - q[:, 2] * sa, (q[:, 1] * sa + q[:, 2] * ca) / sq[1]; return np.hypot(np.hypot(x, z) - R, y) - r
    return f
def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def U(*g, k=0):
    def f(P):
        d = g[0](P)
        for h in g[1:]: d = smin(d, h(P), k) if k else np.minimum(d, h(P))
        return d
    return f
def cut(a, b, k=.0005): return lambda P: -smin(-a(P), b(P), k)
def clip(a, g): return lambda P: np.maximum(a(P), g(P))
def off(a, r): return lambda P: a(P) - r
def loft(tab):
    """rows: y, rx, rz, cz"""
    T = np.array(sorted(tab)); ys = np.linspace(T[0, 0], T[-1, 0], 200); K = [np.convolve(np.pad(np.interp(ys, T[:, 0], T[:, i]), 6, 'edge'), np.ones(13) / 13, 'valid') for i in (1, 2, 3)]
    def f(P):
        x, y, z = P.T; rx, rz, cz = (np.interp(y, ys, k) for k in K); q = z - cz; k = np.hypot(x / rx, q / rz); g = np.hypot(x / rx**2, q / rz**2) / np.maximum(k, 1e-5)
        return np.maximum((k - 1) / np.maximum(g, 1 / np.maximum(rx, rz)) * .9, np.maximum(T[0, 0] - y, y - T[-1, 0])).astype(F)
    return f
def grad(f, P, e=.0007):
    o = np.zeros_like(P); 
    for s in ((1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1)): o += f(P + V(*s) * e)[:, None] * V(*s)
    return o / (4 * e)
def surf(f, lo, hi, h):
    """coarse pass first, fine pass only near the surface"""
    lo, hi = np.array(lo), np.array(hi); m = np.ceil((hi - lo) / (4 * h)).astype(int) + 1; n = (m - 1) * 4 + 1
    g = lambda ax: np.stack(np.meshgrid(*ax, indexing='ij'), -1).reshape(-1, 3).astype(F); ax = [lo[i] + h * np.arange(n[i]) for i in range(3)]
    C = np.concatenate([f(g((ax[0][::4][i:i + 1], ax[1][::4], ax[2][::4]))) for i in range(m[0])]).reshape(m).astype(F)
    D = ni.zoom(C, [n[i] / m[i] for i in range(3)], order=1, grid_mode=False).astype(F); M = np.abs(D) < 9 * h
    for i in range(0, n[0], 8):
        I = np.argwhere(M[i:i + 8]); 
        if len(I): D[i:i + 8][tuple(I.T)] = f(np.stack([ax[0][i:i + 8][I[:, 0]], ax[1][I[:, 1]], ax[2][I[:, 2]]], 1).astype(F))
    v, t, _, _ = marching_cubes(D, 0, spacing=(h,) * 3); v = (v + lo).astype(F); t = t.astype(np.int32)
    c = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); g_ = grad(f, v[t[:, 0]])
    return v, (t if (c * g_).sum() > 0 else t[:, ::-1])
def weld(v, t):
    a = v[t[:, 1]] - v[t[:, 0]]; b = v[t[:, 2]] - v[t[:, 0]]; t = t[np.linalg.norm(np.cross(a, b), axis=1) > 1e-10]; u, i = np.unique(t, return_inverse=True); return v[u], i.reshape(t.shape).astype(np.int32)
def simp(v, t, n, ag=4):
    if len(t) > n: v, t = fs.simplify(np.ascontiguousarray(v, F), np.ascontiguousarray(t, np.int32), target_reduction=float(1 - n / len(t)), agg=ag)
    return weld(v, t)
def vnorm(v, t):
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); return unit(np.stack([np.bincount(t.ravel(), np.repeat(n[:, i], 3), len(v)) for i in range(3)], 1)).astype(F)
def keep(v, t, m): return weld(v, t[m[t].all(1)])
def edges(t): return np.unique(np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1), axis=0)
def adj(t, n):
    e = edges(t); A = sp.csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)); A = A + A.T; return sp.diags(1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)) @ A
def relax(v, t, f, k=8):
    L = adj(t, len(v))
    for _ in range(k): v = v + .5 * (L @ v - v); g = grad(f, v.astype(F)); v = v - unit(g) * f(v.astype(F))[:, None]
    return v.astype(F)
def rim(v, t, k=12, flat=None):
    """smooth open edges along themselves"""
    e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1); u, c = np.unique(e, axis=0, return_counts=True); b = u[c == 1]; n = len(v); A = sp.csr_matrix((np.ones(len(b)), (b[:, 0], b[:, 1])), (n, n)); A = A + A.T; d = np.asarray(A.sum(1)).ravel(); i = np.where(d == 2)[0]; v = v.copy()
    if flat is not None: A = A.tocsr(); nb = A[i]; v0 = v.copy()
    for _ in range(k): m = (A @ v)[i] / 2; v[i] += .5 * (m - v[i])
    return v, i
# ---------- cloth ----------
def cloth(x, t, body, grow=1.0, pin=None, steps=200, it=12, g=9.8, gap=.004, bend=.15, pin_in=0, pull=0, seg=None, selfgap=0, damp=.97, fric=.5, hook=None, rest=None, maxv=.012):
    """position based cloth: keeps edge lengths (x grow), falls, rests on `body` (distance function)"""
    x = x.astype(np.float64); x0 = x.copy(); n = len(x); e = edges(t); r0 = (x if rest is None else rest); d0 = r0[e[:, 1]] - r0[e[:, 0]]; L = np.linalg.norm(d0, axis=1); L = L * (grow(r0[e[:, 0]], d0 / L[:, None]) if callable(grow) else grow)
    w = np.ones(n) if pin is None else 1 - pin; E = sp.csr_matrix((np.r_[-np.ones(len(e)), np.ones(len(e))], (np.r_[e[:, 0], e[:, 1]], np.r_[np.arange(len(e)), np.arange(len(e))])), (n, len(e)))
    val = np.maximum(np.asarray(abs(E).sum(1)).ravel(), 1); Lp = adj(t, n); v = np.zeros_like(x); dt = 1 / 90; w3 = w[:, None]; ws = np.maximum(w[e[:, 0]] + w[e[:, 1]], 1e-6); med = np.median(L)
    for _ in range(6):
        d, gn, _ = body.q(x); h = (d < gap) | (w == 0) * (pin_in > 0); x[h] += gn[h] * (gap - d[h])[:, None]
    for s in range(steps):
        p = x + v * damp * dt * w3; p[:, 1] -= g * dt * dt * w
        m = np.clip(p - x, -maxv, maxv); p = x + m
        for k in range(it):
            d = p[e[:, 1]] - p[e[:, 0]]; l = np.linalg.norm(d, axis=1); c = -(d * ((l - L) / np.maximum(l, 1e-9) / ws)[:, None]); p += (E @ c) * (w / val * 1.5)[:, None]
            if k % 4 == 3: p += bend * (Lp @ p - p) * w3
        if pull: p += pull * (x0 - p) * w3
        if selfgap and s % 4 == 0:
            q = cKDTree(p).query_pairs(selfgap, output_type='ndarray'); q = q[np.linalg.norm(r0[q[:, 0]] - r0[q[:, 1]], axis=1) > 2.2 * med] if len(q) else q
            if len(q):
                d = p[q[:, 1]] - p[q[:, 0]]; l = np.linalg.norm(d, axis=1); c = d * ((selfgap - l) / np.maximum(l, 1e-3) * .5)[:, None]; i = np.r_[q[:, 1], q[:, 0]]; c = np.r_[c, -c]; num = np.maximum(np.bincount(i, minlength=n), 1)
                p += np.stack([np.bincount(i, c[:, a], n) for a in range(3)], 1) / num[:, None] * w3
        d, G, _ = body.q(p); h = np.where(d < gap)[0]
        if len(h): gn = G[h]; p[h] += gn * (gap - d[h])[:, None] * w3[h]; mv = p[h] - x[h]; tn = mv - (mv * gn).sum(1)[:, None] * gn; p[h] -= fric * tn * w3[h]
        if hook: p = hook(p, s)
        v = (p - x) / dt; x = p
    return x.astype(F)
# ---------- noise ----------
def noise(shape, su, sv, seed, wrap=True):
    """smooth random field ranked to 0..1"""
    a = ni.gaussian_filter(np.random.default_rng(seed).standard_normal(shape).astype(F), (sv, su), mode='wrap'); a = (a - a.mean()) / a.std(); from scipy.special import ndtr; return ndtr(a).astype(F)
def samp(img, u, v, order=1): h, w = img.shape[:2]; return ni.map_coordinates(img, [((1 - v) % 1) * h - .5, (u % 1) * w - .5], order=order, mode='grid-wrap')
_N3 = None
def n3(P, s):
    """3D value noise -1..1, feature size s metres"""
    global _N3
    if _N3 is None: a = ni.zoom(np.random.default_rng(5).standard_normal((32,) * 3), 2, order=3, mode='grid-wrap', grid_mode=True); _N3 = (a / a.std() * .5).astype(F)
    return ni.map_coordinates(_N3, [(P[:, i] / s * 2 + 11.3 * i) for i in range(3)], order=1, mode='grid-wrap')
# ---------- uv, tangents, bake ----------
def unwrap(v, t, charts, size):
    """charts(tri centre, tri normal, P) -> list of (mask, fn(P, centre)->uv metres, rect). One texture per piece."""
    c = v[t].mean(1); n = unit(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])); uv = np.zeros((len(t), 3, 2), F)
    for m, fn in charts(c, n):
        for k in range(3): uv[m, k] = fn(v[t[m, k]], c[m])
    key = np.concatenate([t.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 65535)], 1).astype(np.int64); u, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return u[:, 0].astype(int), np.clip(uv.reshape(-1, 2)[first], 0, 1), inv.reshape(t.shape).astype(np.int32)
def tangents(P, N, uv, t):
    e1 = P[t[:, 1]] - P[t[:, 0]]; e2 = P[t[:, 2]] - P[t[:, 0]]; a = uv[t[:, 1]] - uv[t[:, 0]]; b = uv[t[:, 2]] - uv[t[:, 0]]; r = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]; s = np.sign(r)[:, None]
    T = (e1 * b[:, 1:] - e2 * a[:, 1:]) * s; B = (e2 * a[:, :1] - e1 * b[:, :1]) * s; ac = lambda X: np.stack([np.bincount(t.ravel(), np.repeat(X[:, i], 3), len(P)) for i in range(3)], 1)
    T, B = ac(T), ac(B); T = unit(T - N * (T * N).sum(1)[:, None]); return np.concatenate([T, np.where((np.cross(N, T) * B).sum(1) < 0, -1, 1)[:, None]], 1).astype(F)
def raster(xy, w, t, W, H):
    """triangle ids and barycentrics, nearest wins. xy pixels (y down), w depth or None"""
    Z = np.full((H, W), np.inf, F); I = np.full((H, W), -1, np.int32); A = np.zeros((H, W, 2), F); X = xy[t]; lo = np.maximum(np.floor(X.min(1)).astype(int), 0); hi = np.minimum(np.ceil(X.max(1)).astype(int) + 1, (W, H)); ar = (X[:, 1, 0] - X[:, 0, 0]) * (X[:, 2, 1] - X[:, 0, 1]) - (X[:, 1, 1] - X[:, 0, 1]) * (X[:, 2, 0] - X[:, 0, 0])
    for i in np.where((hi > lo).all(1) & (np.abs(ar) > 1e-9))[0]:
        x0, y0 = lo[i]; x1, y1 = hi[i]; a, b, c = X[i]; px = np.arange(x0, x1) + .5; py = (np.arange(y0, y1) + .5)[:, None]
        u = ((px - a[0]) * (c[1] - a[1]) - (py - a[1]) * (c[0] - a[0])) / ar[i]; q = ((b[0] - a[0]) * (py - a[1]) - (b[1] - a[1]) * (px - a[0])) / ar[i]; m = (u >= -1e-4) & (q >= -1e-4) & (u + q <= 1.0001)
        if not m.any(): continue
        z = (w[t[i, 0]] * (1 - u - q) + w[t[i, 1]] * u + w[t[i, 2]] * q) if w is not None else np.zeros_like(u); s = np.s_[y0:y1, x0:x1]; m &= z < Z[s]; Z[s][m] = z[m]; I[s][m] = i; A[s][m, 0] = u[m]; A[s][m, 1] = q[m]
    return I, A, Z
def bake(P, N, T, uv, t, size, hi_v, hi_n, colour, detail=None, flip=0):
    """returns colour (h,w,3) and tangent normal (h,w,3) 0..1. colour(P, n)->rgb, detail(P)->height in metres"""
    I, A, _ = raster(np.stack([uv[:, 0] * size, (1 - uv[:, 1]) * size], 1), None, t, size, size); yx = np.argwhere(I >= 0); C = np.zeros((size, size, 3), F); M = np.zeros((size, size, 3), F); M[:] = (.5, .5, 1); kd = cKDTree(hi_v)
    for i in range(0, len(yx), 200000):
        q = yx[i:i + 200000]; ix = tuple(q.T); tr = t[I[ix]]; a = A[ix]; b = np.stack([1 - a.sum(1), a[:, 0], a[:, 1]], 1)[..., None]; mix = lambda X: (X[tr] * b).sum(1)
        p, n, tg = mix(P).astype(F), unit(mix(N)), mix(T); d, j = kd.query(p, 6); hn = hi_n[j]; w = (1 / (d**2 + 1e-8)) * np.clip((hn * n[:, None]).sum(2) - .05, 0, 1); ok = w.sum(1) > 0; m = np.where(ok[:, None], unit((hn * w[..., None]).sum(1)), n); ps = np.where(ok[:, None], (hi_v[j] * w[..., None]).sum(1) / np.maximum(w.sum(1), 1e-20)[:, None], p).astype(F)
        if detail: g = grad(detail, ps, .00025); m = unit(m - (g - (g * m).sum(1)[:, None] * m))
        tx = unit(tg[:, :3] - n * (tg[:, :3] * n).sum(1)[:, None]); bt = np.cross(n, tx) * np.sign(tg[:, 3:]); M[ix] = np.stack([(m * tx).sum(1), (m * bt).sum(1), (m * n).sum(1)], 1) * .5 + .5; C[ix] = colour(ps, m)
    j = ni.distance_transform_edt(I < 0, return_distances=False, return_indices=True); return C[tuple(j)], M[tuple(j)]
# ---------- file ----------
def write(path, bones, parent, rest, lods, subs, anchors):
    B = io.BytesIO(); s = lambda x: B.write(struct.pack('<B', len(x)) + x.encode()); B.write(b'PPL2'); B.write(struct.pack('<i', len(bones)))
    for b, p, r in zip(bones, parent, rest): s(b); B.write(struct.pack('<i3f', p, *r))
    B.write(struct.pack('<i', len(anchors)))
    for k, (b, r) in anchors.items(): s(k); B.write(struct.pack('<i3f', b, *r))
    B.write(struct.pack('<i', len(subs))); [s(x) for x in subs]; B.write(struct.pack('<i', len(lods)))
    for m in lods:
        B.write(struct.pack('<i', len(m['P'])))
        for a in (np.round(m['P'] * 16000).astype('<i2'), np.round(m['N'] * 32767).astype('<i2'), np.round(m['T'] * 127).astype('i1'), np.round(m['uv'] * 65535).astype('<u2'), m['J'].astype('u1'), m['W'].astype('u1')): B.write(a.tobytes())
        for t in m['tris']: B.write(struct.pack('<i', t.size)); B.write(t.astype('<u2').tobytes())
    open(path, 'wb').write(B.getvalue()); return B.tell()
