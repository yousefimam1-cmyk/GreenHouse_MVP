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
# ---------- garments ----------
def profile(H, cover=.012):
    """half widths of the trunk by height, arms left out: y, rx, rz, cz"""
    a = [BI[b + s] for s in 'RL' for b in ('uarm', 'farm', 'hand', 'fing', 'tip', 'thumb')]; i = H.body[BW[H.body][:, a].sum(1) < .35]; p = H.v[i]; T = []
    for y in np.arange(.06, H.j['neck'][1] + .03, .02): q = p[np.abs(p[:, 1] - y) < .016]; T.append((y, np.abs(q[:, 0]).max() + cover, np.ptp(q[:, 2]) / 2 + cover, (q[:, 2].max() + q[:, 2].min()) / 2))
    return np.array(T)
def robe(H, hem, flare, ease, sleeve, cuff=.012, h=.0095):
    """hanging garment: closed shape -> surface -> open at hem, cuffs and neck"""
    T = profile(H); ych = H.j['chest'][1] + .06; neck = H.j['neck'][1]; T = T[(T[:, 0] >= hem) & (T[:, 0] < neck - .005)]; c = np.interp(ych, T[:, 0], T[:, 1]); cz = np.interp(ych, T[:, 0], T[:, 2]); rows = []
    for y, rx, rz, z in T: d = max(0, ych - y); k = sm(0, .25, d); o = d > 0; rows.append((y, max(rx, c * .96 * o) + ease * k + flare * d, max(rz, cz * .93 * o) + ease * k + flare * .8 * d, z * (1 - .7 * sm(.3, .8, d))))
    parts = [loft(rows)]; L = {}
    for s in 'RL': a, b, e = H.j['uarm' + s], H.j['farm' + s], H.j['hand' + s]; d = unit(e - b); e = e + d * cuff; L[s] = (b, e, d); parts.append(chain([a + (b - a) * .15 - up * .012, b, e], sleeve, .03))
    f = U(*parts, k=.03); v, t = surf(f, (-.62, hem - .03, -.36), (.62, neck + .03, .36), h); v = relax(v, t, f, 10); n = vnorm(v, t); drop = (n[:, 1] < -.6) & (v[:, 1] < hem + .012)
    for s in 'RL': b, e, d = L[s]; drop |= ((v - e) @ d > sleeve[2] * .25) & (np.abs(v[:, 0]) > .2)
    drop |= (np.hypot(v[:, 0], v[:, 2] - H.j['neck'][2] - .004) < .066) & (v[:, 1] > neck - .05); return keep(v, t, ~drop)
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
def garment(name, v, t, n_near, n_far, charts, W, size=1024, solid=None, detail=None, tone=None, both=None, lit=.6):
    """simulated cloth -> low mesh + baked maps + far mesh. both(P) -> where the inside can be seen"""
    hn = vnorm(v, t); O = []; kd = cKDTree(v)
    for lod, n in enumerate((n_near, n_far)):
        a, b = simp(v, t, n, 5); i, uv, t2 = unwrap(a, b, charts, size); P = a[i]; N = hn[kd.query(P)[1]]; T = tangents(P, N, uv, t2); m = dict(P=P, N=N, T=T, uv=uv, t=t2, W=W(P))
        if lod == 0:
            def colour(p, q): k = occl(p, q, solid) if solid else np.ones(len(p)); return np.tile(((1 - (1 - k) * lit) * (tone(p) if tone else 1))[:, None], (1, 3))
            C, M = bake(P, N, T, uv, t2, size, v, hn, colour, detail); jpg(name + '_c', C); jpg(name + '_n', M, 90); tx = dict(col=C, nrm=M)
            if both is not None:
                k = both(P)[t2].all(1); u, inv = np.unique(t2[k], return_inverse=True); e = dict(P=P[u] - N[u] * .0012, N=-N[u], T=T[u] * (1, 1, 1, -1), uv=uv[u], t=inv.reshape(-1, 3)[:, ::-1] + len(P), W=m['W'][u]); m = {x: np.concatenate([m[x], e[x]]) for x in m}
        O.append(m)
    return O, tx
def scarf_fold(H, solid, half=.80, a=.112, h=.0125, steps=420):
    """ghutra: a square cloth folded to a triangle, laid on the head with the fold over the brow, held by the cord"""
    g = np.array([(x, -z) for z in np.arange(0, half, h) for x in np.arange(-half, half + 1e-6, h) if abs(x) <= half - z * .98]); I = {(round(x / h), round(z / h)): i for i, (x, z) in enumerate(g)}; t = []
    for (x, z), i in I.items():
        b, c, d = I.get((x + 1, z)), I.get((x, z - 1)), I.get((x + 1, z - 1))
        if b is not None and c is not None:
            t.append((i, b, c))
            if d is not None: t.append((b, d, c))
    t = np.array(t); c = np.array([0, H.top + .01, H.j['eyeR'][2] - .085]); flat = np.stack([g[:, 0], np.zeros(len(g)), g[:, 1] + a], 1); r = np.hypot(flat[:, 0], flat[:, 2]); k = .11
    ang = np.minimum(r / k, 1.25); far = np.maximum(r - 1.25 * k, 0); x = c + flat / np.maximum(r, 1e-6)[:, None] * (k * np.sin(ang) + far * .55)[:, None] - up * (k * (1 - np.cos(ang)) + far * .835)[:, None]   # starts as a smooth bell
    n = np.cross(x[t[:, 1]] - x[t[:, 0]], x[t[:, 2]] - x[t[:, 0]]); t = t if n[:, 1].sum() > 0 else t[:, ::-1]; hold = np.array([0, H.top - .050, H.j['eyeR'][2] - .088])
    def hook(p, s):
        if s > 60: b = (np.abs(p[:, 1] - hold[1] - (p[:, 2] - hold[2]) * .12) < .008) & (r < .2); d, n, _ = solid.q(p[b]); p[b] -= n * np.clip(d - .004, 0, .004)[:, None]
        return p
    return cloth(x, t, solid, rest=flat, steps=steps, it=14, gap=.0045, bend=.10, selfgap=.006, fric=.35, hook=hook, damp=.96), t, r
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
def solid_piece(f, lo, hi, h, n, bone):
    v, t = surf(f, lo, hi, h); v, t = simp(v, t, n, 4); N = unit(grad(f, v)); W = np.zeros((len(v), len(BONES))); W[:, BI[bone]] = 1; return dict(P=v, N=N, T=np.concatenate([unit(np.cross(N, (.1, .9, .3))), np.ones((len(v), 1))], 1), uv=np.full((len(v), 2), .5, F), t=t, W=W)
