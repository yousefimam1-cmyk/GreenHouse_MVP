"""Props and gathering spots: one 2K atlas (Props), many small models. Fronts face -Y here (+Z in Unity)."""
import sys, os, random; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import patterns

reset()
_rock = rock


def rock(name, r, seed, mat, squash=0.7, loc=(0, 0, 0), rough=0.28, sub=2, stretch=(1, 1)):
    """The library boulder, one subdivision finer, weathered: soft lumps plus flat broken faces."""
    from mathutils import noise
    o = _rock(name, r, seed, mat, squash, (0, 0, 0), rough * .8, sub, stretch)
    if r > .25: sel([o]); m = o.modifiers.new('s', 'SUBSURF'); m.levels = 1; m.render_levels = 1; bpy.ops.object.modifier_apply(modifier='s')
    for v in o.data.vertices:
        q = v.co / r; d = noise.noise(q * 1.7 + Vector((seed, 0, 0))) * .16 + abs(noise.noise(q * 3.6 + Vector((0, seed, 0)))) * -.13; v.co += v.co.normalized() * d * r
        if v.co.z < 0.02: v.co.z = -.06
    shade(o, True, 34); return move(o, loc)


W = {a: m_wood("wood" + a, hexc('8a6038'), axis=a, bevel=0.012) for a in 'XYZ'}
pale = m_wood("pale", hexc('b08a58'), hexc('8a6a40'), axis='X', planks=0.11)
thatch = m_wood("thatch", hexc('d3aa5a'), hexc('93702e'), axis='Z', planks=0.0, bump=1.1, rough=0.95)
straw = m_wood("straw", hexc('dcb863'), hexc('a8842f'), axis='Z', bump=1.2, rough=0.95, bevel=0.05)
clay = m_flat("clay", hexc('b5673c'), rough=0.8, vary=0.15, scale=4, bevel=0.02)
sack = m_plaster("sack", hexc('c9ad7c'), hexc('a2875a'), patch=2.0, grain=40, bump=0.5, bevel=0.05, rough=0.95)
stone = m_plaster("rockm", hexc('9c8769'), hexc('6e5c48'), patch=1.6, grain=9, bump=0.9, bevel=0.07, ground=(hexc('7a5d41'), 0.25)); stone["edge_r"] = 0.09
gyps = m_plaster("gyps", hexc('e9e2d2'), hexc('bfb39a'), patch=2.2, grain=12, bump=0.7, bevel=0.05, ground=(hexc('a88d68'), 0.12))
salt = m_plaster("salt", hexc('efece4'), hexc('cfc8b8'), patch=3.0, grain=30, bump=0.8, bevel=0.03, rough=0.75)
clayb = m_plaster("clayb", hexc('a5603c'), hexc('7c4329'), patch=1.2, grain=14, bump=0.7, bevel=0.06, finger=0.3)
dead = m_wood("dead", hexc('9a8a76'), hexc('6a5a48'), axis='Z', bump=1.0)
ash = m_flat("ash", hexc('4a4440'), rough=0.95, vary=0.3, scale=8)
char = m_flat("char", hexc('2e2623'), rough=0.9, vary=0.3, scale=10, bump=0.6)
iron = m_flat("iron", hexc('4a4038'), rough=0.6, vary=0.2)
brass = m_flat("brass", hexc('c9a24a'), rough=0.35, metal=1.0, vary=0.1)
goat = m_image("goat", patterns.stripe_cloth("goat", palette=[(52, 42, 36), (36, 30, 27), (214, 204, 182), (52, 42, 36), (52, 42, 36)],
               rows=[("plain", 0, 70), ("plain", 1, 26), ("plain", 0, 50), ("line", 2, 7), ("plain", 1, 30), ("line", 2, 7)]), rough=0.97); goat["uv_scale"] = 0.9
