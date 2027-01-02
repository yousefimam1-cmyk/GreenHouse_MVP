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




def standing(sack, col, x, y, z, seed, h=0.7, n=36):
    """A filled sack on its base: sagging belly, creases running into a tied neck, ruffled ears above the tie."""
    rnd = random.Random(seed); lean = (rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05))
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

def fruit(col, cell, r, top):
    """One smooth fruit or vegetable at the origin (long ones along Z); the top layer has its calyx and stem."""
    shapes = {"tomato": [(0, -.75), (.62, -.72), (.96, -.3), (1, .15), (.76, .62), (.28, .74), (0, .62)],
              "aubergine": [(0, -1.8), (.75, -1.5), (1.0, -.7), (.85, .3), (.55, 1.25), (.38, 1.65), (0, 1.75)],
              "green": [(0, -2.5), (.75, -2.15), (.95, -1.0), (.9, 1.0), (.7, 2.15), (0, 2.5)],
              "lemon": [(0, -1.25), (.25, -1.05), (.8, -.65), (.93, 0), (.8, .65), (.25, 1.05), (0, 1.2)]}
    prof = shapes.get(cell, [(0, -.92), (.64, -.72), (.98, -.15), (.9, .48), (.52, .84), (0, .9)])
    if not top:
        prof = [prof[0], prof[2], prof[-3], prof[-1]]
    o = [paint(lathe("veg", [(max(0.002, a * r), b * r) for a, b in prof], (0, 0, 0), col, segs=8 if top else 5, sharp=180, cap_bottom=False), cell)]
    if top:
        zt = prof[-1][1] * r
        if cell == "red":      # pomegranate crown
            o.append(paint(lathe("crown", [(r * .2, zt - .002), (r * .18, zt + r * .18), (r * .32, zt + r * .4)], (0, 0, 0), col, segs=6, cap_bottom=False), "red"))
        elif cell == "lemon":
            pass
        else:
            k, n = (.28 if cell == "orange" else .62), 5
            pts = [(0, 0, zt + r * .1)] + [(math.cos(math.pi * i / n) * r * (k if i % 2 == 0 else k * .35), math.sin(math.pi * i / n) * r * (k if i % 2 == 0 else k * .35), zt - (r * .12 if i % 2 == 0 else -r * .02)) for i in range(2 * n)]
            o.append(paint(raw("calyx", pts, [(0, 1 + i, 1 + (i + 1) % (2 * n)) for i in range(2 * n)], col, sharp=80), "green"))
            o.append(paint(tube("stem", [(0, 0, zt), (r * .08, 0, zt + r * .42)], r * .085, col, segs=4), "green"))
    return o


def crate(wood, col, rnd, x, z, rz, goods):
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
                long_ = cell in ("aubergine", "green")
                M_ = Matrix.Translation(p) @ Matrix.Rotation(rnd.uniform(-.25, .25) + (0 if long_ else rnd.uniform(0, 3.1)), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-.25, .25), 4, 'X')
                if long_:
                    M_ = M_ @ Matrix.Rotation(math.pi / 2, 4, 'Y')
                for f in fruit(col, cell, r, layer == 1):
                    f.data.transform(M_); o.append(f)
    return [place(q, (x, 0, z), rz) for q in o]


if want("Crates"):
    wood, col = planks(), atlas(); rnd = random.Random(2); parts = []

    for x, z, rz, g in ((-0.69, 0, 0.05, ("tomato", 0.058, 1.0, 4, 3)), (0.0, 0, -0.03, ("orange", 0.057, 1.0, 4, 3)), (0.69, 0, 0.08, ("green", 0.034, 3.2, 3, 4)),
                        (-0.36, 0.305, -0.1, ("red", 0.052, 1.0, 4, 3)), (0.35, 0.305, 0.14, ("aubergine", 0.045, 2.1, 3, 4))):
        parts += crate(wood, col, rnd, x, z, rz, g)
    done(parts, "Crates", "Slatted crates of tomatoes, oranges, cucumbers, pomegranates and aubergines", "Markets, farm yard, shops", lods=(0.4, 0.12))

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


# ---------------------------------------------------------------- wave 3: cloth
def cloth_set(name, palette=None, rows=None, seed=3):
    """An own woven stripe pattern over the weave normal of the hessian; tiled."""
    import patterns
    d = fetch_texture("hessian_230"); p = patterns.stripe_cloth("w3_" + name, 1024, 1024, seed=seed, palette=palette, rows=rows)
    flat = d + "/cloth_arm.png"; Image.new("RGB", (64, 64), (235, 240, 0)).save(flat)
    return texset(name, name, p, d + "/hessian_230_nor_gl.jpg", flat)


