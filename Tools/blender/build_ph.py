"""Props made from Poly Haven models and textures (CC0), fitted to the game's sizes. One 2K set per source asset (phone 512),
LOD0-2. Sources are downloaded to /tmp/ph/src and not kept. Rebuild: python3 Tools/blender/build_ph.py [name ...]"""
import sys, os, json, math, random, urllib.request; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import mzlib
from mathutils import noise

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
    g = (mzlib.tex_meta(pa, True, False, 2048), mzlib.tex_meta(pn, False, True, 2048), mzlib.tex_meta(pm, False, False, 1024))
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
    mzlib.register("Props/" + name if name == "Crates" else name, path="Models/Mazraa/Props/" + name, size=[round(v, 2) for v in dim], tris=tl, tex=2048, use=use, place=place_,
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
if want("Sacks"):
    d = fetch_texture("hessian_230"); q = "%s/hessian_230_" % d
    sack = texset("hessian_230", "hessian_230", q + "diff.jpg", q + "nor_gl.jpg", q + "arm.jpg")
    d = fetch_texture("weathered_brown_planks"); q = "%s/weathered_brown_planks_" % d
    wood = texset("weathered_brown_planks", "weathered_brown_planks", q + "diff.jpg", q + "nor_gl.jpg", q + "arm.jpg")

    def boxuv(o, k):
        uv = o.data.uv_layers.get("UVMap") or o.data.uv_layers.new(name="UVMap")
        for p in o.data.polygons:
            a = max(range(3), key=lambda i: abs(p.normal[i])); ia, ib = [(1, 2), (0, 2), (0, 1)][a]
            for li in p.loop_indices:
                v = o.data.vertices[o.data.loops[li].vertex_index].co; uv.data[li].uv = (v[ia] * k, v[ib] * k)

    def bag(loc, rz, seed):
        nu, nv = 22, 12; V_, F_ = [], []
        for j in range(nv + 1):
            ph = -math.pi / 2 + math.pi * j / nv
            for i in range(nu):
                th = 2 * math.pi * i / nu
                c, s = math.cos(th), math.sin(th); cp, sp = math.cos(ph), math.sin(ph)
                pw = lambda v, e: math.copysign(abs(v) ** e, v)
                p = Vector((0.45 * pw(cp, 0.5) * pw(c, 0.65), 0.29 * pw(cp, 0.5) * pw(s, 0.65), 0.15 * pw(sp, 0.8)))
                n = noise.noise(p * 5.0 + Vector((seed, 0, 0)))
                p *= 1.0 + 0.09 * n
                p.z *= 1.0 - 0.35 * max(0.0, abs(p.x) / 0.45 - 0.72) / 0.28       # stitched ends pinch flat
                if p.z < -0.09: p.z = -0.09 - (p.z + 0.09) * 0.15
                V_.append(tuple(p))
        for j in range(nv):
            for i in range(nu):
                a = j * nu + i; b = j * nu + (i + 1) % nu; F_.append((a, b, b + nu, a + nu))
        o = raw("bag", V_, F_, sack, sharp=70)
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.004); bm.to_mesh(o.data); bm.free()
        boxuv(o, 2.2)
        return place(o, loc, rz)

    used_parts = []
    for i in range(12):
        b = box("slat", (0.15, 1.35, 0.03), (-0.93 + i * 0.169, 0, 0.08), wood, bevel=0.006); apply(b); boxuv(b, 0.9); used_parts.append(b)
    for y in (-0.6, 0, 0.6):
        b = box("run", (2.05, 0.12, 0.08), (0, y, 0), wood, bevel=0.008); apply(b); boxuv(b, 0.9); used_parts.append(b)
    for i, (x, y, z, r) in enumerate(((-0.56, -0.33, 0, 0.05), (0.42, -0.3, 0, -0.08), (-0.5, 0.33, 0, -0.04), (0.47, 0.34, 0, 0.1), (-0.3, -0.05, 1, 1.5), (0.32, 0.02, 1, 1.66), (0.0, -0.02, 2, 0.12))):
        used_parts.append(bag((x, y, 0.2 + z * 0.22), r, i * 7.3))
    ob = join(used_parts, "Sacks")
    done([ob], "Sacks", "Burlap grain sacks on a pallet", "Mills, markets, farm store", lods=(0.4, 0.15))
