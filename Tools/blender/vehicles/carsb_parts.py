"""carsb_parts: shared parts (wheels, seats, steering wheel, lamps, mirrors, wells...). All our own shapes."""
import os
from carsb_kit import *

def wheel(c, R=0.34, W=0.19, rim=0.20, holes='slots', look='wheelpaint', cap='steel', nut=5, n=28, dish=0.035, name='w', grooves=2, hubr=0.055, spoke=None, bar=1.0):
    """right-hand wheel (outer face +X) and its mirror, object names WheelR / WheelL"""
    h = W / 2; sw = R - rim
    pr = [(rim - .002, -h + .004), (rim + sw * .5, -h - .004), (R - .022, -h + .010), (R - .006, -h + .024)] if c.lod < 2 else [(rim, -h), (R, -h + .01)]
    if c.lod == 0:
        g = .006; xs = np.linspace(-h + .05, h - .05, grooves)
        for x in xs: pr += [(R, x - g - .001), (R - .009, x - g), (R - .009, x + g), (R, x + g + .001)]
    pr += [(R - .006, h - .024), (R - .022, h - .010), (rim + sw * .66, h + .002), (rim + sw * .62, h + .006), (rim + sw * .3, h + .004), (rim - .002, h - .004)] if c.lod < 2 else [(R, h - .01), (rim, h)]
    c.put('Wheel?', 'rubber', c.geo_lathe(pr, n, 38), mirror=True, name=name + '_tread', lod=2, den=.75)
    # rim barrel, lip, face with real openings
    fx = h - dish
    c.put('Wheel?', look, c.geo_lathe([(rim - .002, h - .010), (rim - .010, h - .004), (rim - .016, h - .010), (rim - .022, fx - .012), (rim - .034, fx - .03), (rim - .034, -h + .02)], n, 40), mirror=True, name=name + '_barrel', lod=1, den=.6)
    ro = rim - .020
    prof = pch([0, hubr, hubr + .02, ro * .62, ro * .85, ro], [.004, .004, -.012, .006, .002, -.012])
    S = Plane((fx, 0, 0), (0, 1, 0), (0, 0, 1), lambda a, b: prof(np.hypot(a, b)) * bar); S.mir = True
    disc = circ(0, 0, ro, 32 if c.lod == 0 else 14)
    if c.lod < 2 and holes: disc = disc.difference(holes if not isinstance(holes, str) else vents(ro, holes))
    c.panel(S, disc, look, 'Wheel?', name + '_face', gap=0, thick=.012, bevel=0, lod=2, share=True, tol=3.0)
    if c.lod < 2: c.panel(Plane_m((fx - .055, 0, 0)), circ(0, 0, rim - .03, 20), 'black', 'Wheel?', name + '_back', gap=0, edge=False, lod=1, den=.15, share=True)
    c.put('Wheel?', cap, c.geo_lathe([(hubr, fx - .004), (hubr - .004, fx + .014), (hubr * .7, fx + .022), (.0005, fx + .024)][::-1], 16, 50), mirror=True, name=name + '_cap', lod=0)
    # back closing plate and brake drum
    c.put('Wheel?', 'iron', c.geo_lathe([(.001, -h + .02), (.13, -h + .02), (.13, fx - .05)][::1], 16, 30), mirror=True, name=name + '_drum', lod=0, den=.25)
    for i in range(nut):
        a = 2 * math.pi * (i + .5) / nut; r = hubr + .022
        c.put('Wheel?', 'steel', c.geo_lathe([(.0085, 0), (.0085, .012), (.0005, .015)][::-1], 6, 20), at=(fx - .010, r * math.cos(a), r * math.sin(a)), mirror=True, name=name + '_nut', lod=0, den=.4)
