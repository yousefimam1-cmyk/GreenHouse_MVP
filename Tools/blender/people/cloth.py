"""Garments: volumes around a body (distance field), cut open, simulated with position based cloth so the folds are real, then thinned."""
import copy, ctypes, numpy as np
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt, gaussian_filter
from skimage.measure import marching_cubes
import view
from view import L, fp, ip, tri, vnormals

H = 0.0125


class Sdf:
    """Signed distance grid of a triangle mesh."""
    def __init__(s, v, t, lo=(-1.0, -0.06, -0.55), hi=(1.0, 2.0, 0.65), h=0.0125, extra=()):
        s.h = h; s.o = np.array(lo, np.float32); s.n = np.ceil((np.array(hi) - lo) / h).astype(np.int32) + 1
        P, Nn = [], []; n = vnormals(v, t)
        for a, b in ((0, 0), (.5, .5), (.5, 0), (0, .5), (1 / 3, 1 / 3), (.25, .25), (.5, .25), (.25, .5)):
            P.append(v[t[:, 0]] * (1 - a - b) + v[t[:, 1]] * a + v[t[:, 2]] * b); Nn.append(n[t[:, 0]] * (1 - a - b) + n[t[:, 1]] * a + n[t[:, 2]] * b)
        for a, b in extra: P.append(a); Nn.append(b)
        P = np.concatenate(P); Nn = np.concatenate(Nn); ax = [s.o[i] + np.arange(s.n[i]) * h for i in range(3)]; G = np.stack(np.meshgrid(*ax, indexing='ij'), -1); s.G = G
        # far field: exact distance transform from the surface voxels; near field (4 cm): nearest surface sample
        I = np.clip(np.round((P - s.o) / h).astype(int), 0, s.n - 1); occ = np.ones(s.n, bool); occ[tuple(I.T)] = False; pid = np.zeros(s.n, np.int32); pid[tuple(I.T)] = np.arange(len(P))
        d, ix = distance_transform_edt(occ, sampling=h, return_indices=True); q = pid[tuple(ix)]; sg = ((G - P[q]) * Nn[q]).sum(-1); near = d < .04
        dn, i = cKDTree(P).query(G[near], 1); m = ((G[near] - P[i]) * Nn[i]).sum(-1); d[near] = dn; sg[near] = m; s.g = np.ascontiguousarray(np.where(sg < 0, -d, d), np.float32)

    def soften(s, y, k=1.6):
        """Blur below height y: clothes hang over the body, not into every dent of it."""
        b = gaussian_filter(s.g, k); w = np.clip((y - s.G[..., 1]) / .06, 0, 1); s.g = np.ascontiguousarray(s.g * (1 - w) + (b - .002) * w, np.float32); return s

    def at(s, p):
        f = (p - s.o) / s.h; f = np.clip(f, 0, np.array(s.n) - 1.001); i = f.astype(int); f = f - i; r = 0
        for a in range(8):
            o = np.array([a & 1, a >> 1 & 1, a >> 2]); w = np.where(o, f, 1 - f).prod(1); r = r + w * s.g[tuple((i + o).T)]
        return r


def cone(G, a, b, ra, rb, sq=1.0):
    """Distance to a capped cone / ellipse column between a and b (radius ra..rb); sq squashes z."""
    a, b = np.array(a, float), np.array(b, float); ab = b - a; l2 = ab @ ab; t = np.clip(((G - a) @ ab) / l2, 0, 1); d = G - (a + t[..., None] * ab); d = d * [1, 1, 1 / sq]
    return np.linalg.norm(d, axis=-1) - (ra + (rb - ra) * t)


def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)


def surface(sdf, d):
    v, f, _, _ = marching_cubes(d, 0, spacing=(sdf.h,) * 3); return v + sdf.o, f.astype(np.int32)   # outward for a field that grows outwards


