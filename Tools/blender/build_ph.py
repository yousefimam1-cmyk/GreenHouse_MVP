"""Props made from Poly Haven models and textures (CC0), fitted to the game's sizes. One 2K set per source asset (phone 512),
LOD0-2. Sources are downloaded to /tmp/ph/src and not kept. Rebuild: python3 Tools/blender/build_ph.py [name ...]"""
import sys, os, json, math, random, urllib.request; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import mzlib
from mathutils import noise
import numpy as np

SRC = "/tmp/ph/src"
PROPS = os.path.join(mzlib.OUT, "Props")
ONLY = sys.argv[1:]


def get(url, p=None):
    d = urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "mazraa-build"}), timeout=180).read()
    if p:
        os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "wb").write(d)
    return d


def fetch_model(a):
    d = os.path.join(SRC, a)
    if not os.path.exists(d + "/ok"):
        g = json.loads(get("https://api.polyhaven.com/files/" + a))["gltf"]["2k"]["gltf"]
        get(g["url"], d + "/m.gltf")
        for k, v in g["include"].items(): get(v["url"], d + "/" + k)
        open(d + "/ok", "w")
    return d


def fetch_texture(a):
    d = os.path.join(SRC, a)
    if not os.path.exists(d + "/ok"):
        f = json.loads(get("https://api.polyhaven.com/files/" + a))
        for k, n in (("Diffuse", "diff"), ("nor_gl", "nor_gl"), ("arm", "arm"), ("AO", "ao"), ("Rough", "rough")):
            if k in f: get(f[k]["2k"]["jpg"]["url"], "%s/%s_%s.jpg" % (d, a, n))
        if "arm" not in f:
            ro = Image.open("%s/%s_rough.jpg" % (d, a)).convert("L")
            ao = Image.open("%s/%s_ao.jpg" % (d, a)).convert("L") if "AO" in f else Image.new("L", ro.size, 255)
            Image.merge("RGB", (ao, ro, Image.new("L", ro.size, 0))).save("%s/%s_arm.jpg" % (d, a))
        open(d + "/ok", "w")
    return d


used = {}      # material name -> mat guid, for this output


def texset(asset, mat, diff, nrm, arm):
    """Write one PH texture set and its Unity material; returns (Blender material, guid)."""
    name = "PH_" + mat
    tdir = os.path.join(PROPS, "Textures"); os.makedirs(tdir, exist_ok=True); mzlib.folder_meta(tdir)
    pa, pn, pm = [os.path.join(tdir, name + s) for s in ("_d.jpg", "_n.jpg", "_m.png")]
    if not os.path.exists(pm):
        Image.open(diff).convert("RGB").resize((2048, 2048), Image.LANCZOS).save(pa, quality=90)
        Image.open(nrm).convert("RGB").resize((2048, 2048), Image.LANCZOS).save(pn, quality=92, subsampling=0)
        a = Image.open(arm).convert("RGB").resize((1024, 1024), Image.LANCZOS)
        ao, ro, me = a.split()
        Image.merge("RGBA", (me, ao, Image.new("L", a.size, 128), ro.point(lambda v: 255 - v))).save(pm, optimize=True)
    g = (mzlib.tex_meta(pa, True, False, 2048, wrap=0), mzlib.tex_meta(pn, False, True, 2048, wrap=0), mzlib.tex_meta(pm, False, False, 1024, wrap=0))   # tiled: repeat, not clamp
    mp = os.path.join(PROPS, "Materials", name + ".mat")
    used[name] = mzlib.mat_file(mp, name, g[0], g[1], g[2], smooth_max=0.75)
    mzlib.folder_meta(os.path.dirname(mp))
    m = bpy.data.materials.get(name) or mzlib.final_material(name, (pa, pn, pm))
    return m


