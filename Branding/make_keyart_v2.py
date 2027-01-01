"""Mazraa key art v2: stills of our own game (footage frames), graded to the brand (ink shadows, sun-gold lights),
with bloom, horizon haze, vignette and grain. Run: python3 Branding/make_keyart_v2.py SRC.png OUT.jpg [sun_x sun_y] [crop_top]"""
import sys, numpy as np
from PIL import Image, ImageFilter

RAMP = [(0.00, (6, 11, 11)), (0.22, (22, 34, 36)), (0.42, (74, 58, 62)), (0.60, (170, 98, 70)), (0.78, (240, 160, 74)), (0.90, (250, 200, 112)), (1.00, (255, 240, 205))]

def ramp_lut():
    xs = np.array([p for p, _ in RAMP]) * 255.0; lut = np.zeros((256, 3), np.float32)
    for c in range(3): lut[:, c] = np.interp(np.arange(256), xs, [col[c] for _, col in RAMP])
    return lut

def grade(src, out, W=2560, H=1180, crop_top=0.13, mix=0.62, dark=0.86, flip=False, cool=0.85):
    im = Image.open(src).convert('RGB')
    k = W / im.width; im = im.resize((W, int(im.height * k)), Image.LANCZOS)
    top = int(im.height * crop_top); im = im.crop((0, top, W, top + H))
    if flip: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    a = np.asarray(im).astype(np.float32)
    lum = (a[..., 0] * 0.30 + a[..., 1] * 0.59 + a[..., 2] * 0.11)
    # S-curve on luminance, then the brand gradient map mixed with the picture's own colour
    l = lum / 255.0; l = np.clip((l - 0.08) / 0.84, 0, 1); l = l * l * (3 - 2 * l) * 0.55 + l * 0.45
    toned = ramp_lut()[np.clip(l * 255, 0, 255).astype(np.uint8)]
    own = a * (l / np.maximum(lum / 255.0, 1e-3))[..., None]
    g = toned * mix + np.clip(own, 0, 255) * (1 - mix)
    g *= dark
    # cool night-ink top of the sky, warm ground light: keeps two colours in the picture instead of one sepia wash
    ty = np.clip(1.0 - np.arange(H, dtype=np.float32) / (H * 0.42), 0, 1)[:, None, None] * cool
    g = g * (1 - ty) + (g * np.array([0.50, 0.74, 0.92], np.float32)) * ty
    # bloom: bright pass at quarter size
    q = Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)).resize((W // 4, H // 4), Image.BILINEAR)
    qa = np.asarray(q).astype(np.float32); ql = qa.max(axis=2)
    bp = np.clip((ql - 175) / 80.0, 0, 1)[..., None] * np.array([255, 196, 110], np.float32)
    b1 = Image.fromarray(bp.astype(np.uint8)).filter(ImageFilter.GaussianBlur(10)); b2 = Image.fromarray(bp.astype(np.uint8)).filter(ImageFilter.GaussianBlur(42))
    bloom = (np.asarray(b1.resize((W, H), Image.BILINEAR)).astype(np.float32) * 0.6 + np.asarray(b2.resize((W, H), Image.BILINEAR)).astype(np.float32) * 2.2)
    g = 255.0 - (255.0 - g) * (255.0 - np.clip(bloom, 0, 255)) / 255.0   # screen
    # horizon haze: a warm band where the brightest row sits
    rows = l.mean(axis=1); hy = int(np.argmax(np.convolve(rows[: int(H * 0.75)], np.ones(40) / 40, 'same')))
    yy = np.arange(H, dtype=np.float32); band = np.exp(-((yy - hy) / (H * 0.10)) ** 2) * 0.20
    g = g * (1 - band[:, None, None]) + np.array([236, 170, 110], np.float32) * band[:, None, None]
    # vignette
    xx = np.linspace(-1, 1, W, dtype=np.float32)[None, :]; y2 = np.linspace(-1, 1, H, dtype=np.float32)[:, None]
    v = 1.0 - 0.42 * np.clip((xx * xx * 0.75 + y2 * y2 * 0.9) - 0.25, 0, 1.2)
    g *= v[..., None]
    # grain
    rng = np.random.default_rng(7); g += rng.normal(0, 2.6, (H, W, 1)).astype(np.float32)
    Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)).save(out, quality=92)

