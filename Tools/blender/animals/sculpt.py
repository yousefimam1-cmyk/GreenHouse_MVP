"""Animal sculpting core (Mazraa's own art): bodies are signed distance fields made of lofts (torso, neck, head) and tapered
limbs, polygonised, unwrapped and textured here. Space: x right, y up, z forward, metres (Unity's axes).
Bodies are symmetric: limbs are written for x > 0 and mirrored. Every shape is tagged with a bone, skin weights follow."""
import numpy as np

def lerp(a, b, t): return a + (b - a) * t
def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)

def catmull(P, n):
    """Dense samples of a centripetal-ish Catmull-Rom curve through rows of P."""
    P = np.asarray(P, float); m = len(P)
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out, ts = [], []
    for i in range(m - 1):
        p0, p1, p2, p3 = Q[i], Q[i + 1], Q[i + 2], Q[i + 3]
        for s in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s**2 + (-p0 + 3 * p1 - 3 * p2 + p3) * s**3)); ts.append(i + s)
    out.append(P[-1]); ts.append(m - 1)
    return np.array(out), np.array(ts)

class Loft:
    """Stations (y, z, half height, half width[, egg]) along a curve in the x = 0 plane. egg > 0: wider at the top, < 0 wider below."""
    def __init__(s, bones, st, k=0.03, n=6, side=0.0, power=2.0):
        st = [tuple(q) + (0.0,) * (5 - len(q)) for q in st]
        s.C, s.T = catmull(st, n); s.C[:, 2:4] = np.maximum(s.C[:, 2:4], 1e-3)
        s.bones = bones; s.k = k; s.x0 = side; s.pw = power
    def eval(s, P):
        x = np.abs(P[:, 0]) - s.x0 if s.x0 else P[:, 0]
        y, z = P[:, 1], P[:, 2]
        best = np.full(len(P), 1e9); T = np.zeros(len(P)); V = np.zeros(len(P)); O = np.zeros(len(P)); I = np.zeros(len(P), int); F = np.zeros(len(P))
        for i in range(len(s.C) - 1):
            a, b = s.C[i], s.C[i + 1]; dy, dz = b[0] - a[0], b[1] - a[1]; L = np.hypot(dy, dz) + 1e-9; dy /= L; dz /= L
            ry, rz = y - a[0], z - a[1]; al = ry * dy + rz * dz; c = np.clip(al, 0, L)
            d2 = (ry - dy * c)**2 + (rz - dz * c)**2
            m = d2 < best
            best[m] = d2[m]; I[m] = i; F[m] = (c / L)[m]; V[m] = (ry * dz - rz * dy)[m]; O[m] = (al - c)[m]
        A, B = s.C[I], s.C[np.minimum(I + 1, len(s.C) - 1)]
        hy = lerp(A[:, 2], B[:, 2], F); hx = lerp(A[:, 3], B[:, 3], F); egg = lerp(A[:, 4], B[:, 4], F)
        T = lerp(s.T[I], s.T[np.minimum(I + 1, len(s.T) - 1)], F)
        w = hx * (1 + egg * np.clip(V / hy, -1, 1)); m = np.minimum(hx, hy)
        cap = m * 0.9
        r = (np.abs(x / w)**s.pw + np.abs(V / hy)**s.pw)**(1 / s.pw)
        r = np.sqrt(r * r + (O / cap)**2)
        # distance estimate: scale by the local radius in that direction
        g = np.sqrt((x / w**2)**2 + (V / hy**2)**2 + (O / cap**2)**2) / np.maximum(r, 1e-6)
        s.last_t, s.last_v = T, V / hy
        return np.where(r > 1e-3, (r - 1) / np.maximum(g, 1.0 / (np.maximum(hx, hy) * 1.6)), -m)