def source(asset, tris_max, h=None, w=None, scale=1.0, drop=None, scatter=None):
    """One PH model joined, decimated, standing on the origin at the wanted height / width, with our materials."""
    d = fetch_model(asset)
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=d + "/m.gltf")
    new = [o for o in bpy.context.scene.objects if o not in before]
    obs = [o for o in new if o.type == 'MESH']
    for o in obs:
        m = o.matrix_world.copy(); o.parent = None; o.matrix_world = m
    for o in new:
        if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    gj = json.load(open(d + "/m.gltf"))
    def img(t, flat=(128, 128, 255), name="flat_n"):      # a map the source leaves out gets a plain one
        if t: return d + "/" + gj["images"][gj["textures"][t["index"]]["source"]]["uri"]
        p = d + "/" + name + ".png"; Image.new("RGB", (64, 64), flat).save(p); return p
    mats = {}
    for gm in gj["materials"]:
        if drop and drop in gm["name"]: continue
        pbr = gm.get("pbrMetallicRoughness", {})
        arm = pbr.get("metallicRoughnessTexture")
        mats[gm["name"]] = texset(asset, gm["name"], img(pbr["baseColorTexture"]), img(gm.get("normalTexture")), img(arm, (255, 200, 0), "flat_arm"))
    for o in obs:
        apply(o)
        keys = [m.name.split(".")[0] if m.name not in mats else m.name for m in o.data.materials]
        if drop:
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if drop in keys[f.material_index]], context='FACES')
            bm.to_mesh(o.data); bm.free()
        for i, k in enumerate(keys):
            if k in mats: o.data.materials[i] = mats[k]
    for o, (x, y, k, rz) in zip(obs, scatter or ()):      # loose pieces laid out as a pile, not in the source's row
        pts = [v.co for v in o.data.vertices]; c = Vector(((min(p.x for p in pts) + max(p.x for p in pts)) / 2, (min(p.y for p in pts) + max(p.y for p in pts)) / 2, min(p.z for p in pts)))
        o.data.transform(Matrix.Translation((x, y, 0)) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Scale(k, 4) @ Matrix.Translation(-c))
    ob = join(obs, asset)
    while ob.data.uv_layers.active and ob.data.uv_layers[0].name != "UVMap": ob.data.uv_layers[0].name = "UVMap"
    n = tris(ob)
    if n > tris_max:
        sel([ob]); m = ob.modifiers.new("d", 'DECIMATE'); m.ratio = tris_max / n; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier="d")
    lo, hi = size_of([ob]); dim = hi - lo
    k = h / dim.z if h else w / max(dim.x, dim.y) if w else scale
    ob.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
    return ob


