"""body.py - makes Assets/People/Resources/People/*.bytes: python3 body.py man casual woman staff"""
import sys
from human import *
from PIL import Image
OUT = os.environ.get('OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Resources/People/')); up = np.array([0, 1., 0])
pic = lambda p, mode='RGB': np.asarray(Image.open(p).convert(mode), F) / 255
to8 = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255).round().astype(np.uint8))
def jpg(name, a, q=86): to8(a).save(OUT + name + '.bytes', 'JPEG', quality=q, subsampling=0 if name.endswith('_n') else 2)
def png(name, a): to8(a).save(OUT + name + '.bytes', 'PNG', optimize=True)
def nmap(h, k):
    """height picture -> normal picture"""
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; gy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * k; return unit(np.stack([-gx, -gy, np.ones_like(h)], -1)) * .5 + .5
def finer(v, t, k=1):
    for _ in range(k): e = edges(t); I = {}; m = sp.csr_matrix((np.arange(len(e)) + len(v), (e[:, 0], e[:, 1])), (len(v),) * 2); a, b, c = t.T; g = lambda i, j: np.asarray(m[np.minimum(i, j), np.maximum(i, j)]).ravel(); ab, bc, ca = g(a, b), g(b, c), g(c, a); v = np.concatenate([v, v[e].mean(1)]); t = np.concatenate([np.stack(q, 1) for q in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))])
    return v, t
def dense(v, t, k=1): v, t = finer(v, t, k); return v, vnorm(v, t)
def outer(H, v, n):
    """skin points without the inside of mouth, nose and eye sockets"""
    c = np.array([0, H.j['eyeR'][1] + .01, H.j['eyeR'][2] - .085]); q = v - c; i = np.where((v[:, 1] > H.j['neck'][1] + .02))[0]; r = np.linalg.norm(q[i], axis=1); d = q[i] / r[:, None]; nb = cKDTree(d).query(d, 40)[1]; bad = np.zeros(len(v), bool); bad[i] = (r < .84 * r[nb].max(1)) | ((n[i] * d).sum(1) < -.3); return v[~bad], n[~bad]
# ---------- garments ----------
def profile(H, cover=.012):
    """half widths of the trunk by height, arms left out: y, rx, rz, cz"""
    a = [BI[b + s] for s in 'RL' for b in ('uarm', 'farm', 'hand', 'fing', 'tip', 'thumb')]; i = H.body[BW[H.body][:, a].sum(1) < .35]; p = H.v[i]; T = []
    for y in np.arange(.06, H.j['neck'][1] + .03, .02): q = p[np.abs(p[:, 1] - y) < max(.016, np.sort(np.abs(p[:, 1] - y))[24])]; T.append((y, np.abs(q[:, 0]).max() + cover, np.ptp(q[:, 2]) / 2 + cover, (q[:, 2].max() + q[:, 2].min()) / 2))
    return np.array(T)
def robe(H, hem, flare, ease, sleeve, cuff=.012, h=.0115, straight=0, fold=.0035):
    """hanging garment: closed shape -> surface -> open at hem, cuffs and neck"""
    T = profile(H); ych = H.j['chest'][1] + .06; neck = H.j['neck'][1]; T = T[(T[:, 0] >= hem) & (T[:, 0] < neck)]; c = np.interp(ych, T[:, 0], T[:, 1]); cz = np.interp(ych, T[:, 0], T[:, 2]); rows = []
    for y, rx, rz, z in T: d = max(0, ych - y); k = sm(0, .25, d); o = d > 0; rows.append((y, max(rx, c * .93 * o) + ease * k + flare * d, max(rz, cz * .93 * o) + ease * k + flare * .8 * d, z * (1 - .7 * sm(.3, .8, d))))
    if straight:
        R_ = np.array(rows)[::-1]; i = R_[:, 0] < ych + .02; R_[i, 1] = np.maximum(np.maximum.accumulate(R_[i, 1]), c * .98) + straight * sm(0, .5, ych - R_[i, 0]); R_[i, 2] = np.maximum.accumulate(R_[i, 2]) + straight * sm(0, .5, ych - R_[i, 0]); R_[i, 3] = ni.gaussian_filter1d(R_[i, 3], 4); i2 = R_[:, 0] < ych; hipw = R_[R_[:, 0] > H.j['hips'][1] - .25]; R_[i2, 1] = np.maximum(R_[i2, 1], (hipw[:, 1].max() - .006) * sm(-.02, .10, ych - R_[i2, 0]) + c * (1 - sm(-.02, .10, ych - R_[i2, 0]))); R_[i2, 2] = np.maximum(R_[i2, 2], hipw[:, 2].max() * .97 * sm(0, .15, ych - R_[i2, 0])); rows = [tuple(x) for x in R_]
    parts = [loft(rows)]; L = {}
    for s in 'RL': a, b, e = H.j['uarm' + s], H.j['farm' + s], H.j['hand' + s]; d = unit(e - b); e = e + d * cuff; L[s] = (b, e, d); parts.append(chain([a + (b - a) * .02 + up * .002, a + (b - a) * .4, b, e], sleeve, .02))
    f = U(*parts, k=.022); v, t = surf(f, (-.62, hem - .03, -.36), (.62, neck + .03, .36), h); v = relax(v, t, f, 10); n = vnorm(v, t); drop = (n[:, 1] < -.6) & (v[:, 1] < hem + .012)
    for s in 'RL': b, e, d = L[s]; drop |= ((v - e) @ d > sleeve[3] * .25) & (np.linalg.norm(v - e, axis=1) < .11)
    drop |= (np.hypot(v[:, 0], v[:, 2] - H.j['neck'][2] - .004) < .070) & (v[:, 1] > neck - .035); v, t = keep(v, t, ~drop); v, i = rim(v, t, 15); i = i[v[i, 1] < hem + .03]; v[i, 1] = hem; th = np.arctan2(v[:, 0], v[:, 2]); k = fold * sm(ych, hem, v[:, 1]) * (np.cos(11 * th + 1.5 * np.sin(2 * th + 1)) + .6 * np.cos(17 * th + 2)) * (np.abs(v[:, 0]) < .33); v = v + (vnorm(v, t) * (1, 0, 1)) * k[:, None]; return v.astype(F), t
def smooth(v, t, k=2, f=.4):
    L = adj(t, len(v))
    for _ in range(k): v = v + f * (L @ v - v); v = v - f * 1.02 * (L @ v - v)
    return v.astype(F)
def hang(v, slack=.012):
    def hook(p, s): p[:, 1] = np.clip(p[:, 1], v[:, 1] - slack, v[:, 1] + .02); return p
    return hook