def Plane_m(o): S = Plane(o, (0, 1, 0), (0, 0, 1)); S.mir = True; return S
def vents(ro, kind):
    """openings in the wheel face, our own patterns"""
    g = []
    def ring(n, r, w, h, rot=0, rr=.008):
        for i in range(n): g.append(shapely.affinity.rotate(rrect(r, 0, w, h, rr), 360 * i / n + rot, origin=(0, 0)))
    if kind == 'slots': ring(10, ro * .76, .020, .042, rr=.009)
    elif kind == 'ovals': ring(8, ro * .73, .034, .052, rr=.0165)
    elif kind == 'round': ring(12, ro * .78, .026, .026, rr=.0125)
    elif kind == 'spoke6':
        for i in range(6):
            a = math.radians(60 * i); w = math.radians(21); r0, r1 = ro * .42, ro * .90
            g.append(fpoly([(r0 * math.cos(a - w * .55), r0 * math.sin(a - w * .55), .012), (r1 * math.cos(a - w), r1 * math.sin(a - w), .02), (r1 * 1.03 * math.cos(a), r1 * 1.03 * math.sin(a), .1), (r1 * math.cos(a + w), r1 * math.sin(a + w), .02), (r0 * math.cos(a + w * .55), r0 * math.sin(a + w * .55), .012)]))
    elif kind == 'twin5':
        for i in range(5):
            for q, w, r0 in ((0, 23, .44), (36, 7, .56)):
                a = math.radians(72 * i + q); w = math.radians(w); r1 = ro * .91; rr = ro * r0
                g.append(fpoly([(rr * math.cos(a - w * .5), rr * math.sin(a - w * .5), .008), (r1 * math.cos(a - w), r1 * math.sin(a - w), .016), (r1 * math.cos(a + w), r1 * math.sin(a + w), .016), (rr * math.cos(a + w * .5), rr * math.sin(a + w * .5), .008)]))
    return unary_union(g)

def well(c, y, z, r, x0, x1, name='well', a=(-8, 188)):
    """inside of a wheel arch; mirrored"""
    n = 14 if c.lod == 0 else 10
    V, N, F, UV = c.geo_lathe([(r, x1), (r, x0), (.02, x0)], n, 20, a[0], a[1])
    V = V[:, [0, 1, 2]]; c.put('Body', 'liner', (V, N, F, UV), at=(0, y, z), mirror=True, name=name, lod=1, den=.2)
    c.put('Body', 'liner', (V, -N, F, UV), at=(0, y, z), mirror=True, name=name + 'o', lod=1, den=.1)

def seat(c, at, w=.50, look='seat', back=.62, rake=14, depth=.48, head=True, obj='Body', base=True, th=.13, lod=0):
    x, y, z = at
    def cush(V): V = V.copy(); V[:, 2] += -.018 * np.cos(np.clip(V[:, 0] / w, -.5, .5) * math.pi) + .03 * (V[:, 1] / depth) ; return V
    c.box((x, y, z), (w, depth, th), look, obj, r=.045, fn=cush, name='seat_c', lod=lod, den=.45)
    def bk(V): V = V.copy(); V[:, 1] += -.03 * np.cos(np.clip(V[:, 0] / w, -.5, .5) * math.pi) ; V[:, 0] *= 1 - .10 * (V[:, 2] / back + .5); return V
    R = rotx(rake); b = np.array([x, y - depth / 2 + .03, z + .02])
    c.box(b + R @ np.array([0, -.02, back / 2]), (w * .98, .11, back), look, obj, r=.045, rot=R, fn=bk, name='seat_b', lod=lod, den=.45)
    if head: c.box(b + R @ np.array([0, -.02, back + .10]), (w * .5, .08, .16), look, obj, r=.035, rot=R, name='seat_h', lod=0, den=.4)
    if base: c.box((x, y - .02, z - th / 2 - .08), (w * .8, depth * .8, .16), 'black', obj, name='seat_u', lod=0, den=.2)

def steering(c, hub, tilt=28, r=.19, look='plastic', spokes=(90, 210, 330)):
    """tilt = lean of the rim plane from vertical, degrees"""
    c.pivots['SteeringWheel'] = hub; h = np.array(hub, float); R = rotx(-tilt); P = lambda a, q=r: h + R @ np.array([q * math.cos(a), 0, q * math.sin(a)])
    c.tube([P(a) for a in np.linspace(0, 2 * math.pi, 24, endpoint=False)], .014, look, 'SteeringWheel', n=7, closed=True, lod=0, den=.5)
    for d in spokes: a = math.radians(d); c.tube([h, P(a, r * .5) - R @ np.array([0, .0, 0]), P(a)], [.016, .012, .010], look, 'SteeringWheel', n=5, lod=0, den=.4)
    c.box(h, (.10, .035, .08), look, 'SteeringWheel', r=.012, rot=R, lod=0)
    c.tube([h, h + R @ np.array([0, .38, 0])], .025, 'black', 'Body', n=6, lod=0, den=.3)