def place(ob, loc=(0, 0, 0), rz=0.0, rx=0.0, ry=0.0):
    ob.data.transform(Matrix.Translation(loc) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X'))
    return ob


def copy(ob):
    d = dup(ob, ob.name + "c"); return d


def floor(ob):
    lo, _ = size_of([ob]); ob.data.transform(Matrix.Translation((0, 0, -lo.z))); return ob


def done(parts, name, use, place_, lods=(0.4, 0.15)):
    ob = floor(join(parts, name))
    sel([ob]); bpy.ops.object.material_slot_remove_unused()
    ob.name = name + "_LOD0"; ob.data.name = ob.name
    objs = [ob] + [lod(ob, r, "%s_LOD%d" % (name, i + 1)) for i, r in enumerate(lods)]
    fbx = os.path.join(PROPS, name + ".fbx")
    export_fbx(objs, fbx)
    names = {m.name for m in ob.data.materials}
    mzlib.fbx_meta(fbx, {n: used[n] for n in names}, lod_pct=(0.12, 0.04, 0.008))
    lo, hi = size_of([ob]); dim = hi - lo; tl = [tris(o) for o in objs]
    shots = render_views([ob], os.path.join("/tmp/ph", name), ((30, 20, 0.85),), res=(600, 520), samples=24, person_at=False)
    os.replace(shots[0], "/tmp/ph/%s.jpg" % name)
    mzlib.register(name, path="Models/Mazraa/Props/" + name, size=[round(v, 2) for v in dim], tris=tl, tex=2048, use=use, place=place_,
                   kb=os.path.getsize(fbx) // 1024, sheet="docs/art/sheets/PH_props.jpg")
    print("DONE", name, tl, [round(v, 2) for v in dim])


def want(n):
    if ONLY and n not in ONLY: return False
    reset(); used.clear()
    return True


if want("Lantern"):
    o = source("wooden_lantern_01", 3000, h=0.66, drop="glass")
    done([o], "Lantern", "Wood and iron lantern; the lit panes are drawn in code", "Every lamp post and gate lamp")
if want("Drum"):
    done([source("barrel_03", 1500, h=0.93)], "Drum", "Blue steel drum", "Yards, depots (WorldPlaces.Barrel)")
if want("DrumRed"):
    done([source("Barrel_01", 2000, h=0.9)], "DrumRed", "Red steel drum", "Yards, depots")
if want("TyreStack"):
    t = source("old_tyre", 1400, w=0.92)
    lo, hi = size_of([t]); th = min(hi.x - lo.x, hi.y - lo.y)
    place(t, (0, 0, -0.46), 0); place(t, (0, 0, 0), 0, math.pi / 2); floor(t)
    parts = [t]
    for i in range(1, 3):
        c = copy(t); place(c, (0, 0, 0), i * 2.1); place(c, (0.04 * (-1) ** i, 0.03 * i, th * i * 0.98)); parts.append(c)
    done(parts, "TyreStack", "Three old tyres", "Workshops, yards, fuel stations")
if want("FirePit"):
    done([source("stone_fire_pit", 3500, w=1.3)], "FirePit", "Ring of stones with ash", "Camps, tea spots")
if want("FlowerPot"):
    done([source("planter_pot_clay", 1200, h=0.5)], "FlowerPot", "Clay planter", "Decor, doorways")
if want("ToolRack"):
    parts = []
    for i, (a, n, h, flip) in enumerate((("rusted_spade_01", 1500, 1.25, False), ("wooden_axe_03", 1000, 0.85, True), ("wooden_broom", 2500, 1.45, False), ("sledgehammer_01", 900, 1.0, True), ("rusted_spade_01", 1500, 1.15, False))):
        o = source(a, n, h=h)
        if flip: place(o, (0, 0, 0), 0, math.pi); floor(o)
        parts.append(place(o, (-1.6 + i * 0.72, 0, 0), 0.25 * (i % 2) - 0.1, -0.16))
    parts.append(place(source("wooden_bucket_01", 1800, h=0.55), (1.8, -0.12, 0), 0.6))
    done(parts, "ToolRack", "Spades, axe, broom, sledge and a bucket leaning on a wall", "Farm yard lean-to", lods=(0.35, 0.12))
if want("Node_rock"):
    done([source("namaqualand_boulder_02", 2500, w=2.25)], "Node_rock", "Boulders: stone", "Gathering spot")
if want("Node_loose_stone"):
    s = source("namaqualand_stones_01", 2500, w=1.15, scatter=((-0.22, 0.05, 2.2, 0.4), (0.2, 0.2, 2.6, 2.0), (0.06, -0.24, 2.0, 4.1), (0.33, -0.06, 2.4, 1.1), (-0.1, 0.3, 1.8, 5.0)))
    done([s], "Node_loose_stone", "Loose stones", "Gathering spot", lods=(0.4, 0.12))


# ---------------------------------------------------------------- wave 2: own shapes on shared sets
CELLS = {"tomato": ((176, 40, 28), .45, 0), "lemon": ((224, 180, 40), .5, 0), "onion": ((160, 92, 48), .55, 0), "green": ((74, 118, 40), .55, 0),
         "aubergine": ((70, 30, 66), .35, 0), "date": ((110, 60, 24), .5, 0), "brass": ((186, 142, 66), .32, 1), "iron": ((62, 56, 52), .55, 1),
         "cream": ((222, 210, 178), .4, 0), "glass": ((88, 36, 12), .08, 0), "rubber": ((26, 24, 22), .8, 0), "white": ((236, 232, 220), .35, 0),
         "teal": ((36, 104, 90), .45, 0), "twine": ((150, 118, 68), .9, 0), "orange": ((214, 116, 24), .55, 0), "red": ((150, 34, 30), .4, 0)}


def atlas():
    """One small colour atlas (4x4 cells) for produce, metals and paint."""
    d = os.path.join(SRC, "atlas"); os.makedirs(d, exist_ok=True)
    n = 256; col = np.zeros((1024, 1024, 3)); arm = np.zeros((1024, 1024, 3)); rnd = np.random.default_rng(5)
    for i, (c, ro, me) in enumerate(CELLS.values()):
        y, x = divmod(i, 4); s = (slice(y * n, y * n + n), slice(x * n, x * n + n))
        mott = np.array(Image.fromarray((rnd.random((16, 16)) * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC)) / 255.0
        col[s] = np.array(c) * (0.82 + 0.36 * mott)[..., None]
        arm[s] = (255, ro * 255, me * 255)
    Image.fromarray(col.clip(0, 255).astype(np.uint8)).save(d + "/d.png"); Image.fromarray(arm.astype(np.uint8)).save(d + "/arm.png")
    Image.new("RGB", (64, 64), (128, 128, 255)).save(d + "/n.png")
    return texset("atlas", "atlas", d + "/d.png", d + "/n.png", d + "/arm.png")


def boxuv(o, k):
    uv = o.data.uv_layers.get("UVMap") or o.data.uv_layers.new(name="UVMap")
    for p in o.data.polygons:
        a = max(range(3), key=lambda i: abs(p.normal[i])); ia, ib = [(1, 2), (0, 2), (0, 1)][a]
        for li in p.loop_indices:
            v = o.data.vertices[o.data.loops[li].vertex_index].co; uv.data[li].uv = (v[ia] * k, v[ib] * k)


def paint(o, cell):
    """All of o takes one atlas cell (a little of its mottling, by position)."""
    apply(o); i = list(CELLS).index(cell); y, x = divmod(i, 4)
    boxuv(o, 0.35)
    for l in o.data.uv_layers["UVMap"].data:
        l.uv = ((x + 0.1 + 0.8 * (l.uv[0] % 1.0)) / 4, 1 - (y + 0.9 - 0.8 * (l.uv[1] % 1.0)) / 4)
    return o


def textured(o, k):
    apply(o); boxuv(o, k); return o


def planks():
    return texset("weathered_brown_planks", "weathered_brown_planks", None, None, None)


def hessian():
    return texset("hessian_230", "hessian_230", None, None, None)


def rope(at, pts, r, mat, segs=5):
    return paint(tube("rope", pts, r, mat, segs=segs), at)


def ring(cell, r, thick, z, mat, sx=1.0, sy=1.0, n=20, cx=0.0, cy=0.0):
    pts = [(cx + r * sx * math.cos(2 * math.pi * i / n), cy + r * sy * math.sin(2 * math.pi * i / n), z) for i in range(n + 1)]
    return rope(cell, pts, thick, mat)


def shell(name, rings, n, mat, sharp=60):
    """Rings of points (each a list of n) joined into a closed skin."""
    V_ = [tuple(p) for r in rings for p in r]; F_ = []
    for j in range(len(rings) - 1):
        for i in range(n):
            a = j * n + i; b = j * n + (i + 1) % n; F_.append((a, b, b + n, a + n))
    F_.append(tuple(range(n))[::-1]); F_.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    o = raw(name, V_, F_, mat, sharp=sharp)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.003); bm.to_mesh(o.data); bm.free()
    return o




def standing(sack, col, x, y, z, seed, h=0.7):
    """A filled sack on its base: sagging belly, creases running into a tied neck, ruffled ears above the tie."""
    n = 36; rnd = random.Random(seed); lean = (rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05))
    prof = ((0, .19, 0), (.015, .25, .2), (.07, .30, .3), (.2, .305, .35), (.38, .265, .45), (.54, .235, .7), (.66, .185, 1.0),
            (.74, .12, 1.3), (.79, .062, 1.0), (.83, .055, .6), (.87, .085, 1.6), (.94, .115, 2.6))
    rings = []
    for hz, r, crease in prof:
        ring_ = []
        for i in range(n):
            a = 2 * math.pi * i / n
            f = 1 + crease * 0.09 * math.sin(a * 7 + seed + 2.5 * noise.noise(Vector((a, hz * 4, seed)))) + 0.06 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, hz * 7 + seed)))
            f += 0.045 * max(0.0, math.cos(a * 2)) ** 24 * (hz < 0.75)          # the side seams stand proud
            zz = hz * h + (0.07 * math.cos(a) ** 2 if hz > 0.9 else 0.0)
            sq = 1.0 if hz < 0.75 else 0.8
            ring_.append((x + r * f * math.cos(a) * 1.04 + lean[0] * hz ** 2 * 3, y + r * f * math.sin(a) * 0.86 * sq + lean[1] * hz ** 2 * 3, z + zz))
        rings.append(ring_)
    o = textured(shell("sack", rings, n, sack), 2.4)
    tx, ty = x + lean[0] * 1.9, y + lean[1] * 1.9
    seam = [(rings[j][0][0] + 0.004, rings[j][0][1], rings[j][0][2]) for j in range(1, 8)]
    return [o, ring("twine", 0.064, 0.013, z + 0.81 * h, col, sy=0.8, n=14, cx=tx, cy=ty),
            rope("twine", [(tx + 0.06, ty - 0.02, z + 0.81 * h), (tx + 0.13, ty - 0.08, z + 0.7 * h), (tx + 0.15, ty - 0.12, z + 0.6 * h)], 0.008, col),
            rope("twine", seam, 0.006, col, 4)]


