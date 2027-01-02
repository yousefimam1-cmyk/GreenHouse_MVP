"""view.py - small software renderer, so the people can be looked at without an engine."""
from core import *
from PIL import Image
lin = lambda c: np.clip(c, 0, 1)**2.2
def tex(img, uv, s=1): h, w = img.shape[:2]; x = uv[:, 0] * w - .5; y = (1 - uv[:, 1]) * h - .5; return np.stack([ni.map_coordinates(img[..., k], [y, x], order=1, mode='nearest') for k in range(img.shape[2])], 1)
def shot(meshes, eye, at, fov, size, path=None, ss=2, bg=(.62, .60, .57)):
    """meshes: dict P N T uv t col nrm base gloss alpha"""
    W, H = size[0] * ss, size[1] * ss; eye, at = np.array(eye, float), np.array(at, float); f = unit(at - eye); r = unit(np.cross((0, 1, 0), f)); u = np.cross(f, r); k = H / 2 / np.tan(np.radians(fov) / 2)
    off_ = 0; Ps = []; Ts = []; Id = []
    for i, m in enumerate(meshes): Ps.append(m['P']); Ts.append(m['t'] + off_); Id.append(np.full(len(m['t']), i)); off_ += len(m['P'])
    P = np.concatenate(Ps); T = np.concatenate(Ts); Id = np.concatenate(Id); q = P - eye; z = q @ f; xy = np.stack([W / 2 + q @ r / z * k, H / 2 - q @ u / z * k], 1)
    cr = (xy[T[:, 1], 0] - xy[T[:, 0], 0]) * (xy[T[:, 2], 1] - xy[T[:, 0], 1]) - (xy[T[:, 1], 1] - xy[T[:, 0], 1]) * (xy[T[:, 2], 0] - xy[T[:, 0], 0]); vis = cr > 0
    lamps = [(unit(np.array([.55, .75, .75])), V(1.0, .93, .84) * 2.1), (unit(np.array([-.8, .35, .5])), V(.75, .85, 1) * .65), (unit(np.array([-.3, .6, -.9])), V(1, .95, .9) * 1.0)]
    # shadow of the key lamp
    L = lamps[0][0]; a = unit(np.cross((0, 1, 0), L)); b = np.cross(L, a); ctr = at; half = max(.16, 1.1 * np.tan(np.radians(fov) / 2) * np.linalg.norm(at - eye)); SN = 1100; sx = np.stack([((P - ctr) @ a / half * .5 + .5) * SN, ((P - ctr) @ b / half * .5 + .5) * SN], 1); sz = -(P - ctr) @ L; op = np.array([m.get('alpha') is None for m in meshes]); To = T[op[Id]]; _, _, SZ = raster(sx, sz, To, SN, SN)
    def layer(Tl, Il):
        I, A, Z = raster(xy, z, Tl, W, H); return I, A, Z, Il
    img = np.tile(lin(np.array(bg, F)), (H, W, 1)) * (1.1 - .35 * np.linspace(0, 1, H)[:, None, None]); ZB = np.full((H, W), np.inf, F)
    order = [i for i, m in enumerate(meshes) if m.get('alpha') is None]; groups = [order] + [[i] for i, m in enumerate(meshes) if m.get('alpha') is not None]
    for gr in groups:
        s = np.isin(Id, gr) & (vis | np.array([bool(m.get('two')) for m in meshes])[Id]); Tl, Il = T[s], Id[s]; I, A, Z = raster(xy, z, Tl, W, H); I[Z >= ZB] = -1
        for mi in gr:
            m = meshes[mi]; yx = np.argwhere((I >= 0) & (np.where(I >= 0, Il[np.maximum(I, 0)], -1) == mi)) if len(Il) else []
            if not len(yx): continue
            ix = tuple(yx.T); tr = Tl[I[ix]]; o = sum(len(x['P']) for x in meshes[:mi]); tr0 = tr - o; a_ = A[ix]; zi = 1 / z[tr]; bb = np.stack([1 - a_.sum(1), a_[:, 0], a_[:, 1]], 1); mix = lambda X: (X[tr0] * bb[..., None]).sum(1)
            uv = mix(m['uv']); n = unit(mix(m['N'])); p = mix(m['P']); tg = mix(m['T'])
            if m.get('alpha') is not None:
                av = tex(m['alpha'][..., None], uv)[:, 0]; al = av > .02; av = av[al][:, None]; yx, uv, n, p, tg = yx[al], uv[al], n[al], p[al], tg[al]; ix = tuple(yx.T)
                if not len(yx): continue
            vd = unit(eye - p); 
            if m.get('two'): n = n * np.sign((n * vd).sum(1))[:, None]
            ng = n
            if m.get('nrm') is not None: t3 = tex(m['nrm'], uv) * 2 - 1; tx = unit(tg[:, :3]); n = unit(t3[:, :1] * tx + t3[:, 1:2] * np.cross(n, tx) * np.sign(tg[:, 3:]) + np.maximum(t3[:, 2:], .1) * n)
            c = lin(mix(m['vc'])) if m.get('vc') is not None else lin(tex(m['col'], uv)) if m.get('col') is not None else np.ones((len(uv), 3)); c = c * lin(np.array(m.get('base', (1, 1, 1)))); gl = m.get('gloss', .35); e = 2 ** (1 + 9 * gl); skin = m.get('skin', 0)
            amb = V(.40, .42, .46) * (.5 + .5 * n[:, 1:2]) * 1.0 + V(.34, .30, .26) * (.5 - .5 * n[:, 1:2]) + .12; out = c * amb
            q_ = np.stack([((p + ng * .003 - ctr) @ a / half * .5 + .5) * SN, ((p + ng * .003 - ctr) @ b / half * .5 + .5) * SN], 1); d_ = -(p + ng * .003 - ctr) @ L; sh = 0
            for ox, oy in ((-1.5, 0), (1.5, 0), (0, 1.5), (0, -1.5), (0, 0), (2.5, 2.5), (-2.5, -2.5)): j = np.clip((q_ + (ox, oy)).astype(int), 0, SN - 1); sh = sh + (d_ < SZ[j[:, 1], j[:, 0]] + .003)
            sh = sh / 7.
            for li, (l, lc) in enumerate(lamps):
                nl = (n * l).sum(1); s_ = sh[:, None] if li == 0 else 1.
                if skin: w = V(.32, .14, .09) * skin; df = np.clip((nl[:, None] + w) / (1 + w), 0, 1) ; s_ = s_ ** V(.6, 1, 1.2) if li == 0 else 1.
                else: df = np.clip(nl, 0, 1)[:, None]
                hv = unit(l + vd); sp_ = np.clip((n * hv).sum(1), 0, 1)**e * (e + 8) / 25 * (.04 + .96 * (1 - (vd * hv).sum(1).clip(0, 1))**5); out = out + (c * df * .62 + (sp_ * np.clip(nl, 0, 1))[:, None]) * lc * s_
            if m.get('sheen'): out = out + m['sheen'] * ((1 - np.clip((n * vd).sum(1), 0, 1))**3)[:, None]
            if m.get('alpha') is not None: img[ix] = img[ix] * (1 - av) + out * av
            else: img[ix] = out; ZB[ix] = Z[ix]
    img = np.clip(img * .95, 0, None); img = img * (1 + img / 6) / (1 + img * .55) * 1.18; o = (np.clip(img, 0, 1)**(1 / 2.2) * 255).astype(np.uint8); im = Image.fromarray(o).resize(size, Image.LANCZOS)
    if path: im.save(path, quality=88)
    return im
def sheet(ims, path): W = sum(i.width for i in ims); H = max(i.height for i in ims); o = Image.new('RGB', (W, H)); x = 0; [(o.paste(i, (sum(j.width for j in ims[:k]), 0))) for k, i in enumerate(ims)]; o.save(path, quality=88)
