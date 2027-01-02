"""Cloth atlas for moving robes: the shade of the folds and the sides was painted into the texture, and the sides have only a few texels (front and back
are projected), so a side that opens in a step showed black streaks. Softens that shade from the hip down and fills round the pieces with plain cloth:
python3 robe_tex.py [folder with the original pngs]"""
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, distance_transform_edt
from sheet import Data, OUT
S = sys.argv[1] if len(sys.argv) > 1 else OUT; D = Data(); load = lambda n: np.asarray(Image.open(f'{S}/{n}.png').convert('RGB')).astype(float) / 255
a, c, nm = load('people_cloth_a'), load('people_cloth_c'), load('people_cloth_a_n'); h, w = a.shape[:2]; body = {'thobe': 'man_young', 'galabeya': 'man_broad', 'abaya': 'woman_young'}
for g, b in body.items():
    pi = D.pi[g]; L = D.parts[pi]['lods'][0]; v = D.rec[D.bi[b], pi][0][0]; j = D.bodies[D.bi[b]]['j']; uv = L['uv'] * [w, h]; uv[:, 1] = h - uv[:, 1]; hip = j[0][1]
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int); x0, y0 = max(x0 - 6, 0), max(y0 - 6, 0); x1, y1 = min(x1 + 6, w), min(y1 + 6, h); im = Image.new('L', (w, h)); d = ImageDraw.Draw(im)
    for t in L['t']: d.polygon([tuple(q) for q in uv[t]], fill=255)
    inside = np.asarray(im) > 0
    f = np.polyfit(v[:, 1], uv[:, 1], 1); y = (np.arange(h) - f[1]) / f[0]; low = np.clip((hip + .05 - y) / .18, 0, 1); low = (low * low * (3 - 2 * low))[:, None] * np.ones((1, w)); edge = np.clip(distance_transform_edt(inside) / (w * .012), 0, 1); m = np.zeros((h, w)); m[y0:y1, x0:x1] = 1
    k = gaussian_filter(np.maximum(1 - inside, low * .80 + low * .2 * (1 - edge)) * 1.0, 1.5) * m
    k = np.maximum(k, (1 - np.clip(distance_transform_edt(inside) / (w * .004), 0, 1)) * m)
    g1 = gaussian_filter(a.mean(2), 1.0); target = .945 + (a.mean(2) - g1) * .8; new = a.mean(2) * (1 - k) + target * k; ratio = new / np.maximum(a.mean(2), .05)
    a = np.clip(a * ratio[..., None], 0, 1); c = np.clip(c * np.where(ratio > 1, np.minimum(ratio, 3.2), ratio)[..., None], 0, 1)
    kn = np.maximum(k * .55, np.maximum(1 - inside, (1 - edge)) * low * m)[..., None]; nm = nm * (1 - kn) + np.array([.5, .5, 1.0]) * kn; print(g, 'rect', x0, y0, x1, y1, 'stretch kept', round(float(ratio.max()), 1))
for n, x in (('people_cloth_a', a), ('people_cloth_c', c), ('people_cloth_a_n', nm)): Image.fromarray(np.round(x * 255).astype('u1')).save(f'{OUT}/{n}.png', optimize=True)
