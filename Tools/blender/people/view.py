"""Deferred software renderer for preview sheets and bakes (one core, seconds): z-buffer in fast.c, shading in numpy.
World: y up, z front, metres. Lighting: warm sun with a shadow map, sky / ground ambient, optional normal map, soft skin wrap."""
import ctypes, os, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

L = ctypes.CDLL(os.environ.get('FAST_SO', '/tmp/people/work/fast.so'))
fp = lambda a: a.ctypes.data_as(ctypes.POINTER(ctypes.c_float)); ip = lambda a: a.ctypes.data_as(ctypes.POINTER(ctypes.c_int))


def raster(sv, tris, W, H, cull=0, zb=None, idb=None, bary=None):
    if zb is None: zb = np.full(W * H, 1e9, np.float32); idb = np.full(W * H, -1, np.int32); bary = np.zeros(W * H * 2, np.float32)
    sv = np.ascontiguousarray(sv, np.float32); tris = np.ascontiguousarray(tris, np.int32)
    L.raster(fp(sv), ip(tris), len(tris), W, H, fp(zb), ip(idb), fp(bary), cull); return zb, idb, bary


def tri(faces):
    out = []
    for f in faces:
        for k in range(1, len(f) - 1): out.append((f[0], f[k], f[k + 1]))
    return np.array(out, np.int32).reshape(-1, 3)


def vnormals(v, t, weld=None):
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); o = np.zeros_like(v)
    for k in range(3): np.add.at(o, t[:, k], n)
    if weld is not None: a = np.zeros((weld.max() + 1, 3)); np.add.at(a, weld, o); o = a[weld]
    return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-12)


_tex = {}
def tex(p):
    if isinstance(p, np.ndarray): return p
    if p not in _tex: _tex[p] = np.asarray(Image.open(p).convert('RGBA'), np.float32) / 255
    return _tex[p]


def fetch(t, uv):
    h, w = t.shape[:2]; x = (uv[:, 0] % 1) * w - .5; y = (1 - uv[:, 1] % 1) * h - .5; x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); fx = (x - x0)[:, None]; fy = (y - y0)[:, None]
    g = lambda a, b: t[np.clip(b, 0, h - 1) if False else b % h, a % w]
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy


