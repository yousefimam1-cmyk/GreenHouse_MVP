"""Original painted patterns drawn with PIL (no copied art): Najdi-style painted doors and shutters, woven stripe cloth,
Delta painted shutters. Colours are sRGB."""
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

RED, YEL, GRN, BLU, BLK, WHT = (176, 52, 40), (226, 168, 48), (58, 124, 78), (46, 96, 150), (44, 34, 30), (236, 226, 204)
TMP = "/tmp/mz/patterns"


def _wood(w, h, base, rnd, plank=None, horizontal=False):
    im = Image.new("RGB", (w, h), base)
    d = ImageDraw.Draw(im)
    n = (w if not horizontal else h)
    for i in range(n * 3):
        x = rnd.randrange(n); k = rnd.uniform(0.82, 1.14); L = rnd.randrange(h // 6, h) if not horizontal else rnd.randrange(w // 6, w)
        c = tuple(min(255, int(v * k)) for v in base)
        if horizontal:
            x0 = rnd.randrange(w); d.line([(x0, x), (x0 + L, x)], fill=c)
        else:
            y0 = rnd.randrange(h); d.line([(x, y0), (x, y0 + L)], fill=c)
    im = im.filter(ImageFilter.GaussianBlur(0.6))
    d = ImageDraw.Draw(im)
    if plank:
        dark = tuple(int(v * 0.45) for v in base)
        for i in range(1, plank):
            if horizontal:
                y = i * h // plank; d.line([(0, y), (w, y)], fill=dark, width=max(2, h // 160))
            else:
                x = i * w // plank; d.line([(x, 0), (x, h)], fill=dark, width=max(2, w // 90))
    return im


def _tri_band(d, x0, y0, x1, y1, n, c1, c2, up=True):
    d.rectangle([x0, y0, x1, y1], fill=c2)
    w = (x1 - x0) / n
    for i in range(n):
        a = x0 + i * w
        pts = [(a, y1), (a + w, y1), (a + w / 2, y0)] if up else [(a, y0), (a + w, y0), (a + w / 2, y1)]
        d.polygon(pts, fill=c1)


def _rosette(d, cx, cy, r, cols, petals=8):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=cols[0], outline=BLK, width=max(1, int(r * 0.08)))
    for i in range(petals):
        a = 2 * math.pi * i / petals
        b = a + math.pi / petals
        d.polygon([(cx, cy), (cx + r * 0.92 * math.cos(a - 0.2), cy + r * 0.92 * math.sin(a - 0.2)),
                   (cx + r * 0.92 * math.cos(a + 0.2), cy + r * 0.92 * math.sin(a + 0.2))], fill=cols[1 + i % 2])
    d.ellipse([cx - r * 0.3, cy - r * 0.3, cx + r * 0.3, cy + r * 0.3], fill=cols[3], outline=BLK)
    d.ellipse([cx - r * 0.1, cy - r * 0.1, cx + r * 0.1, cy + r * 0.1], fill=BLK)


def _wear(im, rnd, amount=0.25, base=None):
    """Sun-worn paint: speckle the wood back through."""
    w, h = im.size
    px = im.load()
    under = _wood(w, h, base or (138, 92, 54), rnd).load()
    noise = Image.effect_noise((w, h), 64).filter(ImageFilter.GaussianBlur(2.2)).load()
    for y in range(h):
        for x in range(w):
            if noise[x, y] > 128 + (1 - amount) * 46:
                px[x, y] = under[x, y]
    return im.filter(ImageFilter.GaussianBlur(0.5))