def near_w(H, P, soft=.03):
    """skin weights for cloth from the body below it"""
    d, j = cKDTree(H.v[H.body]).query(P, 12); w = 1 / (d + soft)**2; W = (BW[H.body][j] * w[..., None]).sum(1)
    for a, L in [('head', ['jaw', 'eyeR', 'eyeL', 'lidR', 'lidL'])] + [('hand' + s, ['fing' + s, 'tip' + s, 'thumb' + s]) for s in 'RL']: i = [BI[b] for b in L]; W[:, BI[a]] += W[:, i].sum(1); W[:, i] = 0
    return W / W.sum(1)[:, None]
def robe_w(H, P):
    """a robe swings between the legs softly"""
    W = near_w(H, P, .05); y = P[:, 1]; hip = H.j['hips'][1]; arms = W[:, [BI[b + s] for s in 'RL' for b in ('uarm', 'farm', 'hand')]].sum(1); k = sm(hip - .02, hip - .22, y) * (arms < .5); a = sm(-.11, .11, P[:, 0]); kn = H.j['shinR'][1]; s_ = sm(kn + .09, kn - .09, y); X = np.zeros_like(W)
    for s, q in (('R', a), ('L', 1 - a)): X[:, BI['thigh' + s]] = q * (1 - s_); X[:, BI['shin' + s]] = q * s_
    return W * (1 - k)[:, None] + X * k[:, None]
def occl(P, N, solid, steps=((.015, .5), (.04, .45), (.09, .4))):
    o = np.zeros(len(P))
    for h, w in steps: o += w * np.clip(1 - solid((P + N * h).astype(F)) / h, 0, 1)
    return np.clip(1 - o * .7, .25, 1)
def around(r, P, C): tc = r(C); return tc + (r(P) - tc + np.pi) % (2 * np.pi) - np.pi
def robe_charts(H):
    def charts(c, n):
        out = []; used = np.zeros(len(c), bool)
        for s, u0 in (('R', .715), ('L', .905)):
            a, e = H.j['uarm' + s], H.j['hand' + s]; sg = 1 if s == 'R' else -1; d = unit(e - a); x = unit(np.cross(d, (0, 0, 1))); z = np.cross(d, x); m = (c[:, 0] * sg > a[0] * sg + .012) & ((c - a) @ d > .03); used |= m
            out.append((m, lambda P, C, a=a, d=d, x=x, z=z, u0=u0: np.stack([u0 + around(lambda q: np.arctan2((q - a) @ x, (q - a) @ z), P, C) / (2 * np.pi) * .165, .97 - ((P - a) @ d) * 1.45], 1)))
        def body(P, C): rho = np.hypot(P[:, 0], P[:, 2]); y = P[:, 1] - .55 * rho * sm(H.j['chest'][1] + .08, H.j['uarmR'][1], P[:, 1]); return np.stack([.305 + around(lambda q: np.arctan2(q[:, 0], q[:, 2] + .01), P, C) / (2 * np.pi) * .57, .02 + y * .64], 1)
        out.append((~used, body)); return out
    return charts
def warped(v, t, n, crown=None):
    """decimate, but spend more triangles above `crown` = (height, centre)"""
    if crown is None: return simp(v, t, n, 5)
    y, c = crown; k = lambda p: 1 + 1.5 * sm(y - .05, y + .05, p[:, 1:2]); a, b = simp(c + (v - c) * k(v), t, n, 5); p = a.copy()
    for _ in range(60): p = .5 * p + .5 * (c + (a - c) / k(p))
    return p.astype(F), b
def garment(name, v, t, n_near, n_far, charts, W, size=1024, crown=None, solid=None, detail=None, tone=None, both=None, lit=.6):
    """simulated cloth -> low mesh + baked maps + far mesh. both(P) -> where the inside can be seen"""
    hn = vnorm(v, t); O = []; kd = cKDTree(v)
    for lod, n in enumerate((n_near, n_far)):
        a, b = warped(v, t, n, crown); i, uv, t2 = unwrap(a, b, charts, size); P = a[i]; N = hn[kd.query(P)[1]]; T = tangents(P, N, uv, t2); m = dict(P=P, N=N, T=T, uv=uv, t=t2, W=W(P))
        if lod == 0:
            def colour(p, q): k = occl(p, q, solid) if solid else np.ones(len(p)); return np.tile(((1 - (1 - k) * lit) * (tone(p) if tone else 1))[:, None], (1, 3))
            C, M = bake(P, N, T, uv, t2, size, v, hn, colour, detail); jpg(name + '_c', C); jpg(name + '_n', M, 90); tx = dict(col=C, nrm=M)
            if both is not None:
                k = both(P)[t2].all(1); u, inv = np.unique(t2[k], return_inverse=True); e = dict(P=P[u] - N[u] * .0012, N=-N[u], T=T[u] * (1, 1, 1, -1), uv=uv[u], t=inv.reshape(-1, 3)[:, ::-1] + len(P), W=m['W'][u]); m = {x: np.concatenate([m[x], e[x]]) for x in m}
        O.append(m)
    return O, tx
def scarf_fold(H, solid, half=.80, a=.112, h=.0100, steps=300):
    """ghutra: a square cloth folded to a triangle, laid on the head with the fold over the brow, held by the cord"""
    g = np.array([(x, -z) for z in np.arange(0, half, h) for x in np.arange(-half, half + 1e-6, h) if abs(x) <= half - z * .98]); I = {(round(x / h), round(z / h)): i for i, (x, z) in enumerate(g)}; t = []
    for (x, z), i in I.items():
        b, c, d = I.get((x + 1, z)), I.get((x, z - 1)), I.get((x + 1, z - 1))
        if b is not None and c is not None:
            t.append((i, b, c))
            if d is not None: t.append((b, d, c))
    u, t = np.unique(np.array(t), return_inverse=True); t = t.reshape(-1, 3); g = rim(np.pad(g[u], ((0, 0), (0, 1))), t, 6)[0][:, :2]; c = np.array([0, H.top + .01, H.j['eyeR'][2] - .085]); flat = np.stack([g[:, 0], np.zeros(len(g)), g[:, 1] + a], 1); r = np.hypot(flat[:, 0], flat[:, 2]); k = .135
    ang = np.minimum(r / k, 1.25); far = np.maximum(r - 1.25 * k, 0); x = c + flat / np.maximum(r, 1e-6)[:, None] * (k * np.sin(ang) + far * .55)[:, None] - up * (k * (1 - np.cos(ang)) + far * .835)[:, None]   # starts as a smooth bell
    n = np.cross(x[t[:, 1]] - x[t[:, 0]], x[t[:, 2]] - x[t[:, 0]]); t = t if n[:, 1].sum() > 0 else t[:, ::-1]; hold = np.array([0, H.top - .050, H.j['eyeR'][2] - .088])
    mi = cKDTree(flat).query(flat * (-1, 1, 1))[1]
    def hook(p, s):
        if s < steps - 50: q = p[mi] * (-1, 1, 1); p = (p + q) / 2
        w = np.clip(np.abs(p[:, 0]) - .085 - .05 * (p[:, 2] < 0), 0, .2) * sm(H.top - .12, H.top - .25, p[:, 1]) * (s < 220); p[:, 0] -= np.sign(p[:, 0]) * w * .05
        if s > 60: b = (np.abs(p[:, 1] - hold[1] - (p[:, 2] - hold[2]) * .12) < .008) & (r < .2); d, n, _ = solid.q(p[b]); p[b] -= n * np.clip(d - .004, 0, .004)[:, None]
        return p
    p = cloth(x, t, solid, rest=flat, steps=steps, it=14, gap=.0065, bend=.10, selfgap=.006, fric=.15, hook=hook, damp=.94, pin=np.where((r < .055) | ((g[:, 1] > -.006) & (np.abs(g[:, 0]) < .045)), 1., 0.), pin_in=1, g=6); L = adj(t, len(p)); k = sm(.150, .115, r)[:, None] * (flat[:, 2:] < a - .012)
    for _ in range(60): p = p + .5 * k * (L @ p - p); d, n, _ = solid.q(p); p = p + n * np.clip(.0065 - d, 0, None)[:, None]
    return p.astype(F), t, r
