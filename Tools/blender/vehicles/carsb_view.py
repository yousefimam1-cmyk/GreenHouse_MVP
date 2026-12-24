"""carsb_view: tiny software viewer (numpy z-buffer, one core, seconds) for shape checks without a render job."""
from carsb_kit import *
def view(car, path, wheels, cams=('front', 'rear', 'side', 'top'), L=5.0, zc=.9, size=(900, 520), hide=(), tex=None):
    """tex: RGB float atlas (v up); then chunks need atlas UVs (after carsb_out.pack)"""
    from PIL import Image
    tris = []
    for c in car.chunks:
        if c.look == 'glass' or c.look in ('head',) or c.obj in hide: al = .45
        else: al = 1
        rgb = {'glass': (.10, .14, .15), 'head': (.8, .85, .85), 'tail': (.6, .03, .03), 'amber': (.9, .4, .05), 'white': (.8, .8, .8), 'plate': (.9, .88, .8)}.get(c.look) or car.looks[c.look][1]
        off = [np.array(p) for k, p in wheels.items() if wheel_obj(car.chunks, k, p) == c.obj] if c.obj.startswith('Wheel') else [np.zeros(3)]
        for o in off: tris.append((c.V[c.F] + o, c.N[c.F], np.array(rgb), al, c.look in ('chrome', 'glass', 'paint', 'paint2', 'paint3', 'paint4'), c.UV[c.F] if tex is not None and car.looks[c.look][0] in ('VPaint', 'VTrim', 'VMetal') else None))
    ims = []; W, H = size
    for cn in cams:
        D = max(L * 1.75, 4.2); p, t = {'front': ((D*.6, D*.86, 1.6), (.1, 0, zc)), 'rear': ((D*.6, -D*.86, 1.6), (.1, 0, zc)), 'side': ((D*1.12, 0, 1.6), (0, 0, zc)), 'left': ((-D*.6, D*.86, 1.6), (0, 0, zc)), 'lside': ((-D*1.12, 0, 1.6), (0, 0, zc)),
                 'top': ((D*.5, D*.6, D*.85), (0, 0, zc)), 'face': ((D*.10, D*.62, 1.1), (0, L*.3, zc*.85)), 'wheel': ((D*.36, D*.36, .6), (.6, L*.27, .5)), 'tail': ((D*.12, -D*.62, 1.2), (0, -L*.3, zc*.9))}[cn]
        p, t = np.array(p), np.array(t); f = t - p; f /= np.linalg.norm(f); r = np.cross(f, [0, 0, 1.]); r /= np.linalg.norm(r); u = np.cross(r, f); fo = 50 / 36 * W
        zb = np.full((H, W), 1e9); im = np.zeros((H, W, 3)); im[:] = (.62, .70, .80); hor = int(H/2 + fo * (f[2] / (f @ [f[0], f[1], 0] if 0 else np.hypot(f[0], f[1])))); im[max(hor, 0):] = (.60, .50, .38)
        sun = np.array([.45, .35, .82]); sun /= np.linalg.norm(sun); order = sorted(tris, key=lambda a: -a[3])
        for V, N, rgb, al, gl, U in order:
            q = V.reshape(-1, 3) - p; z = q @ f; sx = (W/2 + fo * (q @ r) / z).reshape(-1, 3); sy = (H/2 - fo * (q @ u) / z).reshape(-1, 3); z = z.reshape(-1, 3)
            ar = (sx[:, 1]-sx[:, 0])*(sy[:, 2]-sy[:, 0]) - (sx[:, 2]-sx[:, 0])*(sy[:, 1]-sy[:, 0])
            for i in np.nonzero(ar < -1e-3)[0]:
                a, b = sx[i], sy[i]; x0, x1 = max(int(a.min()), 0), min(int(a.max()) + 2, W); y0, y1 = max(int(b.min()), 0), min(int(b.max()) + 2, H)
                if x0 >= x1 or y0 >= y1: continue
                X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); d = ar[i]
                w1 = ((X - a[0])*(b[2]-b[0]) - (a[2]-a[0])*(Y - b[0])) / d; w2 = ((a[1]-a[0])*(Y - b[0]) - (X - a[0])*(b[1]-b[0])) / d; w0 = 1 - w1 - w2
                m = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4); zz = 1 / (w0 / z[i, 0] + w1 / z[i, 1] + w2 / z[i, 2]); m &= zz < zb[y0:y1, x0:x1]
                if not m.any(): continue
                n = w0[m][:, None] * N[i, 0] + w1[m][:, None] * N[i, 1] + w2[m][:, None] * N[i, 2]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
                k = .38 + .22 * n[:, 2] + .62 * np.clip(n @ sun, 0, 1); 
                if U is not None:
                    uv = (w0[m]*zz[m]/z[i, 0])[:, None] * U[i, 0] + (w1[m]*zz[m]/z[i, 1])[:, None] * U[i, 1] + (w2[m]*zz[m]/z[i, 2])[:, None] * U[i, 2]; Z = tex.shape[0]; ij = np.clip((uv * Z).astype(int), 0, Z - 1); rgb = tex[ij[:, 1], ij[:, 0]]
                col = rgb * k[:, None]
                if gl: # fake sky reflection so surface flow can be judged
                    rv = f - 2 * (n @ f)[:, None] * n; s = np.clip(rv[:, 2] * 3 + .3, 0, 1); fr = .10 + .5 * (1 - np.abs(n @ f)) ** 3; col = col * (1 - fr[:, None]) + (s[:, None] * np.array([.85, .92, 1.]) + (1 - s[:, None]) * np.array([.35, .28, .2])) * fr[:, None]
                S = im[y0:y1, x0:x1]; S[m] = S[m] * (1 - al) + col * al
                if al == 1: zb[y0:y1, x0:x1][m] = zz[m]
        ims.append((np.clip(im, 0, 1) ** .85 * 255).astype(np.uint8))
    k = 2 if len(ims) > 1 else 1; rows = [np.concatenate(ims[i:i + k] + [np.zeros_like(ims[0])] * (k - len(ims[i:i + k])), 1) for i in range(0, len(ims), k)]
    Image.fromarray(np.concatenate(rows)).save(path, quality=90)