if want("Sack"):
    done(standing(hessian(), atlas(), 0, 0, 0, 2.0, 0.8), "Sack", "One tied grain sack", "Roadside and story spots", lods=(0.4, 0.15))

if want("Sacks"):
    sack, wood, col = hessian(), planks(), atlas()
    parts = []
    for i in range(12):
        parts.append(textured(box("slat", (0.15, 1.35, 0.03), (-0.93 + i * 0.169, 0, 0.08), wood, bevel=0.006), 0.9))
    for y in (-0.6, 0, 0.6):
        parts.append(textured(box("run", (2.05, 0.12, 0.08), (0, y, 0), wood, bevel=0.008), 0.9))

    def lying(loc, rz, seed):
        """A stitched sack laid flat: slumped under its weight, creased, with pointed ears at the four corners."""
        n = 44; rings = []
        for j in range(13):
            ph = -math.pi / 2 + math.pi * j / 12; cp, sp = math.cos(ph), math.sin(ph); r = []
            for i in range(n):
                th = 2 * math.pi * i / n; c, s = math.cos(th), math.sin(th)
                pw = lambda v, e: math.copysign(abs(v) ** e, v)
                p = Vector((0.44 * pw(cp, 0.45) * pw(c, 0.55), 0.27 * pw(cp, 0.45) * pw(s, 0.55), 0.14 * pw(sp, 0.75)))
                corner = abs(math.sin(2 * th)) ** 10 * cp ** 2
                p.x += math.copysign(0.07 * corner, c); p.y += math.copysign(0.045 * corner, s); p.z *= 1 - 0.75 * corner
                p.z *= 1 - 0.45 * max(0.0, abs(p.x) / 0.44 - 0.6) / 0.4
                p *= 1 + 0.07 * noise.noise(p * 5 + Vector((seed, 0, 0)))
                p.z += 0.016 * math.sin(p.x * 38 + 3 * noise.noise(p * 4)) * max(0.0, sp) * min(1.0, abs(p.x) / 0.25)
                if p.z < -0.08: p.z = -0.08 + (p.z + 0.08) * 0.12
                r.append(p)
            rings.append(r)
        o = textured(shell("flat", rings, n, sack, 70), 2.4)
        seam = rope("twine", [tuple(p * 1.012) for p in rings[6]] + [tuple(rings[6][0] * 1.012)], 0.007, col, 4)
        return [place(o, loc, rz), place(seam, loc, rz)]

    for i, (x, y) in enumerate(((-0.66, -0.3), (-0.04, -0.36), (0.6, -0.31))):
        parts += standing(sack, col, x, y, 0.11, i * 3.7 + 1, 0.74 - 0.05 * (i % 2))
    for x, y, z, r in ((-0.48, 0.32, 0.19, 0.03), (0.46, 0.33, 0.19, -0.07), (0.04, 0.3, 0.4, 0.16)):
        parts += lying((x, y, z), r, x * 9 + z * 5)
    done(parts, "Sacks", "Woven grain sacks, tied and stitched, on a pallet", "Mills, markets, farm store", lods=(0.4, 0.15))