def sheet(name, grid, mat, k=0.5, turn=False, thick=0.008):
    """A cloth surface through grid[j][i] (rows of points), seen from both sides; uv by length along it."""
    nv, nu = len(grid), len(grid[0])
    def normal(j, i):      # out of the surface's first side; the second side lies behind it
        a = Vector(grid[j][min(i + 1, nu - 1)]) - Vector(grid[j][max(i - 1, 0)]); b = Vector(grid[min(j + 1, nv - 1)][i]) - Vector(grid[max(j - 1, 0)][i])
        return a.cross(b).normalized()
    N_ = [normal(j, i) for j in range(nv) for i in range(nu)]
    V_ = [tuple(p) for r in grid for p in r]
    V_ += [tuple(Vector(p) - N_[k] * thick) for k, p in enumerate(V_)]
    F_, U_ = [], []
    lu = [0.0]; lv = [0.0]
    for i in range(1, nu): lu.append(lu[-1] + (Vector(grid[0][i]) - Vector(grid[0][i - 1])).length)
    for j in range(1, nv): lv.append(lv[-1] + (Vector(grid[j][0]) - Vector(grid[j - 1][0])).length)
    for side in (0, 1):
        o = side * nv * nu
        for j in range(nv - 1):
            for i in range(nu - 1):
                q = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]
                if side: q.reverse()
                F_.append([o + a * nu + b for a, b in q])
                U_.append([(lv[a] * k, lu[b] * k) if turn else (lu[b] * k, lv[a] * k) for a, b in q])
    o = raw(name, V_, F_, mat, sharp=80)
    # raw() turns all normals "outward", which makes both sides of an open cloth face the same way and one side vanish
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bm.normal_update()
    wrong = [f for f in bm.faces if f.normal.dot(N_[f.verts[0].index % (nu * nv)]) * (1 if f.verts[0].index < nu * nv else -1) < 0]
    bmesh.ops.reverse_faces(bm, faces=wrong); bm.to_mesh(o.data); bm.free(); shade(o, True, 80)
    uv = o.data.uv_layers.new(name="UVMap")
    for p, u in zip(o.data.polygons, U_):
        for li in p.loop_indices:
            co = o.data.vertices[o.data.loops[li].vertex_index].co
            n = min(range(len(F_[p.index])), key=lambda t: (Vector(V_[F_[p.index][t]]) - co).length_squared)
            uv.data[li].uv = u[n]
    return o


def pillow(mat, w, d, h, loc, rz=0.0, seed=0, k=0.9):
    """A stuffed cushion: puffed middle, pinched seams, pointed corners."""
    n = 10; top, bot = [], []
    for j in range(n + 1):
        a, b = [], []
        for i in range(n + 1):
            u, v = i / n * 2 - 1, j / n * 2 - 1
            puff = max(0.0, (1 - abs(u) ** 4) * (1 - abs(v) ** 4)) ** 0.4
            x, y = u * w / 2 * (1 - 0.06 * (1 - v * v) * abs(u)), v * d / 2 * (1 - 0.08 * (1 - u * u) * abs(v))
            z = h * puff * (0.9 + 0.2 * noise.noise(Vector((u * 2 + seed, v * 2, 0))))
            a.append((x, y, h * 0.22 + z * 0.78)); b.append((x, y, h * 0.22 - min(h * 0.22, z * 0.3)))
        top.append(a); bot.append(b)
    parts = [sheet("pt", top, mat, k, thick=0.001), sheet("pb", bot, mat, k, thick=0.001)]
    return [place(o, loc, rz) for o in parts]


def floor_rug(mat, col, w, d, loc, rz=0.0):
    """A rug with thickness, a few soft wrinkles and a knotted fringe at both ends."""
    nx, ny = 24, 16
    top = [[(-w / 2 + w * i / nx, -d / 2 + d * j / ny, 0.025 + 0.012 * max(0.0, noise.noise(Vector((i * 0.35, j * 0.35, 2))))) for i in range(nx + 1)] for j in range(ny + 1)]
    parts = [sheet("rug", top, mat, 0.45, thick=0.022)]
    rnd = random.Random(8)
    for s in (-1, 1):
        for j in range(int(d / 0.035)):
            y = -d / 2 + 0.02 + j * 0.035
            parts.append(paint(raw("fr", [(s * w / 2, y - 0.007, 0.018), (s * w / 2, y + 0.007, 0.018), (s * (w / 2 + rnd.uniform(0.09, 0.13)), y + rnd.uniform(-0.015, 0.015), 0.004)],
                                   [(0, 1, 2), (2, 1, 0)] if s > 0 else [(2, 1, 0), (0, 1, 2)]), "cream"))
            parts[-1].data.materials.clear(); parts[-1].data.materials.append(col)
    for y in (-d / 2, d / 2):
        parts.append(paint(tube("edge", [(-w / 2, y, 0.012), (w / 2, y, 0.012)], 0.014, col, segs=5), "red"))
    return [place(o, loc, rz) for o in parts]