def clean(v, t, keep_big=True):
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    if keep_big and len(t):
        e = np.concatenate([t[:, :2], t[:, 1:]]); _, c = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(v), len(v))), directed=False); cnt = np.bincount(c[t[:, 0]]); t = t[c[t[:, 0]] == cnt.argmax()]
    u, i = np.unique(t, return_inverse=True); return v[u], i.reshape(-1, 3).astype(np.int32), u


def edges(t):
    e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1); op = np.concatenate([t[:, 2], t[:, 0], t[:, 1]]); o = np.lexsort((e[:, 1], e[:, 0])); e = e[o]; op = op[o]
    same = (e[1:] == e[:-1]).all(1); bend = np.stack([op[1:][same], op[:-1][same]], 1); return np.unique(e, axis=0), bend


def boundary(t):
    e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1); u, c = np.unique(e, axis=0, return_counts=True); return u[c == 1]


def relax(v, t, it=5, k=0.5, fixed=None):
    e, _ = edges(t); n = np.bincount(e.ravel(), minlength=len(v))[:, None]
    for _ in range(it):
        a = np.zeros_like(v); np.add.at(a, e[:, 0], v[e[:, 1]]); np.add.at(a, e[:, 1], v[e[:, 0]]); w = v + (a / np.maximum(n, 1) - v) * k
        if fixed is not None: w[fixed] = v[fixed]
        v = w
    return v


def sim(v, t, sdf, pin=None, size=1.0, bend=0.12, steps=120, iters=14, thick=0.008, fric=0.35, grav=9.8, damp=0.985, selfd=0.0, dt=1 / 90, sizev=None):
    e, b = edges(t); im = np.ones(len(v), np.float32)
    if pin is not None: im[pin] = 0
    le = np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1); 
    if sizev is not None: le = le * sizev[e].mean(1)
    lb = np.linalg.norm(v[b[:, 0]] - v[b[:, 1]], axis=1); E = np.concatenate([e, b]).astype(np.int32); rl = np.concatenate([le * size, lb * size]).astype(np.float32); ks = np.concatenate([np.full(len(e), .9), np.full(len(b), bend)]).astype(np.float32)
    rng = np.random.default_rng(1); o = rng.permutation(len(E)); E = E[o].copy(); rl = rl[o].copy(); ks = ks[o].copy(); x = np.ascontiguousarray(v, np.float32).copy(); gn = np.ascontiguousarray(sdf.n, np.int32); go = np.ascontiguousarray(sdf.o, np.float32)
    f = ctypes.c_float; L.cloth(fp(x), fp(im), len(x), ip(E), fp(rl), fp(ks), len(E), fp(sdf.g), ip(gn), fp(go), f(sdf.h), f(thick), f(fric), f(grav), f(damp), steps, iters, f(dt), f(selfd))
    return x.astype(float)


def ao(v, t, n, blockers=(), dirs=72, res=700):
    """Vertex ambient occlusion from many small shadow maps."""
    V = [v] + [b[0] for b in blockers]; T = [t]; o = len(v)
    for b in blockers: T.append(b[1] + o); o += len(b[0])
    A = np.concatenate(V); T = np.concatenate(T); i = np.arange(dirs) + .5; ph = np.arccos(1 - 1.35 * i / dirs); th = np.pi * (1 + 5 ** .5) * i; D = np.stack([np.cos(th) * np.sin(ph), np.cos(ph), np.sin(th) * np.sin(ph)], 1); s = np.zeros(len(v)); w = np.zeros(len(v))
    for d in D:
        r = np.cross(d, [0.01, 1, 0.02]); r /= np.linalg.norm(r); u = np.cross(r, d); a, b = A @ r, A @ u; k = res / (max(np.ptp(a), np.ptp(b)) + .02); sv = np.stack([(a - a.min() + .01) * k, (b - b.min() + .01) * k, -(A @ d), np.ones(len(A))], 1); z, _, _ = view.raster(sv, T, res, res)
        q = v + n * .006 + d * .004; x = np.clip(((q @ r - a.min() + .01) * k).astype(int), 0, res - 1); y = np.clip(((q @ u - b.min() + .01) * k).astype(int), 0, res - 1); c = np.clip(n @ d, 0, 1) + .05; s += c * (z[y * res + x] > -(q @ d) - .004); w += c
    return s / np.maximum(w, 1e-6)