def drape_w(H):
    def f(P): W = np.zeros((len(P), len(BONES))); y = P[:, 1]; hd, nk = H.j['head'][1] - .01, H.j['neck'][1]; a = sm(nk + .01, hd + .01, y); b = sm(nk - .07, nk + .03, y) * (1 - a); W[:, BI['head']] = a; W[:, BI['neck']] = b; W[:, BI['chest']] = 1 - a - b; return W
    return f
def scarf_charts(H):
    zc = H.j['eyeR'][2] - .085
    def fn(P, C): rho = np.hypot(P[:, 0], P[:, 2] - zc); v = H.top - P[:, 1] + np.minimum(rho, .1) + .5 * np.maximum(rho - .13, 0); return np.stack([.5 + around(lambda q: np.arctan2(q[:, 0], -(q[:, 2] - zc)), P, C) / (2 * np.pi) * .96, .99 - v * 1.15], 1)
    return lambda c, n: [(np.ones(len(c), bool), fn)]
# ---------- pieces ----------
def merge(pieces):
    """[(sub, mesh)] -> one mesh with submeshes"""
    subs = list(dict.fromkeys(s for s, _ in pieces)); o = 0; A = {k: [] for k in 'P N T uv W'.split()}; tr = {s: [] for s in subs}
    for s, m in pieces:
        for k in A: A[k].append(m[k])
        tr[s].append(m['t'] + o); o += len(m['P'])
    r = {k: np.concatenate(v).astype(np.float64) for k, v in A.items()}; W = r.pop('W'); j = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, j, 1); w = np.round(w / w.sum(1)[:, None] * 255).astype(int); w[:, 0] += 255 - w.sum(1); r['uv'] = np.clip(r['uv'], 0, 1); return {s: np.concatenate(tr[s]) for s in subs}, dict(r, J=j, W=w)
def card(H, path): P, W, vt, f, ft = H.fit(path); m = corners(P, W, vt, f, ft); m['T'] = tangents(m['P'], m['N'], m['uv'], m['t']); return m
def part(m, k): u, i = np.unique(m['t'][k], return_inverse=True); return {a: (i.reshape(-1, 3).astype(np.int32) if a == 't' else v[u]) for a, v in m.items()}
def coarse(m, n):
    """far level of a piece with uv: each uv island alone"""
    from scipy.sparse.csgraph import connected_components as cc
    e = edges(m['t']); k, lab = cc(sp.csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(m['P']),) * 2), directed=False); r = {a: [] for a in m}; o = 0
    for c in range(k):
        s = lab[m['t'][:, 0]] == c; want = int(round(n * s.sum() / len(s)))
        if want < 4: continue
        q = part(m, s); v, t = simp(q['P'], q['t'], want, 6)
        if not len(t): continue
        j = cKDTree(q['P']).query(v)[1]
        for a in r: r[a].append(v if a == 'P' else t + o if a == 't' else q[a][j])
        o += len(v)
    return {a: np.concatenate(v) for a, v in r.items()}
def eyes(H):
    m = card(H, SYS + 'eyes/high-poly/high-poly.mhclo'); uv = m['uv'][m['t']].mean(1); return part(m, ~((uv[:, 0] > .86) & (uv[:, 1] < .135)))
def collar(H, n=900, gap=.0):
    """stand-up band round the neck, closed in front"""
    y, z = H.j['neck'][1], H.j['neck'][2]; f = loft([(y - .05, .100, .085, z + .002), (y - .03, .083, .076, z + .006), (y - .005, .070, .067, z + .009), (y + .02, .0655, .064, z + .017), (y + .06, .065, .064, z + .026)]); g = lambda P: np.maximum(np.abs(f(P)) - .0019, np.maximum(y - .040 - P[:, 1], P[:, 1] - y - .026 + .16 * (P[:, 2] - z)))
    return solid_piece(g, (-.12, y - .05, -.12), (.12, y + .05, .14), .0024, n, 'neck')
def ease(v, horizontal=.045, along=.0):
    return lambda p, d: 1 + along + (horizontal - along) * (1 - d[:, 1]**2)
def solid_piece(f, lo, hi, h, n, bone):
    v, t = surf(f, lo, hi, h); v, t = simp(v, t, n, 4); N = unit(grad(f, v)); W = np.zeros((len(v), len(BONES))); W[:, BI[bone]] = 1; return dict(P=v, N=N, T=np.concatenate([unit(np.cross(N, (.1, .9, .3))), np.ones((len(v), 1))], 1), uv=np.full((len(v), 2), .5, F), t=t, W=W)

# ---------- skin ----------
ALL = BG == 'body'
def skin_mesh(H, want):
    """want(centre, weights) -> triangles that stay visible"""
    f, ft = BF[ALL], BFT[ALL]; m = want(H.v[f].mean(1), BW[f].mean(1)); nn = vnorm(H.v, f); M = corners(H.v, BW, BT, f[m], ft[m], nn); M['T'] = tangents(M['P'], M['N'], M['uv'], M['t']); return M
