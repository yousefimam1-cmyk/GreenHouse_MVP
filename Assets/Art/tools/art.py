"""Wall pictures without text: overlapping lens circles in the shop palette. -> Textures/art1_c.jpg (16:9), art2_c.jpg (3:4)"""
import os
import numpy as np
from PIL import Image
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Textures')
SAND, CLAY, GREEN, CREAM, SKY = (np.array(c, float) for c in ((222, 200, 168), (190, 106, 74), (30, 72, 55), (240, 232, 216), (150, 178, 176)))
def art(name, w, h, rings, seed):
    y, x = np.mgrid[0:h, 0:w] / h
    im = np.broadcast_to(CREAM, (h, w, 3)).copy(); im -= (y * 14)[..., None]
    for cx, cy, r, col, a in rings:
        d = np.hypot(x - cx, y - cy); m = np.clip((r - d) * h / 2 + .5, 0, 1); shade = .9 + .2 * np.clip((y - cy + r) / (2 * r), 0, 1)
        im = im * (1 - (m * a)[..., None]) + col * shade[..., None] * (m * a)[..., None]
        line = np.clip(1 - np.abs(d - r * .86) * h / 2.5, 0, 1) * .35; im = im * (1 - line[..., None]) + CREAM * line[..., None]
    g = np.random.default_rng(seed).normal(0, 3.2, (h, w, 1)); Image.fromarray(np.clip(im + g, 0, 255).astype('uint8')).save(f'{OUT}/{name}_c.jpg', quality=90)
art('art1', 2048, 1152, [(.52, .62, .46, GREEN, 1), (1.16, .5, .4, CLAY, .88), (.85, .86, .2, SAND, .95), (1.5, .26, .17, SKY, .9), (1.62, .8, .1, GREEN, .9)], 1)
art('art2', 1152, 1536, [(.36, .36, .28, CLAY, 1), (.5, .66, .26, GREEN, .88), (.2, .74, .1, SAND, .95)], 2)