if want("Bale"):
    d = fetch_texture("thatch_roof_angled"); q = "%s/thatch_roof_angled_" % d
    a = np.array(Image.open(q + "diff.jpg").convert("RGB"), np.float32); lum = a.mean(axis=2, keepdims=True) / a.mean()
    Image.fromarray((np.array((186, 152, 82), np.float32) * lum ** 1.05).clip(0, 255).astype(np.uint8)).save(d + "/straw.jpg", quality=95)
    straw = texset("thatch_roof_angled", "straw", d + "/straw.jpg", q + "nor_gl.jpg", q + "arm.jpg"); col = atlas()
    rnd = random.Random(11)
    b = box("bale", (1.14, 2.36, 0.76), (0, 0, 0.02), straw); apply(b)
    bm = bmesh.new(); bm.from_mesh(b.data); bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=13, use_grid_fill=True)
    for v in bm.verts:
        p = v.co
        p.x *= 1 - 0.05 * max(0.0, abs(p.z - 0.4) / 0.38 - 0.6) / 0.4; p.z = 0.4 + (p.z - 0.4) * (1 - 0.06 * max(0.0, abs(p.x) / 0.57 - 0.6) / 0.4)
        pinch = 1 - 0.07 * max(0.0, 1 - abs(abs(p.y) - 0.62) / 0.09)             # the twine bites in
        p.x *= pinch; p.z = 0.4 + (p.z - 0.4) * pinch
        p += Vector((noise.noise(p * 9), noise.noise(p * 9 + Vector((7, 0, 0))), noise.noise(p * 9 + Vector((0, 7, 0))))) * 0.028
    bm.to_mesh(b.data); bm.free(); textured(b, 0.75)
    parts = [b]
    V_, F_ = [], []
    for i in range(420):                                                        # loose stalks standing out of every face
        ax = rnd.choices((0, 1, 2), (0.4, 0.2, 0.4))[0]; s = rnd.choice((-1, 1)) if ax < 2 else (1 if rnd.random() < 0.85 else -1)
        p = [rnd.uniform(-0.56, 0.56), rnd.uniform(-1.16, 1.16), rnd.uniform(0.05, 0.76)]
        p[ax] = (0.565 * s, 1.17 * s, 0.4 + 0.375 * s)[ax]
        dv = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.6, 1))).normalized(); dv[ax] = abs(dv[ax]) * s * 0.6
        L = rnd.uniform(0.06, 0.17); side = dv.orthogonal().normalized() * 0.004; p = Vector(p); k = len(V_)
        V_ += [tuple(p - side), tuple(p + side), tuple(p + dv * L)]; F_ += [(k, k + 1, k + 2), (k + 2, k + 1, k)]
    parts.append(textured(raw("stalks", V_, F_, straw, sharp=10), 1.7))
    for y in (-0.62, 0.62):
        pts = [(-0.54, y, 0.05), (-0.545, y, 0.4), (-0.52, y, 0.74), (-0.3, y, 0.785), (0, y, 0.775), (0.3, y, 0.79), (0.52, y, 0.74), (0.545, y, 0.4), (0.54, y, 0.05)]
        parts.append(rope("twine", pts, 0.012, col))
    done(parts, "Bale", "Straw bale tied with two twines", "Barns, farm yards, depots (WorldPlaces.Bales)", lods=(0.3, 0.08))