def tractor():
    """Side silhouette of the game's open-cab tractor (drawn after our own screenshot 3_tractor_and_palms), about 4.4 x 3.5 units."""
    import os, sys
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from brandv2 import stroke, dot, arc
    from shapely.geometry import Polygon, box
    from shapely.ops import unary_union
    p = [dot(0, 1.0, 1.0), dot(2.85, 0.6, 0.6)]
    p.append(Polygon([(0.9, 1.15), (0.95, 2.02), (1.25, 2.12), (3.25, 2.0), (3.42, 1.85), (3.42, 1.2), (2.2, 0.75), (0.9, 0.8)]))   # hood and frame
    p.append(stroke(arc(0, 1.0, 1.22, 20, 165), 0.16, 'round'))                                   # rear fender
    p.append(stroke([(-0.78, 3.38), (1.55, 3.38)], 0.14, 'round'))                                 # sun roof
    p.append(stroke([(-0.62, 3.38), (-0.72, 1.7)], 0.09, 'round')); p.append(stroke([(1.4, 3.38), (1.28, 2.1)], 0.09, 'round'))
    p.append(stroke([(0.18, 2.2), (0.08, 2.85)], 0.2, 'round')); p.append(dot(0.06, 3.0, 0.17))    # driver
    p.append(stroke([(0.2, 2.45), (0.85, 2.5)], 0.1, 'round')); p.append(stroke([(1.0, 2.1), (0.86, 2.62)], 0.07, 'round'))   # arm, wheel
    p.append(stroke([(2.45, 2.0), (2.45, 2.95)], 0.09, 'round'))                                   # exhaust
    p.append(stroke([(-1.0, 1.0), (-1.75, 0.55), (-2.3, 0.55)], 0.1, 'round')); 
    for i in range(3): p.append(stroke([(-1.35 - i * 0.42, 0.85), (-1.5 - i * 0.42, 0.12), (-1.3 - i * 0.42, 0.0)], 0.1, 'round'))   # plough shares
    p.append(stroke([(-1.2, 0.9), (-2.4, 0.9)], 0.1, 'round'))
    return unary_union(p)

def add_tractor(path, x, base, height, flip=False):
    """Stand the tractor on the shore as a backlit silhouette, with its long shadow toward the viewer."""
    import os, sys
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from brandv2 import mask
    from shapely import affinity
    im = Image.open(path).convert('RGB'); W, H = im.size
    g = tractor(); x0, y0, x1, y1 = g.bounds
    if flip: g = affinity.scale(g, -1, 1, origin=((x0 + x1) / 2, 0))
    k = height / (y1 - y0)
    m = mask(g, (W, H), x - x0 * k, H - base - y0 * k, k)
    # shadow: the same shape flipped down and stretched, blurred
    sh = mask(affinity.scale(g, 1, -0.55, origin=(0, y0)), (W, H), x - x0 * k, H - base - y0 * k, k).filter(ImageFilter.GaussianBlur(5)).point(lambda v: int(v * 0.55))
    im.paste(Image.new('RGB', (W, H), (10, 13, 14)), (0, 0), sh)
    im.paste(Image.new('RGB', (W, H), (12, 16, 16)), (0, 0), m.filter(ImageFilter.GaussianBlur(0.7)))
    im.save(path, quality=92)

if __name__ == '__main__':
    grade(sys.argv[1], sys.argv[2], crop_top=float(sys.argv[3]) if len(sys.argv) > 3 else 0.13, mix=float(sys.argv[4]) if len(sys.argv) > 4 else 0.62, dark=float(sys.argv[5]) if len(sys.argv) > 5 else 0.86)