def texmap(m, size): I, A, _ = raster(np.stack([m['uv'][:, 0] * size, (1 - m['uv'][:, 1]) * size], 1), None, m['t'], size, size); yx = np.argwhere(I >= 0); ix = tuple(yx.T); tr = m['t'][I[ix]]; a = A[ix]; b = np.stack([1 - a.sum(1), a[:, 0], a[:, 1]], 1)[..., None]; return I >= 0, ix, (m['P'][tr] * b).sum(1).astype(F)
def beard_reg(H, P):
    """>0 where a beard grows, metres from its edge"""
    a, e, z = np.abs(P[:, 0]), P[:, 1] - H.j['eyeR'][1], P[:, 2] - H.j['eyeR'][2]; top = np.interp(a, [0, .020, .027, .036, .050, .058, .064, .072], [-.0550, -.0590, -.0730, -.0800, -.0700, -.0480, -.0200, .004]); lip = np.hypot(a / 2.7, e + .0785) - .0098
    return np.minimum.reduce([top - e, e + .130 - .35 * np.maximum(0, .005 - z), lip * 1.3, z + .076 - 3 * np.maximum(0, a - .0705)]) + .0018 * n3(P, .007)
def skin_tex(name, H, m, src, nrm=None, tint=(1, 1, 1), stubble=0, size=2048, extra=None):
    """the CC0 skin picture, only where skin shows; the rest is a plain tone"""
    C = pic(src); C = C if C.shape[0] == size else np.asarray(to8(C).resize((size, size)), F) / 255; mask, ix, P = texmap(m, size); c = C[ix]; g = c.mean(1, keepdims=True); c = (g + (c - g) * .92) * V(*tint)
    if stubble:
        st = noise((size, size), .5, .5, 9)[ix]; k = sm(-.004, .012, beard_reg(H, P)) * (.45 + .55 * sm(.35, .75, st)) * stubble; c = c * (1 - k[:, None]) + V(.13, .11, .10) * k[:, None]
    if extra: k = (sm(-.004, .010, hair_reg(H, P)) * (.72 + .28 * noise((size, size), .5, .9, 12)[ix]))[:, None] * .93; c = c * (1 - k) + V(.085, .066, .055) * k
    O = np.zeros_like(C); O[:] = c.mean(0); O[ix] = c; far = ni.distance_transform_edt(~mask, return_distances=True, return_indices=True); near = far[0] < 14; O[near] = O[tuple(far[1][:, near])]; h = ni.gaussian_filter(pic(src).mean(2), .6) - ni.gaussian_filter(pic(src).mean(2), 5)
    N = nmap(h, 1.6); 
    if nrm: a = pic(nrm) * 2 - 1; b = N * 2 - 1; N = unit(np.stack([a[..., 0] * .25 + b[..., 0], a[..., 1] * .25 + b[..., 1], np.maximum(a[..., 2], .3)], -1)) * .5 + .5
    N[~near & ~mask] = (.5, .5, 1); jpg(name + '_c', O, 88); jpg(name + '_n', np.asarray(to8(N).resize((1024, 1024), Image.LANCZOS), F) / 255, 88); return dict(col=O, nrm=N)
def hair_reg(H, P):
    """>0 where head hair grows"""
    a, e, z = np.abs(P[:, 0]), P[:, 1] - H.j['eyeR'][1], P[:, 2] - H.j['eyeR'][2]; low = np.interp(z, [-.20, -.14, -.122, -.112, -.084, -.074, -.066, -.056, -.046, -.030, -.012, .004], [-.070, -.066, -.045, .006, .014, .012, -.020, -.012, .022, .050, .066, .071])
    return e - low - np.where((z > -.122) & (z < -.07) & (e < .036), np.maximum(a - .0775, 0) * 6, 0) + .0045 * n3(P, .013) + .0015 * n3(P, .004)
def fur(name, H, m, reg, depth, layers=4, w=1024, h=1024, seed=4, tris=1150, count=15000, length=.007, span=3.7, lean=None):
    """short hair: thin see-through shells with single hairs drawn on them, sparser to the outside and to the edge. Own round projection"""
    from PIL import ImageDraw
    E = H.j['eyeR']; c = np.array([0, E[1] + .03, E[2] - .078]); r0 = reg(H, m['P']); q = m['P'] - c; outw = (m['N'] * unit(q * (1, .6, 1))).sum(1) > -.2; clean = cKDTree(H.skin[0]).query(m['P'])[0] < 1e-5; q = part(m, ((r0 > -.006) & outw & clean)[m['t']].all(1)); _, i, j = np.unique(np.round(q['P'] * 1e5), axis=0, return_index=True, return_inverse=True); v, t = weld(q['P'][i], j.ravel()[q['t']]); kd = cKDTree(q['P'])
    v, t = finer(v, t); v = smooth(v, t, 3); v, t = simp(v, t, tris, 3); i = kd.query(v)[1]; W = q['W'][i]; N = vnorm(v, t); N = unit(N + q['N'][i])
    def proj(P): p = P - c; rho = np.hypot(p[:, 0], p[:, 2]); y = np.where(p[:, 1] > 0, .10 * np.arctan2(p[:, 1], rho), p[:, 1]); return np.stack([np.arctan2(p[:, 0], p[:, 2]), y], 1)
    g = proj(v); y0, y1 = g[:, 1].min() - .002, g[:, 1].max() + .002; C = v[t].mean(1); gc = proj(C)[:, 0]; back = span > 6; tu = g[t][:, :, 0]
    if back:                                                                       # all round: the seam is at the nape
        tu = gc[:, None] + (tu - gc[:, None] + np.pi) % (2 * np.pi) - np.pi; uv3 = np.stack([tu, g[t][:, :, 1]], -1); key, fi, t2 = np.unique(np.concatenate([t.reshape(-1, 1), np.round(uv3.reshape(-1, 2) * 1e4)], 1), axis=0, return_index=True, return_inverse=True); vi = t.ravel()[fi]; g = uv3.reshape(-1, 2)[fi]; v, N, W, t = v[vi], N[vi], W[vi], t2.reshape(-1, 3).astype(np.int32)
    uv = np.stack([.5 + g[:, 0] / span, (g[:, 1] - y0) / (y1 - y0)], 1).astype(F); I, A_, _ = raster(np.stack([uv[:, 0] * w, (1 - uv[:, 1]) * h], 1), None, t, w, h); ix = tuple(np.argwhere(I >= 0).T); a = A_[ix]; r = np.full((h, w), -.01, F); r[ix] = reg(H, (v[t[I[ix]]] * np.stack([1 - a.sum(1), a[:, 0], a[:, 1]], 1)[..., None]).sum(1).astype(F)); r = r[tuple(ni.distance_transform_edt(I < 0, return_distances=False, return_indices=True))]
    A = np.zeros((2 * h, 2 * w, 2), F); out = []; base = reg(H, v); T = tangents(v, N, uv, t); rg = np.random.default_rng(seed); px = np.array([w / (span * .085), h / (y1 - y0)]); S = 2
    for i in range(layers):
        im = Image.new('LA', (w * S, h * S), (70, 0)); dr = ImageDraw.Draw(im); n = int(count * (1.15 - .20 * i)); X = rg.uniform(0, w, n); Y = rg.uniform(0, h, n); k = r[Y.astype(int), X.astype(int)]; ok = rg.uniform(0, 1, n) < sm(-.002, .011 + .002 * i, k) ** 1.3; an = (lean((X / w - .5) * span, y1 - Y / h * (y1 - y0)) if lean else 0) + rg.normal(0, .22, n); L = length * rg.uniform(.6, 1.15, n) * (.45 + .55 * sm(0, .014, k)); tone = np.clip(rg.normal(118 + 16 * i, 30, n), 40, 235); al = rg.uniform(95, 200, n); bend = rg.normal(0, .25, n)
        for x, y, a_, l, to, o, be in zip(X[ok], Y[ok], an[ok], L[ok], tone[ok], al[ok], bend[ok]):
            p = [(S * (x + px[0] * l * f * np.sin(a_ + be * f)), S * (y + px[1] * l * f * np.cos(a_ + be * f))) for f in (0, .35, .7, 1)]
            for s_ in range(3): dr.line(p[s_:s_ + 2], fill=(int(to), int(o * (1, .85, .5)[s_])), width=2 if s_ < 2 else 1)
        a = np.asarray(im, F) / 255; al_ = a[..., 1]; pre = a[..., 0] * al_; box = lambda q: q.reshape(h, S, w, S).mean((1, 3)); al2 = box(al_); g_ = box(pre) / np.maximum(al2, 1e-3); g_ = np.where(al2 > .02, g_, .42); al2 = np.clip(al2 * 1.25, 0, 1)
        if i == 0: al2 = np.maximum(al2, .5 * sm(.001, .016, r))
        y, x = divmod(i, 2); A[y * h:(y + 1) * h, x * w:(x + 1) * w] = np.stack([np.round(g_ * 40) / 40, np.round(al2 * 24) / 24], -1); d = (depth(v) if callable(depth) else depth) * sm(-.003, .014, base) * (.35 + .65 * i / (layers - 1))
        out.append(dict(P=(v + N * np.asarray(d)[..., None]).astype(F), N=N.astype(F), T=T, W=W, t=t, uv=((uv * .994 + .003) * .5 + np.array([.5 * x, .5 * (1 - y)])).astype(F)))
    to8(A).convert('RGBA').save(OUT + name + '_c.bytes', 'PNG', optimize=True); return out, dict(col=np.repeat(A[..., :1], 3, 2), alpha=A[..., 1])
