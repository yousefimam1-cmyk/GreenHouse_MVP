"""Tiny numpy z-buffer viewer: a few seconds, no renderer. Back faces show magenta (Unity would cull them)."""
import numpy as np, math
from PIL import Image
from vkit import KINDS, KIND_IDS

def tris_of(objs):
    P = []; C = []; A = []
    for o in objs:
        me = o.data; mw = o.matrix_world
        vs = np.array([mw @ v.co for v in me.vertices], dtype=np.float32)
        kl = me.attributes.get('kind')
        for p in me.polygons:
            kn = KIND_IDS[kl.data[p.index].value]; col = KINDS[kn]['rgb']; al = 0.35 if kn == 'glass' else 1.0
            idx = list(p.vertices)
            for i in range(1, len(idx) - 1):
                P.append((vs[idx[0]], vs[idx[i]], vs[idx[i + 1]])); C.append(col); A.append(al)
    return np.array(P, np.float32), np.array(C, np.float32), np.array(A, np.float32)

def shot(T, C, A, eye, target, path, W=900, H=520, fov=34, extra=None):
    eye = np.array(eye, np.float32); fwd = np.array(target, np.float32) - eye; fwd /= np.linalg.norm(fwd)
    right = np.cross(fwd, [0, 0, 1]); right /= np.linalg.norm(right); up = np.cross(right, fwd)
    R = np.stack([right, up, fwd]); Pc = (T - eye) @ R.T
    f = (W / 2) / math.tan(math.radians(fov) / 2)
    z = Pc[..., 2]; ok = (z > 0.2).all(1)
    sx = W / 2 + f * Pc[..., 0] / np.maximum(z, 0.01); sy = H / 2 - f * Pc[..., 1] / np.maximum(z, 0.01)
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); ln = np.linalg.norm(n, axis=1) + 1e-12; n /= ln[:, None]
    view = T.mean(1) - eye; facing = (n * view).sum(1) < 0
    L = np.array([0.35, -0.45, 0.82], np.float32); L /= np.linalg.norm(L)
    sh = 0.35 + 0.65 * np.clip((n * L).sum(1), 0, 1)
    col = C * sh[:, None]; col[~facing] = (1.0, 0.0, 1.0)
    img = np.zeros((H, W, 3), np.float32); img[:] = (0.62, 0.70, 0.80); img[int(H * 0.0):, :] = (0.62, 0.70, 0.80)
    zb = np.full((H, W), 1e9, np.float32)
    order = np.argsort(-z.mean(1))
    for t in order:
        if not ok[t]: continue
        x0, x1 = int(max(0, math.floor(sx[t].min()))), int(min(W - 1, math.ceil(sx[t].max())))
        y0, y1 = int(max(0, math.floor(sy[t].min()))), int(min(H - 1, math.ceil(sy[t].max())))
        if x1 < x0 or y1 < y0: continue
        ax, ay, bx, by, cx, cy = sx[t, 0], sy[t, 0], sx[t, 1], sy[t, 1], sx[t, 2], sy[t, 2]
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-9: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / den; w1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / den; w2 = 1 - w0 - w1
        m = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        if not m.any(): continue
        zz = w0 * z[t, 0] + w1 * z[t, 1] + w2 * z[t, 2]
        sub = zb[y0:y1 + 1, x0:x1 + 1]; m &= zz < sub
        if A[t] < 1:
            im = img[y0:y1 + 1, x0:x1 + 1]; im[m] = im[m] * (1 - A[t]) + col[t] * A[t]
        else:
            sub[m] = zz[m]; img[y0:y1 + 1, x0:x1 + 1][m] = col[t]
    Image.fromarray((np.clip(img, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)).save(path, quality=88)

def views(objs, base, L=5.0, H=1.8, which=('front', 'rear', 'side'), fc=0.0, extra=None):
    T, C, A = tris_of(objs)
    # 1.8 m reference post + ground
    g = np.array([[(-6, -6, 0), (6, -6, 0), (6, 6, 0)], [(-6, -6, 0), (6, 6, 0), (-6, 6, 0)]], np.float32)
    px, py = -0.95, -(L / 2 + 0.7 + fc)
    post = []
    for (a, b) in (((px - 0.2, py, 0), (px + 0.2, py, 1.8)), ):
        post += [[(a[0], py, 0), (b[0], py, 0), (b[0], py, 1.8)], [(a[0], py, 0), (b[0], py, 1.8), (a[0], py, 1.8)], [(a[0], py, 0), (b[0], py, 1.8), (b[0], py, 0)], [(a[0], py, 0), (a[0], py, 1.8), (b[0], py, 1.8)]]
    T = np.concatenate([T, g, np.array(post, np.float32)]); C = np.concatenate([C, [(0.5, 0.42, 0.31)] * 2, [(0.2, 0.4, 0.6)] * 4]); A = np.concatenate([A, [1] * 6])
    d = max(L * 1.55, 6.0); tz = H * 0.42
    cams = {'front': ((-d * 0.62, -d * 0.80 - fc, 1.55), (0, -0.1 - fc, tz)), 'rear': ((d * 0.66, d * 0.78 - fc, 1.6), (0, 0.1 - fc, tz)), 'side': ((-d * 1.12, -fc, 1.45), (0, -fc, tz)),
            'top': ((0.01, -fc, d * 1.5), (0, -fc, 0)), 'under': ((-d * 0.5, -d * 0.6 - fc, 0.25), (0, -fc, 0.5)), 'face': ((0, -d * 0.9 - fc, 1.0), (0, -fc, 0.8)), 'tail': ((0, d * 0.9 - fc, 1.0), (0, -fc, 0.8))}
    if extra: cams.update(extra)
    for w in which:
        shot(T, C, A, cams[w][0], cams[w][1], f'{base}_{w}.jpg')
