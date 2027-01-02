"""One pass over baked house sheets: occlusion no longer bleeds over the island edges, window panes read as dusty glass, not as holes.
python3 fix_houses8.py NAME...  (bake8 does the first part itself now)"""
import sys, os, glob; import numpy as np; from PIL import Image, ImageFilter
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); D = os.path.join(ROOT, 'Assets/Resources/Models/Mazraa/House')
lin = lambda a: np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4).astype(np.float32); srgb = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * np.power(np.maximum(a, 1e-6), 1 / 2.4) - .055)
T3 = np.array([.85, 1, 1.1], np.float32); up = lambda a: np.repeat(np.repeat(a, 2, 0), 2, 1)
for n in sys.argv[1:]:
    p = os.path.join(D, 'Textures', n + '_d.jpg'); q = os.path.join(D, 'Textures', n + '_m.png'); d = np.asarray(Image.open(p).convert('RGB')); m = np.asarray(Image.open(q)).copy(); s = d.shape[0]
    a = (m[..., 1] / 255. - .15) / .85; h = s // 2; cov = d.reshape(h, 2, h, 2, 3).max((1, 3, 4)) > 17; b = np.asarray(Image.fromarray((cov * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s / 1100)), np.float32) / 255
    new = np.clip((np.clip((a * .88 + .06) / np.maximum(b, .25), 0, 1) - .06) / .88, 0, 1); new = np.where(a > .985, 1, np.maximum(new, a)); f = lambda x: 1 - (1 - up(x)[..., None]) * .42 * T3
    c = lin(d / 255.) * f(new) / f(a); m[..., 1] = (np.clip(new * .85 + .15, 0, 1) * 255).astype(np.uint8)
    g = up((m[..., 3] > 140) & cov) & (d.max(-1) < 75); c = np.where(g[..., None], c * 2.2 + np.array([.016, .020, .024], np.float32), c)
    Image.fromarray((np.clip(srgb(np.clip(c, 0, 1)), 0, 1) * 255 + .5).astype(np.uint8)).save(p, quality=90, subsampling=0); Image.fromarray(m).save(q)
    t = open(os.path.join(D, 'Materials', n + '.mat')).read().replace('- _AORemapMin: 0\n', '- _AORemapMin: 1\n'); open(os.path.join(D, 'Materials', n + '.mat'), 'w').write(t)
    for e in ('_mid', '_far'):
        r = os.path.join(D, 'Textures', n + e + '_d.jpg')
        if os.path.exists(r): x = np.asarray(Image.open(r).convert('RGB')); k = (x.max(-1) < 44) & (x.max(-1) > 16); y = lin(x / 255.); y = np.where(k[..., None], y * 2.2 + np.array([.016, .020, .024], np.float32), y); Image.fromarray((np.clip(srgb(y), 0, 1) * 255 + .5).astype(np.uint8)).save(r, quality=90, subsampling=0)
    print(n, 'panes %.3f' % g.mean(), 'edge occlusion %.3f' % (new - a).mean(), flush=True)