def bowl(c, P, n, r, look='reflector', depth=None, obj='Body', bulb=True, name='bowl'):
    """round reflector facing n"""
    n = np.array(n, float); n /= np.linalg.norm(n); u = np.cross([0, 0, 1.], n); u /= np.linalg.norm(u); v = np.cross(n, u); R = np.stack([n, u, v], 1); d = depth or r * .7
    pr = [(r * k, d * (k * k) - d) for k in (1, .8, .55, .25, .02)]
    V, N, F, UV = c.geo_lathe(pr, 18, 60); c.put(obj, look, (V, np.where((N[:, :1] < 0), -N, N), F, UV), at=P, rot=R, mirror=True, name=name, lod=0, den=.4)
    if bulb: c.put(obj, 'steel', c.geo_lathe([(.001, .0), (r * .16, -.004), (r * .16, -d * .9)], 8, 30), at=P, rot=R, mirror=True, name=name + 'b', lod=0, den=.3)

def lens(c, S, g, look, obj, name=None, off=0.0, bulge=0.0, lod=1, thick=.010):
    c.panel(S, g, look, obj, name or obj, off=off + bulge, gap=.004, thick=thick, bevel=.003, lod=lod, share=True)

def frame(c, S, g, w, look='plastic', obj='Body', off=.002, depth=.05, name='frame', lod=1):
    c.panel(S, g.difference(inset(S, g, w)), look, obj, name, off=off, gap=0.002, thick=depth, bevel=.002, lod=lod, den=.7)

def seal(c, S, g, w=.018, obj='Body', off=-.001, name='seal', out=.0, lod=0, look='seal', **kw):
    c.panel(S, g.buffer(out).difference(inset(S, g, w)), look, obj, name, off=off + .002, gap=0, edge=False, bevel=0, lod=lod, den=.6, tol=1.6, **kw)

def handle(c, S, y, z, w=.13, h=.028, obj='Body', look='plastic', recess=True, sides=None, lod=0):
    if recess: c.panel(S, S.side(rrect(y, z, w + .03, h + .035, .015)), 'black', obj, 'hrec', off=.0015, gap=0, thick=.004, lod=lod, share=True, sides=sides, den=.5)
    c.panel(S, S.side(rrect(y, z + .006, w, h, .012)), look, obj, 'hbar', off=.024, gap=0, thick=.022, bevel=.004, lod=lod, share=True, sides=sides, den=.8)

def mirror(c, base, size=(.17, .06, .13), out=.13, look='plastic', obj='Body', fwd=.03, stalk=.014, lod=1, r=.03, both=True):
    b = np.array(base, float); m = b + [out + size[0] / 2, fwd, .03]
    if stalk: c.tube([b, b + [out * .6, fwd * .8, -.005], m - [size[0] * .2, 0, size[2] * .3]], stalk, look, obj, n=6, mirror=both, name='mstalk', lod=0, den=.4)
    c.box(m, size, look, obj, r=r, mirror=both, name='mhouse', lod=lod, den=.8)
    S = Plane(m + [size[0] / 2 - .012, -size[1] / 2 - .001, -size[2] / 2 + .012], (-1, 0, 0), (0, 0, 1)); S.mir = both
    c.panel(S, rrect((size[0] - .024) / 2, (size[2] - .024) / 2, size[0] - .024, size[2] - .024, r * .7), 'chrome', obj, 'mglass', gap=0, thick=.002, lod=0, share=True, den=.5)

def wiper(c, S, x0, z0, x1, z1, obj='Body', view='frontv', mirror=False):
    """on a windscreen: from pivot (x0,z0) to tip; x may be either side"""
    P = lambda x, z, o: (lambda q: (S.P(q[0], q[1]) + S.N(q[0], q[1]) * o)[0] * [1 if x >= 0 else -1, 1, 1])(getattr(S, '_pt')(abs(x), z))
    a, b = P(x0, z0, .012), P(x1, z1, .012); mid = P((x0 + x1) / 2, (z0 + z1) / 2, .03)
    c.tube([a, mid, P(x0 + (x1 - x0) * .75, z0 + (z1 - z0) * .75, .022)], [.007, .006, .005], 'black', obj, n=4, lod=0, name='wip', den=.4)
    c.tube([P(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, .008) for t in (.35, .55, .75, .95, 1.12)], .0055, 'black', obj, n=4, lod=0, name='wipb', den=.4)

def pt_front(S):
    def f(x, z):
        x = np.atleast_1d(float(x)); z = np.atleast_1d(float(z)); q = x / S.xA(z) * S.k[1]
        if x[0] > S.xA(z)[0]: q = S._inv(S.k[1], S.k[2], z, x, 0)
        return q, S.zp(q, z)
    S._pt = f; return S