if want("Stall"):
    wood, col, burlap = planks(), atlas(), hessian(); rnd = random.Random(6)
    awn = cloth_set("awning", palette=[(176, 74, 34), (236, 226, 204), (236, 226, 204), (176, 74, 34), (176, 74, 34)], rows=[("plain", 0, 40), ("line", 2, 4), ("plain", 1, 40), ("line", 2, 4)] * 3)
    skirt = texset("rug", "rug", None, None, None)
    parts = []
    for i in range(9):
        parts.append(textured(box("top", (3.15, 0.135, 0.045), (0, -0.56 + i * 0.14, 0.9), wood, bevel=0.007), 1.1))
    for sx in (-1.45, 1.45):
        for sy in (-0.5, 0.5):
            parts.append(textured(box("leg", (0.09, 0.09, 0.9), (sx, sy, 0), wood, bevel=0.012), 1.6))
        parts.append(textured(box("brace", (0.05, 1.0, 0.07), (sx, 0, 0.22), wood, bevel=0.008), 1.6))
    parts.append(textured(box("back", (2.9, 0.04, 0.5), (0, 0.52, 0.3), wood, bevel=0.006), 1.1))
    parts.append(sheet("skirt", [[(-1.55 + 3.1 * i / 18, -0.6 - 0.035 * math.sin(i * 2.3) * (1 - j / 4), 0.14 + 0.78 * j / 4) for i in range(19)] for j in range(5)], skirt, 0.8))
    for sx in (-1.5, 1.5):
        for sy, hh in ((-0.85, 2.27), (0.75, 2.7)):
            parts.append(textured(cyl("post", 0.05, hh, (sx, sy, 0), wood, segs=7, r_top=0.04), 1.6))
    roof = []
    for j in range(9):
        v = j / 8; y = -1.12 + 2.07 * v; z = 2.25 + 0.5 * v - 0.11 * math.sin(math.pi * v)
        roof.append([(-1.68 + 3.36 * i / 24, y, z - 0.09 * math.sin(math.pi * i / 24) * math.sin(math.pi * v) + 0.014 * math.sin(i * 2.5 + j)) for i in range(25)])
    parts.append(sheet("awn", roof, awn, 0.75, turn=True))
    val = []
    for j, drop in enumerate((1.0, 0.5, 0.0)):
        val.append([(-1.68 + 3.36 * i / 36, -1.13 - 0.02 * drop * math.sin(i * 1.35), 2.25 - drop * (0.17 + 0.11 * abs(math.sin(i / 36 * math.pi * 9)))) for i in range(37)])
    parts.append(sheet("val", val, awn, 0.75, turn=True))
    for x in (-1.6, 1.6):
        parts.append(textured(tube("rail", [(x, -1.12, 2.25), (x, 0.95, 2.73)], 0.028, wood, segs=6), 2))
    for x, g in ((-1.05, ("tomato", 0.06, 1.0, 3, 3)), (-0.35, ("lemon", 0.052, 1.3, 3, 3)), (0.35, ("red", 0.06, 1.0, 3, 3)), (1.05, ("aubergine", 0.05, 2.0, 3, 3))):
        for o in crate(wood, col, rnd, 0, 0, 0, g):
            o.data.transform(Matrix.Translation((x, -0.16, 0.99)) @ Matrix.Rotation(0.2, 4, 'X') @ Matrix.Scale(0.92, 4)); parts.append(o)
    for x, seed in ((-1.15, 3), (0.9, 9)):
        parts += standing(burlap, col, x, 0.33, 0.945, seed, 0.46, 15)
    for x, h in ((-0.35, 0.3), (0.05, 0.24), (0.42, 0.33)):
        parts.append(paint(lathe("jar", [(0.06, 0), (0.11, 0.07), (0.12, h * 0.5), (0.06, h * 0.82), (0.07, h), (0.004, h * 0.96)], (x, 0.36, 0.945), col, segs=9), "orange"))
    parts += standing(burlap, col, -1.95, 0.15, 0, 5, 0.7, 18)
    done(parts, "Stall", "Market stall: sagging striped awning with scalloped edge, crates, sacks and jars; counter faces +Z", "Souqs, roadside stand, farm shop", lods=(0.35, 0.1))

if want("Tent"):
    wood, col = planks(), atlas(); sadu = texset("rug", "rug", None, None, None)
    goat = cloth_set("goat", palette=[(62, 50, 42), (40, 33, 30), (206, 196, 174), (62, 50, 42), (62, 50, 42)],
                     rows=[("plain", 0, 60), ("plain", 1, 26), ("line", 2, 7), ("plain", 1, 26), ("plain", 0, 60), ("plain", 1, 14)], seed=5)
    tw, td = 5.2, 3.6; parts = []
    def roofz(x, y):
        u = x / tw + 0.5; peak = 1.0 - abs(y / td) * 2; sag = 0.2 * abs(math.sin(u * math.pi * 3))
        return 1.5 + (1.0 - sag) * max(0.0, peak) ** 0.8 - sag * 0.2
    xs = [-tw / 2 - 0.1 + (tw + 0.2) * i / 42 for i in range(43)]; ys = [-td / 2 - 0.12 + (td + 0.24) * j / 20 for j in range(21)]
    parts.append(sheet("roof", [[(x, y, roofz(x, y) + 0.012 * noise.noise(Vector((x * 3, y * 3, 0)))) for x in xs] for y in ys], goat, 0.55, thick=0.025))
    parts.append(sheet("back", [[(x, td / 2 - 0.05 + 0.05 * math.sin(x * 5) * math.sin(math.pi * j / 6), roofz(x, td / 2 - 0.05) * j / 6) for x in xs[1:-1]] for j in range(7)], goat, 0.55))
    for sx in (-1, 1):
        parts.append(sheet("side", [[(sx * (tw / 2 - 0.03) + 0.04 * math.sin(y * 6) * math.sin(math.pi * j / 6), y, roofz(sx * (tw / 2 - 0.03), y) * j / 6) for y in ys[1:-1]] for j in range(7)], goat, 0.55))
    val = [[(x, -td / 2 - 0.13, roofz(x, -td / 2) - drop * (0.12 + 0.07 * abs(math.sin(x * 7)))) for x in xs] for drop in (1.0, 0.0)]
    parts.append(sheet("val", val, sadu, 1.2))
    for px in (-tw / 3, 0, tw / 3):
        parts.append(textured(cyl("pole", 0.05, roofz(px, 0), (px, 0, 0), wood, segs=7), 1.6))
        parts.append(textured(cyl("front", 0.042, roofz(px, -td / 2), (px, -td / 2 + 0.05, 0), wood, segs=7), 1.6))
    for px in (-tw / 2, -tw / 6, tw / 6, tw / 2):
        for sy in (-1, 1):
            parts.append(rope("twine", [(px, sy * td / 2, 1.45), (px * 1.12, sy * (td / 2 + 1.2), 0.02)], 0.012, col, 4))
            parts.append(textured(cyl("peg", 0.035, 0.18, (px * 1.12, sy * (td / 2 + 1.2), 0), wood, segs=5), 3))
    parts += floor_rug(sadu, col, 3.6, 2.3, (0, -0.15, 0))
    div = [[(0.9 + 0.035 * math.sin(y * 7) * (1 - j / 5), y, 1.35 * j / 5) for y in [-0.3 + 2.0 * i / 20 for i in range(21)]] for j in range(6)]
    parts.append(sheet("div", div, sadu, 0.9))
    for i, x in enumerate((-2.0, -1.25, -0.5, 0.25)):
        parts += pillow(sadu, 0.72, 0.52, 0.22, (x, 1.35, 0.03), 0.04 * (i % 2), i)
        parts += pillow(sadu, 0.6, 0.18, 0.42, (x, 1.64, 0.18), 0.02, i + 7)
    for i, y in enumerate((-0.4, 0.45)):
        parts += pillow(sadu, 0.75, 0.5, 0.2, (-2.2, y, 0.03), math.pi / 2, i + 3)
    done(parts, "Tent", "Goat-hair camp tent, open to +Z: sagging cloth, rug with fringe, cushions, divider", "Bedouin camp, desert rest stops, herders", lods=(0.4, 0.12))