sadu = m_image("sadu", patterns.stripe_cloth("sadu"), rough=0.95); sadu["uv_scale"] = 2.2
awn = m_image("awn", patterns.stripe_cloth("awn2", palette=[(206, 106, 40), (236, 226, 204), (236, 226, 204), (206, 106, 40), (206, 106, 40)], rows=[("plain", 0, 40), ("plain", 1, 40)] * 4), rough=0.95); awn["uv_scale"] = 1.4
rug = m_image("rug", patterns.stripe_cloth("rug", seed=9, palette=[(128, 36, 34), (34, 28, 30), (226, 214, 190), (40, 70, 110), (128, 36, 34)]), rough=0.97); rug["uv_scale"] = 1.6
goods = [m_flat("g%d" % i, hexc(h), rough=0.6, vary=0.3, scale=30, bump=0.8) for i, h in enumerate(('c23b22', 'e0a030', '5f8f3a', '7a3a1c', 'd8862a'))]
JAR = [(0.1, 0), (0.17, 0.05), (0.27, 0.3), (0.28, 0.48), (0.2, 0.68), (0.13, 0.76), (0.16, 0.84), (0.11, 0.8)]
P = []; PIECES = []; S = 7.0


def add(objs, name, use, place):
    pid = len(PIECES) + 1; x = (pid - 1) % 6 * S; y = (pid - 1) // 6 * S
    o = join([q for q in objs if q is not None], name); move(o, (x, y, 0)); piece(o, pid); P.append(o)
    PIECES.append(dict(id=pid, name=name, origin=(x, y, 0), use=use, place=place))


def cloth(mat, w, d, loc, rot=(0, 0, 0), thick=0.035, axis='Z', r90=False):
    o = box("cloth", (w, d, thick), (0, 0, 0), mat); uv_planar(o, axis, rot90=r90)
    return move(o, loc, rot)


def crate(loc, k, rz=0.0, fill=True):
    o = [box("cr", (0.6, 0.42, 0.3), (0, 0, 0), pale, bevel=0.012)]
    c = box("c", (0.54, 0.36, 0.3), (0, 0, 0.05), pale); cut(o[0], c)
    if fill:
        for i in range(3):
            for j in range(2):
                o.append(tag(lathe("fruit", [(0.01, 0), (0.085, 0.05), (0.09, 0.1), (0.01, 0.16)], (-0.18 + i * 0.18, -0.09 + j * 0.18, 0.2), goods[k % 5], segs=9), 2))
    return move(join(o, "crate"), loc, (0, 0, rz))


def sackm(loc, rz=0.0, lying=False):
    o = lathe("sack", [(0.2, 0), (0.27, 0.08), (0.29, 0.4), (0.24, 0.62), (0.09, 0.7), (0.13, 0.8), (0.01, 0.78)], (0, 0, 0), sack, segs=16)
    for v in o.data.vertices: a = math.atan2(v.co.y, v.co.x); k = 1 + .035 * math.sin(a * 5 + v.co.z * 9) + .05 * math.sin(a * 2 + 1); v.co.x *= k; v.co.y *= k
    return move(o, loc, (math.pi / 2 if lying else 0, 0, rz), (1, 0.8, 1))


# ---- market stall (3.1 x 2.1 footprint, counter towards the front)
o = [box("counter", (3.0, 1.1, 0.9), (0, 0, 0), pale, bevel=0.015), box("top", (3.15, 1.25, 0.06), (0, 0, 0.9), W['X'], bevel=0.01)]
sk = box("skirt", (3.0, 0.03, 0.75), (0, 0, 0), sadu); uv_planar(sk, 'Y'); o.append(move(sk, (0, -0.57, 0.1)))
for sx in (-1.5, 1.5):
    for sy, hh in ((-0.85, 2.25), (0.75, 2.7)):
        o.append(box("post", (0.08, 0.08, hh), (sx, sy, 0), W['Z']))