def robe(sdf, j, B, neck, hem=0.03, ease=0.022, skirt=0.20, flare=0.30, sleeve=(0.075, 0.085), wrist=0.03, squash=0.72, neck_r=0.085, steps=130, size=1.02, bend=0.10, vneck=0.0, seed=0, foldk=.009, armk=.03):
    """One long garment. neck = height of the neck opening; flare = hem radius; sleeve radii at shoulder / cuff; wrist = stop this far before the hand."""
    G = sdf.G; d = sdf.g - ease; hy = j[B['Hips']][1]; ch = j[B['UpperChest']]; hipz = j[B['Hips']][2]
    d = smin(d, cone(G, [0, hy + .20, hipz + .015], [0, hem - .12, hipz + .02], skirt, flare, squash), .05)
    for s, sx in (('Left', 1), ('Right', -1)):
        a, b = j[B[s + 'UpperArm']], j[B[s + 'Hand']]; dr = (b - a) / np.linalg.norm(b - a); a2 = a - dr * .02 + [0, -.01, 0]; d = smin(d, cone(G, a2, b + dr * .10, sleeve[0], sleeve[1] + (sleeve[1] - sleeve[0]) * .25, .85), armk)
    v, t = surface(sdf, d.astype(np.float32)); c = v[t].mean(1); keep = c[:, 1] > hem
    # neck opening: a tilted disc around the neck, optionally a dip in front
    nz = j[B['Neck']][2] + .012; rr = np.hypot(c[:, 0], c[:, 2] - nz); dip = np.clip((c[:, 2] - nz) / .07, -1, 1)
    lim = neck - .032 * dip - vneck * np.clip(dip, 0, 1) * np.clip(1 - abs(c[:, 0]) / .045, 0, 1) - np.clip(rr - neck_r, 0, 1) * .0; keep &= ~((rr < neck_r + .035) & (c[:, 1] > lim)); keep &= ~((abs(c[:, 0]) < .3) & (c[:, 1] > neck + .045))
    for s in ('Left', 'Right'):
        a, b = j[B[s + 'LowerArm']], j[B[s + 'Hand']]; dr = (b - a) / np.linalg.norm(b - a); keep &= ~((((c - b) @ dr) > -wrist) & (abs(c[:, 0]) > .3))
    v, t, _ = clean(v, t[keep]); bd = np.zeros(len(v), bool); bd[boundary(t).ravel()] = True; v = relax(v, t, 6, .5); 
    # even out the ragged cut edges
    be = boundary(t)
    for _ in range(12):
        a = np.zeros_like(v); n = np.zeros(len(v)); np.add.at(a, be[:, 0], v[be[:, 1]]); np.add.at(a, be[:, 1], v[be[:, 0]]); np.add.at(n, be.ravel(), 1); m = n > 0; v[m] += (a[m] / n[m][:, None] - v[m]) * .5
    v = even(v, t, 40); rest = v.copy(); r = np.hypot(v[:, 0], v[:, 2] - nz); top = (r < neck_r + .075) & (v[:, 1] > neck - .10); pin = np.nonzero(bd & top)[0]
    # the top line of each sleeve lies on the arm and stays there (it would slide off the thin forearm)
    v = v.copy()
    for s_ in ('Left', 'Right'):
        a, b = j[B[s_ + 'UpperArm']], j[B[s_ + 'Hand']]; dr = (b - a) / np.linalg.norm(b - a); up = np.array([0, 1.0, 0]) - dr * dr[1]; up /= np.linalg.norm(up); q = v - a; al = q @ dr; off = q - np.outer(al, dr); h_ = off @ up; sd = np.linalg.norm(off - np.outer(h_, up), axis=1); L_ = np.linalg.norm(b - a); r_ = np.interp(al / L_, [0, .45, .55, 1], [.060, .046, .044, .034]) + .016; w_ = np.clip((al + .02) / .12, 0, 1) * np.clip((abs(v[:, 0]) - abs(a[0]) + .02) / .06, 0, 1) * (al < L_ + .3); rad = sleeve[0] + (sleeve[1] - sleeve[0]) * np.clip(al / (L_ + .10), 0, 1.3); v -= np.outer(w_ * np.clip(rad - r_, 0, .2), up); pin = np.union1d(pin, np.nonzero((al > .10) & (h_ > 0) & (sd < .010))[0])
    rng = np.random.default_rng(seed); th = np.arctan2(v[:, 0], v[:, 2] - hipz); below = np.clip((hy + .15 - v[:, 1]) / .7, 0, 1); a = sum(np.sin(th * k + rng.uniform(0, 6.28)) * rng.uniform(.4, 1) for k in (5, 8, 11, 14, 19)) * foldk * below; v2 = v.copy(); v2[:, 0] += np.sin(th) * a; v2[:, 2] += np.cos(th) * a
    x = sim(v2, t, sdf, pin=pin, size=size, bend=bend, steps=steps, selfd=0.0); x = level(x, np.array([0, 0, hipz]), hem + .025); x = sleeves(x, t, j, B, wrist); return dict(rest=rest, v=x, t=t, field=np.maximum(d, G[..., 1] - neck - .01).astype(np.float32))