if want("Cushion"):
    sadu = texset("rug", "rug", None, None, None)
    done(pillow(sadu, 1.2, 0.55, 0.28, (0, 0, 0), 0, 2), "Cushion", "Floor cushion", "Majlis corners", lods=(0.4, 0.15))


# ---------------------------------------------------------------- irrigation, feeders, shop shelves
def cylx(col, cell, r, a, b, segs=14):
    return paint(tube("p", [a, b], r, col, segs=segs), cell)


def flange(col, at, axis, r):
    d = Vector(axis) * 0.025
    return [cylx(col, "iron", r, Vector(at) - d, Vector(at) + d)]


if want("Pump"):
    col = atlas(); P_ = [paint(box("pad", (0.9, 0.62, 0.12), (0, 0, 0), col, bevel=0.025), "cream")]
    P_ += [cylx(col, "teal", 0.16, (-0.38, 0, 0.34), (0.06, 0, 0.34), 18), cylx(col, "iron", 0.175, (-0.42, 0, 0.34), (-0.37, 0, 0.34), 18)]
    for i in range(7):
        P_.append(cylx(col, "teal", 0.178, (-0.32 + i * 0.05, 0, 0.34), (-0.305 + i * 0.05, 0, 0.34), 18))
    P_ += [cylx(col, "iron", 0.06, (0.04, 0, 0.34), (0.16, 0, 0.34)), cylx(col, "teal", 0.2, (0.15, 0, 0.34), (0.28, 0, 0.34), 20),
           cylx(col, "iron", 0.07, (0.26, 0, 0.34), (0.48, 0, 0.34)), cylx(col, "iron", 0.065, (0.215, 0, 0.5), (0.215, 0, 0.84)),
           cylx(col, "iron", 0.065, (0.215, 0, 0.84), (0.215, -0.34, 0.84)), cylx(col, "red", 0.015, (0.215, -0.18, 0.86), (0.215, -0.18, 0.98))]
    P_.append(paint(tube("wheel", [(0.215 + 0.09 * math.cos(a), -0.18 + 0.09 * math.sin(a), 0.98) for a in [i * math.pi / 8 for i in range(17)]], 0.012, col), "red"))
    for at, ax, r in (((0.46, 0, 0.34), (1, 0, 0), 0.105), ((0.215, 0, 0.55), (0, 0, 1), 0.1), ((0.215, -0.33, 0.84), (0, 1, 0), 0.1)):
        P_ += flange(col, at, ax, r)
    for x in (-0.25, 0.2):
        P_.append(paint(box("foot", (0.09, 0.3, 0.1), (x, 0, 0.12), col, bevel=0.012), "iron"))
    P_.append(paint(box("terminal", (0.14, 0.12, 0.08), (-0.15, 0, 0.5), col, bevel=0.015), "iron"))
    done(P_, "Pump", "Electric pump with motor fins, flanged outlet and hand valve", "Wells (IrrigationSystem)")

if want("Valve"):
    col = atlas()
    P_ = [cylx(col, "rubber", 0.06, (-0.3, 0, 0.12), (0.3, 0, 0.12)), cylx(col, "rubber", 0.06, (0, -0.3, 0.12), (0, 0, 0.12)),
          paint(lathe("body", [(0.08, 0.04), (0.115, 0.09), (0.115, 0.17), (0.06, 0.21), (0.04, 0.25)], (0, 0, 0), col, segs=14, cap_top=True), "teal"),
          cylx(col, "iron", 0.016, (0, 0, 0.24), (0, 0, 0.38)), paint(box("block", (0.22, 0.22, 0.05), (0, 0, 0), col, bevel=0.012), "cream")]
    P_.append(paint(tube("wheel", [(0.1 * math.cos(a), 0.1 * math.sin(a), 0.38) for a in [i * math.pi / 8 for i in range(17)]], 0.013, col), "red"))
    for a in (0, math.pi / 2):
        P_.append(cylx(col, "red", 0.008, (-0.1 * math.cos(a), -0.1 * math.sin(a), 0.38), (0.1 * math.cos(a), 0.1 * math.sin(a), 0.38), 6))
    for at, ax in (((-0.27, 0, 0.12), (1, 0, 0)), ((0.27, 0, 0.12), (1, 0, 0)), ((0, -0.27, 0.12), (0, 1, 0))):
        P_ += flange(col, at, ax, 0.085)
    done(P_, "Valve", "Gate valve with red hand wheel on a tee", "Pipe junctions")

if want("Sprinkler"):
    col = atlas()
    P_ = [paint(cyl("foot", 0.09, 0.05, (0, 0, 0), col, segs=10, bevel=0.01), "iron"), cylx(col, "iron", 0.022, (0, 0, 0.04), (0, 0, 1.12), 10),
          paint(lathe("head", [(0.04, 1.1), (0.045, 1.14), (0.025, 1.17), (0.035, 1.2), (0.012, 1.25)], (0, 0, 0), col, segs=12, cap_top=True), "brass"),
          cylx(col, "brass", 0.012, (0, 0, 1.19), (0.17, 0, 1.24), 8), cylx(col, "iron", 0.009, (0, 0, 1.19), (-0.09, 0, 1.22), 8),
          paint(box("arm", (0.05, 0.02, 0.05), (0.08, 0, 1.23), col, bevel=0.006), "brass")]
    for a in (0.5, 2.6, 4.7):
        P_.append(cylx(col, "iron", 0.01, (0, 0, 0.35), (0.25 * math.cos(a), 0.25 * math.sin(a), 0.01), 6))
    done(P_, "Sprinkler", "Impact sprinkler on a riser", "Fields (IrrigationSystem)")