o.append(cloth(awn, 3.3, 2.1, (0, -0.1, 2.42), (math.radians(-15), 0, 0), r90=True))
fr = box("fringe", (3.3, 0.03, 0.26), (0, 0, 0), awn); uv_planar(fr, 'Y'); o.append(move(fr, (0, -1.12, 1.92)))
for i in range(4):
    bx = -1.1 + i * 0.74
    o.append(lathe("basket", [(0.2, 0), (0.3, 0.18), (0.27, 0.18), (0.18, 0.03)], (bx, -0.1, 0.96), thatch, segs=16))
    o.append(tag(lathe("heap", [(0.27, 0), (0.2, 0.12), (0.01, 0.2)], (bx, -0.1, 1.1), goods[i], segs=14, cap_bottom=False), 1))
o.append(tag(crate((1.0, 0.95, 0), 1, 0.2), 1)); o.append(tag(sackm((-1.9, 0.2, 0), 0.4), 1))
add(o, "Stall", "Market stall with striped awning, baskets of produce; counter faces +Z", "Souqs, roadside stand, farm shop (catalog id ShopStall)")

# ---- camp tent (goat hair, open to the front), 5.2 x 3.6 x 2.5
o = []
nx, ny = 6, 4; tw, td = 5.2, 3.6
V_, F_ = [], []
for j in range(ny + 1):
    for i in range(nx + 1):
        u, v = i / nx, j / ny
        peak = 1.0 - abs(v - 0.5) * 2
        sagx = 0.22 * abs(math.sin(u * math.pi * 2))
        z = 1.45 + (1.0 - sagx) * peak * 1.0 - sagx * 0.25
        V_.append(((u - 0.5) * tw, (v - 0.5) * td, z))
for j in range(ny):
    for i in range(nx):
        a = j * (nx + 1) + i; F_.append((a, a + 1, a + nx + 2, a + nx + 1))
roof = raw("roof", V_, F_, goat, sharp=60); uv_planar(roof, 'Z'); sol = roof.modifiers.new("s", 'SOLIDIFY'); sol.thickness = 0.04; sel([roof]); bpy.ops.object.modifier_apply(modifier="s"); o.append(roof)
bk = box("back", (tw, 0.04, 1.5), (0, td / 2 - 0.05, 0), goat); uv_planar(bk, 'Y'); o.append(bk)
for sx in (-1, 1):
    sd = box("side", (0.04, td - 0.1, 1.5), (sx * (tw / 2 - 0.03), 0, 0), goat); uv_planar(sd, 'X'); o.append(sd)
for px in (-tw / 3, 0, tw / 3):
    o.append(cyl("pole", 0.045, 2.5, (px, 0, 0), W['Z'], segs=6))
    o.append(cyl("pole", 0.04, 1.5, (px, -td / 2 + 0.05, 0), W['Z'], segs=5))
for px in (-tw / 2, -tw / 6, tw / 6, tw / 2):
    for sy in (-1, 1):
        o.append(tag(tube("rope", [(px, sy * td / 2, 1.45), (px * 1.12, sy * (td / 2 + 1.2), 0.0)], 0.015, W['Z'], segs=3, caps=False), 2))
o.append(cloth(rug, 3.4, 2.2, (0, 0.2, 0.0), thick=0.03))
div = box("div", (0.05, 2.0, 1.3), (0.9, 0.6, 0), sadu); uv_planar(div, 'X'); o.append(div)
for cx in (-1.8, -0.6):
    c = box("cush", (1.1, 0.5, 0.2), (cx, 1.3, 0.03), sadu, bevel=0.06); uv_planar(c, 'Z'); o.append(tag(c, 1))
add(o, "Tent", "Goat-hair camp tent, open to +Z, rug, cushions, Sadu-style divider", "Bedouin camp, desert rest stops, herders (WorldPlaces.Tent)")