def level(x, c, y, top=.75, bins=36):
    """Even hem: cloth stretched onto the floor is taken up along its length, so nothing lies flat under the feet."""
    th = (np.arctan2(x[:, 0] - c[0], x[:, 2] - c[2]) / (2 * np.pi) % 1) * bins; b = th.astype(int) % bins; low = np.full(bins, np.inf); np.minimum.at(low, b, x[:, 1]); low = np.where(np.isfinite(low) & (low < .4), low, np.median(low))
    for _ in range(3): low = (np.roll(low, 1) + low * 2 + np.roll(low, -1)) / 4
    k = th - .5; i = np.floor(k).astype(int); f = k - i; m = low[i % bins] * (1 - f) + low[(i + 1) % bins] * f; x = x.copy(); x[:, 1] += (y - m) * np.clip((top - x[:, 1]) / np.maximum(top - m, .01), 0, 1); x[:, 1] = np.maximum(x[:, 1], y - .012); return x


def sleeves(x, t, j, B, wrist, bins=20):
    """The cuff ends evenly at the wrist (the drape pulls it up the arm) and the shoulder seam runs smoothly into the sleeve."""
    x = x.copy(); e, _ = edges(t); cnt = np.maximum(np.bincount(e.ravel(), minlength=len(x)), 1)[:, None]
    for s, sx in (('Left', 1), ('Right', -1)):
        a, b = j[B[s + 'UpperArm']], j[B[s + 'Hand']]; L = np.linalg.norm(b - a); dr = (b - a) / L; k = x[:, 0] * sx > abs(a[0]) - .06; al = (x - a) @ dr
        w = (k * np.clip((al + .05) / .07, 0, 1) * np.clip((.34 - al) / .12, 0, 1) * np.clip((x[:, 1] - a[1] + al * -dr[1] + .06) / .05, 0, 1))[:, None]
        for _ in range(26): g = np.zeros_like(x); np.add.at(g, e[:, 0], x[e[:, 1]]); np.add.at(g, e[:, 1], x[e[:, 0]]); x += (g / cnt - x) * .5 * w
        al = (x - a) @ dr; be = np.unique(boundary(t))
        up = np.cross(dr, [0, 0, 1.0]); up /= np.linalg.norm(up); off = x - a - np.outer(al, dr); near = np.clip((.20 - np.linalg.norm(off, axis=1)) / .05, 0, 1); cu = be[k[be] & (al[be] > L * .55) & (near[be] > .5)]; th = (np.arctan2(off @ up, off[:, 2]) / (2 * np.pi) % 1) * bins; q = th.astype(int) % bins; m = np.array([np.median(al[cu][q[cu] == i]) if (q[cu] == i).any() else np.nan for i in range(bins)]); m = np.where(np.isfinite(m), m, np.nanmedian(m))
        for _ in range(3): m = (np.roll(m, 1) + 2 * m + np.roll(m, -1)) / 4
        z = th - .5; i = np.floor(z).astype(int); f = z - i; mm = m[i % bins] * (1 - f) + m[(i + 1) % bins] * f; h = L * .42; want = L - wrist * .3
        x += np.outer(k * near * np.clip((al - h) / np.maximum(mm - h, .02), 0, 1.02) * (want - mm), dr)
    return x