if want("PipeFilter"):
    col = atlas()
    P_ = [paint(box("pad", (0.72, 0.46, 0.06), (0, 0, 0), col, bevel=0.015), "cream"), cylx(col, "iron", 0.05, (-0.36, 0, 0.22), (0.36, 0, 0.22))]
    for x in (-0.16, 0.16):
        P_ += [paint(lathe("can", [(0.07, 0.07), (0.11, 0.11), (0.11, 0.4), (0.13, 0.41), (0.13, 0.45), (0.04, 0.5)], (x, 0, 0), col, segs=16, cap_top=True), "teal"),
               cylx(col, "red", 0.012, (x, 0, 0.49), (x, 0, 0.56), 8), cylx(col, "red", 0.012, (x - 0.06, 0, 0.56), (x + 0.06, 0, 0.56), 8)]
    P_ += [paint(cyl("gauge", 0.05, 0.025, (0, -0.06, 0.32), col, segs=14, rot=(math.pi / 2, 0, 0)), "white"), cylx(col, "brass", 0.01, (0, -0.05, 0.22), (0, -0.07, 0.29), 6)]
    for x in (-0.33, 0.33):
        P_ += flange(col, (x, 0, 0.22), (1, 0, 0), 0.075)
    done(P_, "PipeFilter", "Twin drip filters with a gauge", "Drip fields")

if want("Intake"):
    col, wood = atlas(), planks(); d = fetch_texture("weathered_brown_planks")
    P_ = []
    for x, y, w, dp, h in ((-0.72, 0, 0.16, 1.2, 0.6), (0.72, 0, 0.16, 1.2, 0.6), (0, -0.54, 1.28, 0.12, 0.42), (0, 0.54, 1.28, 0.12, 0.6), (0, 0, 1.28, 1.0, 0.18)):
        P_.append(paint(box("wall", (w, dp, h), (x, y, 0), col, bevel=0.035), "cream"))
    P_.append(paint(box("water", (1.28, 0.96, 0.02), (0, 0, 0.36), col), "glass"))
    for x in (-0.56, 0.56):
        P_.append(paint(box("guide", (0.08, 0.1, 0.9), (x, 0.44, 0.4), col, bevel=0.012), "iron"))
    for i in range(4):
        P_.append(textured(box("board", (1.04, 0.05, 0.16), (0, 0.44, 0.42 + i * 0.17), wood, bevel=0.008), 1.6))
    P_ += [paint(box("beam", (1.26, 0.12, 0.08), (0, 0.44, 1.28), col, bevel=0.015), "iron"), cylx(col, "iron", 0.02, (0, 0.44, 1.05), (0, 0.44, 1.55), 8)]
    P_.append(paint(tube("wheel", [(0.16 * math.cos(a), 0.44 + 0.16 * math.sin(a), 1.55) for a in [i * math.pi / 10 for i in range(21)]], 0.016, col), "red"))
    P_.append(cylx(col, "red", 0.01, (-0.16, 0.44, 1.55), (0.16, 0.44, 1.55), 6))
    done(P_, "Intake", "Canal intake: rendered basin, plank sluice and screw wheel", "Canal nodes")

if want("WaterTank"):
    col = atlas()
    P_ = [paint(lathe("shell", [(1.48, 0.12), (1.5, 2.55), (1.54, 2.57), (1.54, 2.63), (0.9, 2.82), (0.25, 2.92), (0.25, 3.0), (0.004, 3.02)], (0, 0, 0), col, segs=32), "white"),
          paint(cyl("base", 1.62, 0.14, (0, 0, 0), col, segs=32, bevel=0.02), "cream")]
    for z in (0.55, 1.2, 1.85, 2.45):
        P_.append(ring("iron", 1.505, 0.028, z, col, n=32))
    for s_ in (-0.2, 0.2):
        P_.append(cylx(col, "iron", 0.022, (s_, -1.58, 0.1), (s_, -1.58, 2.75), 6))
    for i in range(9):
        P_.append(cylx(col, "iron", 0.014, (-0.2, -1.58, 0.35 + i * 0.27), (0.2, -1.58, 0.35 + i * 0.27), 5))
    P_ += [cylx(col, "teal", 0.07, (1.4, 0, 0.35), (1.85, 0, 0.35))] + flange(col, (1.78, 0, 0.35), (1, 0, 0), 0.11)
    done(P_, "WaterTank", "Banded water tank with ladder and outlet", "Tank nodes")

if want("PivotWheel"):
    col = atlas()
    def hoop(r, th, cell):
        return paint(tube("h", [(0, r * math.cos(a), 0.45 + r * math.sin(a)) for a in [i * math.pi / 12 for i in range(25)]], th, col, segs=8), cell)
    P_ = [hoop(0.36, 0.09, "rubber"), hoop(0.26, 0.03, "iron"), cylx(col, "iron", 0.08, (-0.09, 0, 0.45), (0.09, 0, 0.45))]
    for i in range(6):
        a = i * math.pi / 3
        P_.append(cylx(col, "iron", 0.022, (0, 0, 0.45), (0, 0.26 * math.cos(a), 0.45 + 0.26 * math.sin(a)), 6))
    done(P_, "PivotWheel", "Drive wheel of a pivot tower", "Pivot irrigation")