class Scene:
    """add(v, tris, uv, mat, n): uv per vertex; mat = dict(color, tex, nrm, rough, cut, skin, two)."""
    def __init__(s): s.v = []; s.t = []; s.uv = []; s.n = []; s.m = []; s.mats = []; s.o = 0
    def add(s, v, t, uv=None, mat=None, n=None):
        t = np.asarray(t, np.int32); v = np.asarray(v, float)
        s.v.append(v); s.t.append(t + s.o); s.uv.append(np.zeros((len(v), 2)) if uv is None else uv); s.n.append(vnormals(v, t) if n is None else n)
        s.m.append(np.full(len(t), len(s.mats))); s.mats.append(mat or {}); s.o += len(v)

    def render(s, path, W, H, look, cam, fov=None, ortho=None, sun=(-0.45, 0.75, 0.55), ground=None, ss=2, bg=((0.50, 0.64, 0.82), (0.80, 0.82, 0.82)), gcol=(0.66, 0.54, 0.40), expo=1.0):
        W *= ss; H *= ss; v = np.concatenate(s.v); t = np.concatenate(s.t); uv = np.concatenate(s.uv); n = np.concatenate(s.n); m = np.concatenate(s.m); mats = list(s.mats)
        if ground is not None:
            c = np.array(look); g = np.array([[c[0] - 40, ground, c[2] - 40], [c[0] - 40, ground, c[2] + 40], [c[0] + 40, ground, c[2] + 40], [c[0] + 40, ground, c[2] - 40]])
            # tessellated so near clipping cannot drop it
            q = np.linspace(-1, 1, 81); gx, gz = np.meshgrid(np.sign(q) * abs(q) ** 2 * 40 + c[0], np.sign(q) * abs(q) ** 2 * 40 + c[2], indexing='ij'); gv = np.stack([gx.ravel(), np.full(gx.size, ground), gz.ravel()], 1)
            a = np.arange(80 * 81).reshape(80, 81)[:, :80].ravel(); gt = np.concatenate([np.stack([a, a + 1, a + 82], 1), np.stack([a, a + 82, a + 81], 1)])
            t = np.concatenate([t, gt + len(v)]); m = np.concatenate([m, np.full(len(gt), len(mats))]); mats.append(dict(color=gcol, rough=1)); v = np.concatenate([v, gv]); uv = np.concatenate([uv, gv[:, [0, 2]]]); n = np.concatenate([n, np.tile([0, 1.0, 0], (len(gv), 1))])
        look = np.array(look, float); cam = np.array(cam, float); f = look - cam; f /= np.linalg.norm(f); r = np.cross(f, [0, 1, 0]); r /= np.linalg.norm(r); u = np.cross(r, f); d = v - cam
        x, y, z = d @ r, d @ u, d @ f
        if ortho: k = W / ortho; sv = np.stack([W / 2 + x * k, H / 2 - y * k, z, np.ones(len(v))], 1)
        else: k = H / 2 / np.tan(np.radians(fov or 30) / 2); zc = np.where(z > 0.05, z, 1); sv = np.stack([W / 2 + x / zc * k, H / 2 - y / zc * k, -1 / zc, np.where(z > 0.05, 1 / zc, 0)], 1)
        cut = np.array([bool(a.get('cut')) for a in mats])
        zb, idb, ba = raster(sv, t[~cut[m]], W, H); remap = np.nonzero(~cut[m])[0]; idb = np.where(idb >= 0, remap[np.maximum(idb, 0)], -1)
        # cut-out layers: depth peel a few times
        ci = np.nonzero(cut[m])[0]; lim = np.full(W * H, -1e9, np.float32)
        def attr(idb, ba, sel, A): T = t[idb[sel]]; b1 = ba[2 * sel][:, None]; b2 = ba[2 * sel + 1][:, None]; return A[T[:, 0]] * (1 - b1 - b2) + A[T[:, 1]] * b1 + A[T[:, 2]] * b2
        if len(ci):
            left = ci
            z2, i2, b2 = raster(sv, t[ci], W, H, zb=zb.copy(), idb=np.full(W * H, -1, np.int32), bary=np.zeros(W * H * 2, np.float32))
            for _ in range(4):
                sel = np.nonzero(i2 >= 0)[0]
                if not len(sel): break
                gi = ci[i2[sel]]; T = t[gi]; b1 = b2[2 * sel][:, None]; bb = b2[2 * sel + 1][:, None]; U = uv[T[:, 0]] * (1 - b1 - bb) + uv[T[:, 1]] * b1 + uv[T[:, 2]] * bb; ok = np.zeros(len(sel), bool)
                for mi in np.unique(m[gi]): q = m[gi] == mi; ok[q] = fetch(tex(mats[mi]['tex']), U[q])[:, 3] > mats[mi].get('clip', .4)
                w = sel[ok]; zb[w] = z2[w]; idb[w] = gi[ok]; ba[2 * w] = b2[2 * w]; ba[2 * w + 1] = b2[2 * w + 1]
                bad = np.unique(i2[sel[~ok]])
                if not len(bad): break
                # drop failing triangles only where fully transparent: approximate by removing the front-most failing triangles and retry
                keep = np.ones(len(ci), bool); keep[bad] = False; ci = ci[keep]
                if not len(ci): break
                z2, i2, b2 = raster(sv, t[ci], W, H, zb=zb.copy(), idb=np.full(W * H, -1, np.int32), bary=np.zeros(W * H * 2, np.float32))
        S = np.array(sun, float); S /= np.linalg.norm(S)
        # shadow map
        sr = np.cross(S, [0, 1, 0.01]); sr /= np.linalg.norm(sr); su = np.cross(sr, S); nm = len(v) if ground is None else len(v) - 81 * 81
        ox, oy = v[:nm] @ sr, v[:nm] @ su; lo = np.array([ox.min(), oy.min()]) - .05; sc = 2400 / (max(np.ptp(ox), np.ptp(oy)) + .1)
        st = t if ground is None else t[:-12800]
        SV = np.stack([(v @ sr - lo[0]) * sc, (v @ su - lo[1]) * sc, -(v @ S), np.ones(len(v))], 1); sz, _, _ = raster(SV, st, 2400, 2400)
        img = np.zeros((W * H, 3)); yy = np.repeat(np.linspace(0, 1, H), W)[:, None]; img[:] = np.array(bg[0]) ** 2.2 * (1 - yy) + np.array(bg[1]) ** 2.2 * yy
        sel = np.nonzero(idb >= 0)[0]; P = attr(idb, ba, sel, v); NN = attr(idb, ba, sel, n); NN /= np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9); UV = attr(idb, ba, sel, uv); M = m[idb[sel]]
        Vw = (cam - P) if not ortho else np.tile(-f, (len(P), 1)); Vw = Vw / np.linalg.norm(Vw, axis=1, keepdims=True)
        T = t[idb[sel]]; G = np.cross(v[T[:, 1]] - v[T[:, 0]], v[T[:, 2]] - v[T[:, 0]]); G /= np.maximum(np.linalg.norm(G, axis=1, keepdims=True), 1e-12)
        back = (G * Vw).sum(1) < 0; NN[back] *= -1; G[back] *= -1
        # shadow, 9 taps
        q = P + G * .006 + S * .004; a, b = (q @ sr - lo[0]) * sc, (q @ su - lo[1]) * sc; dep = -(q @ S); sh = np.zeros(len(P))
        for i in (-1.4, 0, 1.4):
            for j in (-1.4, 0, 1.4): X = np.clip((a + i).astype(int), 0, 2399); Y = np.clip((b + j).astype(int), 0, 2399); sh += (sz[Y * 2400 + X] < dep - .004)
        lit = 1 - sh / 9; out = np.zeros((len(P), 3)); col = np.zeros((len(P), 3))
        for mi in np.unique(M):
            k = M == mi; o = mats[mi]; c = np.tile(np.array(o.get('color', (.8, .8, .8)))[:3] ** np.float64(2.2), (k.sum(), 1)); N_ = NN[k]
            if o.get('tex') is not None: c = c * fetch(tex(o['tex']), UV[k])[:, :3] ** 2.2
            if o.get('nrm') is not None:
                tn = fetch(tex(o['nrm']), UV[k])[:, :3] * 2 - 1; TT = T[k]; e1, e2 = v[TT[:, 1]] - v[TT[:, 0]], v[TT[:, 2]] - v[TT[:, 0]]; u1, u2 = uv[TT[:, 1]] - uv[TT[:, 0]], uv[TT[:, 2]] - uv[TT[:, 0]]
                det = u1[:, 0] * u2[:, 1] - u2[:, 0] * u1[:, 1]; det = np.where(abs(det) < 1e-12, 1e-12, det)[:, None]; tg = (e1 * u2[:, 1:] - e2 * u1[:, 1:]) / det; bt = (e2 * u1[:, :1] - e1 * u2[:, :1]) / det
                tg -= N_ * (tg * N_).sum(1, keepdims=True); tg /= np.maximum(np.linalg.norm(tg, axis=1, keepdims=True), 1e-9); hs = np.sign((np.cross(N_, tg) * bt).sum(1, keepdims=True)); bt = np.cross(N_, tg) * hs
                ks = o.get('nscale', 1.0); N_ = tg * tn[:, :1] * ks + bt * tn[:, 1:2] * ks + N_ * tn[:, 2:3]; N_ /= np.linalg.norm(N_, axis=1, keepdims=True)
            nl = N_ @ S; wrap = .35 if o.get('skin') else .08; df = np.clip((nl + wrap) / (1 + wrap), 0, 1); amb = .5 + .5 * N_[:, 1:2]; A = np.array([.46, .55, .70]) * amb + np.array([.36, .29, .22]) * (1 - amb)
            sc_ = np.array([3.0, 2.75, 2.4]) * (df * (lit[k] if not o.get('skin') else lit[k]))[:, None]
            if o.get('skin'): sc_ *= np.array([1.05, .97, .93])
            Hv = S + Vw[k]; Hv /= np.linalg.norm(Hv, axis=1, keepdims=True); ro = o.get('rough', .8); pw = 2 / max(ro ** 4, 1e-3); sp = np.clip((N_ * Hv).sum(1), 0, 1) ** pw * (pw + 2) / 8 * .04 * lit[k] * np.clip(nl, 0, 1) * 3
            out[k] = c * (sc_ + A * .9) + sp[:, None]
        img[sel] = out; img = img.reshape(H, W, 3) * expo; img = img * .40; img = (img * (2.51 * img + .03)) / (img * (2.43 * img + .59) + .14); img = np.clip(img, 0, 1) ** (1 / 2.2)
        im = Image.fromarray((img * 255).astype(np.uint8)).resize((W // ss, H // ss), Image.LANCZOS)
        if path: im.save(path, quality=90)
        return im