def over(sdf, g, k=.004):
    """Distance field of the body with a garment on it (for the next layer)."""
    o = copy.copy(sdf); o.g = np.ascontiguousarray(np.minimum(sdf.g, g['field'] - k), np.float32); return o


def ray(sdf, o, d, off, far=.30):
    """March from outside towards o: point where the field equals off, for directions d (n,3)."""
    r = np.full(len(d), far)
    for _ in range(40): r = np.maximum(r - (sdf.at(o + d * r[:, None]) - off) * .8, .005)
    return r


def triangle_scarf(sdf, j, B, top, front, width=1.30, depth=.66, agal=None, thick=.007, seed=3, back=0.0):
    """A square cloth folded to a triangle, laid on the head with the long edge over the forehead, then dropped. agal = (centre, normal, radii)."""
    h = .0125; nx = int(width / h); nz = int(depth / h); hz = j[B['Head']][2]; P = []; I = -np.ones((nz + 1, nx + 1), int)
    for b in range(nz + 1):
        for a in range(nx + 1):
            x = (a / nx - .5) * width; q = b / nz
            if abs(x) <= width / 2 * (1 - q) + h * .5: I[b, a] = len(P); P.append((x, q * depth))
    P = np.array(P); t = []
    for b in range(nz):
        for a in range(nx):
            q = [I[b, a], I[b, a + 1], I[b + 1, a + 1], I[b + 1, a]]
            if min(q) >= 0: t += [(q[0], q[1], q[2]), (q[0], q[2], q[3])] if (a + b) % 2 else [(q[0], q[1], q[3]), (q[1], q[2], q[3])]
            elif q[0] >= 0 and q[1] >= 0 and q[3] >= 0: t.append((q[0], q[1], q[3]))
            elif q[0] >= 0 and q[1] >= 0 and q[2] >= 0: t.append((q[0], q[1], q[2]))
    t = np.array(t, np.int32); rng = np.random.default_rng(seed)
    v = np.stack([P[:, 0], np.full(len(P), top + .012) + rng.normal(0, .0008, len(P)), front - P[:, 1]], 1); v[:, 1] -= .10 * np.clip(abs(v[:, 0]) - .10, 0, 9)
    im = np.nonzero(np.hypot(v[:, 0], v[:, 2] - hz - .01) < .035)[0]
    x = sim(v, t, sdf, pin=im, bend=.02, steps=150, iters=16, thick=thick, fric=.55, damp=.97)
    if agal is not None:
        c, n, rr = agal
        for _ in range(3):
            d = (x - c) @ n; g = abs(d) < .012; k = x[g] - c; k = k - np.outer(k @ n, n); l = np.linalg.norm(k, axis=1, keepdims=True); x[g] = c + k / l * np.minimum(l, ray(sdf, c, k / l, thick * .9)[:, None]) + np.outer(d[g], n)
            x = sim(x, t, sdf, pin=np.unique(np.concatenate([im, np.nonzero(g)[0]])), bend=.02, steps=40, iters=16, thick=thick, fric=.5, damp=.96)
    return dict(rest=np.stack([P[:, 0], -P[:, 1], np.zeros(len(P))], 1), v=x, t=t[:, ::-1].copy(), flat=P)


