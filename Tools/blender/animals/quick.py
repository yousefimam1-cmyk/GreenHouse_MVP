"""Fast look at a sculpt without Blender: python quick.py horse camel ... -> /tmp/an/quick_<name>.png (numpy z-buffer)."""
import sys, numpy as np, time
from sculpt import *; import species
from PIL import Image
def raster(V, F, C, yaw, pitch, W=520, H=460, box=None, light=(.45, .75, .5)):
    cy, sy, cp, sp = np.cos(yaw), np.sin(yaw), np.cos(pitch), np.sin(pitch)
    R = np.array([[cy, 0, -sy], [0, 1, 0], [sy, 0, cy]]); R = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ R
    lo, hi = box if box is not None else (V.min(0), V.max(0)); c = (lo + hi) / 2; Q = (V - c) @ R.T; s = min(W, H) * .92 / np.linalg.norm(hi - lo) * 1.22
    X = np.stack([W / 2 + Q[:, 0] * s, H / 2 - Q[:, 1] * s, Q[:, 2]], 1); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); vn = np.zeros_like(V); [np.add.at(vn, F[:, i], fn) for i in range(3)]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    l = np.array(light); l = l / np.linalg.norm(l); L = R.T @ l; sh = .30 + .78 * np.clip(vn @ L, 0, 1) + .12 * vn[:, 1]
    img = np.full((H, W, 3), .80); Z = np.full((H, W), -1e9); col = C * sh[:, None]
    T = X[F]; area = (T[:, 1, 0] - T[:, 0, 0]) * (T[:, 2, 1] - T[:, 0, 1]) - (T[:, 1, 1] - T[:, 0, 1]) * (T[:, 2, 0] - T[:, 0, 0])
    for f in np.nonzero(area < 0)[0]:
        t = T[f]; x0, x1 = max(0, int(t[:, 0].min())), min(W - 1, int(t[:, 0].max()) + 1); y0, y1 = max(0, int(t[:, 1].min())), min(H - 1, int(t[:, 1].max()) + 1)
        if x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); a = area[f]
        w1 = ((gx - t[0, 0]) * (t[2, 1] - t[0, 1]) - (gy - t[0, 1]) * (t[2, 0] - t[0, 0])) / a; w2 = ((t[1, 0] - t[0, 0]) * (gy - t[0, 1]) - (t[1, 1] - t[0, 1]) * (gx - t[0, 0])) / a; w0 = 1 - w1 - w2
        z = w0 * t[0, 2] + w1 * t[1, 2] + w2 * t[2, 2]; m = (w0 >= -1e-3) & (w1 >= -1e-3) & (w2 >= -1e-3) & (z > Z[y0:y1 + 1, x0:x1 + 1])
        Z[y0:y1 + 1, x0:x1 + 1][m] = z[m]; img[y0:y1 + 1, x0:x1 + 1][m] = (w0[..., None] * col[F[f, 0]] + w1[..., None] * col[F[f, 1]] + w2[..., None] * col[F[f, 2]])[m]
    return img
def build(name, vox=None, wing=False):
    m = species.ALL[name](); L = max(np.ptp([b[0][2] for b in m.bones.values()]) * 1.15, .05); V, F = polygonise(m, vox or L / 150)
    parts = [(V, F, None, 'body')]
    for p in m.extra:
        if p[3] in ('wing', 'wingc') and not wing: continue
        parts.append((p[0], fix_winding(p[0], p[1]), p[2], p[3]))
    e, r = m.eye; parts += [(*ball(e * [s, 1, 1], r, 'head', 'eye')[:2], 'head', 'eye') for s in (1, -1)]
    return m, parts
def colours(m, parts, rnd=''):
    C = []
    for V, F, b, tag in parts:
        if tag == 'eye': C.append(np.tile([.05, .04, .035], (len(V), 1))); continue
        if tag == 'body': W = m.weights(V, .02 * m.meta['size'] + .002); N = m.grad(V)
        else:
            W = np.zeros((len(V), len(m.order))); W[:, m.order.index(b)] = 1; fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); N = np.zeros_like(V); [np.add.at(N, F[:, i], fn) for i in range(3)]; N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
        C.append(m.coat(V, N, {n: W[:, i] for i, n in enumerate(m.order)}, tag, rnd))
    return C
if __name__ == '__main__':
    import os; os.makedirs('/tmp/an', exist_ok=True)
    todo = open('/tmp/an_list').read().split() if os.path.exists('/tmp/an_list') else sys.argv[1:]
    for name in todo:
      try:
        t = time.time(); wing = name.endswith('+'); name = name.rstrip('+'); m, parts = build(name, wing=wing); C = colours(m, parts, getattr(m, 'variants', [''])[0]); off = 0; Vs, Fs = [], []
        for V, F, _, _ in parts: Vs.append(V); Fs.append(F + off); off += len(V)
        V, F, C = np.vstack(Vs), np.vstack(Fs), np.vstack(C); hd = np.array(m.eye[0]) * [0, 1, 1]; hs = np.linalg.norm(m.bones['head'][1] - m.bones['head'][0]) * 1.1
        ims = [raster(V, F, C, np.pi / 2, .0), raster(V, F, C, .75, .18), raster(V, F, C, .75, .1, box=(hd - hs, hd + hs), W=460), raster(V, F, C, 0, .0, W=300, box=(V.min(0), V.max(0)))]
        Image.fromarray((np.clip(np.hstack(ims), 0, 1) * 255).astype('uint8')).save(f'/tmp/an/quick_{name}.png'); print(name, len(F), round(time.time() - t, 1), 's', V.min(0).round(2), V.max(0).round(2), flush=True)
      except Exception as ex:
        import traceback; traceback.print_exc()