if want("Manger"):
    wood, col = planks(), atlas(); straw = texset("thatch_roof_angled", "straw", None, None, None); rnd = random.Random(12); P_ = []
    for x in (-0.95, 0.95):
        for s_ in (-1, 1):
            P_.append(textured(tube("leg", [(x, s_ * 0.34, 0), (x, -s_ * 0.3, 0.82)], 0.04, wood, segs=6), 2))
    for s_ in (-1, 1):
        P_.append(textured(box("rail", (2.05, 0.06, 0.07), (0, s_ * 0.32, 0.78), wood, bevel=0.012), 1.4))
        for i in range(12):
            x = -0.9 + i * 0.164
            P_.append(textured(tube("slat", [(x, s_ * 0.31, 0.8), (x, s_ * 0.08, 0.34)], 0.016, wood, segs=5), 3))
    P_.append(textured(box("bottom", (1.95, 0.22, 0.05), (0, 0, 0.3), wood, bevel=0.01), 1.4))
    V_, F_ = [], []
    for i in range(520):
        p = Vector((rnd.uniform(-0.88, 0.88), rnd.uniform(-0.2, 0.2), rnd.uniform(0.42, 0.76)))
        dv = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.3, 0.7))).normalized() * rnd.uniform(0.1, 0.24)
        sd = dv.orthogonal().normalized() * 0.006; k = len(V_)
        V_ += [tuple(p - sd), tuple(p + sd), tuple(p + dv)]; F_ += [(k, k + 1, k + 2), (k + 2, k + 1, k)]
    P_.append(textured(raw("hay", V_, F_, straw, sharp=10), 1.5))
    done(P_, "Manger", "Wooden hay rack full of straw", "Stock pens", lods=(0.4, 0.15))

if want("ShopShelf"):
    wood, col, burlap = planks(), atlas(), hessian(); rnd = random.Random(21)
    P_ = [textured(box("back", (2.5, 0.015, 1.95), (0, 0.055, 0), wood), 0.8)]
    for x in (-1.24, -0.62, 0.62, 1.24):
        P_.append(textured(box("upright", (0.04, 0.13, 1.95), (x, 0, 0), wood, bevel=0.006), 1.4))
    for l in range(4):
        z = 0.08 + l * 0.48
        P_.append(textured(box("board", (2.5, 0.13, 0.035), (0, 0, z), wood, bevel=0.005), 1.2))
        if l == 3: break
        x = -1.16
        while x < 1.14:
            kind = rnd.randrange(4); z0 = z + 0.035
            if kind == 0:                                     # a row of tins
                c_ = rnd.choice(("red", "teal", "brass", "orange"))
                for k in range(3):
                    P_ += [paint(cyl("tin", 0.045, 0.14, (x + k * 0.095, -0.01, z0), col, segs=8, bevel=0.006), c_), paint(cyl("label", 0.047, 0.05, (x + k * 0.095, -0.01, z0 + 0.045), col, segs=8, caps=False), "white")]
                x += 0.31
            elif kind == 1:                                   # glass jars with lids
                for k in range(2):
                    P_ += [paint(lathe("jar", [(0.05, 0), (0.068, 0.02), (0.068, 0.17), (0.04, 0.2), (0.04, 0.22)], (x + 0.02 + k * 0.145, -0.01, z0), col, segs=9), rnd.choice(("date", "lemon", "tomato", "green"))),
                           paint(cyl("lid", 0.046, 0.025, (x + 0.02 + k * 0.145, -0.01, z0 + 0.215), col, segs=9), "iron")]
                x += 0.3
            elif kind == 2:                                   # cartons
                w_ = rnd.uniform(0.17, 0.26); h_ = rnd.uniform(0.2, 0.33); c_ = rnd.choice(("cream", "teal", "orange", "red"))
                P_ += [paint(box("carton", (w_, 0.09, h_), (x + w_ / 2 - 0.04, -0.01, z0), col, bevel=0.008), c_), paint(box("band", (w_ * 0.7, 0.004, h_ * 0.28), (x + w_ / 2 - 0.04, -0.058, z0 + h_ * 0.4), col), "white")]
                x += w_ + 0.04
            else:                                             # small sacks
                o_ = standing(burlap, col, x + 0.08, 0.0, z0, rnd.randrange(30), 0.26, 14)
                o_[0].data.transform(Matrix.Translation((x + 0.08, 0, z0)) @ Matrix.Scale(0.55, 4, (1, 0, 0)) @ Matrix.Scale(0.4, 4, (0, 1, 0)) @ Matrix.Translation((-(x + 0.08), 0, -z0)))
                bpy.data.objects.remove(o_[1]); bpy.data.objects.remove(o_[2]); bpy.data.objects.remove(o_[3]); P_.append(o_[0])
                x += 0.22
    done(P_, "ShopShelf", "Shop shelves with tins, jars, cartons and sacks (faces +Z)", "Shop windows", lods=(0.3, 0.08))

if want("Pallet"):
    wood = planks(); parts = []
    for i in range(3):
        for j in range(3):
            parts.append(textured(box("block", (0.1, 0.14, 0.08), (-0.55 + i * 0.55, -0.43 + j * 0.43, 0.022), wood, bevel=0.008), 1.6))
        parts.append(textured(box("skid", (0.1, 1.0, 0.022), (-0.55 + i * 0.55, 0, 0), wood, bevel=0.004), 1.4))
    for i in range(6):
        parts.append(textured(box("slat", (1.2, 0.135, 0.022), (0, -0.43 + i * 0.172, 0.102), wood, bevel=0.005), 1.2))
    done(parts, "Pallet", "Wooden pallet", "Farm yard, markets", lods=(0.5, 0.2))