if want("Sheaf"):
    straw = texset("thatch_roof_angled", "straw", None, None, None); col = atlas(); rnd = random.Random(4); parts = []
    for k in range(3):
        cx = (k - 1) * 0.52; V_, F_ = [], []
        for i in range(85):
            a = rnd.uniform(0, 6.283); r = rnd.random() ** 0.5
            lo = Vector((cx + r * 0.25 * math.cos(a), r * 0.2 * math.sin(a), 0)); mid = Vector((cx + r * 0.09 * math.cos(a), r * 0.08 * math.sin(a), 0.85))
            hi = Vector((cx + r * 0.33 * math.cos(a) + rnd.uniform(-.05, .05), r * 0.27 * math.sin(a), rnd.uniform(1.45, 1.9)))
            base = len(V_)
            for p, w in ((lo, 0.011), (mid, 0.009), (hi, 0.005)):
                V_ += [tuple(p + Vector((w * math.cos(a + t), w * math.sin(a + t), 0))) for t in (0, 2.1, 4.2)]
            for j in (0, 3):
                for t in range(3):
                    F_.append((base + j + t, base + j + (t + 1) % 3, base + j + 3 + (t + 1) % 3, base + j + 3 + t))
            if i % 2 == 0:                                                      # a dry leaf bending off the stalk
                d_ = Vector((math.cos(a), math.sin(a), 0)); p = mid.lerp(hi, rnd.random()); s = Vector((-d_.y, d_.x, 0)) * 0.018; b_ = len(V_)
                V_ += [tuple(p), tuple(p + d_ * 0.1 + Vector((0, 0, 0.07)) + s), tuple(p + d_ * 0.24 + Vector((0, 0, -0.03))), tuple(p + d_ * 0.1 + Vector((0, 0, 0.07)) - s)]
                F_ += [(b_, b_ + 1, b_ + 2, b_ + 3), (b_ + 3, b_ + 2, b_ + 1, b_)]
        parts.append(textured(raw("stalks", V_, F_, straw, sharp=30), 1.3))
        parts.append(ring("twine", 0.105, 0.016, 0.85, col, sy=0.9, n=14, cx=cx))
    done(parts, "Sheaf", "Three standing sheaves of dry stalks, tied", "Against the farm yard wall", lods=(0.35, 0.12))

if want("Crates"):
    wood, col = planks(), atlas(); rnd = random.Random(2); parts = []

    def crate(x, z, rz, goods):
        o = [textured(box("bot", (0.6, 0.42, 0.025), (0, 0, 0), wood, bevel=0.004), 1.4)]
        for s in (-1, 1):
            for h in (0.02, 0.115, 0.21):
                o.append(textured(box("side", (0.62, 0.018, 0.07), (0, s * 0.21, h), wood, bevel=0.004), 1.5))
                o.append(textured(box("end", (0.018, 0.4, 0.07), (s * 0.3, 0, h), wood, bevel=0.004), 1.5))
            for t in (-1, 1):
                o.append(textured(box("post", (0.04, 0.04, 0.3), (s * 0.29, t * 0.19, 0), wood, bevel=0.005), 2.0))
        cell, r, sx, nx, ny = goods
        o.append(paint(box("fill", (0.54, 0.36, 0.14), (0, 0, 0.03), col), cell))
        for layer in range(2):
            for i in range(nx - layer):
                for j in range(ny - layer):
                    p = (-0.27 + 0.54 * (i + 0.5 + layer * 0.5) / nx + rnd.uniform(-.012, .012), -0.18 + 0.36 * (j + 0.5 + layer * 0.5) / ny + rnd.uniform(-.012, .012), 0.22 + layer * r * 1.1)
                    f = lathe("veg", [(0.004, -r), (r * 0.85, -r * 0.55), (r * 0.9, r * 0.5), (0.004, r * 0.85)], (0, 0, 0), col, segs=6, sharp=80)
                    paint(f, cell); f.data.transform(Matrix.Translation(p) @ Matrix.Rotation(rnd.uniform(0, 3.1), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-.3, .3), 4, 'Y') @ Matrix.Diagonal(Vector((sx, 1, 1, 1))))
                    o.append(f)
        return [place(q, (x, 0, z), rz) for q in o]

    for x, z, rz, g in ((-0.69, 0, 0.05, ("tomato", 0.048, 1.0, 5, 4)), (0.0, 0, -0.03, ("lemon", 0.04, 1.3, 5, 4)), (0.69, 0, 0.08, ("green", 0.032, 3.2, 3, 5)),
                        (-0.36, 0.305, -0.1, ("onion", 0.052, 1.0, 4, 3)), (0.35, 0.305, 0.14, ("aubergine", 0.045, 2.1, 3, 4))):
        parts += crate(x, z, rz, g)
    done(parts, "Crates", "Slatted crates of tomatoes, lemons, cucumbers, onions and aubergines", "Markets, farm yard, shops", lods=(0.4, 0.12))