# ---- crates, sacks, jars
add([crate((0, 0, 0), 0), crate((0.68, 0.02, 0), 2, 0.08), crate((0.3, 0, 0.3), 4, -0.1), crate((1.4, 0.1, 0), 3, 0.5, False)], "Crates", "Stack of produce crates", "Markets, packing shed, farm store (WorldPlaces.Crates)")
add([box("pal", (2.1, 1.4, 0.1), (0, 0, 0), pale, bevel=0.01), sackm((-0.5, -0.3, 0.1)), sackm((0.1, -0.3, 0.1), 0.6), sackm((0.7, -0.25, 0.1), 0.2), sackm((-0.3, 0.3, 0.1), 1.0), sackm((0.45, 0.35, 0.1), -0.4),
     sackm((0.1, 0.0, 0.95), 0.3, True)], "Sacks", "Grain sacks on a pallet", "Mills, markets, farm store (WorldPlaces.Sacks)")
add([lathe("j", JAR, (0, 0, 0.0), clay, segs=20), lathe("j", [(r * 0.75, z * 0.8) for r, z in JAR], (0.55, 0.1, 0), clay, segs=18), lathe("j", [(r * 1.3, z * 1.25) for r, z in JAR], (-0.7, 0.15, 0), clay, segs=20),
     tag(box("lid", (0.3, 0.3, 0.03), (-0.7, 0.15, 1.04), W['X'], bevel=0.01), 2)], "Jars", "Three clay water jars", "Doorways, wells, markets (WorldPlaces.Jar)")

# ---- straw heap, cushions (floor majlis), campfire
hp = lathe("heap", [(1.42, 0), (1.36, 0.12), (1.3, 0.35), (1.17, 0.65), (1.0, 0.95), (0.78, 1.25), (0.52, 1.52), (0.27, 1.72), (0.01, 1.82)], (0, 0, 0), straw, segs=26, sharp=80)
rnd = random.Random(5)
for v in hp.data.vertices: v.co.x += rnd.uniform(-0.05, 0.05); v.co.y += rnd.uniform(-0.05, 0.05)
wisps = []
for k in range(90):      # loose straw standing off the heap and lying round it
    a = rnd.uniform(0, 6.283); t = rnd.random(); q = 1.42 * (1 - t * .8) + (.25 if t < .1 else 0); z = 0.02 if t < .1 else 1.75 * t ** 1.15; d = Vector((math.cos(a), math.sin(a), rnd.uniform(-.2, .9) if t >= .1 else .05)).normalized(); w = Vector((-math.sin(a), math.cos(a), 0)) * rnd.uniform(-.6, .6); p0 = Vector((math.cos(a) * q * .95, math.sin(a) * q * .95, z)); wisps.append(tube('wisp', [tuple(p0), tuple(p0 + (d + w).normalized() * rnd.uniform(.14, .34))], .008, straw, segs=3, caps=False))
wisps = tag(join(wisps, 'wisps'), 1)
add([hp, wisps, tag(box("fork", (0.05, 0.05, 1.7), (1.0, -0.6, 0), W['Z'], rot=(0.3, 0.25, 0)), 2)], "StrawHeap", "Straw heap 2.6 m wide with a pitchfork", "Farm yards, threshing floors, Delta roofs and fields")
o = [cloth(rug, 3.2, 2.2, (0, 0, 0), thick=0.03)]
for (cx, cy, w, d) in ((0, 1.0, 3.2, 0.6), (-1.45, -0.1, 0.6, 1.8), (1.45, -0.1, 0.6, 1.8)):
    c = box("seat", (w, d, 0.22), (cx, cy, 0.03), sadu, bevel=0.07); uv_planar(c, 'Z', rot90=w < d); o.append(c)
for (cx, cy, rz) in ((-0.9, 1.25, 0), (0.9, 1.25, 0), (-1.72, 0.1, math.pi / 2), (1.72, 0.1, math.pi / 2)):
    c = box("backc", (0.9, 0.2, 0.42), (0, 0, 0), rug, bevel=0.07); uv_planar(c, 'Y'); o.append(tag(move(c, (cx, cy, 0.25), (0, 0, rz)), 1))