if want("Beehive"):
    wood, col = planks(), atlas(); parts = []
    for sx in (-0.28, 0.28):
        for sy in (-0.2, 0.2):
            parts.append(textured(box("leg", (0.07, 0.07, 0.14), (sx, sy, 0), wood, bevel=0.008), 1.6))
    parts.append(textured(box("floor", (0.72, 0.6, 0.035), (0, 0, 0.14), wood, bevel=0.006), 1.4))
    for z0, h in ((0.175, 0.26), (0.44, 0.17)):
        parts.append(paint(box("body", (0.68, 0.52, h), (0, 0, z0), col, bevel=0.015), "cream"))
        for sx in (-0.345, 0.345):
            parts.append(textured(box("grip", (0.02, 0.18, 0.035), (sx, 0, z0 + h * 0.55), wood, bevel=0.005), 2))
    parts.append(textured(box("ledge", (0.4, 0.1, 0.018), (0, -0.33, 0.17), wood, bevel=0.004), 2))
    parts.append(paint(box("slot", (0.3, 0.012, 0.025), (0, -0.262, 0.19), col), "iron"))
    parts.append(paint(box("lid", (0.76, 0.6, 0.06), (0, 0, 0.61), col, bevel=0.018), "teal"))
    parts.append(paint(box("cap", (0.6, 0.46, 0.02), (0, 0, 0.67), col, bevel=0.008), "iron"))
    done(parts, "Beehive", "Box beehive on feet; entrance faces +Z", "Apiary", lods=(0.4, 0.15))

if want("Feeder"):
    col = atlas()
    parts = [paint(lathe("tray", [(0.24, 0), (0.27, 0.07), (0.25, 0.07), (0.23, 0.02), (0.004, 0.02)], (0, 0, 0), col, segs=18), "iron"),
             paint(lathe("grain", [(0.23, 0.022), (0.17, 0.05), (0.13, 0.06)], (0, 0, 0), col, segs=14, cap_bottom=False), "lemon"),
             paint(lathe("hopper", [(0.13, 0.06), (0.14, 0.09), (0.14, 0.36), (0.15, 0.37), (0.02, 0.47), (0.004, 0.47)], (0, 0, 0), col, segs=16), "teal"),
             paint(ring("iron", 0.045, 0.008, 0.49, col, n=10), "iron")]
    done(parts, "Feeder", "Round poultry feeder", "Chicken run", lods=(0.4, 0.15))

if want("Coop"):
    wood, col = planks(), atlas(); parts = []
    for sx in (-0.6, 0.6):
        for sy in (-0.5, 0.5):
            parts.append(textured(box("leg", (0.09, 0.09, 0.4), (sx, sy, 0), wood, bevel=0.01), 1.6))
    parts.append(textured(box("floor", (1.34, 1.14, 0.06), (0, 0, 0.36), wood, bevel=0.008), 1.2))
    for i in range(9):
        x = -0.6 + i * 0.15
        for sy in (-0.53, 0.53):
            parts.append(textured(box("board", (0.143, 0.035, 0.74 + 0.1 * (sy > 0)), (x, sy, 0.42), wood, bevel=0.006), 1.3))
    for i in range(7):
        for sx in (-0.65, 0.65):
            parts.append(textured(box("board", (0.035, 0.143, 0.76 + i * 0.015), (sx, -0.45 + i * 0.15, 0.42), wood, bevel=0.006), 1.3))
    parts.append(paint(box("door", (0.3, 0.02, 0.36), (-0.25, -0.556, 0.43), col), "iron"))
    for x in (-0.42, -0.08):
        parts.append(textured(box("jamb", (0.05, 0.03, 0.42), (x, -0.565, 0.42), wood, bevel=0.006), 2))
    parts.append(textured(box("head", (0.39, 0.03, 0.05), (-0.25, -0.565, 0.82), wood, bevel=0.006), 2))
    ramp = [textured(box("ramp", (0.28, 0.66, 0.025), (0, 0, 0), wood, bevel=0.005), 1.5)] + [textured(box("cleat", (0.27, 0.025, 0.018), (0, -0.25 + i * 0.125, 0.025), wood), 2) for i in range(5)]
    for o in ramp:
        parts.append(place(o, (-0.25, -0.85, 0.2), rx=0.62))
    tilt = math.atan2(0.1, 1.06)
    for i in range(13):
        parts.append(place(paint(box("rib", (0.125, 1.42, 0.022), (0, 0, 0), col, bevel=0.008), "iron"), (-0.75 + i * 0.125, 0, 1.235 + 0.012 * (i % 2)), rx=tilt))
    done(parts, "Coop", "Plank hen house on legs with a ramp; door faces +Z", "Chicken run, story", lods=(0.4, 0.12))

if want("WashLine"):
    wood, col = planks(), atlas(); parts = []
    for sy in (-2.2, 2.2):
        parts.append(textured(cyl("post", 0.05, 2.0, (0, sy, 0), wood, segs=9, r_top=0.04), 1.6))
        parts.append(textured(box("arm", (0.34, 0.05, 0.05), (0, sy, 1.9), wood, bevel=0.006), 2))
    line = lambda y: 1.93 - 0.14 * (1 - (y / 2.2) ** 2)
    parts.append(paint(tube("rope", [(0, -2.2 + i * 0.4, line(-2.2 + i * 0.4)) for i in range(12)], 0.009, col, segs=4), "twine"))
    cloths = [cloth_set("wash%d" % i, palette=pal, rows=[("plain", 0, 60), ("line", 1, 3)] * 4) for i, pal in enumerate((
        [(236, 232, 222)] * 2 + [(190, 186, 176)] * 3, [(52, 82, 132), (210, 210, 200)] + [(52, 82, 132)] * 3, [(150, 52, 40), (226, 200, 150)] + [(150, 52, 40)] * 3))]
    for k, (y0, w, drop, c) in enumerate(((-1.75, 0.62, 0.95, 0), (-0.95, 0.5, 0.6, 1), (-0.25, 0.8, 1.15, 2), (0.75, 0.45, 0.7, 0), (1.35, 0.6, 0.85, 1))):
        grid = [[(0.012 + 0.05 * (j / 6) * math.sin(i * 1.9 + k), y0 + w * i / 10 * (1 - 0.06 * j / 6), line(y0 + w * i / 10) - drop * j / 6 - 0.02 * math.sin(i * 1.3) * (j / 6)) for i in range(11)] for j in range(7)]
        parts.append(sheet("cloth%d" % k, grid, cloths[c], 0.9))
        for t in (0.08, 0.92):
            parts.append(textured(box("peg", (0.035, 0.02, 0.07), (0.012, y0 + w * t, line(y0 + w * t) - 0.04), wood), 3))
    done(parts, "WashLine", "Washing line with clothes on two posts; runs along Unity z", "Farm yard", lods=(0.4, 0.15))