def plate(c, P, n, name, w=.36, h=.16):
    n = np.array(n, float); n /= np.linalg.norm(n); u = np.cross([0, 0, 1.], n); u /= np.linalg.norm(u); v = np.cross(n, u)
    S = Plane(np.array(P) - u * w / 2 - v * h / 2 + n * .006, u, v); c.panel(S, sbox(0, 0, w, h), 'plate', name, gap=0, edge=False, lod=1)
    S = Plane(np.array(P) - u * w / 2 - v * h / 2 + n * .004, u, v); c.panel(S, rrect(w / 2, h / 2, w + .016, h + .016, .01), 'black', 'Body', 'platebase', gap=0, thick=.012, lod=0, den=.3)

def liner(c, S, g, off=-.022, look='black', lod=1, name='under', out=True, inn=True, il='inner', ioff=-.034, idn=.35, obj='Body', **kw):
    """dark layer behind the panel gaps, and the trimmed inside face"""
    if out: c.panel(S, g, look, obj, name, off=off, gap=0, edge=False, lod=lod, den=.06, tol=2.5, share=True, **kw)
    if inn: c.panel(S, g, il, obj, name + 'i', off=ioff, gap=0, edge=False, lod=0, den=idn, tol=3, flip=True, share=True, **kw)

def badge(c, S, x, z, s=.075, view='frontv', obj='Body', off=.004):
    """Madarik Cars mark: three leaves in a rounded square"""
    f = getattr(S, view); g = f(rrect(x, z, s, s, s * .24)); c.panel(S, g, 'chrome', obj, 'badge', off=off, gap=0, thick=.006, lod=0, tol=2)
    lv = unary_union([circ(x + s * .17 * math.cos(math.radians(a)), z + s * .07 + s * .17 * math.sin(math.radians(a)), s * .155, 10) for a in (90, 205, 335)] +
                     [fpoly([(x - s * .03, z + s * .05), (x + s * .03, z + s * .05), (x + s * .13, z - s * .36), (x + s * .06, z - s * .38)])])   # clover with a bent stem
    c.panel(S, f(lv), 'black', obj, 'badgel', off=off + .0012, gap=0, edge=False, lod=0, tol=2)

