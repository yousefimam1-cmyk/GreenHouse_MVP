"""Plants of the greenhouse beds (own work): cucumber, pepper, strawberry, eggplant, green beans, cantaloupe, lettuce, four stages each.
One plant per file, one painted leaf atlas (drawn here, no photos), one alpha-cut material. Metres, foot of the stem at 0.
CropbedVisuals.cs plants them in rows.   Run: python3 Tools/blender/build_bedcrops.py"""
import sys, os, random; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mzlib import *

G = "BedCrops"; N = 1024; C = 256
CELL = {}


# ------------------------------------------------------------------ atlas
def rgb(h): h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
def mul(c, k): return tuple(max(0, min(255, int(v * k))) for v in c)


def leaf(outline, col, vein, veins=6, spread=1.0, lobes=1):
    """Leaf with its stalk at the bottom middle. outline(t) for t 0..1 from foot to tip = half width (0..1)."""
    S = 1024; im = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im); rnd = random.Random(3)
    for l in range(lobes):
        a = (l - (lobes - 1) / 2) * 1.05; k = 1.0 if lobes == 1 else .6; ox, oy = S / 2, S * (.97 if lobes == 1 else .8)
        def at(x, y): x, y = x * S * .47 * k, y * S * .94 * k; return ox + x * math.cos(a) + y * math.sin(a), oy + x * math.sin(a) - y * math.cos(a)
        L = [(-outline(i / 60), i / 60) for i in range(61)]; R = [(outline(i / 60), i / 60) for i in range(61)]
        d.polygon([at(*p) for p in L + R[::-1]], fill=col)
        for q in range(8):                                        # paler towards the middle of each half, darker rim
            f = 1 - q / 8; d.polygon([at(-outline(i / 60) * f, i / 60) for i in range(61)] + [at(outline(i / 60) * f, i / 60) for i in range(60, -1, -1)], fill=mul(col, .86 + .03 * q))
        for i in range(1, veins + 1):
            t = i / (veins + 1) * .85
            for s in (-1, 1): w = outline(min(1, t + .14 * spread)) * .93; d.line([at(0, t), at(s * w * .55, t + .06 * spread), at(s * w, t + .15 * spread)], fill=vein, width=7)
        d.line([at(0, 0), at(0, .96)], fill=vein, width=15)
        if lobes > 1: d.line([(S / 2, S), (ox, oy)], fill=vein, width=18)
    return im.resize((C, C), Image.LANCZOS)


def skin(base, fn):
    im = Image.new('RGBA', (C, C), base + (255,)); fn(ImageDraw.Draw(im), random.Random(5)); return im