if want("Cart"):
    wood, col = planks(), atlas(); parts = []
    for i in range(7):
        parts.append(textured(box("bed", (0.19, 2.4, 0.05), (-0.6 + i * 0.2, 0, 0.72), wood, bevel=0.008), 1.1))
    for s in (-1, 1):
        for h in (0.86, 1.06):
            parts.append(textured(box("side", (0.045, 2.42, 0.14), (s * 0.7, 0, h), wood, bevel=0.008), 1.3))
        for y in (-1.14, -0.38, 0.38, 1.14):
            parts.append(textured(box("stake", (0.07, 0.07, 0.52), (s * 0.73, y, 0.72), wood, bevel=0.01), 2))
        parts.append(textured(box("shaft", (0.09, 2.2, 0.08), (s * 0.5, -2.2, 0.66), wood, bevel=0.015), 1.2))
        x = s * 0.83
        for rr, th, cell in ((0.575, 0.045, None), (0.615, 0.018, "iron")):
            pts = [(x, rr * math.cos(2 * math.pi * i / 24), 0.63 + rr * math.sin(2 * math.pi * i / 24)) for i in range(25)]
            t = tube("rim", pts, th, wood if cell is None else col, segs=6)
            parts.append(textured(t, 2.5) if cell is None else paint(t, cell))
        for i in range(12):
            a = math.pi * i / 6
            parts.append(textured(tube("spoke", [(x, 0, 0.63), (x, 0.55 * math.cos(a), 0.63 + 0.55 * math.sin(a))], 0.022, wood, segs=5), 3))
        parts.append(textured(cyl("hub", 0.1, 0.17, (x - 0.085, 0, 0.63), wood, segs=12, bevel=0.015, rot=(0, math.pi / 2, 0)), 2))
        parts.append(paint(cyl("pin", 0.045, 0.24, (x - 0.12, 0, 0.63), col, segs=8, rot=(0, math.pi / 2, 0)), "iron"))
    parts.append(paint(cyl("axle", 0.04, 1.66, (-0.83, 0, 0.63), col, segs=8, rot=(0, math.pi / 2, 0)), "iron"))
    for y in (-1.2, 1.2):
        parts.append(textured(box("board", (1.42, 0.045, 0.3), (0, y, 0.77), wood, bevel=0.008), 1.3))
    parts.append(textured(box("yoke", (1.16, 0.08, 0.08), (0, -3.2, 0.66), wood, bevel=0.02), 2))
    done(parts, "Cart", "Wooden farm cart with spoked, iron-tyred wheels", "Yards, depots, markets", lods=(0.4, 0.12))

if want("FuelPump"):
    col = atlas(); parts = [paint(box("plinth", (0.68, 0.96, 0.08), (0, 0, 0), col, bevel=0.02), "iron"),
                            paint(box("body", (0.6, 0.86, 1.62), (0, 0, 0.08), col, bevel=0.09, seg=3), "cream"),
                            paint(box("cap", (0.64, 0.9, 0.07), (0, 0, 1.7), col, bevel=0.025), "teal"),
                            paint(box("belt", (0.615, 0.875, 0.06), (0, 0, 0.24), col, bevel=0.01), "teal")]
    for s in (-1, 1):
        parts.append(paint(box("frame", (0.02, 0.6, 0.44), (s * 0.3, 0, 1.1), col, bevel=0.008), "iron"))
        parts.append(paint(box("dial", (0.012, 0.54, 0.38), (s * 0.309, 0, 1.13), col), "white"))
        for i in range(5):                                                      # the counter's digit wheels
            parts.append(paint(box("digit", (0.006, 0.055, 0.09), (s * 0.317, -0.16 + i * 0.08, 1.33), col), "rubber"))
        for i in range(2):
            parts.append(paint(cyl("knob", 0.03, 0.02, (s * 0.312 - 0.01, -0.1 + i * 0.2, 1.2), col, segs=10, rot=(0, math.pi / 2, 0)), "brass"))
        y = s * 0.44
        parts.append(paint(box("holster", (0.16, 0.06, 0.24), (0.06, y, 0.9), col, bevel=0.012), "iron"))
        parts.append(paint(tube("spout", [(0.06, y + s * 0.05, 1.08), (0.06, y + s * 0.09, 1.16), (0.06, y + s * 0.02, 1.2)], 0.018, col, segs=7), "brass"))
        parts.append(paint(box("grip", (0.06, 0.09, 0.14), (0.06, y + s * 0.06, 0.97), col, bevel=0.015), "red"))
        parts.append(rope("rubber", [(0.06, y + s * 0.06, 0.98), (0.08, y + s * 0.12, 0.6), (0.02, y + s * 0.13, 0.28), (-0.12, y + s * 0.07, 0.24), (-0.18, y, 0.5), (-0.16, y - s * 0.02, 1.35)], 0.022, col, 7))
    done(parts, "FuelPump", "Fuel pump with counter, hoses and nozzles (brand head drawn in code)", "Fuel stations")