def smallwheel(c, R, W, rim, obj, name, look='wheelpaint', wire=0, holes='round', n=24, hub=.035, block=True):
    """symmetric narrow wheel (bike, tuk-tuk, cart), centred, axis X"""
    h = W / 2; sw = R - rim
    pr = [(rim, -h * .72), (rim + sw * .45, -h), (R - sw * .22, -h * .80), (R, -h * .42)] + ([(R - .005, -h * .06), (R - .005, h * .06)] if c.lod == 0 else []) + [(R, h * .42), (R - sw * .22, h * .80), (rim + sw * .45, h), (rim, h * .72)]
    if c.lod == 2: pr = [(rim, -h), (R, -h * .6), (R, h * .6), (rim, h)]
    c.put(obj, 'rubber', c.geo_lathe(pr, n, 50), name=name + '_tread', lod=2, den=.75)
    if wire and c.lod < 2:
        c.put(obj, look, c.geo_lathe([(rim + .004, -h * .72), (rim - .014, -h * .5), (rim - .018, 0), (rim - .014, h * .5), (rim + .004, h * .72)][::-1], n, 50), name=name + '_barrel', lod=1, den=.6)
        c.put(obj, look, c.geo_lathe([(rim + .004, -h * .72), (rim + .001, -h * .60), (rim + .001, h * .60), (rim + .004, h * .72)], n, 50), name=name + '_barrelo', lod=1, den=.3)
        for i in range(wire if c.lod == 0 else wire // 3):
            a = 2 * math.pi * i / (wire if c.lod == 0 else wire // 3); s = 1 if i % 2 else -1; b = a + s * .45 * (1 if i % 4 < 2 else -1)
            c.tube([(s * h * .55, hub * .9 * math.cos(b), hub * .9 * math.sin(b)), (0, (rim - .014) * math.cos(a), (rim - .014) * math.sin(a))], .0022 if c.lod == 0 else .004, 'steel', obj, n=3, cap=False, name=name + '_spk', lod=1, den=.2)
    else:
        for s in (1, -1):
            S = Plane((s * h * .20, 0, 0), (0, s, 0), (0, 0, 1), lambda a, b: np.interp(np.hypot(a, b), [0, hub, rim * .55, rim * .8, rim], [.012, .012, 0, .004, h * .4]))
            c.panel(S, circ(0, 0, rim + .002, n).difference(vents(rim, holes)) if c.lod == 0 else circ(0, 0, rim, 10), look, obj, name + '_face', gap=0, thick=h * .20 if c.lod == 0 else 0, edge=c.lod == 0, bevel=.002, lod=2, share=True, tol=3)
    c.put(obj, 'steel', c.geo_lathe([(.0005, h * .95), (hub * .5, h * .95), (hub * .55, h * .6), (hub, h * .55), (hub, -h * .55), (hub * .55, -h * .6), (hub * .5, -h * .95), (.0005, -h * .95)][::-1], 12, 30), name=name + '_hub', lod=1 if wire else 0, den=.4)

def guard(c, y, z, r, W, a0, a1, look='paint', obj='Body', name='guard', n=10, crown=.18, lod=2, lip=.02):
    """curved mudguard over a wheel, a0..a1 in degrees from +Y"""
    S = Plane((0, 0, 0), (1, 0, 0), (0, 1, 0), sym=True)
    def P(q, p):
        q = np.atleast_1d(np.asarray(q, float)); p = np.atleast_1d(np.asarray(p, float)); q, p = np.broadcast_arrays(q, p)
        rr = r - crown * r * (q / (W / 2)) ** 2 * .5 - lip * sstep(.80, 1.0, np.abs(q) / (W / 2)); a = p / r; return np.c_[q, y + rr * np.cos(a), z + rr * np.sin(a)]
    S.P = P; S.sgn = 1; m = S.N(np.array([.0]), np.array([math.radians((a0 + a1) / 2) * r])); d = S.P(np.array([0.]), np.array([math.radians((a0 + a1) / 2) * r]))[0] - [0, y, z]
    if m[0] @ d < 0: S.sgn = -1
    g = rrect(0, math.radians((a0 + a1) / 2) * r, W, math.radians(a1 - a0) * r, W * .2)
    c.panel(S, g, look, obj, name, gap=0, thick=.006, bevel=.002, lod=lod); c.panel(S, g, 'black', obj, name + 'u', off=-.006, gap=0, edge=False, flip=True, lod=min(lod, 1), den=.2, share=True, tol=2)

def tassels(c, pts, look=('cloth2', 'cloth3'), h=.05, r=.012, obj='Body', name='tas'):
    for i, p in enumerate(pts):
        p = np.array(p, float); c.tube([p, p - [0, 0, h * .3], p - [0, 0, h]], [r * .5, r, r * .75], look[i % len(look)], obj, n=4, name=name, lod=0, den=.4, cap=False)

FONT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../../Assets/Resources/Fonts/Tajawal-Bold.ttf'))
def text_img(s, size=120, pad=.12):
    from PIL import Image, ImageDraw, ImageFont
    f = ImageFont.truetype(FONT, size); x0, y0, x1, y1 = f.getbbox(s); p = int(size * pad); im = Image.new('L', (x1 - x0 + 2 * p, y1 - y0 + 2 * p), 0); ImageDraw.Draw(im).text((p - x0, p - y0), s, font=f, fill=255); return np.asarray(im, np.float32) / 255
def decal(d, m, u, v, img, rgb, tint=0):
    """u, v 0..1 (v up) arrays; img = coverage; rgb sRGB"""
    from carsb_out import lin
    ok = m & (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1); h, w = img.shape
    a = ndimage_map(img, (1 - v[ok]) * (h - 1), u[ok] * (w - 1)); d['alb'][ok] += (lin(rgb) - d['alb'][ok]) * a[:, None]; d['tint'][ok] *= 1 - a * (1 - tint)
def ndimage_map(img, y, x):
    from scipy import ndimage
    return np.clip(ndimage.map_coordinates(img, [y, x], order=1), 0, 1)
def side_text(d, m, s, yc, zc, h, rgb):
    """readable on both sides"""
    im = text_img(s); w = h * im.shape[1] / im.shape[0]; P = d['pos']; sg = np.sign(P[..., 0])
    decal(d, m, (P[..., 1] - yc) * sg / w + .5, (P[..., 2] - zc) / h + .5, im, rgb)
def rear_text(d, m, s, zc, h, rgb, xc=0, face=-1):
    im = text_img(s); w = h * im.shape[1] / im.shape[0]; P = d['pos']; decal(d, m & (d['nrm'][..., 1] * face > .4), (P[..., 0] - xc) * -face / w + .5, (P[..., 2] - zc) / h + .5, im, rgb)