def atlas_picture():
    A = Image.new('RGBA', (N, N), (0, 0, 0, 0)); saw = lambda f, n, a: (lambda t: f(t) * (1 - a * ((t * n) % 1)))
    ovate = lambda t: .62 * math.sin(math.pi * min(1, t) ** .72) ** .9; heart = lambda t: .85 * math.sin(math.pi * min(1, t) ** .55)
    def seeds(d, r):
        for i in range(12):
            for j in range(12): x, y = (j + (i % 2) * .5) * 22, i * 22; d.ellipse((x, y, x + 6, y + 9), fill=(240, 200, 90)); d.arc((x - 3, y - 3, x + 9, y + 12), 180, 360, fill=(150, 14, 14), width=2)
    def net(d, r):
        for _ in range(150): x, y = r.random() * C, r.random() * C; pts = [(x, y)]; [pts.append((pts[-1][0] + r.uniform(-26, 26), pts[-1][1] + r.uniform(-26, 26))) for _ in range(3)]; d.line(pts, fill=(214, 200, 158), width=4)
        for i in range(9): d.line((i * 32, 0, i * 32, C), fill=(140, 142, 84), width=5)
    def grad(top, low): return lambda d, r: [d.line((0, y, C, y), fill=tuple(int(a + (b - a) * y / C) for a, b in zip(top, low))) for y in range(C)] and None
    def flower(col, eye):
        im = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
        for k in range(5): a = k * 2 * math.pi / 5; x, y = 256 + 130 * math.cos(a), 256 + 130 * math.sin(a); d.ellipse((x - 105, y - 105, x + 105, y + 105), fill=col, outline=mul(col, .85), width=6)
        d.ellipse((190, 190, 322, 322), fill=eye); return im.resize((C, C), Image.LANCZOS)
    def swatches():
        im = Image.new('RGBA', (C, C)); d = ImageDraw.Draw(im)
        for i, h in enumerate(('5f7f35', '7c9a4a', 'b89a62', '4f8a34', '5a2a48', '86a85a', '3e6a2c', 'a8bc6e')): d.rectangle((i % 4 * 64, i // 4 * 64, i % 4 * 64 + 63, i // 4 * 64 + 63), fill=rgb(h))
        [d.line((x, 128, x, C), fill=mul(rgb('2f6a2a'), 1.0 + .35 * (x % 32 < 5))) for x in range(C)]; return im
    lettuce = lambda t: .95 * math.sin(math.pi * min(1, t * .62 + .06)) ** .8 * (1 - .06 * math.sin(t * 60)) * (1 if t < .62 else math.sqrt(max(0, 1 - ((t - .62) / .38) ** 2)))
    cells = dict(pepper=leaf(ovate, rgb('3f7d2c'), rgb('7da552')), eggplant=leaf(lambda t: heart(t) * (1 + .1 * math.sin(t * 17)), rgb('5d7f4a'), rgb('8d7f86'), 5), bean=leaf(heart, rgb('4d8b34'), rgb('83b05a'), 5, lobes=3),
                 strawberry=leaf(saw(lambda t: .8 * math.sin(math.pi * min(1, t) ** 1.15) ** .7, 9, .2), rgb('35702c'), rgb('77a254'), 7, lobes=3), melon=leaf(lambda t: 1.0 * math.sin(math.pi * min(1, t) ** .6) ** .6 * (1 + .09 * math.sin(t * 20)), rgb('558a3c'), rgb('90b368'), 5),
                 lettuce=leaf(lettuce, rgb('8fbf4a'), rgb('cfe09a'), 8), white=flower((248, 246, 238), (232, 196, 60)), purple=flower((156, 110, 190), (240, 206, 70)), yellow=flower((246, 206, 50), (214, 150, 30)), solid=swatches(),
                 berry=skin((206, 26, 28), seeds), net=skin((168, 164, 100), net), aubergine=skin((58, 22, 62), grad((74, 34, 80), (34, 10, 40))), red=skin((200, 30, 22), grad((214, 44, 28), (166, 18, 16))), gold=skin((236, 170, 30), grad((244, 190, 50), (214, 140, 20))), unripe=skin((96, 146, 60), grad((120, 166, 76), (80, 128, 50))))
    for i, (k, im) in enumerate(cells.items()): x, y = i % 4 * C, i // 4 * C; A.paste(im, (x, y)); e = 3; CELL[k] = ((x + e) / N, 1 - (y + C - e) / N, (x + C - e) / N, 1 - (y + e) / N)
    u0, v0, u1, v1 = CELL['solid']; CELL['cuke'] = (u0, v0, u1, v0 + (v1 - v0) * .46)
    return A


def swatch(i): u0, v0, u1, v1 = CELL['solid']; w, h = (u1 - u0) / 4, (v1 - v0) / 4; x, y = i % 4, i // 4; return (u0 + w * (x + .3), v1 - h * (y + .7), u0 + w * (x + .7), v1 - h * (y + .3))


# ------------------------------------------------------------------ plant kit
class Plant:
    def __init__(s, seed): s.v = []; s.f = []; s.uv = []; s.r = random.Random(seed)
    def quad(s, p, uv): i = len(s.v); s.v += p; s.f.append(tuple(range(i, i + len(p)))); s.uv += uv
    def leaf(s, foot, yaw, pitch, size, cell, wide=1.0, droop=.9, fold=.25, rows=3):
        """Card in the shape of a leaf: runs out from foot, bends down by droop, folded along the midrib."""
        u0, v0, u1, v1 = CELL[cell]; p = Vector(foot); out = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-out.y, out.x, 0)); ring = []
        for i in range(rows + 1):
            a = pitch - droop * i / rows; up = out * -math.sin(a) + Vector((0, 0, math.cos(a))); w = size * wide * .5
            ring.append((p - side * w + up * w * fold, Vector(p), p + side * w + up * w * fold)); p = p + (out * math.cos(a) + Vector((0, 0, math.sin(a)))) * size / rows
        for i in range(rows):
            a, b = v0 + (v1 - v0) * i / rows, v0 + (v1 - v0) * (i + 1) / rows; m = (u0 + u1) / 2
            for k, (x, y) in enumerate(((u0, m), (m, u1))): s.quad([ring[i][k], ring[i][k + 1], ring[i + 1][k + 1], ring[i + 1][k]], [(x, a), (y, a), (y, b), (x, b)])
    def stalk(s, pts, r, sw=0, n=4):
        u0, v0, u1, v1 = swatch(sw); pts = [Vector(p) for p in pts]; R = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); x = d.cross(Vector((0, 1, .01))).normalized(); y = d.cross(x); q = r * (1 - .45 * i / max(1, len(pts) - 1))
            R.append([p + (x * math.cos(k * 2 * math.pi / n) + y * math.sin(k * 2 * math.pi / n)) * q for k in range(n)])
        for i in range(len(R) - 1):
            for k in range(n): s.quad([R[i][k], R[i][(k + 1) % n], R[i + 1][(k + 1) % n], R[i + 1][k]], [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    def fruit(s, top, prof, cell, axis=(0, 0, -1), n=8, tile=1.0, ribs=0.0):
        """Turned body hanging from top along axis. prof: (distance along, radius)."""
        u0, v0, u1, v1 = CELL[cell]; ax = Vector(axis).normalized(); x = ax.cross(Vector((.3, 1, .1))).normalized(); y = ax.cross(x); L = prof[-1][0]
        P = [[Vector(top) + ax * d + (x * math.cos(k * 2 * math.pi / n) + y * math.sin(k * 2 * math.pi / n)) * r * (1 - (ribs if k % 2 else 0)) for k in range(n + 1)] for d, r in prof]
        for i in range(len(P) - 1):
            a, b = v1 - (v1 - v0) * prof[i][0] / L, v1 - (v1 - v0) * prof[i + 1][0] / L
            for k in range(n): q, w = u0 + (u1 - u0) * k / n, u0 + (u1 - u0) * (k + 1) / n; s.quad([P[i][k], P[i + 1][k], P[i + 1][k + 1], P[i][k + 1]], [(q, a), (q, b), (w, b), (w, a)])
    def flower(s, at, size, cell): s.leaf((at[0] - size / 2, at[1], at[2]), 0, .5, size, cell, droop=0, fold=0, rows=1)
    def obj(s, name, mat):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in s.v], [], s.f); uv = me.uv_layers.new(name="UVMap")
        for lp in me.loops: uv.data[lp.index].uv = s.uv[lp.vertex_index]
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(me); bm.free()      # round fruit, soft leaves
        me.materials.append(mat); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.update(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


GA = 2.39996                                                      # golden angle


def bush(p, h, n, size, cell, wide, stem=.008, first=.25):
    r = p.r; p.stalk([(0, 0, -.03), (.01, 0, h * .5), (0, .01, h)], stem); tips = []
    for i in range(n):
        t = first + (1 - first) * (i + .5) / n; a = i * GA + r.uniform(-.3, .3); z = h * t; reach = h * .3 * (1 - .5 * t) * r.uniform(.5, 1.15); q = (math.cos(a) * reach, math.sin(a) * reach, z + reach * .25)
        if i % 2 == 0 and h > .2: p.stalk([(0, 0, z - reach * .35), q], stem * .5, 0, 3)
        p.leaf(q if h > .2 else (0, 0, z), a, r.uniform(.15, .6), size * r.uniform(.8, 1.15) * (1 - .3 * t * (n > 8)), cell, wide); tips.append((q, a))
    return tips


def pepper(p, s):
    h = (.10, .3, .52, .72)[s]; tips = bush(p, h, (5, 14, 30, 40)[s], (.07, .12, .15, .16)[s], 'pepper', .7)
    bell = [(0, .008), (.012, .03), (.035, .04), (.065, .036), (.085, .022), (.09, .004)]
    for i in range((0, 0, 3, 8)[s]):
        (x, y, z), a = tips[4 + i * 3 % (len(tips) - 6)]; x, y = x * 1.25, y * 1.25; p.stalk([(x, y, z), (x, y, z - .03)], .004, 3, 3); p.fruit((x, y, z - .025), bell, 'unripe' if s == 2 else ('red', 'red', 'gold')[i % 3], n=8, ribs=.14)
    if s == 2: [p.flower((*t[0][:2], t[0][2] + .03), .035, 'white') for t in tips[-4:]]


def eggplant(p, s):
    h = (.10, .32, .62, .85)[s]; tips = bush(p, h, (5, 12, 26, 32)[s], (.08, .16, .21, .23)[s], 'eggplant', .8, .011)
    k = (0, 0, .5, 1)[s]; prof = [(0, .012), (.015, .024), (.06, .03), (.12, .042), (.165, .04), (.195, .02), (.2, .003)]
    for i in range((0, 0, 2, 6)[s]):
        (x, y, z), a = tips[3 + i * 3 % (len(tips) - 6)]; x, y = x * 1.3, y * 1.3; p.stalk([(x, y, z), (x, y, z - .04)], .006, 3, 3); p.fruit((x, y, z - .035), [(d * k, r * k) for d, r in prof], 'aubergine'); p.fruit((x, y, z - .03), [(0, .006), (.012, .027 * k), (.035 * k, .034 * k)], 'unripe', n=6)
    if s == 2: [p.flower((*t[0][:2], t[0][2] + .02), .045, 'purple') for t in tips[-4:]]


def beans(p, s):
    h = (.10, .6, 1.35, 1.7)[s]; r = p.r
    if s > 0: p.stalk([(.02, 0, -.05), (.02, 0, 1.85)], .009, 2, 5)                # cane
    vine = [(.02 + .022 * math.cos(i * 1.3) * (s > 0), .022 * math.sin(i * 1.3) * (s > 0), h * i / 16) for i in range(17)]; p.stalk(vine, .005, 0, 3); n = (4, 14, 34, 42)[s]
    for i in range(n):
        t = .15 + .85 * (i + .5) / n; a = i * GA + r.uniform(-.4, .4); d = .05 + .07 * r.random(); z = h * t; q = (math.cos(a) * d, math.sin(a) * d, z + .02)
        if i % 3 == 0: p.stalk([(.02, 0, z - .02), q], .003, 0, 3)
        p.leaf(q, a, r.uniform(0, .5), (.08, .13, .16, .16)[s] * r.uniform(.8, 1.15), 'bean', 1.05)
    for i in range((0, 0, 6, 22)[s]):
        a = i * GA; z = h * (.25 + .65 * i / 22 * (1 if s == 3 else 3)); x, y = .13 * math.cos(a), .13 * math.sin(a); L = .16 if s == 3 else .07; p.fruit((x, y, z), [(0, .002), (.01, .006), (L * .5, .0065), (L * .95, .005), (L, .001)], 'unripe', (math.cos(a) * .15, math.sin(a) * .15, -1), n=4)
    if s == 2: [p.flower((.12 * math.cos(i * GA), .12 * math.sin(i * GA), h * (.5 + .08 * i)), .028, 'white') for i in range(6)]


def strawberry(p, s):
    r = p.r; n = (4, 9, 16, 20)[s]; H = (.05, .10, .15, .17)[s]
    for i in range(n):
        a = i * GA + r.uniform(-.2, .2); t = (i + .5) / n; d = H * (1.15 - .75 * t); z = H * (.45 + .6 * t); q = (math.cos(a) * d, math.sin(a) * d, z); p.stalk([(0, 0, 0), (q[0] * .45, q[1] * .45, z * .75), q], .003, 1, 3); p.leaf(q, a, r.uniform(.1, .45), (.05, .08, .11, .12)[s] * r.uniform(.85, 1.1), 'strawberry', 1.1, .8)
    cone = [(0, .006), (.005, .015), (.014, .019), (.026, .015), (.036, .007), (.04, .001)]
    for i in range((0, 0, 5, 11)[s]):
        a = i * 1.17 + .3; d = .15 + .035 * (i % 3); x, y = math.cos(a) * d, math.sin(a) * d; z = .05 + .02 * (i % 2); p.stalk([(0, 0, .03), (x * .6, y * .6, .11), (x, y, z)], .0022, 1, 3); green = s == 2 or i % 5 == 4; k = .75 if green else 1.15
        p.fruit((x, y, z), [(e * k, q * k) for e, q in cone], 'unripe' if green else 'berry', (math.cos(a) * .3, math.sin(a) * .3, -1), n=7); [p.leaf((x, y, z + .001), a + j * 1.57, -.2, .018 * k, 'pepper', .6, .5, rows=1) for j in range(4)]
    for i in range((0, 0, 5, 3)[s]): a = i * 1.9 + 1; p.stalk([(0, 0, .03), (math.cos(a) * .12, math.sin(a) * .12, H + .05)], .002, 1, 3); p.flower((math.cos(a) * .12, math.sin(a) * .12, H + .055), .03, 'white')


def melon(p, s):
    r = p.r
    if s == 0: bush(p, .06, 4, .07, 'melon', 1.0); return
    runs = 3 if s == 1 else 4; L = (0, .25, .42, .48)[s]
    for k in range(runs):
        a0 = k * 2 * math.pi / runs + .5; pts = [(math.cos(a0 + .35 * i / 6) * L * i / 6 * (1 if abs(math.cos(a0)) < .5 else .7), math.sin(a0 + .35 * i / 6) * L * i / 6 * 1.2, .02 + .015 * math.sin(i * 1.4)) for i in range(7)]; p.stalk(pts, .006, 0, 4)
        for i in range(1, 7):
            for q in range(2 if s > 1 else 1):
                x, y, z = pts[i]; a = a0 + (1.2 if (i + q) % 2 else -1.2) + r.uniform(-.4, .4); hh = r.uniform(.06, .13) * (.7 if s == 1 else 1); e = (x + math.cos(a) * .05, y + math.sin(a) * .05, z + hh); p.stalk([(x, y, z), e], .003, 1, 3); p.leaf(e, a, r.uniform(-.1, .35), (.0, .09, .13, .14)[s] * r.uniform(.8, 1.15), 'melon', 1.05, .7)
        if s == 2: p.flower((pts[4][0], pts[4][1], .13), .04, 'yellow')
    ball = [(1 - math.cos(math.pi * i / 8), math.sin(math.pi * i / 8)) for i in range(9)]
    for i in range((0, 0, 2, 3)[s]): R = .03 if s == 2 else .078 - .006 * i; a = .2 + i * 2.2; p.fruit((math.cos(a) * .17, math.sin(a) * .26, 2 * R * .97), [(d * R * .97, q * R) for d, q in ball], 'unripe' if s == 2 else 'net', (.15, .1, -1), n=12)


def lettuce(p, s):
    r = p.r; n = (5, 11, 20, 30)[s]; S = (.05, .09, .14, .165)[s]
    for i in range(n): t = i / n; a = i * GA; d = S * .16 * (1 - t); p.leaf((math.cos(a) * d, math.sin(a) * d, .004 + .02 * t), a, .25 + 1.1 * t + r.uniform(-.08, .08), S * (1.05 - .35 * t) * r.uniform(.9, 1.1), 'lettuce', 1.15 - .2 * t, .15 + .3 * t, .5, 4)


def cucumber(p, s):
    """Trained up a string: big lobed leaves, yellow flowers, long fruit hanging below them."""
    h = (.10, .55, 1.2, 1.55)[s]; r = p.r
    if s == 0: bush(p, .08, 4, .08, 'melon', 1.0); return
    p.stalk([(.02, 0, -.05), (.02, 0, 1.75)], .004, 2, 4); p.stalk([(.02 + .02 * math.cos(i * 1.2), .02 * math.sin(i * 1.2), h * i / 14) for i in range(15)], .008, 0, 4); n = (0, 10, 20, 26)[s]
    for i in range(n):
        t = .12 + .88 * (i + .5) / n; a = i * GA + r.uniform(-.3, .3); d = .09 + .05 * r.random(); z = h * t; q = (math.cos(a) * d, math.sin(a) * d, z + .05); p.stalk([(.02, 0, z), q], .004, 1, 3); p.leaf(q, a, r.uniform(-.1, .35), (0, .15, .19, .2)[s] * r.uniform(.85, 1.1), 'melon', 1.05, 1.0)
    for i in range((0, 0, 4, 10)[s]):
        a = i * GA + .8; z = h * (.3 + .062 * i * (1 if s == 3 else 2)); x, y = .1 * math.cos(a), .1 * math.sin(a); k = 1 if s == 3 else .45; p.stalk([(.02, 0, z + .03), (x, y, z)], .004, 1, 3)
        p.fruit((x, y, z), [(0, .006 * k), (.012 * k, .016 * k), (.05 * k, .02 * k), (.13 * k, .02 * k), (.165 * k, .014 * k), (.175 * k, .003)], 'cuke', (math.cos(a) * .1, math.sin(a) * .1, -1), n=7)
    for i in range(5): a = i * GA + 2; p.flower((.13 * math.cos(a), .13 * math.sin(a), h * (.45 + .1 * i)), .045, 'yellow')


CROPS = dict(Cucumber=cucumber, Pepper=pepper, Eggplant=eggplant, Beans=beans, Strawberry=strawberry, Cantaloupe=melon, Lettuce=lettuce)

if __name__ == "__main__":
    reset(); d = os.path.join(OUT, G); g3, ps = card_textures(os.path.join(d, "Textures"), "BedCrops", atlas_picture(), smooth=80)
    folder_meta(os.path.join(d, "Materials")); gm = mat_file(os.path.join(d, "Materials", "BedCrops.mat"), "BedCrops", *g3, cutout=True); m = final_material("BedCrops", ps, cutout=True); show = []
    for c, (name, fn) in enumerate(CROPS.items()):
        for s in range(4):
            p = Plant(c * 10 + s); fn(p, s); nm = "%s_%d" % (name, s + 1); o = p.obj(nm + "_LOD0", m); f = os.path.join(d, nm + ".fbx"); far = lod(o, .45, nm + "_LOD1") if tris(o) > 150 else dup(o, nm + "_LOD1")
            export_fbx([o, far], f); fbx_meta(f, {"BedCrops": gm}, lod_pct=(.12, .012)); lo, hi = size_of([o]); dm = hi - lo; t = [tris(o), tris(far)]; print("PLANT", nm, t, [round(v, 2) for v in dm])
            register("Bed_" + nm, path="%s/%s/%s" % (RES, G, nm), size=[round(v, 2) for v in dm], tris=t, tex=N, use="One plant, growth stage %d of 4" % (s + 1), place="Greenhouse beds (CropbedVisuals)", kb=os.path.getsize(f) // 1024, sheet="docs/art/sheets/BedCrops.jpg")
            bpy.data.objects.remove(far, do_unlink=True); show.append(o)
    shots = []
    for c, name in enumerate(CROPS):
        row = show[c * 4:c * 4 + 4]; w = (.7, .6, .7, .6, .45, 1.0, .4)[c]
        for i, o in enumerate(row): o.location.x = (i - 1.5) * w
        bpy.context.view_layer.update(); bpy.context.view_layer.objects.active = row[0]; [apply(o) for o in row]
        shots += render_views(row, os.path.join(SHEETS, "_" + name), ((12, 24, 1.15),), res=(760, 420), samples=24, person_at=False, ground_col=(.12, .07, .045))
    sheet(shots, os.path.join(SHEETS, "BedCrops.jpg"), cols=2, label="Greenhouse bed plants: cucumber, pepper / eggplant, beans / strawberry, cantaloupe / lettuce")