def sandals(H, body):
    v = H.v[H.body]; b = v[v[:, 1] < .028]; kd = cKDTree(b[:, [0, 2]]); ft = v[v[:, 1] < .12]; z1 = ft[:, 2].max(); ank = H.j['footR'][2]
    def sole(P): d = kd.query(P[:, [0, 2]], 3)[0].mean(1) - .0135; return np.maximum(d, np.maximum(-.020 - P[:, 1], P[:, 1] - .0015)).astype(F)
    bd = lambda P: (lambda q: np.where(q[2] > .015, q[2], q[0]))(body.q(P))
    def strap(z, w, tilt): return lambda P: np.maximum(np.abs(bd(P) - .0035) - .0016, np.maximum(np.abs(P[:, 2] - z + tilt * P[:, 1]) - w, np.maximum(P[:, 1] - .085, -P[:, 1]))).astype(F)
    O = [solid_piece(sole, (-.17, -.03, -.13), (.17, .01, .25), .0035, 900, 'footR'), solid_piece(U(strap(z1 - .105, .017, .55), strap(z1 - .062, .011, .15)), (-.17, -.01, 0), (.17, .12, .25), .0026, 1100, 'footR')]
    for m in O: l = m['P'][:, 0] < 0; m['W'][l] = 0; m['W'][l, BI['footL']] = 1
    return O
def anchors(H):
    v = H.v[H.body]; e = H.j['eyeR']; b = v[(np.abs(v[:, 0]) < .006) & (np.abs(v[:, 1] - e[1] - .002) < .008)][:, 2].max(); A = {'face': ('head', (0, e[1] + .002, max(b + .004, e[2] + .0265)))}
    for s, g in (('R', 1), ('L', -1)):
        A['ear' + s] = ('head', (g * .0715, e[1] + .004, e[2] - .083)); w = np.zeros(len(BV)); q = '.L' if s == 'R' else '.R'; T = []
        for n in ('finger1-3', 'finger2-3'): i = np.array([a for a, k in _w[n + q] if k > .6 and a in H.bset]); T.append(H.v[i].mean(0))
        A['grip' + s] = ('hand' + s, tuple((T[0] + T[1]) / 2))
    return A
LIFT = [0]
def finish(file, H, near, far, A, lift):
    subs = list(near[0]); L = []
    for s, m in (near, far): m['P'] = m['P'] + (0, lift, 0); m['tris'] = [s.get(k, np.zeros((0, 3), int)) for k in subs]; L.append(m)
    R = H.R + (0, lift, 0); n = write(OUT + file + '.bytes', BONES, PARENT, R, L, subs, {k: (BI[b], np.array(p) + (0, lift, 0)) for k, (b, p) in A.items()}); print(file, 'bytes', n, 'near', {s: len(t) for s, t in zip(subs, L[0]['tris'])}, 'far', sum(len(t) for t in L[1]['tris']), flush=True)
def small(name, src, size, mode='RGB', f=None): im = Image.open(src).convert(mode).resize((size, size), Image.LANCZOS); a = np.asarray(im, F) / 255; a = f(a) if f else a; (png if mode == 'RGBA' else jpg)(name + '_c', a); return dict(col=a[..., :3], **({'alpha': a[..., 3]} if mode == 'RGBA' else {}))
from human import _w
HANDS = [BI[b + s] for s in 'RL' for b in ('hand', 'fing', 'tip', 'thumb')]
def bare(H, feet, low=-.03, wide=.072):
    nk, z = H.j['neck'][1], H.j['neck'][2]; return skin_mesh(H, lambda c, w: ((c[:, 1] > nk + low) & (np.hypot(c[:, 0], c[:, 2] - z - .01) < wide)) | ((c[:, 1] > nk - .012) & (np.abs(c[:, 0]) < .066)) | (c[:, 1] > nk + .03) | (w[:, HANDS].sum(1) > .35) | (feet & (c[:, 1] < .17)))