class Cone:
    """Tapered capsule from a (radius ra) to b (rb). side=True: mirrored limb. flat: squash across x."""
    def __init__(s, bone, a, b, ra, rb, k=0.03, side=True, flat=1.0):
        s.bone = bone; s.a = np.array(a, float); s.b = np.array(b, float); s.ra = ra; s.rb = rb; s.k = k; s.side = side; s.flat = flat
    def eval(s, P):
        Q = P.copy()
        if s.side: Q[:, 0] = np.abs(Q[:, 0])
        ba = s.b - s.a; pa = Q - s.a
        sc = np.array([1 / s.flat, 1, 1]); pa = pa * sc; ba = ba * sc
        h = np.clip(pa @ ba / max(ba @ ba, 1e-9), 0, 1)
        d = np.linalg.norm(pa - h[:, None] * ba, axis=1) - lerp(s.ra, s.rb, h)
        return d * min(1.0, s.flat)

class Model:
    def __init__(s, name): s.name = name; s.bones = {}; s.order = []; s.prims = []; s.cuts = []; s.extra = []; s.eyes = []; s.meta = {}
    def bone(s, name, head, tail, parent, side=False):
        """side: makes nameL (x < 0, Unity's left when facing +z) and nameR."""
        if side:
            for sfx, sg in (("L", -1), ("R", 1)):
                h = np.array(head, float) * [sg, 1, 1]; t = np.array(tail, float) * [sg, 1, 1]
                p = parent + sfx if parent + sfx in s.bones else parent
                s.bones[name + sfx] = (h, t, p); s.order.append(name + sfx)
        else: s.bones[name] = (np.array(head, float), np.array(tail, float), parent); s.order.append(name)
    def add(s, p): s.prims.append(p); return p
    def loft(s, bones, st, **k): return s.add(Loft(bones, st, **k))
    def cone(s, bone, a, b, ra, rb, **k): return s.add(Cone(bone, a, b, ra, rb, **k))
    def cut(s, a, b, ra, rb, k=0.01, flat=1.0): s.cuts.append(Cone(None, a, b, ra, rb, k=k, flat=flat))
    def sdf(s, P):
        d = None
        for p in s.prims:
            e = p.eval(P); d = e if d is None else smin(d, e, p.k)
        for c in s.cuts:
            e = -c.eval(P); d = -smin(-d, -e, c.k)
        if s.meta.get('disp'): d = d - s.meta['disp'](P)
        return d
    def grad(s, P, e=0.004):
        g = np.stack([s.sdf(P + np.eye(3)[i] * e) - s.sdf(P - np.eye(3)[i] * e) for i in range(3)], 1)
        return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
    def weights(s, P, soft):
        names = s.order; ix = {n: i for i, n in enumerate(names)}; W = np.zeros((len(P), len(names)))
        D, parts = [], []
        for p in s.prims:
            e = p.eval(P); D.append(e); parts.append(getattr(p, 'last_t', None) if isinstance(p, Loft) else None)
        D = np.array(D); a = np.exp(-(D - D.min(0)) / soft)
        for p, w, t in zip(s.prims, a, parts):
            if isinstance(p, Loft):
                bs = p.bones            # [(bone, t centre)...]
                if len(bs) == 1: W[:, ix[bs[0][0]]] += w; continue
                tc = np.array([b[1] for b in bs]); q = np.interp(t, tc, np.arange(len(bs))); i0 = np.floor(q).astype(int); f = q - i0; f = f * f * (3 - 2 * f)
                for j, b in enumerate(bs):
                    W[:, ix[b[0]]] += w * ((i0 == j) * (1 - f) + (i0 + 1 == j) * f)
            elif p.bone + "L" in ix:
                r = sstep(-0.03, 0.03, P[:, 0] / max(s.meta.get('size', 1), .3)); W[:, ix[p.bone + "R"]] += w * r; W[:, ix[p.bone + "L"]] += w * (1 - r)
            else: W[:, ix[p.bone]] += w
        return top4(W)

def top4(W):
    o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); w[w < 0.02 * w[:, :1]] = 0
    R = np.zeros_like(W); np.put_along_axis(R, o, w / w.sum(1, keepdims=True), 1); return R