o.append(tag(cyl("tray", 0.3, 0.02, (0, 0, 0.04), brass, segs=12), 1))
o.append(tag(lathe("dallah", [(0.07, 0), (0.1, 0.03), (0.06, 0.14), (0.085, 0.2), (0.03, 0.27), (0.01, 0.33)], (0.05, 0, 0.06), brass, segs=8), 2))
add(o, "Cushions", "Floor seating: rug, three long cushions, back rests, coffee tray", "Majlis, tents, cafe corners, house decor (FarmDecor / Decorations)")
o = [cyl("ashes", 0.5, 0.04, (0, 0, 0), ash, segs=10)]
for k in range(8):
    a = 2 * math.pi * k / 8; o.append(rock("st", 0.17, 30 + k, stone, 0.8, (0.62 * math.cos(a), 0.62 * math.sin(a), 0), sub=1))
for k in range(4):
    a = math.pi * k / 4 + 0.3
    o.append(cyl("log", 0.06, 0.8, (0.3 * math.cos(a), 0.3 * math.sin(a), 0.03), char if k % 2 else dead, segs=6, rot=(0, math.radians(62), a + math.pi)))
add(o, "Campfire", "Fire place: stone ring, charred logs, ash (flame and smoke come from the vfx)", "Camps, farm yard evenings, tea spots")

# ---- fence and gate (wood posts, rails, palm-rib infill), 3 m segment along X
o = []
for px in (-1.5, 1.5): o.append(cyl("fp", 0.07, 1.35, (px, 0, 0), W['Z'], segs=6, r_top=0.06))
for z in (0.35, 0.95): o.append(box("rail", (3.0, 0.05, 0.09), (0, 0, z), W['X']))
for i in range(13): o.append(tag(box("rib", (0.035, 0.03, 1.1 + 0.08 * ((i * 7) % 3)), (-1.38 + i * 0.23, 0.04, 0.08), W['Z'], rot=(0, 0.04 * ((i % 3) - 1), 0)), 1))
add(o, "Fence_3m", "Fence segment 3 m: posts, two rails, palm ribs", "Pens, yard edges, gardens (replaces Resources/Models/Fence)")
o = []
for px in (-1.0, 1.0): o.append(cyl("gp", 0.09, 1.9, (px, 0, 0), W['Z'], segs=6))
o.append(box("gtop", (2.3, 0.1, 0.1), (0, 0, 1.85), W['X']))
for z in (0.3, 0.75, 1.2): o.append(box("gr", (1.8, 0.05, 0.1), (0, 0, z), W['X']))
o.append(box("gd", (0.09, 0.04, 2.0), (-0.85, 0.03, 0.25), W['Z'], rot=(0, math.radians(58), 0)))
for i in range(7): o.append(tag(box("gs", (0.09, 0.03, 1.15), (-0.75 + i * 0.25, 0.03, 0.2), W['Z']), 1))
add(o, "Fence_Gate", "Wooden gate 2 m between posts with a top bar", "Pens and yards")

# ---- gathering spots (StationLooks asks for Nodes/<id>)
G = "Gathering spot (crafting); about 1.6 m footprint"
add([rock("r", 0.7, 1, stone, 0.75), rock("r", 0.42, 2, stone, 0.7, (0.8, 0.3, 0)), rock("r", 0.3, 3, stone, 0.7, (-0.6, 0.5, 0))], "Node_rock", "Boulders: stone", G)
add([rock("r", 0.6, 4, stone, 0.6, stretch=(1.3, 0.9)), rock("g", 0.42, 5, gyps, 0.9, (0.25, -0.35, 0.1), rough=0.4, sub=1), rock("g", 0.3, 6, gyps, 1.1, (-0.45, -0.3, 0.05), rough=0.4, sub=1),
     rock("g", 0.22, 7, gyps, 0.8, (0.7, 0.1, 0), rough=0.4, sub=1)], "Node_gypsum_seam", "Gypsum seam: pale crystals in tan rock", G)