def trim(m):
    w = m['W'][m['t']].mean(1); h = w[:, HANDS].sum(1) > .3; f = w[:, [BI['footR'], BI['footL'], BI['shinR'], BI['shinL']]].sum(1) > .3; O = [part(m, ~h & ~f), coarse(part(m, h), 3600)] + ([coarse(part(m, f), 900)] if f.any() else []); o = 0; r = {k: [] for k in m}
    for q in O:
        for k in r: r[k].append(q[k] + o if k == 't' else q[k])
        o += len(q['P'])
    return {k: np.concatenate(v) for k, v in r.items()}
def adder():
    near, far, X = [], [], {}
    def add(sub, m, n, tx=None):
        near.append((sub, m))
        if n: far.append((sub, coarse(m, n)))
        if tx: X[sub] = tx
    return near, far, X, add
def person(mix, size):
    mix = {**mix, 'mouth/mouth-angles-up': .55}
    H = Human(mix, arm=30, size=size); H.top = H.v[H.body][:, 1].max(); H.bset = set(H.body.tolist()); H.skin = outer(H, *dense(H.v, BF[ALL])); return H, Solid(H.skin)
def hijab(H, body):
    E = H.j['eyeR']; y, z = H.j['neck'][1], H.j['neck'][2]; e = E[1]; c = E[2] - .085; hd = ell((0, e + .012, c + .003), (.0925, .113, .1235)); ck = loft([(y - .17, .205, .155, z + .030), (y - .11, .198, .150, z + .026), (y - .05, .172, .135, z + .018), (y - .015, .125, .115, z + .014), (y + .03, .082, .092, z + .020), (y + .09, .080, .092, z + .018)]); fo = ell((0, e - .0265, E[2] + .04), (.0655, .0800, .092)); foc = np.array([0, e - .06, E[2] + .01])
    def folds(P):
        q = P - foc; D = np.linalg.norm(q * (1, .8, .7), axis=1); lowr = sm(e - .05, e - .14, P[:, 1]); an = np.arctan2(P[:, 0], P[:, 2] - c); ph = D / .021 + .9 * np.sin(1.3 * an + .5) + 1.1 * P[:, 0] / .05 * lowr + n3(P, .06); return (np.abs(np.sin(ph * 2.2)) ** 1.5 * .0052 - .002) * (.22 + .78 * lowr) * sm(0, .012, fo(P))
    hull = 0; bd = lambda P: (lambda q: np.where(q[2] > .03, q[2], q[0]))(body.q(P)) + .06 * sm(y - .02, y + .04, P[:, 1]); f0 = lambda P: smin(smin(hd(P), ck(P), .035), bd(P) - .0085, .012) - folds(P); f = lambda P: -smin(-f0(P), fo(P), .004)
    v, t = surf(f, (-.24, y - .18, -.2), (.24, H.top + .05, .24), .0055); n = vnorm(v, t); low = y - .165 + .25 * np.maximum(0, np.abs(v[:, 0]) - .1) + .02 * np.sin(v[:, 0] * 14 + 1); v, t = keep(v, t, (v[:, 1] > low) & (np.abs(fo(v)) > .0012)); v, i = rim(v, t, 20); return smooth(v, t, 2), t
def woman(file='woman'):
    H, body = person(WOMAN, 1.645); near, far, X, add = adder(); E = H.j['eyeR']; nk = H.j['neck'][1]; hd = lambda P, s: np.linalg.norm(P - H.j['hand' + s], axis=1); ends = lambda P: np.minimum(hd(P, 'R'), hd(P, 'L'))
    v, t = robe(H, .055, .045, .01, (.074, .074, .078, .084), cuff=.03, straight=.012, fold=.007); top = H.j['uarmR'][1]; x = cloth(v, t, body, grow=ease(v, .03), pin=np.maximum(sm(top + .03, top + .07, v[:, 1]), .8 * (ends(v) < .085)), steps=150, it=14, gap=.007, g=5, damp=.9, hook=hang(v)); x = smooth(x, t, 2)
    def detail(P): o = -.0012 * sm(.0008, -.0008, np.abs(P[:, 0] - .03 - .0) - .012) * (P[:, 2] > 0) * (P[:, 1] < nk); d = ends(P); return o.astype(F)
    (a, b), tx = garment(file + '_cloth', x, t, 8600, 1600, robe_charts(H), lambda P: robe_w(H, P), solid=Solid((x, vnorm(x, t))), lit=.5, detail=detail, both=lambda P: (ends(P) < .11) | (P[:, 1] < .13)); near.append(('cloth', a)); far.append(('cloth', b)); X['cloth'] = tx
    G, gt = hijab(H, Solid(H.skin, (x, vnorm(x, t)))); (a, b), tx = garment(file + '_scarf', G, gt, 7500, 1100, scarf_charts(H), drape_w(H), crown=(E[1] - .08, np.array([0, E[1] - .1, E[2] - .088])), solid=Solid((G, vnorm(G, gt))), lit=.6, both=lambda P: P[:, 1] > 9); near.append(('scarf', a)); far.append(('scarf', b)); X['scarf'] = tx
    S = bare(H, False); add('skin', trim(S), 1700, skin_tex(file + '_skin', H, S, SYS + 'skins/young_caucasian_female/young_lightskinned_female_diffuse.png', None, (.95, .875, .815))); add('eye', eyes(H), 120, small(file + '_eye', SYS + 'eyes/materials/brown_eye.png', 512, f=brown)); face(H, file, add, 'eyebrow001', .5)
    shoes(H, file, add); finish(file, H, merge(near), merge(far), anchors(H), .018); return H, near, far, X
def shoes(H, file, add, n=2000):
    d = SYS + 'clothes/shoes04/'; m = card(H, d + 'shoes04.mhclo'); im = [p for p in glob.glob(d + '*diffuse*.png')][0]; m = part(m, (m['P'][m['t']][:, :, 1].mean(1) < .085)); add('shoe', coarse(m, n), 160, small(file + '_shoe', im, 512))