def polygonise(m, voxel, pad=0.06):
    from skimage.measure import marching_cubes
    pts = [b[0] for b in m.bones.values()] + [b[1] for b in m.bones.values()]
    lo, hi = np.min(pts, 0) - m.meta.get('pad', 0.45), np.max(pts, 0) + m.meta.get('pad', 0.45)
    # shrink the box with a coarse pass
    def grid(lo, hi, v):
        ax = [np.arange(lo[i], hi[i] + v, v) for i in range(3)]; G = np.stack(np.meshgrid(*ax, indexing='ij'), -1).reshape(-1, 3); return ax, G
    ax, G = grid(lo, hi, voxel * 5); d = m.sdf(G); In = G[d < voxel * 9]; lo, hi = In.min(0) - voxel * 3, In.max(0) + voxel * 3
    hi[0] = max(abs(lo[0]), hi[0]); lo[0] = -hi[0]
    n = np.ceil((hi - lo) / voxel).astype(int) + 1
    ax = [lo[i] + np.arange(n[i]) * voxel for i in range(3)]
    # only evaluate near the surface: coarse blocks
    D = np.full(n, 1.0, np.float32); half = np.arange(n[0])[ax[0] >= -voxel]
    X = ax[0][half]
    cs = 6; cg = np.stack(np.meshgrid(X[::cs], ax[1][::cs], ax[2][::cs], indexing='ij'), -1); cd = m.sdf(cg.reshape(-1, 3)).reshape(cg.shape[:3])
    lim = voxel * cs * 2.2
    from scipy.ndimage import maximum_filter
    near = np.abs(cd) < lim; near = maximum_filter(near, 3)
    big = np.repeat(np.repeat(np.repeat(np.where(cd < 0, -1.0, 1.0), cs, 0), cs, 1), cs, 2)[:len(X), :n[1], :n[2]]
    nb = np.repeat(np.repeat(np.repeat(near, cs, 0), cs, 1), cs, 2)[:len(X), :n[1], :n[2]]
    I = np.argwhere(nb); P = np.stack([X[I[:, 0]], ax[1][I[:, 1]], ax[2][I[:, 2]]], 1)
    big = big.astype(np.float32); big[tuple(I.T)] = np.concatenate([m.sdf(P[i:i + 400000]) for i in range(0, len(P), 400000)])
    # mirror
    H = big
    j = np.round(np.abs(ax[0]) / voxel - X[0] / voxel).astype(int); xs = np.interp
    pos = (np.abs(ax[0]) - X[0]) / voxel; i0 = np.clip(np.floor(pos).astype(int), 0, len(X) - 2); f = (pos - i0)[:, None, None]
    D = H[i0] * (1 - f) + H[i0 + 1] * f
    V, F, _, _ = marching_cubes(D, 0.0, spacing=(voxel,) * 3); V = V + lo
    return V, fix_winding(V, F)

# ---------------------------------------------------------------- separate thin parts (closed meshes)
def tube(path, radii, bone, tag, n=10, flat=1.0, flatdir=None):
    """Swept tube (horns, beaks, toes). path Nx3."""
    P = np.asarray(path, float); R = np.asarray(radii, float); V, F = [], []
    T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
    up = np.array(flatdir if flatdir is not None else [0.0, 1, 0.13]); up = up / np.linalg.norm(up)
    for p, r, t in zip(P, R, T):
        s = np.cross(t, up); s /= np.linalg.norm(s) + 1e-9; u = np.cross(s, t)
        for a in np.linspace(0, 2 * np.pi, n, endpoint=False): V.append(p + r * (np.cos(a) * s + np.sin(a) * u * flat))
    for i in range(len(P) - 1):
        for j in range(n):
            a, b, c, d = i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j; F += [(a, c, b), (a, d, c)]
    V += [P[0], P[-1]]; e = len(P) * n
    for j in range(n): F += [(e, j, (j + 1) % n), (e + 1, (len(P) - 1) * n + (j + 1) % n, (len(P) - 1) * n + j)]
    return np.array(V), np.array(F), bone, tag