if __name__ == '__main__':
    import sys, importlib, time; from collections import Counter
    m = importlib.import_module(sys.argv[1]); cams = sys.argv[2].split(',') if len(sys.argv) > 2 else ('front', 'rear', 'side', 'top'); lods = [int(x) for x in (sys.argv[3] if len(sys.argv) > 3 else '0').split(',')]
    for l in lods:
        t = time.time(); c = Car(sys.argv[1], l); m.body(c); W = m.WHEELS; k = Counter()
        for q in c.chunks: k[q.name.split(':')[0].split('.')[0]] += len(q.F) * (sum(wheel_obj(c.chunks, a, b) == q.obj for a, b in W.items()) if q.obj.startswith('Wheel') else 1)
        print('lod', l, 'tris', sum(k.values()), k.most_common(22), f'{time.time()-t:.1f}s'); view(c, f'/tmp/cb/{sys.argv[1]}_v{l}.jpg', W, cams, getattr(m, 'LEN', 4.6), getattr(m, 'ZC', .8)); print(f'{time.time()-t:.1f}s')

def textured(id, mod, tag=None, cams=('front', 'rear', 'side', 'left')):
    """view with the saved albedo; repeats the packing so UVs match the saved atlas"""
    import json; from PIL import Image; from carsb_out import pack, ROOT, RES
    d = f'{ROOT}/{RES}/{id}/{tag or id}_Albedo.png'; im = np.asarray(Image.open(d).convert('RGB'), float)[::-1] / 255
    c = Car(id, 0); mod.body(c); pack([c], im.shape[0]); view(c, f'/tmp/cb/{tag or id}_tex.jpg', mod.WHEELS, cams, mod.LEN, mod.ZC, tex=im)