def suit(file, mix, size, piece, skin, brow, hair, stub, beard_, plain=False):
    H, body = person(mix, size); near, far, X, add = adder(); d = SYS + f'clothes/{piece}/'; m = card(H, d + piece + '.mhclo'); im = pic([p for p in glob.glob(d + '*diffuse*.png')][0]); wa = H.j['hips'][1] + .0; y = m['P'][m['t']][:, :, 1].mean(1); arms = m['W'][m['t']].mean(1)[:, [BI[b + s] for s in 'RL' for b in ('uarm', 'farm', 'hand')]].sum(1) > .3
    nr = [p for p in glob.glob(d + '*normal*.png')]; N = np.asarray(Image.open(nr[0]).convert('RGB').resize((1024, 1024), Image.LANCZOS), F) / 255; g = im.mean(2); g = np.asarray(to8(g).resize((1024, 1024), Image.LANCZOS), F) / 255
    if plain: lo = ni.gaussian_filter(g, 14); g = np.clip(lo * (1 + .05 * (noise(g.shape, .7, .7, 2) - .5)), 0, 1)
    from scipy.sparse.csgraph import connected_components as cc
    Pw, inv = np.unique(np.round(m['P'] * 1e4), axis=0, return_inverse=True); tt = inv.ravel()[m['t']]; e = edges(tt); lab = cc(sp.csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(Pw),) * 2), directed=False)[1][tt[:, 0]]; hi = np.array([np.median(y[lab == q]) for q in range(lab.max() + 1)])[lab] > H.j['hips'][1]; print(file, 'parts', [(int((lab == q).sum()), round(float(np.median(y[lab == q])), 2)) for q in range(lab.max() + 1)])
    for sub, k in (('cloth', hi | arms), ('trouser', ~(hi | arms))):
        q = part(m, k); ma, ix, _ = texmap(q, 1024); c = g / np.percentile(g[ma], 80) * .9; C = np.repeat(np.clip(c, 0, 1)[..., None], 3, 2); jpg(f'{file}_{sub}_c', C); jpg(f'{file}_{sub}_n', N, 88); add(sub, q, int(1500 * k.mean()), dict(col=C, nrm=N))
    S = bare(H, False, -.16, .105); add('skin', trim(S), 1700, skin_tex(file + '_skin', H, S, skin, MH + '/x_skins02/skins/mindfront_aksel_skin/Aksel_Skin_NRM.png', (.89, .80, .73), stub, extra=1)); add('eye', eyes(H), 120, small(file + '_eye', SYS + 'eyes/materials/brown_eye.png', 512, f=brown)); face(H, file, add, brow)
    crop(file, H, S, near, far, X, *hair)
    if beard_: beard(file, H, S, near, far, X, .0035)
    shoes(H, file, add); finish(file, H, merge(near), merge(far), anchors(H), .018); return H, near, far, X
MAN2 = {**MAN, 'macrodetails/caucasian-male-young': .45, 'macrodetails/african-male-young': .30, 'macrodetails/asian-male-young': .25}
MAN3 = {**MAN, 'macrodetails/caucasian-male-young': .55, 'macrodetails/caucasian-male-old': .20, 'macrodetails/asian-male-young': .10, 'macrodetails/african-male-young': .15}
def casual(): return suit('casual', MAN2, 1.74, 'male_casualsuit03', SYS + 'skins/young_caucasian_male2/young_lightskinned_male_diffuse2.png', 'eyebrow008', (.0095, .0042), .6, True)
def staff(): return suit('staff', MAN3, 1.76, 'male_casualsuit03', SYS + 'skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png', 'eyebrow008', (.0065, .0030), .5, False, True)
def beard(file, H, S, near, far, X, depth):
    lean = lambda a, y: np.sign(a) * np.interp(np.abs(a), [0, .12, .35, .9, 1.9], [.05, .55, .35, -.15, -.25]) * 1.
    F_, X['beard'] = fur(file + '_beard', H, S, beard_reg, depth, lean=lean)
    for m in F_: near.append(('beard', m))
    far.append(('beard', coarse(F_[1], 260)))
def crop(file, H, S, near, far, X, top, side):
    e = H.j['eyeR'][1]; z = H.j['eyeR'][2]; dep = lambda v: side + (top - side) * sm(e + .035, e + .085, v[:, 1]) * (.75 + .25 * sm(z - .14, z - .02, v[:, 2]))
    F_, X['hair'] = fur(file + '_hair', H, S, hair_reg, dep, seed=8, tris=2300, count=38000, length=.016, span=6.5, lean=lambda a, y: .5 * np.sin(a * 1.0 + .6))
    for m in F_: near.append(('hair', m))
    far.append(('hair', coarse(F_[1], 420)))