def lumpy(name, r, flat, seed, mat, amp=0.18, sub=3, sharp=180):
    """A smooth, knobbly earth clod."""
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    for v in bm.verts:
        d = v.co.normalized(); v.co *= 1 + amp * noise.noise(d * 2.2 + Vector((seed, 0, 0))) * 2 + 0.06 * noise.noise(d * 7 + Vector((0, seed, 0)))
        v.co.z = max(v.co.z * flat, -0.03)
    V_ = [tuple(v.co) for v in bm.verts]; F_ = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
    return raw(name, V_, F_, mat, sharp=sharp)


def limb(wood, rnd, a, b, r0, r1, k=7, segs=9):
    a, b = Vector(a), Vector(b)
    path = [a.lerp(b, i / k) + Vector([rnd.uniform(-1, 1) * r0 * 0.5 if 0 < i < k else 0 for _ in range(3)]) for i in range(k + 1)]
    return textured(tube("limb", path, [r0 + (r1 - r0) * i / k for i in range(k + 1)], wood, segs=segs), 2.5), path


if want("Node_deadwood"):
    wood = planks(); rnd = random.Random(8); parts = []
    trunk, tp = limb(wood, rnd, (0, 0, -0.05), (0.1, 0.05, 1.45), 0.17, 0.08, 9, 12); parts.append(trunk)
    for i in range(5):
        q = i * 1.256; parts.append(limb(wood, rnd, (0, 0, 0.14), (math.cos(q) * 0.45, math.sin(q) * 0.45, 0.0), 0.085, 0.015, 5)[0])
    for i in range(5):
        q = i * 1.9; s = tp[3 + i % 5]; e = s + Vector((math.cos(q) * 0.55, math.sin(q) * 0.55, 0.3 + 0.1 * (i % 3)))
        o, path = limb(wood, rnd, s, e, 0.06, 0.018, 6, 7); parts.append(o)
        for k in (2, 4):
            parts.append(limb(wood, rnd, path[k], path[k] + Vector((rnd.uniform(-.25, .25), rnd.uniform(-.25, .25), rnd.uniform(.08, .28))), 0.018, 0.004, 3, 5)[0])
    done(parts, "Node_deadwood", "Dead tree with forked limbs", "Gathering spot")

if want("Node_twigs"):
    wood = planks(); rnd = random.Random(3); parts = []
    for i in range(22):
        a = rnd.uniform(0, math.pi * 2); l = rnd.uniform(0.35, 0.7); c = Vector((rnd.uniform(-.2, .2), rnd.uniform(-.2, .2), 0.025 + i * 0.005)); d = Vector((math.cos(a), math.sin(a), rnd.uniform(-.06, .08))) * l / 2
        o, path = limb(wood, rnd, c - d, c + d, 0.018, 0.006, 5, 5); parts.append(o)
        parts.append(limb(wood, rnd, path[2], path[2] + Vector((rnd.uniform(-.16, .16), rnd.uniform(-.16, .16), 0.05)), 0.009, 0.003, 2, 4)[0])
    done(parts, "Node_twigs", "Pile of dry branching twigs", "Gathering spot")

if want("Node_clay_bank"):
    col = atlas(); rnd = random.Random(5); parts = []
    for x, y, r, f, s in ((0, 0, 0.75, 0.55, 1), (0.72, 0.32, 0.42, 0.6, 2), (-0.62, 0.42, 0.3, 0.6, 3)):
        parts.append(place(paint(lumpy("mound", r, f, s, col), "date"), (x, y, 0)))
    for i in range(22):
        a = rnd.uniform(0, 6.28); d = rnd.uniform(0.6, 1.2); r = rnd.uniform(0.04, 0.12)
        parts.append(place(paint(lumpy("clod", r, 0.75, i + 9, col, 0.25, 2), "date" if i % 3 else "onion"), (math.cos(a) * d, math.sin(a) * d * 0.8, r * 0.35)))
    done(parts, "Node_clay_bank", "Damp clay mounds with loose clods", "Gathering spot")

if want("Node_salt_crust"):
    col = atlas(); rnd = random.Random(9); parts = []
    for i in range(34):
        a = i * 2.4; d = 0.17 * math.sqrt(i)
        p = place(paint(lumpy("plate", rnd.uniform(0.13, 0.24), 0.2, i, col, 0.3, 2, 40), "white" if i % 4 else "cream"), (math.cos(a) * d, math.sin(a) * d * 0.85, 0.01), rnd.uniform(0, 6), rnd.uniform(-.2, .2))
        parts.append(p)
    for i in range(30):
        a = rnd.uniform(0, 6.28); d = rnd.uniform(0, 1.0); s = rnd.uniform(0.02, 0.065)
        parts.append(place(paint(box("crystal", (s, s, s * rnd.uniform(0.8, 1.8)), (0, 0, 0), col, bevel=s * 0.15), "white"), (math.cos(a) * d, math.sin(a) * d * 0.85, 0.02), rnd.uniform(0, 3), rnd.uniform(-.5, .5), rnd.uniform(-.5, .5)))
    done(parts, "Node_salt_crust", "Broken salt plates and crystals", "Gathering spot")