add([rock("r", 0.16 + 0.03 * (k % 3), 10 + k, stone, 0.7, (0.4 * math.cos(k * 1.3), 0.4 * math.sin(k * 1.3), 0), sub=1) for k in range(6)], "Node_loose_stone", "Loose stones", G)
o = [cyl("crust", 0.85, 0.035, (0, 0, 0), salt, segs=9)]
for k in range(7):
    a = k * 0.9; o.append(prism("plate", [(-0.2, 0), (0.22, 0.02), (0.18, 0.05), (-0.16, 0.04)], 0.34, (0.5 * math.cos(a), 0.5 * math.sin(a), 0.03), salt, rot=(0, 0, a * 1.7)))
o += [rock("s", 0.2, 20, salt, 0.8, (0.1, 0.05, 0), sub=1), rock("s", 0.13, 21, salt, 0.8, (-0.35, 0.3, 0), sub=1)]
add(o, "Node_salt_crust", "Salt crust: white plates and small mounds", G)
o = []
rnd = random.Random(3)
for k in range(12):
    a = rnd.uniform(0, math.pi); L = rnd.uniform(0.6, 1.2); x, y, z = rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), 0.02 + 0.03 * (k % 4); d = Vector((math.cos(a), math.sin(a), 0)); w = Vector((-d.y, d.x, 0)); c = Vector((x, y, z)); m = dead if k % 2 else W['Z']
    p = [c - d * L / 2, c - d * L * .15 + w * rnd.uniform(-.06, .06) + Vector((0, 0, .03)), c + d * L * .2 + w * rnd.uniform(-.06, .06), c + d * L / 2 + Vector((0, 0, rnd.uniform(0, .1)))]
    o.append(tube("tw", [tuple(q) for q in p], [.024, .02, .015, .006], m, segs=5)); o.append(tag(tube("tw", [tuple(p[2]), tuple(p[2] + (d + w * rnd.choice((-1, 1))) * rnd.uniform(.12, .24) + Vector((0, 0, .05)))], [.012, .004], m, segs=3), 1))
add(o, "Node_twigs", "Fallen twigs: a scatter of dry sticks", G)
o = [tube("dw", [(0, 0, -.1), (.02, 0, .25), (.06, .02, .7), (.02, .05, 1.2), (.1, .02, 1.65)], [.27, .2, .16, .13, .08], dead, segs=11), tube("dw", [(.05, .03, .9), (.3, -.05, 1.25), (.62, -.02, 1.45), (.8, .1, 1.8)], [.09, .07, .045, .015], dead, segs=7),
     tube("dw", [(.03, .04, 1.15), (-.2, .1, 1.45), (-.3, .05, 1.8), (-.55, .1, 2.0)], [.08, .06, .04, .012], dead, segs=7), tube("dw", [(.1, .02, 1.6), (.12, -.1, 1.95), (.02, -.2, 2.3)], [.07, .04, .012], dead, segs=6), tube("dw", [(.62, -.02, 1.45), (.85, -.15, 1.5), (1.0, -.12, 1.62)], [.03, .02, .008], dead, segs=4),
     tube("dw", [(-.3, .05, 1.8), (-.28, -.1, 2.05)], [.03, .008], dead, segs=4), tube("dw", [(.1, -.25, .03), (.5, -.5, .09), (1.0, -.55, .04)], [.05, .045, .02], dead, segs=6)]
add(o, "Node_deadwood", "Dead tree stump with broken branches", G)
o = [rock("c", 0.75, 40, clayb, 0.55, stretch=(1.3, 0.9)), rock("c", 0.3, 41, clayb, 0.7, (0.7, -0.5, 0), sub=1), rock("c", 0.22, 42, clayb, 0.7, (-0.6, -0.55, 0), sub=1)]
add(o, "Node_clay_bank", "Clay bank: red-brown lumps", G)

ob = join(P, "props")
finish_kit(ob, "Props", "Props", PIECES, size=2048, ao_dist=0.7, views=((25, 28, 1.0), (205, 30, 1.0)))