if want("Radio"):
    wood, col = planks(), atlas()
    parts = [textured(box("case", (0.52, 0.2, 0.32), (0, 0, 0.02), wood, bevel=0.035, seg=2), 2.2), paint(box("cloth", (0.27, 0.012, 0.22), (-0.09, -0.1, 0.07), col), "twine")]
    for i in range(7):
        parts.append(paint(box("slat", (0.27, 0.01, 0.01), (-0.09, -0.109, 0.085 + i * 0.03), col), "iron"))
    parts += [paint(box("dial", (0.15, 0.012, 0.09), (0.15, -0.1, 0.19), col, bevel=0.004), "cream"), paint(box("needle", (0.006, 0.006, 0.08), (0.17, -0.11, 0.195), col), "red")]
    for x in (0.11, 0.2):
        parts.append(paint(cyl("knob", 0.028, 0.03, (x, -0.095, 0.1), col, segs=12, rot=(math.pi / 2, 0, 0)), "brass"))
    for x in (-0.2, 0.2):
        parts.append(paint(cyl("foot", 0.022, 0.025, (x, 0, 0), col, segs=8), "iron"))
    parts += [paint(tube("handle", [(-0.16, 0, 0.33), (-0.1, 0, 0.39), (0.1, 0, 0.39), (0.16, 0, 0.33)], 0.012, col), "iron"),
              paint(tube("aerial", [(0.22, 0.06, 0.33), (0.4, 0.06, 0.72)], 0.005, col, segs=5), "brass")]
    done(parts, "Radio", "Old wooden radio", "Roadside radio spot")

if want("Bell"):
    col = atlas()
    parts = [paint(lathe("bell", [(0.2, 0), (0.205, 0.025), (0.17, 0.05), (0.13, 0.14), (0.115, 0.25), (0.085, 0.31), (0.03, 0.34)], (0, 0, 0.05), col, segs=24, cap_bottom=False, cap_top=True), "brass"),
             paint(lathe("inner", [(0.03, 0.31), (0.1, 0.24), (0.13, 0.12), (0.19, 0.004)], (0, 0, 0.05), col, segs=24, cap_bottom=False), "iron"),
             ring("brass", 0.135, 0.008, 0.19, col), paint(tube("crown", [(-0.04, 0, 0.38), (-0.035, 0, 0.44), (0.035, 0, 0.44), (0.04, 0, 0.38)], 0.014, col), "iron"),
             paint(tube("tongue", [(0, 0, 0.3), (0.02, 0, 0.05)], 0.01, col), "iron"), paint(lathe("ball", [(0.004, 0), (0.035, 0.03), (0.004, 0.065)], (0.02, 0, 0.0), col, segs=10), "iron")]
    done(parts, "Bell", "Brass bell with its clapper", "Roadside school bell")

if want("TeaSet"):
    col = atlas()
    parts = [paint(cyl("tray", 0.27, 0.014, (0, 0, 0), col, segs=28, bevel=0.005), "brass"), ring("brass", 0.265, 0.01, 0.018, col, n=28)]
    kx = -0.08
    parts += [paint(lathe("pot", [(0.07, 0), (0.1, 0.03), (0.11, 0.09), (0.085, 0.15), (0.05, 0.17), (0.055, 0.185), (0.02, 0.2), (0.015, 0.225), (0.022, 0.235), (0.004, 0.245)], (kx, 0, 0.015), col, segs=18), "teal"),
              paint(tube("spout", [(kx + 0.09, 0, 0.07), (kx + 0.16, 0, 0.11), (kx + 0.18, 0, 0.18)], 0.016, col, segs=8), "teal"),
              paint(tube("grip", [(kx - 0.08, 0, 0.16), (kx - 0.17, 0, 0.14), (kx - 0.16, 0, 0.06), (kx - 0.09, 0, 0.05)], 0.012, col), "iron")]
    for x, y in ((0.13, -0.08), (0.16, 0.06), (0.04, 0.15)):
        parts.append(paint(lathe("glass", [(0.02, 0), (0.028, 0.02), (0.022, 0.045), (0.033, 0.085)], (x, y, 0.015), col, segs=12, cap_bottom=True), "glass"))
        parts.append(ring("brass", 0.033, 0.003, 0.1, col, n=12, cx=x, cy=y))
    done(parts, "TeaSet", "Enamel tea pot and glasses on a brass tray", "Tea spots")

if want("Rug"):
    import patterns
    d = fetch_texture("hessian_230"); p = patterns.stripe_cloth("sadu", 1024, 1024)
    flat = d + "/rug_arm.png"; Image.new("RGB", (64, 64), (235, 240, 0)).save(flat)
    texset("rug", "rug", p, d + "/hessian_230_nor_gl.jpg", flat)
    print("DONE Rug")