def ring(sdf, c, n, off, r=.007, seg=40, tube=6, turns=2, gap=.0125):
    """Agal: stacked cords round the head, following its real outline."""
    n = np.array(n, float) / np.linalg.norm(n); a = np.cross(n, [0, 0, 1.0]); a /= np.linalg.norm(a); b = np.cross(a, n); V, T, U = [], [], []
    for k in range(turns):
        cc = np.array(c) + n * (k - (turns - 1) / 2) * gap; th = np.arange(seg + 1) / seg * 2 * np.pi; D = np.outer(np.cos(th), a) + np.outer(np.sin(th), b); R = ray(sdf, cc, D, off + r); R = np.minimum(R, np.median(R) * 1.16); s = len(V) and sum(map(len, V)); 
        for i in range(seg + 1):
            ph = np.arange(tube + 1) / tube * 2 * np.pi; V.append(cc + D[i] * R[i] + r * (np.outer(np.cos(ph), D[i]) + np.outer(np.sin(ph), n))); U.append(np.stack([np.full(tube + 1, i / seg * 10 % 1), ph / 6.2832], 1))
        for i in range(seg):
            for q in range(tube): w = s + i * (tube + 1) + q; T += [(w, w + tube + 1, w + 1), (w + 1, w + tube + 1, w + tube + 2)]
    V = np.concatenate(V); T = np.array(T, np.int32); nn = vnormals(V, T); ce = V.mean(0)
    return dict(v=V, t=T, uv=np.concatenate(U))


def turban(sdf, c, n, thick=.045, height=.085, wraps=5, seg=72, rows=26, tail=False):
    """Emma: cloth wound round a cap; the slanted ridges are the wraps."""
    n = np.array(n, float) / np.linalg.norm(n); a = np.cross(n, [0, 0, 1.0]); a /= np.linalg.norm(a); b = np.cross(a, n); th = np.arange(seg + 1) / seg * 2 * np.pi; D = np.outer(np.cos(th), a) + np.outer(np.sin(th), b); V = np.zeros((rows + 1, seg + 1, 3)); U = np.zeros((rows + 1, seg + 1, 2))
    for i in range(rows + 1):
        q = i / rows; ang = (q * 1.18 - .12) * np.pi; hh = (-np.cos(np.clip(ang, 0, np.pi)) * .5) * height; pr = np.sin(np.clip(ang + .10, .02, np.pi - .02)) ** .55
        R = ray(sdf, c + n * hh, D, .004); R = np.minimum(R, np.median(R) * 1.16); R = np.convolve(np.r_[R[-4:-1], R, R[1:4]], np.ones(7) / 7, 'valid'); s = np.sin(th * 2 + .6) * .22 + np.sin(th + 2.0) * .20; ph = (q * wraps + s) ; ridge = abs(np.sin(np.pi * ph)) ** .6; cross = np.sin(th * 3 - q * 9) * .06
        rr = R + thick * pr * (.72 + .30 * ridge + cross)
        V[i] = c + n * hh + D * rr[:, None]; U[i] = np.stack([th / 6.2832, np.full(seg + 1, q)], 1)
    V[:, -1] = V[:, 0]; idx = np.arange((rows + 1) * (seg + 1)).reshape(rows + 1, seg + 1); A, Bb, C, E = idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel(); T = np.concatenate([np.stack([A, Bb, C], 1), np.stack([A, C, E], 1)])
    return dict(v=V.reshape(-1, 3), t=T.astype(np.int32), uv=U.reshape(-1, 2))


def cap(sdf, plane_c, plane_n, off=.006, puff=0.0, relaxn=3):
    n = np.array(plane_n, float) / np.linalg.norm(plane_n); d = sdf.g - off; v, t = surface(sdf, d.astype(np.float32)); c = v[t].mean(1); v, t, _ = clean(v, t[(c - plane_c) @ n > 0])
    if puff: h = np.clip((v - plane_c) @ n / .07, 0, 1); v = v + vnormals(v, t) * (puff * h)[:, None]
    be = boundary(t); v = relax(v, t, relaxn, .5)
    e = np.unique(be); k = (v[e] - plane_c) @ n; v[e] -= np.outer(k, n); return dict(v=v, t=t, rest=v.copy())