def najdi_door(name, w=384, h=768, seed=1, accent=RED, leaves=1, wood=(128, 84, 50)):
    """Plank door with painted bands of triangles, rosettes and dot rows. Returns the file path."""
    rnd = random.Random(seed)
    im = _wood(w, h, wood, rnd, plank=5)
    d = ImageDraw.Draw(im)
    m = w // 14
    bh = h // 16
    cols = [accent, YEL, GRN, BLU]
    # top and bottom triangle bands
    _tri_band(d, m, m, w - m, m + bh, 9, accent, YEL, True)
    _tri_band(d, m, h - m - bh, w - m, h - m, 9, accent, YEL, False)
    d.rectangle([m, m + bh, w - m, m + bh + bh // 4], fill=BLK)
    d.rectangle([m, h - m - bh - bh // 4, w - m, h - m - bh], fill=BLK)
    # three cross bars with studs
    for k, fy in enumerate((0.27, 0.52, 0.77)):
        y = int(h * fy)
        d.rectangle([0, y - bh // 2, w, y + bh // 2], fill=tuple(int(v * 0.62) for v in wood), outline=BLK, width=2)
        _tri_band(d, m, y - bh // 4, w - m, y + bh // 4, 14, cols[(k + 2) % 4], cols[(k + 1) % 4], k % 2 == 0)
        for i in range(6):
            x = m + (w - 2 * m) * (i + 0.5) / 6
            d.ellipse([x - 5, y - bh // 2 - 3, x + 5, y - bh // 2 + 7], fill=(70, 62, 58), outline=BLK)
    # rosettes between the bars
    r = w * 0.19
    for k, fy in enumerate((0.165, 0.395, 0.645, 0.868)):
        cy = h * fy
        if k in (0, 3):
            for cx in (w * 0.3, w * 0.7):
                _rosette(d, cx, cy, r * 0.6, [YEL, accent, BLU, GRN])
        else:
            _rosette(d, w * 0.5, cy, r, [YEL, accent, GRN, BLU] if k == 1 else [WHT, BLU, accent, YEL], 10)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    x, y = w * 0.5 + sx * w * 0.33, cy + sy * h * 0.075
                    d.polygon([(x, y - 14), (x + 12, y), (x, y + 14), (x - 12, y)], fill=cols[(k + sx + 2) % 4], outline=BLK)
    if leaves == 2:
        d.line([(w // 2, 0), (w // 2, h)], fill=BLK, width=5)
    # ring handle
    hx, hy = (w * 0.84, h * 0.52) if leaves == 1 else (w * 0.56, h * 0.52)
    d.ellipse([hx - 14, hy + 16, hx + 14, hy + 44], outline=(60, 54, 50), width=5)
    im = _wear(im, rnd, 0.22, wood)
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, name + ".png"); im.save(p)
    return p


def najdi_shutter(name, w=256, h=256, seed=2, accent=BLU):
    rnd = random.Random(seed)
    wood = (120, 80, 48)
    im = _wood(w, h, wood, rnd, plank=3)
    d = ImageDraw.Draw(im)
    m = w // 10
    d.rectangle([m, m, w - m, h - m], outline=BLK, width=4)
    _tri_band(d, m + 4, m + 4, w - m - 4, m + h // 7, 6, accent, YEL, True)
    _tri_band(d, m + 4, h - m - h // 7, w - m - 4, h - m - 4, 6, accent, YEL, False)
    _rosette(d, w / 2, h / 2, w * 0.22, [YEL, RED, GRN, accent])
    d.line([(w // 2, 0), (w // 2, h)], fill=BLK, width=4)
    im = _wear(im, rnd, 0.2, wood)
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, name + ".png"); im.save(p)
    return p


def stripe_cloth(name, w=512, h=512, seed=3, palette=None, rows=None):
    """Woven stripe cloth in the spirit of Bedouin weaving, with an original sequence of small geometric rows.
    Stripes run along X (v = across the stripes). Tileable in both directions."""
    rnd = random.Random(seed)
    pal = palette or [(150, 40, 34), (38, 30, 28), (232, 222, 200), (214, 120, 40), (150, 40, 34)]
    im = Image.new("RGB", (w, h), pal[0])
    d = ImageDraw.Draw(im)
    seq = rows or [("plain", 0, 44), ("line", 1, 8), ("tri", 2, 30), ("line", 1, 8), ("plain", 3, 16), ("dia", 2, 44), ("plain", 3, 16),
                   ("line", 1, 8), ("hour", 2, 30), ("line", 1, 8), ("plain", 0, 60), ("line", 2, 5), ("plain", 1, 34), ("dots", 2, 14),
                   ("plain", 1, 34), ("line", 2, 5), ("plain", 0, 40), ("line", 3, 6), ("zig", 2, 36), ("line", 3, 6)]
    tot = sum(s[2] for s in seq)
    y = 0.0
    for kind, ci, hh in seq:
        y0, y1 = int(y * h / tot), int((y + hh) * h / tot)
        c = pal[ci]; bg = pal[1] if ci != 1 else pal[0]
        n = 16
        cw = w / n
        if kind in ("plain", "line"):
            d.rectangle([0, y0, w, y1], fill=c)
        else:
            d.rectangle([0, y0, w, y1], fill=bg)
            for i in range(n):
                a = i * cw; mid = (y0 + y1) / 2
                if kind == "tri":
                    d.polygon([(a, y1), (a + cw, y1), (a + cw / 2, y0)], fill=c)
                elif kind == "dia":
                    d.polygon([(a + cw / 2, y0 + 2), (a + cw - 2, mid), (a + cw / 2, y1 - 2), (a + 2, mid)], fill=c)
                    d.polygon([(a + cw / 2, mid - 6), (a + cw / 2 + 6, mid), (a + cw / 2, mid + 6), (a + cw / 2 - 6, mid)], fill=pal[3])
                elif kind == "hour":
                    d.polygon([(a + 2, y0), (a + cw - 2, y0), (a + cw / 2, mid)], fill=c)
                    d.polygon([(a + 2, y1), (a + cw - 2, y1), (a + cw / 2, mid)], fill=pal[3])
                elif kind == "dots":
                    d.ellipse([a + cw / 2 - 4, mid - 4, a + cw / 2 + 4, mid + 4], fill=c)
                elif kind == "zig":
                    d.line([(a, y1 - 3), (a + cw / 2, y0 + 3), (a + cw, y1 - 3)], fill=c, width=6)
        y += hh
    # weave: fine thread lines
    px = im.load()
    for yy in range(h):
        for xx in range(w):
            k = 0.9 + 0.1 * ((xx + yy) % 2) + rnd.uniform(-0.04, 0.04)
            r, g, b = px[xx, yy]
            px[xx, yy] = (int(r * k), int(g * k), int(b * k))
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, name + ".png"); im.save(p)
    return p


def delta_shutter(name, w=256, h=384, seed=5, col=(54, 128, 120)):
    """Louvred painted shutter (two leaves) for the Delta houses."""
    rnd = random.Random(seed)
    im = _wood(w, h, col, rnd)
    d = ImageDraw.Draw(im)
    dark = tuple(int(v * 0.55) for v in col); lite = tuple(min(255, int(v * 1.2)) for v in col)
    for leaf in range(2):
        x0 = leaf * w // 2 + 8; x1 = (leaf + 1) * w // 2 - 8
        d.rectangle([x0, 10, x1, h - 10], outline=dark, width=5)
        for i in range(14):
            y = 26 + i * (h - 52) / 14
            d.rectangle([x0 + 10, y, x1 - 10, y + 5], fill=dark)
            d.line([(x0 + 10, y + 8), (x1 - 10, y + 8)], fill=lite, width=2)
    d.line([(w // 2, 0), (w // 2, h)], fill=(30, 40, 40), width=4)
    im = _wear(im, rnd, 0.14, (150, 130, 100))
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, name + ".png"); im.save(p)
    return p


def delta_door(name, w=320, h=640, seed=6, col=(52, 110, 140)):
    """Panelled painted two-leaf door with a fan light, Delta village style."""
    rnd = random.Random(seed)
    im = _wood(w, h, col, rnd)
    d = ImageDraw.Draw(im)
    dark = tuple(int(v * 0.55) for v in col); lite = tuple(min(255, int(v * 1.25)) for v in col)
    for leaf in range(2):
        x0 = leaf * w // 2 + 10; x1 = (leaf + 1) * w // 2 - 10
        for (a, b) in ((0.06, 0.30), (0.34, 0.62), (0.66, 0.94)):
            d.rectangle([x0, h * a, x1, h * b], outline=dark, width=5)
            d.rectangle([x0 + 10, h * a + 10, x1 - 10, h * b - 10], outline=lite, width=2)
        cx = (x0 + x1) / 2
        d.polygon([(cx, h * 0.42), (cx + 16, h * 0.48), (cx, h * 0.54), (cx - 16, h * 0.48)], fill=(226, 190, 90), outline=dark)
    d.line([(w // 2, 0), (w // 2, h)], fill=(26, 34, 40), width=5)
    d.ellipse([w / 2 + 10, h * 0.5 - 8, w / 2 + 26, h * 0.5 + 8], fill=(190, 160, 80), outline=(40, 30, 20))
    im = _wear(im, rnd, 0.16, (140, 120, 96))
    os.makedirs(TMP, exist_ok=True)
    p = os.path.join(TMP, name + ".png"); im.save(p)
    return p


if __name__ == "__main__":
    ps = [najdi_door("t_door"), najdi_door("t_door2", seed=4, accent=BLU, leaves=2), najdi_shutter("t_sh"), stripe_cloth("t_cloth"), delta_shutter("t_dsh"), delta_door("t_dd")]
    S = Image.new("RGB", (1800, 780), (30, 30, 30)); x = 0
    for p in ps:
        im = Image.open(p); im.thumbnail((400, 768)); S.paste(im, (x, 0)); x += im.size[0] + 10
    S.save("/tmp/mz/patterns.jpg")