def man(file='man'):
    H, body = person(MAN, 1.755); E = H.j['eyeR']; nk = H.j['neck'][1]; X = {}; near = []; far = []
    def add(sub, m, n, tx=None):
        near.append((sub, m)); 
        if n: far.append((sub, coarse(m, n)))
        if tx: X[sub] = tx
    hd = lambda P, s: np.linalg.norm(P - H.j['hand' + s], axis=1)
    v, t = robe(H, .125, .045, .02, (.076, .066, .056, .047)); top = H.j['uarmR'][1]; x = cloth(v, t, body, grow=ease(v), pin=np.maximum(sm(top + .03, top + .07, v[:, 1]), .85 * (np.minimum(hd(v, 'R'), hd(v, 'L')) < .075)), steps=130, it=14, gap=.006, g=5, damp=.9, hook=hang(v)); x = smooth(x, t, 2)
    TH = Solid(outer(H, *dense(H.v, BF[ALL])), (x, vnorm(x, t))); G, gt, r = scarf_fold(H, TH); G, gt = finer(G, gt); G = smooth(G, gt, 4); cr = sm(H.top - .046, H.top - .030, G[:, 1])[:, None]; L_ = adj(gt, len(G)); d, n, _ = body.q(G); G = G - n * (np.maximum(d - .009, 0)[:, None] * cr)
    for _ in range(25): G = G + .5 * cr * (L_ @ G - G); d, n, _ = body.q(G); G = G + n * np.clip(.007 - d, 0, None)[:, None] * cr
    G = G.astype(F)
    wrist = lambda P: np.minimum(hd(P, 'R'), hd(P, 'L')) < .09; zf = lambda P: (P[:, 2] > 0) & (P[:, 1] > H.j['hips'][1] + .2) & (P[:, 1] < nk)
    def detail(P):
        """placket, stitches, chest pocket, buttons, cuffs, hem; then the weave"""
        x_, y = P[:, 0], P[:, 1]; o = 0; f = zf(P); o = o - .0011 * sm(.0155, .0145, np.abs(x_)) * f * (y > nk - .33); py = nk - .30
        pk = np.maximum(np.abs(x_ - .088) - .052, np.abs(y - py) - .062); o -= .0012 * sm(.0010, -.0010, pk) * f; o += .0005 * np.exp(-((pk + .005) / .0012)**2) * f
        for k in range(5): o -= .0016 * sm(.0058, .0048, np.hypot(x_, y - (nk - .035 - .065 * k))) * f
        o += .0008 * np.exp(-((y - .155) / .0012)**2); return o.astype(F)
    (a, b), tx = garment(file + '_cloth', x, t, 6800, 1500, robe_charts(H), lambda P: robe_w(H, P), solid=Solid((x, vnorm(x, t))), lit=.45, detail=detail, both=lambda P: wrist(P) | (P[:, 1] < .19)); near.append(('cloth', a)); far.append(('cloth', b)); X['cloth'] = tx
    c = collar(H); c['uv'][:] = (.305, .5); near.append(('cloth', c)); far.append(('cloth', coarse(c, 90)))
    (a, b), tx = garment(file + '_scarf', G, gt, 5600, 1000, scarf_charts(H), drape_w(H), crown=(H.top - .07, np.array([0, H.top - .2, E[2] - .088])), solid=Solid((G, vnorm(G, gt))), lit=.4, both=lambda P: P[:, 1] < H.top - .10); near.append(('scarf', a)); far.append(('scarf', b)); X['scarf'] = tx
    hl = H.top - .050; zc = E[2] - .088; q = G[np.abs(G[:, 1] - hl - (G[:, 2] - zc) * .12) < .016]; th = np.arctan2(q[:, 0], q[:, 2] - zc); rr = np.hypot(q[:, 0], q[:, 2] - zc); bins = np.linspace(-np.pi, np.pi, 49); rad = np.array([rr[np.abs((th - b + np.pi) % (2 * np.pi) - np.pi) < .14].max(initial=.08) for b in bins[:-1]]); rad = ni.gaussian_filter1d(rad, 1.6, mode='wrap'); rad = np.r_[rad, rad[0]]
    def ag(P): a = np.arctan2(P[:, 0], P[:, 2] - zc); r = np.hypot(P[:, 0], P[:, 2] - zc) - np.interp(a, bins, rad) - .0005; h_ = P[:, 1] - hl - (P[:, 2] - zc) * .12; return np.minimum(np.hypot(r, h_) - .0060, np.hypot(r + .0025, h_ - .0108) - .0058).astype(F)
    m = solid_piece(ag, (-.14, hl - .05, zc - .15), (.14, hl + .05, zc + .15), .0020, 1100, 'head'); add('cord', m, 120)
    S = bare(H, True); add('skin', trim(S), 1900, skin_tex(file + '_skin', H, S, SYS + 'skins/young_caucasian_male/young_lightskinned_male_diffuse.png', MH + '/x_skins02/skins/mindfront_aksel_skin/Aksel_Skin_NRM.png', (.90, .815, .745), .6))
    add('eye', eyes(H), 120, small(file + '_eye', SYS + 'eyes/materials/brown_eye.png', 512, f=brown)); face(H, file, add, 'eyebrow012')
    beard(file, H, S, near, far, X, .0042)
    for m in sandals(H, body): add('shoe', m, 120)
    finish(file, H, merge(near), merge(far), anchors(H), .020); return H, near, far, X
def brown(c): g = c.mean(-1, keepdims=True); red = np.clip((c[..., :1] - c[..., 2:3]) * 3, 0, 1); return c * (1 - red) + red * (g * V(1.45, .95, .58) + V(.03, .018, .01))
def thin(k): return lambda a: np.concatenate([a[..., :3] * .8 + .06, a[..., 3:] * k], -1)
def face(H, file, add, brow, f=None):
    add('brow', card(H, SYS + f'eyebrows/{brow}/{brow}.mhclo'), 60, small(file + '_brow', SYS + f'eyebrows/{brow}/{brow}.png', 512, 'RGBA', thin(f or .78))); L = card(H, SYS + 'eyelashes/eyelashes01/eyelashes01.mhclo'); 
    for s_ in 'RL': c = H.j['eye' + s_]; d = L['P'] - c; r = np.linalg.norm(d, axis=1); k = r < .05; L['P'][k] = (c + d[k] / r[k][:, None] * (.0158 + .55 * np.maximum(r[k] - .0150, 0))[:, None]).astype(F)
    add('lash', L, 0, small(file + '_lash', SYS + 'eyelashes/eyelashes01/eyelashes01.png', 512, 'RGBA', thin(.6)))
LOOK = dict(trouser=dict(base=(.13, .13, .14), gloss=.2), skin=dict(skin=1, gloss=.42), cloth=dict(base=(.95, .95, .94), gloss=.2), scarf=dict(base=(.96, .96, .96), gloss=.2), cord=dict(base=(.05, .05, .05), gloss=.3), eye=dict(gloss=.93), brow=dict(base=(.5, .45, .42), gloss=.1, two=1), lash=dict(base=(.5, .45, .42), gloss=.1, two=1), beard=dict(base=(.30, .24, .21), gloss=.25, two=1), hair=dict(base=(.30, .24, .21), gloss=.25, two=1), shoe=dict(base=(.16, .09, .055), gloss=.5))
def show(file, H, pieces, X, skip=(), look=None, tag=''):
    import view
    M = [dict(m, **dict(LOOK[s], **(look or {}).get(s, {})), **X.get(s, {})) for s, m in pieces if s not in skip]; y = H.j['eyeR'][1]; h = H.top * .52
    B = []
    for m in M:
        m = dict(m)
        for s_ in 'RL': w = m['W'][:, BI['lid' + s_]][:, None]; c = H.j['lid' + s_] + (0, LIFT[0], 0); q = m['P'] - c; m['P'] = m['P'] + w * (q @ turn((1, 0, 0), np.radians(46)).T - q)
        B.append(m)
    ims = [view.shot(M, (0, 1.15, 4.3), (0, h, 0), 26, (320, 640)), view.shot(M, (-3.3, 1.25, 2.7), (0, h, 0), 26, (320, 640)), view.shot(M, (.16, y + .01, .95), (0, y - .03, .03), 21, (560, 640)), view.shot(M, (.75, y + .0, .55), (0, y - .03, .03), 21, (460, 640)), view.shot(B, (0, y + .01, .95), (0, y, .03), 12, (330, 640))]; view.sheet(ims, '/tmp/body/out/' + file + tag + '.jpg')
if __name__ == '__main__':
    for k in sys.argv[1:]: H, n, f, X = globals()[k](); np.save('/tmp/body/' + k, 0); show(k, H, n, X, look=dict(woman=dict(cloth=dict(base=(.10, .10, .11)), scarf=dict(base=(.30, .27, .26)), shoe=dict(base=(.3, .3, .3))), staff=dict(cloth=dict(base=(.10, .27, .20)), shoe=dict(base=(.6, .6, .6))), casual=dict(cloth=dict(base=(.45, .52, .62)), shoe=dict(base=(1, 1, 1)))).get(k))