def veil(sdf, j, B, top, chin, face, length=.30, size=1.01, spread=.17, bunback=.02, steps=130, bend=.03, off=.010, seed=5, width=1.0):
    """Hijab / tarha: snug round the face, over neck and shoulders, falling length below the neck. face = (centre, half width, half height)."""
    G = sdf.G; hd, nk = j[B['Head']], j[B['Neck']]; sh = j[B['LeftUpperArm']]; g = sdf.g - off
    d = np.where(G[..., 1] > nk[1] - .02, g, 9); d = smin(d, cone(G, [0, chin - .01, hd[2] + .005], [0, nk[1] - .06, nk[2] + .015], .068, .105, 1.0), .035)
    bk = cone(G, [0, hd[1] + .06, hd[2] - .055], [0, nk[1], nk[2] - .055], .075 + bunback, .07, 1.0); d = smin(d, bk, .04)
    # cape: follows shoulders and chest
    cp = np.maximum(sdf.g - off - .012, np.maximum(G[..., 1] - (nk[1] + .015), (nk[1] - length) - G[..., 1])); el = lambda P, k: np.hypot(P[..., 0] / (abs(sh[0]) + k + .06 * width), (nk[1] + .02 - P[..., 1]) / length); cp = np.maximum(cp, (el(G, .06) - 1) * .1); d = smin(d, cp, .035)
    v, t = surface(sdf, d.astype(np.float32)); c = v[t].mean(1); fc, fw, fh = face; e = ((c[:, 0]) / fw) ** 2 + ((c[:, 1] - fc[1]) / np.where(c[:, 1] > fc[1], fh * .92, fh)) ** 2; keep = ~((e < 1) & (c[:, 2] > fc[2]))
    keep &= (c[:, 1] > nk[1]) | (el(c, .02) < .97); keep &= sdf.at(c) > off * .45; v, t, _ = clean(v, t[keep]); v = relax(v, t, 8, .5); be = boundary(t)
    for _ in range(25):
        a = np.zeros_like(v); n = np.zeros(len(v)); np.add.at(a, be[:, 0], v[be[:, 1]]); np.add.at(a, be[:, 1], v[be[:, 0]]); np.add.at(n, be.ravel(), 1); m = n > 0; v[m] += (a[m] / n[m][:, None] - v[m]) * .5
    bd = np.unique(be); pin = bd[(v[bd, 1] > chin - .03)]; rng = np.random.default_rng(seed); w = np.clip((chin + .0 - v[:, 1]) / .12, 0, 1); w = w * np.clip((abs(v[:, 0]) - .02) / .06, .15, 1); f = np.sin(v[:, 1] * 95 + v[:, 0] * 40 + rng.uniform(0, 6)) * .0035 + np.sin(v[:, 1] * 60 - v[:, 0] * 55) * .003; v2 = v + vnormals(v, t) * (f * w)[:, None]
    x = sim(v2, t, sdf, pin=pin, size=size, bend=bend, steps=steps, iters=14, thick=.006, fric=.5); y = relax(x, t, 5, .5, None); k = np.clip(1 - np.hypot(x[:, 0] / .07, (x[:, 1] - (chin - .055)) / .055), 0, 1)[:, None] * 1.6; k = np.clip(k, 0, 1) * (x[:, 2:] > nk[2]); x = x * (1 - k) + y * k; x[bd] = even(x, t, 15)[bd]; return dict(rest=v, v=x, t=t)


def even(v, t, it=40):
    """Straighten ragged cut edges (moves only border vertices along their border)."""
    be = boundary(t); v = v.copy()
    for _ in range(it):
        a = np.zeros_like(v); n = np.zeros(len(v)); np.add.at(a, be[:, 0], v[be[:, 1]]); np.add.at(a, be[:, 1], v[be[:, 0]]); np.add.at(n, be.ravel(), 1); m = n == 2; v[m] += (a[m] / n[m][:, None] - v[m]) * .5
    return v