def leaf(base, tip, widthdir, width, bone, tag, cup=0.35, thick=0.006, nl=7, nw=4, droop=0.0, shape=None, curl=0.0):
    """Ear / feather: a cupped leaf with thickness. widthdir ~ across the leaf; its normal = along x width."""
    base, tip = np.array(base, float), np.array(tip, float); L = tip - base; ln = np.linalg.norm(L); a = L / ln
    w = np.array(widthdir, float); w -= a * (w @ a); w /= np.linalg.norm(w); nrm = np.cross(a, w)
    shape = shape or (lambda t: np.sin(np.pi * min(1, (0.16 + 0.84 * t))**0.9)**0.8)
    V, F = [], []; 
    for sidx, off in ((0, 0.5), (1, -0.5)):
        for i in range(nl):
            t = i / (nl - 1); hw = width * 0.5 * max(shape(t), 0.03)
            c = base + a * ln * t - nrm * curl * t * t * ln + np.array([0, -droop * t * t * ln, 0])
            for j in range(nw + 1):
                q = 2 * j / nw - 1; edge = 1 - abs(q)**3
                V.append(c + w * hw * q + nrm * (cup * hw * (q * q) + off * thick * (0.3 + 0.7 * edge) * (1 - 0.6 * t)))
    N = nl * (nw + 1); idx = lambda s, i, j: s * N + i * (nw + 1) + j
    for i in range(nl - 1):
        for j in range(nw):
            a0, b0, c0, d0 = idx(0, i, j), idx(0, i, j + 1), idx(0, i + 1, j + 1), idx(0, i + 1, j); F += [(a0, b0, c0), (a0, c0, d0)]
            a1, b1, c1, d1 = [q + N for q in (a0, b0, c0, d0)]; F += [(a1, c1, b1), (a1, d1, c1)]
        for j, fl in ((0, 0), (nw, 1)):
            p, q, r, s_ = idx(0, i, j), idx(0, i + 1, j), idx(1, i + 1, j), idx(1, i, j)
            F += [(p, q, r), (p, r, s_)] if not fl else [(p, r, q), (p, s_, r)]
    for j in range(nw):
        i = nl - 1; F += [(idx(0, i, j), idx(0, i, j + 1), idx(1, i, j + 1)), (idx(0, i, j), idx(1, i, j + 1), idx(1, i, j))]
        i = 0; F += [(idx(0, i, j), idx(1, i, j + 1), idx(0, i, j + 1)), (idx(0, i, j), idx(1, i, j), idx(1, i, j + 1))]
    return np.array(V), np.array(F), bone, tag

def ball(c, r, bone, tag, n=10, sq=(1, 1, 1)):
    V, F = [], []
    for i in range(n // 2 + 1):
        th = np.pi * i / (n // 2)
        for j in range(n): ph = 2 * np.pi * j / n; V.append(np.array(c) + r * np.array([np.cos(th) * sq[0], np.sin(th) * np.cos(ph) * sq[1], np.sin(th) * np.sin(ph) * sq[2]]))
    for i in range(n // 2):
        for j in range(n):
            a, b, c_, d = i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j; F += [(a, c_, b), (a, d, c_)]
    V, F = np.array(V), np.array(F)
    keep = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1) > 1e-12
    return V, F[keep], bone, tag

def mirror(part):
    """(V, F, 'earR', tag) -> its left twin."""
    V, F, b, tag = part; return V * [-1, 1, 1], F[:, ::-1], b[:-1] + "L" if b.endswith("R") else b, tag

def fix_winding(V, F):
    """Closed part: make faces point outwards."""
    vol = np.einsum('ij,ij->i', V[F[:, 0]], np.cross(V[F[:, 1]], V[F[:, 2]])).sum(); return F if vol > 0 else F[:, ::-1]

# ---------------------------------------------------------------- noise
def _hash(I, seed):
    n = (I[..., 0].astype(np.int64) * 374761393 + I[..., 1].astype(np.int64) * 668265263 + I[..., 2].astype(np.int64) * 2147483647 + seed * 1274126177) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff; n = n ^ (n >> 16); return (n & 0xffff) / 65535.0
def noise(P, f, seed=0):
    Q = P * f; I = np.floor(Q).astype(np.int64); u = Q - I; u = u * u * (3 - 2 * u); r = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                r = r + w * _hash(I + np.array([dx, dy, dz]), seed)
    return r
def fbm(P, f, seed=0, o=3):
    r, a, t = 0, 1.0, 0
    for i in range(o): r = r + a * noise(P, f * 2**i, seed + i); t += a; a *= .5
    return r / t
