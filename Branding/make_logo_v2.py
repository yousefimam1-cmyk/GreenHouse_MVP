"""Mazraa logo v2: three directions of custom lettering (Arabic المزرعة, English MAZRAA), contact sheet, final files.
Run: python3 Branding/make_logo_v2.py sheet|final   (see brandv2.py for what it needs)."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from brandv2 import *
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE)
TAJ = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts', 'Tajawal-Bold.ttf')


def qarc(cx, cy, r, a0, a1): return arc(cx, cy, r, a0, a1, 64)


# ---------------------------------------------------------------- direction A: "Ufuq" (horizon), drawn from strokes
def ar_ufuq(t=0.92, H=5.2, cut=0.0, R=1.75):
    """المزرعة as one heavy geometric line on a flat baseline (the horizon); the dot of the zay is the sun.
    x runs left, written right to left; returns (body, dots, sun)."""
    def S(pts, cap='flat'): return stroke([(-d, y) for d, y in pts], t, cap)
    h = t / 2
    p = []
    p.append(S([(0.5, -h), (0.5, H)]))                                   # alif
    p.append(S([(2.25, H), (2.25, 0)])); p.append(dot(-2.25, 0, h))       # lam, soft outer corner
    p.append(S([(2.25, 0), (6.55, 0)]))                                   # baseline through the meem to the zay
    p.append(Point(-4.4, 0.55).buffer(1.3, resolution=64).difference(Point(-4.4, 0.6).buffer(0.36, resolution=48)))   # meem
    zx = 6.55
    p.append(stroke([(-zx + h, 0)] + qarc(-zx - R, 0, R, 0, -90), t, 'flat')); p.append(dot(-zx, 0, h))   # zay, joined
    rx = 9.75
    p.append(stroke([(-rx, 1.25)] + qarc(-rx - R, 0, R, 0, -90), t, 'flat'))                              # reh
    cx = 13.35; r = 1.12
    p.append(stroke(qarc(-cx, r, r, 42, 270), t, 'flat'))                                                 # ain head
    lx = cx + 3.45
    p.append(S([(cx - 1.5, 0), (lx, 0)]))
    p.append(Point(-lx, 0.92).buffer(1.38, resolution=64).difference(Point(-lx, 0.98).buffer(0.5, resolution=48)))  # teh marbuta
    body = unary_union(p)
    if cut > 0:   # slanted tops of the two tall strokes
        for d in (0.5, 2.25):
            body = body.difference(Polygon([(-d - h - 0.01, H - cut), (-d + h + 0.01, H), (-d + h + 0.01, H + 3), (-d - h - 0.01, H + 3)]))
    dots = unary_union([dot(-lx - 0.6, 3.15, 0.47), dot(-lx + 0.6, 3.15, 0.47)])
    sun = dot(-zx - 0.95, 1.85, 0.6)
    return body, dots, sun


def en_ufuq(t=0.92, H=4.3, gap=0.95, bar=False, sun_a=2, mdrop=0.0):
    """MAZRAA in the same line weight: straight strokes, flat cuts, round bowl; returns (body, sun)."""
    box_ = lambda x0, x1: box(x0 - 3, 0, x1 + 3, H)
    def M(x):
        w = 5.3; g = stroke([(x + t / 2, -1), (x + t / 2, H + 1)], t, 'flat').union(stroke([(x + w - t / 2, -1), (x + w - t / 2, H + 1)], t, 'flat'))
        v = stroke([(x + t * 0.55, H + 0.62), (x + w / 2, 0.42 + mdrop), (x + w - t * 0.55, H + 0.62)], t * 0.94, 'flat', 'mitre')
        return g.union(v).intersection(box(x, 0, x + w, H)), w
    def A(x, sun=False):
        w = 4.7; s = (H + 2) / H
        g = stroke([(x + t * 0.52 - (w / 2 - t * 0.52) * (s - 1) * 0.5, -1), (x + w / 2, H + 0.62), (x + w - t * 0.52 + (w / 2 - t * 0.52) * (s - 1) * 0.5, -1)], t, 'flat', 'mitre')
        g = g.intersection(box(x - 1, 0, x + w + 1, H))
        if bar: g = g.union(stroke([(x + 1.2, 1.15), (x + w - 1.2, 1.15)], t * 0.8, 'flat'))
        return g, w, (dot(x + w / 2, 0.62, 0.62) if sun else None)
    def Z(x):
        w = 3.9
        g = stroke([(x, H - t / 2), (x + w, H - t / 2)], t, 'flat').union(stroke([(x, t / 2), (x + w, t / 2)], t, 'flat'))
        dx = t * 1.28; d = Polygon([(x + w, H - t), (x + w - dx, H - t), (x, t), (x + dx, t)])
        return g.union(d), w
    def R_(x):
        w = 3.9; r = (H * 0.56 - t) / 2 + t / 2; cy = H - t / 2 - r
        g = stroke([(x + t / 2, 0), (x + t / 2, H)], t, 'flat')
        g = g.union(stroke([(x + t / 2, H - t / 2), (x + w - t / 2 - r, H - t / 2)] + qarc(x + w - t / 2 - r, cy, r, 90, -90) + [(x + t / 2, cy - r)], t, 'flat'))
        dx = t * 1.25; yt = cy - r - t / 2 + 0.02; xa = x + w * 0.40
        leg = Polygon([(xa, yt), (xa + dx, yt), (x + w + 0.2, 0), (x + w + 0.2 - dx, 0)])
        return g.union(leg), w
    x = 0; parts = []; sun = None; na = 0
    for ch in 'MAZRAA':
        if ch == 'M': g, w = M(x)
        elif ch == 'Z': g, w = Z(x)
        elif ch == 'R': g, w = R_(x)
        else:
            g, w, s = A(x, na == sun_a); na += 1
            if s is not None: sun = s
        parts.append(g)
        nxt = {'M': gap * 0.62, 'A': gap * 0.62, 'Z': gap, 'R': gap * 0.55}[ch]
        x += w + nxt
    return unary_union(parts), sun



# ---------------------------------------------------------------- direction B: "Qalam" (reed pen), Tajawal Black reworked
TAJBLACK = '/home/claude/mzg30/tools/g30_fonts/Tajawal-Black.ttf'   # SIL OFL 1.1 (only used for this study sheet)

def split_dots(g, ymin):
    """Split shaped text into the body and its dots (small separate pieces above ymin)."""
    body = []; dots = []
    for p in polys(g): (dots if (p.area < 26000 and p.bounds[1] > ymin) else body).append(p)
    return unary_union(body), dots

def ar_qalam():
    gl = font_text(TAJBLACK, 'المزرعة'); g = unary_union([x for _, x in gl])
    body, dots = split_dots(g, 300)
    dots.sort(key=lambda p: p.centroid.x)
    r = 78
    nd = [diamond(p.centroid.x, p.centroid.y + 10, r) for p in dots]
    # the two dots of the teh marbuta sit closer, tip to tip
    if len(nd) == 3:
        cy = nd[0].centroid.y; mx = (nd[0].centroid.x + nd[1].centroid.x) / 2
        nd[0] = diamond(mx - r - 6, cy, r); nd[1] = diamond(mx + r + 6, cy, r)
    x0, y0, x1, y1 = body.bounds
    return body, unary_union(nd[:-1]) if len(nd) > 1 else Polygon(), (nd[-1] if nd else None)

def en_qalam():
    gl = font_text(TAJBLACK, 'MAZRAA'); out = []; x = 0
    g = unary_union([gg for _, gg in gl])
    x0, y0, x1, y1 = g.bounds
    return g, diamond(x1 + 150, y0 + 78, 78)


# ---------------------------------------------------------------- direction C: "Khayt" (thread), the same skeleton as one thin line
def ar_khayt(): return ar_ufuq_thin()

def ar_ufuq_thin(t=0.26, H=5.6, R=1.9):
    def S(pts, cap='round'): return stroke([(-d, y) for d, y in pts], t, cap)
    p = []
    p.append(S([(0.5, 0), (0.5, H)]))
    p.append(S([(2.6, H), (2.6, 0.7)] + [(2.6 + 0.7 - 0.7 * math.cos(math.radians(a)), 0.7 - 0.7 * math.sin(math.radians(a))) for a in range(0, 91, 5)] + [(8.2, 0)]))
    p.append(stroke(qarc(-5.3, 0.95, 0.95, 0, 360), t, 'round'))
    zx = 8.2
    p.append(stroke(qarc(-zx - R, 0, R, 0, -90), t, 'round'))
    rx = 12.2
    p.append(stroke([(-rx, 1.1)] + qarc(-rx - R, 0, R, 0, -90), t, 'round'))
    cx = 16.6; r = 1.05
    p.append(stroke(qarc(-cx, r, r, 35, 270) + [(-cx - 4.2, 0)], t, 'round'))
    p.append(S([(cx - 1.4, 0), (cx, 0)]))
    lx = cx + 4.2
    p.append(stroke(qarc(-lx, 1.05, 1.05, -90, 270), t, 'round'))
    body = unary_union(p)
    dots = unary_union([dot(-lx - 0.5, 3.0, 0.24), dot(-lx + 0.5, 3.0, 0.24)])
    sun = dot(-zx - 1.0, 1.9, 0.42)
    return body, dots, sun

def en_khayt(t=0.26, H=3.4, gap=2.1):
    def M(x): w = 3.6; return stroke([(x, 0), (x, H), (x + w / 2, 0.9), (x + w, H), (x + w, 0)], t, 'round', 'round'), w
    def A(x): w = 3.3; return stroke([(x, 0), (x + w / 2, H), (x + w, 0)], t, 'round', 'round').union(stroke([(x + w * 0.2, H * 0.3), (x + w * 0.8, H * 0.3)], t, 'round')), w
    def Z(x): w = 2.7; return stroke([(x, H), (x + w, H), (x, 0), (x + w, 0)], t, 'round', 'round'), w
    def R_(x):
        w = 2.6; r = H * 0.27
        return stroke([(x, 0), (x, H), (x + w - r, H)] + qarc(x + w - r, H - r, r, 90, -90) + [(x, H - 2 * r)], t, 'round').union(stroke([(x + w * 0.45, H - 2 * r), (x + w, 0)], t, 'round')), w
    x = 0; parts = []
    for ch in 'MAZRAA':
        g, w = {'M': M, 'A': A, 'Z': Z, 'R': R_}[ch](x); parts.append(g); x += w + gap
    return unary_union(parts), None



# ---------------------------------------------------------------- marks (app icon symbol), each in a 10 x 10 box
def mark_ufuq(t=1.9):
    """The letter zay, root of زرع (to sow): one sweep of ground and the sun / seed above it."""
    t = 2.5; R = 5.0; cx, cy = 2.2, 6.0
    sweep = stroke([(cx + R, cy + 2.3)] + qarc(cx, cy, R, 0, -90), t, 'flat')
    return sweep, dot(2.6, 8.1, 1.75)

def mark_qalam():
    r = 1.9; g = unary_union([diamond(5, 7.6, r), diamond(5 - r - 0.25, 7.6 - r - 0.25, r), diamond(5 + r + 0.25, 7.6 - r - 0.25, r)])
    stem = Polygon([(4.45, 0.6), (5.55, 0.6), (5.55, 3.4), (4.45, 3.4)])
    return g.union(stem), diamond(5, 7.6, r)

def mark_khayt(t=0.42):
    ring = stroke(qarc(5, 5.6, 2.5, 0, 360), t, 'round'); line = stroke([(0.8, 2.0), (9.2, 2.0)], t, 'round')
    return line, ring


def show(parts, width, pad, bg=INK, height=None):
    allg = unary_union([g for g, _ in parts if g is not None]); x0, y0, x1, y1 = allg.bounds
    k = width / (x1 - x0) if height is None else min(width / (x1 - x0), height / (y1 - y0))
    im = Image.new('RGBA', (int((x1 - x0) * k + 2 * pad), int((y1 - y0) * k + 2 * pad)), tuple(bg) + ((255,) if bg is not None and len(bg) == 3 else ()))
    for g, c in parts:
        if g is not None: paint(im, g, c, pad - x0 * k, pad - y0 * k, k)
    return im

def tile(mark, size, bg=INK2, fg=BONE, acc=GOLD, inset=0.21, round_=0.22):
    """Square icon: the mark centred and scaled to fill the tile minus the inset."""
    a, b = mark; allg = unary_union([a, b]); x0, y0, x1, y1 = allg.bounds
    k = size * (1 - 2 * inset) / max(x1 - x0, y1 - y0); ox = (size - (x1 - x0) * k) / 2 - x0 * k; oy = (size - (y1 - y0) * k) / 2 - y0 * k
    im = Image.new('RGBA', (size, size), tuple(bg) + (255,))
    paint(im, a, fg, ox, oy, k); paint(im, b, acc, ox, oy, k)
    if round_ > 0:
        m = Image.new('L', (size * 2, size * 2), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, size * 2 - 1, size * 2 - 1], int(size * 2 * round_), fill=255)
        im.putalpha(m.resize((size, size), Image.LANCZOS))
    return im

DIRS = {
    'A': ('A  UFUQ / the horizon', 'custom drawn from strokes: one heavy line on a flat ground, the dot of the zay is the sun', ar_ufuq, en_ufuq, mark_ufuq),
    'B': ('B  QALAM / the reed pen', 'Tajawal Black (SIL OFL 1.1) reworked: reed-pen diamond dots, one gold', ar_qalam, en_qalam, mark_qalam),
    'C': ('C  KHAYT / the thread', 'custom drawn: the same skeleton as a single thin line, wide and quiet', ar_khayt, en_khayt, mark_khayt),
}

def sheet(path):
    f1 = ImageFont.truetype(TAJ, 30); f2 = ImageFont.truetype(TAJ, 20)
    W, RH = 2400, 660; im = Image.new('RGB', (W, RH * 3 + 40), INK); dr = ImageDraw.Draw(im)
    for n, key in enumerate('ABC'):
        title, note, far, fen, fmark = DIRS[key]; y = n * RH + 30
        dr.text((60, y), title + ('    CHOSEN' if key == 'A' else ''), font=f1, fill=GOLD); dr.text((60, y + 40), note, font=f2, fill=MUTED)
        dr.line([(60, y + RH - 22), (W - 60, y + RH - 22)], fill=INK3, width=1)
        b, d, s = far() if key != 'A' else ar_ufuq(cut=0.34); e, s2 = fen(); mk = fmark()
        a_im = show([(b, BONE), (d, BONE), (s, GOLD)], 640, 0, height=300); e_im = show([(e, BONE), (s2, GOLD)], 600, 0, height=170)
        im.paste(a_im, (60 + (640 - a_im.width) // 2, y + 110 + (300 - a_im.height) // 2)); im.paste(e_im, (780, y + 110 + (300 - e_im.height) // 2))
        tl = tile(mk, 300); im.paste(tl, (1460, y + 110), tl)
        # one colour on light
        lb = Image.new('RGB', (520, 300), BONE)
        a1 = show([(unary_union([g for g in (b, d, s) if g is not None]), INK)], 300, 0, bg=BONE, height=150); lb.paste(a1, ((520 - a1.width) // 2, 28))
        e1 = show([(unary_union([g for g in (e, s2) if g is not None]), INK)], 300, 0, bg=BONE, height=60); lb.paste(e1, ((520 - e1.width) // 2, 212))
        im.paste(lb, (1820, y + 110))
        # small sizes: icon 64 / 32 / 16, wordmarks 160 and 96 px wide
        x = 60; yy = y + 470
        for sz in (96, 48, 32, 16):
            t_ = tile(mk, sz * 4).resize((sz, sz), Image.LANCZOS); im.paste(t_, (x, yy + (96 - sz) // 2), t_); x += sz + 22
        mono = tile((unary_union(list(mk)), Polygon()), 128, bg=BONE, fg=INK, round_=0).resize((32, 32), Image.LANCZOS); im.paste(mono, (x, yy + 32)); x += 70
        for wd in (220, 120, 72):
            s_ = show([(b, BONE), (d, BONE), (s, GOLD)], wd * 3, 0, height=96 * 3); s_ = s_.resize((s_.width // 3, s_.height // 3), Image.LANCZOS); im.paste(s_, (x, yy + (96 - s_.height) // 2)); x += s_.width + 36
        for wd in (240, 130, 80):
            s_ = show([(e, BONE), (s2, GOLD)], wd * 3, 0); s_ = s_.resize((s_.width // 3, s_.height // 3), Image.LANCZOS); im.paste(s_, (x, yy + (96 - s_.height) // 2)); x += s_.width + 36
    im.save(path)


def wordmark(lang, width=None, height=None, fg=BONE, acc=GOLD, pad=0):
    """The chosen logo (direction A) as a transparent RGBA picture. lang 'ar' or 'en'."""
    if lang == 'ar': b, d, sn = ar_ufuq(cut=0.34); parts = [(unary_union([b, d]), fg), (sn, acc)]
    else: e, sn = en_ufuq(); parts = [(e, fg), (sn, acc)]
    allg = unary_union([g for g, _ in parts]); x0, y0, x1, y1 = allg.bounds
    k = width / (x1 - x0) if width else height / (y1 - y0)
    im = Image.new('RGBA', (int(round((x1 - x0) * k)) + 2 * pad, int(round((y1 - y0) * k)) + 2 * pad), (0, 0, 0, 0))
    for g, c in parts:
        m = mask(g, im.size, pad - x0 * k, pad - y0 * k, k); lay = Image.new('RGBA', im.size, tuple(c) + (0,)); lay.putalpha(m); im.alpha_composite(lay)
    return im

def lockup(lang, width, fg=BONE, acc=GOLD, sub=True):
    """Main wordmark with the other script small underneath, on the reading side."""
    main = wordmark(lang, width=width, fg=fg, acc=acc)
    if not sub: return main
    other = wordmark('en' if lang == 'ar' else 'ar', height=int(main.height * (0.13 if lang == 'ar' else 0.62)), fg=fg, acc=acc)
    gap = int(main.height * (0.14 if lang == 'ar' else 0.36))
    im = Image.new('RGBA', (main.width, main.height + gap + other.height), (0, 0, 0, 0))
    im.alpha_composite(main, (0, 0)); im.alpha_composite(other, (main.width - other.width if lang == 'ar' else 0, main.height + gap))
    return im

def icon(size, inset=0.2, round_=0.0):
    """App icon: the zay mark on night ink with a low warm glow."""
    S = size; bg = Image.new('RGB', (S, S), INK2); px = bg.load()
    import numpy as np
    yy, xx = np.mgrid[0:S, 0:S].astype('float32') / S
    glow = np.clip(1.0 - np.hypot(xx - 0.30, yy - 0.26) / 0.75, 0, 1) ** 2
    base = np.array(INK, 'float32')[None, None, :] * (1 - yy[..., None] * 0.25) + np.array([10, 12, 10], 'float32')
    a = base + glow[..., None] * np.array([58, 40, 14], 'float32')
    bg = Image.fromarray(np.clip(a, 0, 255).astype('uint8')).convert('RGBA')
    t = tile(mark_ufuq(), S, bg=(0, 0, 0), inset=inset, round_=0)
    mk = mark_ufuq(); allg = unary_union(list(mk)); x0, y0, x1, y1 = allg.bounds
    k = S * (1 - 2 * inset) / max(x1 - x0, y1 - y0); ox = (S - (x1 - x0) * k) / 2 - x0 * k; oy = (S - (y1 - y0) * k) / 2 - y0 * k
    paint(bg, mk[0], BONE, ox, oy, k); paint(bg, mk[1], GOLD, ox, oy, k)
    if round_ > 0:
        m = Image.new('L', (S, S), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, S - 1, S - 1], int(S * round_), fill=255); bg.putalpha(m)
    return bg


def on_ink(size, art, glow=False):
    """Art centred on flat night ink."""
    W, H = size; im = Image.new('RGBA', (W, H), INK + (255,))
    im.alpha_composite(art, ((W - art.width) // 2, (H - art.height) // 2)); return im

def poster(key, W, H, lang='en', logo_w=0.42, ay=0.45):
    """Store picture: our key art, a soft ink foot, the logo low in the middle."""
    import numpy as np
    k = max(W / key.width, H / key.height); im = key.resize((int(key.width * k + 1), int(key.height * k + 1)), Image.LANCZOS)
    x = (im.width - W) // 2; y = int((im.height - H) * ay); im = im.crop((x, y, x + W, y + H))
    a = np.asarray(im.convert('RGB')).astype('float32'); yy = np.linspace(0, 1, H, dtype='float32')
    s_ = (np.clip((yy - 0.45) / 0.55, 0, 1) ** 1.4 * 0.88)[:, None, None]
    im = Image.fromarray((a * (1 - s_) + np.array(INK, 'float32') * s_).astype('uint8')).convert('RGBA')
    lg = lockup(lang, int(W * logo_w)); im.alpha_composite(lg, ((W - lg.width) // 2, int(H * 0.93) - lg.height)); return im

def final(keydir):
    A = os.path.join(ROOT, 'Assets'); RB = os.path.join(A, 'Resources', 'Branding')
    # in-game logos: same names as before, 1024 px wide, transparent
    for lang in ('ar', 'en'):
        lg = lockup(lang, 1008); im = Image.new('RGBA', (1024, lg.height + 16), (0, 0, 0, 0)); im.alpha_composite(lg, (8, 8))
        im.save(os.path.join(RB, 'mazraa_logo_%s_512.png' % lang)); lockup(lang, 2000).save(os.path.join(HERE, 'mazraa_logo_%s.png' % lang))
        st = on_ink((1600, 1600), lockup(lang, 900), glow=False); st.save(os.path.join(HERE, 'mazraa_logo_%s_stacked.png' % lang))
        b, d, sn = ar_ufuq(cut=0.34) if lang == 'ar' else (en_ufuq()[0], Polygon(), en_ufuq()[1])
        svg([(unary_union([b, d]), '#F4EFE4'), (sn, '#F6B93B')], os.path.join(HERE, 'mazraa_logo_%s.svg' % lang))
    mk = mark_ufuq(); svg([(mk[0], '#F4EFE4'), (mk[1], '#F6B93B')], os.path.join(HERE, 'mazraa_mark.svg'))
    # splash: both scripts on ink
    ar = wordmark('ar', width=620); en = wordmark('en', width=300); both = Image.new('RGBA', (620, ar.height + 70 + en.height), (0, 0, 0, 0))
    both.alpha_composite(ar, (0, 0)); both.alpha_composite(en, (160, ar.height + 70))
    on_ink((1600, 900), both).save(os.path.join(A, 'Branding', 'MazraaSplashLogo.png'))
    # icons
    ic = icon(1024, inset=0.23); ic.save(os.path.join(A, 'Branding', 'MazraaIcon.png')); ic.save(os.path.join(HERE, 'mazraa_icon_1024.png')); ic.resize((512, 512), Image.LANCZOS).save(os.path.join(HERE, 'mazraa_icon_512.png'))
    small = icon(1024, inset=0.16, round_=0.2)   # the .ico carries its own rounded tile; tighter so 16 px still reads
    for p in (os.path.join(HERE, 'mazraa.ico'), os.path.join(ROOT, 'installer', 'mazraa.ico')): small.save(p, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    mx = os.path.join(ROOT, 'installer', 'msix', 'Assets')
    for f in sorted(os.listdir(mx)):
        if not f.endswith('.png'): continue
        w, h = Image.open(os.path.join(mx, f)).size
        if w == h: im = icon(1024, inset=0.16 if w <= 100 else 0.22).resize((w, h), Image.LANCZOS)
        elif f.startswith('Splash'): im = on_ink((w * 2, h * 2), wordmark('ar', height=int(h * 0.9))).resize((w, h), Image.LANCZOS)
        else: im = on_ink((w * 2, h * 2), wordmark('en', width=int(w * 1.2))).resize((w, h), Image.LANCZOS)
        im.save(os.path.join(mx, f))
    sa = os.path.join(ROOT, 'installer', 'store_art')
    icon(1080, inset=0.22).save(os.path.join(sa, 'app_icon_1080x1080.png')); icon(1200, inset=0.2).resize((300, 300), Image.LANCZOS).save(os.path.join(sa, 'store_logo_300x300.png'))
    najd = Image.open(os.path.join(keydir, 'key_najd.jpg')); delta = Image.open(os.path.join(keydir, 'key_ezba_towers.jpg'))
    poster(najd, 1920, 1080, 'en', 0.36).save(os.path.join(sa, 'key_art_1920x1080.png')); poster(najd, 1920, 1080, 'ar', 0.30).save(os.path.join(sa, 'key_art_ar_1920x1080.png'))
    poster(delta, 1920, 1080, 'en', 0.36, 0.3).save(os.path.join(sa, 'key_art_delta_1920x1080.png')); poster(najd, 3840, 2160, 'en', 0.36).save(os.path.join(sa, 'key_art_3840x2160.png'))
    poster(najd, 2160, 1080, 'en', 0.32).save(os.path.join(sa, 'hero_2160x1080.png')); poster(najd, 1080, 1080, 'ar', 0.5).save(os.path.join(sa, 'box_art_1080x1080.png'))
    poster(najd, 720, 1080, 'ar', 0.62).save(os.path.join(sa, 'poster_720x1080.png'))
    k = max(1920 / najd.width, 1080 / najd.height); bgc = najd.resize((int(najd.width * k + 1), int(najd.height * k + 1)), Image.LANCZOS); bgc.crop(((bgc.width - 1920) // 2, 0, (bgc.width - 1920) // 2 + 1920, 1080)).save(os.path.join(sa, 'background_clean_1920x1080.jpg'), quality=92)
    # key art of the game itself
    kd = os.path.join(RB, 'KeyArt'); os.makedirs(kd, exist_ok=True)
    najd.save(os.path.join(kd, 'najd.jpg'), quality=90); delta.save(os.path.join(kd, 'delta.jpg'), quality=90)


if __name__ == '__main__':
    out = sys.argv[2] if len(sys.argv) > 2 else '/home/claude/plan/mazraa-aaa/brand_v2'
    if sys.argv[1] == 'sheet': sheet(out + '/sheet.png')
    if sys.argv[1] == 'final': final(out)
