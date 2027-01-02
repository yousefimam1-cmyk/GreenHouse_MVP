"""Breakable things, pre-cut: each FBX holds <Kind>_whole and <Kind>_p00.. (object origin = centre of the piece).
No textures: the material names below are swapped for flat colours at run time (Smash.Colours).
Rebuild: python3 Tools/blender/build_smash.py   (LOOK=dir renders assembled + exploded pictures)"""
import sys, os, math, random; sys.path.insert(0, os.path.dirname(__file__))
import bpy, bmesh
from mathutils import Vector, Matrix, noise
import mzlib

OUT = os.path.join(mzlib.ROOT, "Assets", "Resources", "Models", "Smash")
COL = dict(melon=(.05, .2, .06), stripe=(.2, .42, .1), rind=(.75, .85, .6), flesh=(.75, .07, .09), seed=(.02, .012, .01),
           pumpkin=(.8, .3, .02), pith=(.95, .65, .2), stem=(.18, .22, .05), tomato=(.7, .04, .02), pulp=(.85, .18, .08),
           clay=(.45, .17, .08), clayedge=(.75, .36, .18), wood=(.25, .12, .04), woodin=(.7, .48, .22), straw=(.72, .52, .12), strawin=(.9, .72, .25))


def mat(n):
    m = bpy.data.materials.get(n)
    if m is None:
        m = bpy.data.materials.new(n); m.use_nodes = True
        b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*COL[n], 1); b.inputs['Roughness'].default_value = .7
    return m


def obj(name, bm, mats, centre=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    c = Vector((0, 0, 0))
    if centre:
        vs = [v.co for v in bm.verts]
        c = (Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))) + Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))) / 2
        for v in bm.verts: v.co -= c
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(mat(m))
    o = bpy.data.objects.new(name, me); o.location = c
    bpy.context.scene.collection.objects.link(o)
    return o


def ball(r, sq, z0, lobes=0, stripes=0, sub=3):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in bm.verts:
        a = math.atan2(v.co.y, v.co.x); k = 1 + (0.07 * abs(math.sin(a * lobes / 2)) if lobes else 0)
        v.co = Vector((v.co.x * r * k, v.co.y * r * sq[1] * k, v.co.z * r * sq[2] + z0))
    if stripes:
        for f in bm.faces:
            c = f.calc_center_median(); f.material_index = 1 if math.sin(math.atan2(c.z - z0, c.x) * stripes + noise.noise(c * 9) * 1.5) > .45 else 0
    for f in bm.faces: f.smooth = True
    return bm


def melon_shell(r, sq, z0):
    """A smooth oval, poles along the long axis (Y), with wavy light stripes from stem to tip."""
    bm = bmesh.new(); seg = 45
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=18, radius=1.0)
    bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.pi / 2, 4, 'X'), verts=bm.verts)
    for f in bm.faces:
        c = f.calc_center_median(); k = int((math.atan2(c.z, c.x) % math.tau) / math.tau * seg)
        f.material_index = 1 if k % 5 in (0, 1) else 0; f.smooth = True
    for v in bm.verts:
        a = math.atan2(v.co.z, v.co.x); q = math.hypot(v.co.x, v.co.z)
        a += noise.noise(Vector((math.cos(a) * 2.5, math.sin(a) * 2.5, v.co.y * 7))) * .11
        v.co = Vector((math.cos(a) * q * r, v.co.y * r * sq[1], math.sin(a) * q * r * sq[2] + z0))
    return bm


def stem(bm, at, mi):
    """The dry stub at the end of the melon."""
    rings = [[bm.verts.new(at + Vector((math.cos(i * math.tau / 6) * rad + dx, y, math.sin(i * math.tau / 6) * rad + dz))) for i in range(6)]
             for y, rad, dx, dz in ((-.012, .028, 0, 0), (.012, .012, 0, .004), (.04, .01, .008, .022))]
    for a, b in zip(rings, rings[1:]):
        for i in range(6):
            bm.faces.new((a[i], a[(i + 1) % 6], b[(i + 1) % 6], b[i])).material_index = mi
    bm.faces.new(rings[-1]).material_index = mi


def cells(shell, seeds, inner, ring=None, ringw=0.02):
    """Voronoi cut of a closed shell: one closed piece per seed, cut faces get material index `inner`."""
    for i, s in enumerate(seeds):
        bm = shell.copy()
        for j, t in enumerate(seeds):
            if i == j or not bm.faces: continue
            n = (t - s).normalized()
            geo = list(bm.verts) + list(bm.edges) + list(bm.faces)
            cut = bmesh.ops.bisect_plane(bm, geom=geo, plane_co=(s + t) / 2, plane_no=n, clear_outer=True, dist=1e-5)
            edges = [e for e in bm.edges if e.is_boundary]
            if edges:
                for f in bmesh.ops.holes_fill(bm, edges=edges, sides=0)['faces']:
                    f.material_index = inner; f.smooth = False
        if bm.faces: yield i, bm
        else: bm.free()


def add_blob(bm, at, normal, size, mi):
    """A seed or a straw: a flat diamond lying on a face."""
    n = normal.normalized(); a = n.orthogonal().normalized(); b = n.cross(a)
    at = at + n * 0.003
    v = [bm.verts.new(at + a * size[0]), bm.verts.new(at + b * size[1]), bm.verts.new(at - a * size[0]), bm.verts.new(at - b * size[1]), bm.verts.new(at + n * size[1])]
    for i in range(4):
        bm.faces.new((v[i], v[(i + 1) % 4], v[4])).material_index = mi


def round_thing(name, r, sq, mats, inner, n, lobes=0, stripes=0, seeds=0, ringw=0.0, sub=3, melon=False):
    z0 = r * sq[2]; rnd = random.Random(name)
    whole = melon_shell(r, sq, z0) if melon else ball(r, sq, z0, lobes, stripes, sub)
    tip = Vector((0, r * sq[1], z0))
    full = whole.copy()
    if melon: stem(full, tip, mats.index("stem"))
    obj(name + "_whole", full, mats, centre=False)
    golden = math.pi * (3 - 5 ** .5); pts = []
    for i in range(n):
        y = 1 - 2 * (i + .5) / n; q = (1 - y * y) ** .5; a = golden * i
        p = Vector((math.cos(a) * q, math.sin(a) * q * sq[1], y * sq[2])) * r * rnd.uniform(.45, .7)
        pts.append(p + Vector((0, 0, z0)))
    for k, bm in cells(whole, pts, inner):
        cut = [f for f in bm.faces if f.material_index == inner]
        if ringw and cut:
            # a pale rind where the cut meets the skin
            ins = bmesh.ops.inset_region(bm, faces=cut, thickness=ringw, depth=0, use_even_offset=False)
            for f in ins['faces']: f.material_index = inner - 1
        if seeds:
            for f in [f for f in bm.faces if f.material_index == inner and f.calc_area() > 2e-4][:seeds * 2]:
                for _ in range(seeds):
                    vs = [v.co for v in f.verts]; w = [rnd.random() + .15 for _ in vs]
                    at = sum((p * x for p, x in zip(vs, w)), Vector()) / sum(w)
                    f.normal_update(); add_blob(bm, at.copy(), f.normal.copy(), (.017, .01), mats.index("seed"))
        if melon and k == min(range(n), key=lambda i: (pts[i] - tip).length): stem(bm, tip, mats.index("stem"))
        obj("%s_p%02d" % (name, k), bm, mats)


def jar():
    prof = [(.10, 0), (.21, .08), (.27, .24), (.25, .40), (.14, .52), (.11, .58), (.14, .64)]
    def radius(z):
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
            if z <= z1: return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return prof[-1][0]
    def jag(a, z): return noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, z * 9)))
    def shard(name, a0, a1, z0, z1, na=5, nz=5, whole=False):
        bm = bmesh.new(); grid = {}
        for side in (0, 1):
            for i in range(na + 1):
                for j in range(nz + 1):
                    a = a0 + (a1 - a0) * i / na; z = z0 + (z1 - z0) * j / nz
                    if not whole:
                        if i in (0, na): a += jag(a, z) * .22
                        if j in (0, nz) and 0.01 < z < .63: z += jag(a + 7, z) * .055
                    r = radius(max(0, min(.64, z))) - side * .028
                    grid[side, i, j] = bm.verts.new((r * math.cos(a), r * math.sin(a), z))
        def quad(vs, mi, smooth):
            f = bm.faces.new(vs); f.material_index = mi; f.smooth = smooth
        for i in range(na):
            for j in range(nz):
                for side in (0, 1): quad([grid[side, i, j], grid[side, i + 1, j], grid[side, i + 1, j + 1], grid[side, i, j + 1]], 0, True)
            for j in (0, nz): quad([grid[0, i, j], grid[0, i + 1, j], grid[1, i + 1, j], grid[1, i, j]], 1, False)
        if not whole:
            for i in (0, na):
                for j in range(nz): quad([grid[0, i, j], grid[0, i, j + 1], grid[1, i, j + 1], grid[1, i, j]], 1, False)
        else:
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        obj(name, bm, ["clay", "clayedge"], centre=not whole)
    shard("Jar_whole", 0, math.tau, 0, .64, na=20, nz=10, whole=True)
    k = 0
    for z0, z1, n, off in ((0, .24, 3, 0), (.24, .45, 5, .4), (.45, .64, 3, .9)):
        for i in range(n):
            shard("Jar_p%02d" % k, off + i * math.tau / n, off + (i + 1) * math.tau / n, z0, z1); k += 1


def plank(bm, a, b, w, t, up, rnd, jag0=0.0, jag1=0.0, out=0, end=1):
    """A board from a to b; a jagged end is a row of splinters in the pale inside wood."""
    d = (b - a).normalized(); side = d.cross(up).normalized(); n = 4
    rings = []
    for at, j, s in ((a, jag0, 1), (b, jag1, -1)):
        ring = []
        for k in range(n + 1):
            e = s * rnd.uniform(0, 1) * j * (1.0 if k % 2 else .2)
            for h in (-t / 2, t / 2): ring.append(bm.verts.new(at + d * e + side * (k / n - .5) * w + up * h))
        rings.append(ring)
    p, q = rings
    def face(vs, mi):
        bm.faces.new(vs).material_index = mi
    for k in range(n):
        i = 2 * k
        face([p[i], p[i + 2], q[i + 2], q[i]], out); face([p[i + 1], q[i + 1], q[i + 3], p[i + 3]], out)
        face([p[i], p[i + 1], p[i + 3], p[i + 2]], end); face([q[i], q[i + 2], q[i + 3], q[i + 1]], end)
    face([p[0], q[0], q[1], p[1]], out); face([p[2 * n], p[2 * n + 1], q[2 * n + 1], q[2 * n]], out)


def boards(name, list_):
    """list_: (a, b, width, thick, up, jag0, jag1). Whole = the same boards uncut and joined."""
    rnd = random.Random(name); whole = bmesh.new()
    for k, (a, b, w, t, up, j0, j1) in enumerate(list_):
        bm = bmesh.new(); plank(bm, Vector(a), Vector(b), w, t, Vector(up), rnd, j0, j1)
        obj("%s_p%02d" % (name, k), bm, ["wood", "woodin"])
        plank(whole, Vector(a), Vector(b), w, t, Vector(up), rnd, out=0, end=0)
    obj(name + "_whole", whole, ["wood", "woodin"], centre=False)


def crate():
    h, l = .28, []
    for s in (-1, 1):   # four walls of two half boards and the lid / floor
        for z in (.15, .41):
            l.append(((-h, s * h, z), (h, s * h, z), .24, .035, (0, s, 0), 0, 0))
        l.append(((s * h, -h, .28), (s * h, h, .28), .50, .035, (s, 0, 0), 0, 0))
    for x in (-.14, .14): l.append(((x, -h, .55), (x, h, .55), .27, .03, (0, 0, 1), .0, .0))
    for x in (-.14, .14): l.append(((x, -h, .02), (x, h, .02), .27, .03, (0, 0, 1), 0, 0))
    # split four of them so the break shows fresh wood
    out = []
    for i, (a, b, w, t, up, _, _) in enumerate(l):
        if i in (0, 4):
            m = tuple((x + y) / 2 for x, y in zip(a, b))
            out += [(a, m, w, t, up, 0, .11), (m, b, w, t, up, .11, 0)]
        else: out.append((a, b, w, t, up, 0, 0))
    boards("Crate", out[:12])


def fence():
    l = []
    for x in (-.9, .9):
        l += [((x, 0, 0), (x, 0, .38), .11, .11, (0, 1, 0), 0, .14), ((x, 0, .38), (x, 0, .85), .11, .11, (0, 1, 0), .14, 0)]
    for z, m in ((.35, .15), (.68, -.2)):
        l += [((-.9, -.07, z), (m, -.07, z), .11, .03, (0, 1, 0), 0, .25), ((m, -.07, z), (.9, -.07, z), .11, .03, (0, 1, 0), .25, 0)]
    boards("Fence", l)


def bale():
    rnd = random.Random("bale")
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=5, use_grid_fill=True)
    for v in bm.verts: v.co = Vector((v.co.x * .9, v.co.y * .5, v.co.z * .45 + .225)) + noise.noise_vector(v.co * 7) * .018
    def straws(m, n, mi):
        for f in list(m.faces):
            if f.calc_area() < 1e-4 or rnd.random() > n: continue
            f.normal_update(); c = f.calc_center_median(); no = f.normal.copy(); t = no.orthogonal().normalized()
            d = (t * rnd.uniform(-1, 1) + no.cross(t) * rnd.uniform(-1, 1) + no * .5).normalized()
            a, b, e = m.verts.new(c - t * .006), m.verts.new(c + t * .006), m.verts.new(c + d * rnd.uniform(.05, .11))
            m.faces.new((a, b, e)).material_index = mi
    whole = bm.copy(); straws(whole, .9, 1); obj("Bale_whole", whole, ["straw", "strawin"], centre=False)
    pts = [Vector((x * .24 + rnd.uniform(-.07, .07), y * .13, .225 + z * .11 + rnd.uniform(-.04, .04))) for x in (-1, 0, 1) for y in (-1, 1) for z in (-1, 1)]
    for k, m in cells(bm, pts, 1):
        straws(m, .7, 1); obj("Bale_p%02d" % k, m, ["straw", "strawin"])


KINDS = {
    "Melon": lambda: round_thing("Melon", .21, (1, 1.25, 1), ["melon", "stripe", "rind", "flesh", "seed", "stem"], 3, 10, seeds=3, ringw=.022, melon=True),
    "Pumpkin": lambda: round_thing("Pumpkin", .25, (1, 1, .78), ["pumpkin", "stem", "pumpkin", "pith", "seed"], 3, 9, lobes=10, seeds=2, ringw=.025),
    "Tomato": lambda: round_thing("Tomato", .13, (1, 1, .85), ["tomato", "tomato", "tomato", "pulp", "seed"], 3, 7, seeds=2, sub=2),
    "Jar": jar, "Crate": crate, "Fence": fence, "Bale": bale}

for name, make in KINDS.items():
    mzlib.reset(); make()
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    path = os.path.join(OUT, name + ".fbx")
    mzlib.export_fbx(objs, path); mzlib.fbx_meta(path, {}, lod_pct=None, readable=False)
    t = open(path + ".meta").read().replace("  externalObjects:\n  materials:", "  externalObjects: {}\n  materials:")
    open(path + ".meta", "w", newline="\n").write(t)
    pieces = [o for o in objs if "_p" in o.name]
    assert 6 <= len(pieces) <= 12, (name, len(pieces))
    print(name, len(pieces), "pieces", sum(len(o.data.polygons) for o in pieces), "faces", os.path.getsize(path) // 1024, "KB")
    if os.environ.get("LOOK"):
        sc = bpy.context.scene
        for o in pieces:
            p = o.location.copy(); o.location = p * 1.7 + Vector((1.1 if name != "Fence" else 2.4, 0, .15))
        sun = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.8, .3, .4); sc.collection.objects.link(sun)
        cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.4 if name != "Fence" else 4.6
        aim = Vector((.55 if name != "Fence" else 1.2, 0, .3)); d = Vector((.25, -1, .65)).normalized()
        cam.location = aim + d * 6; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
        sc.world.use_nodes = True; bg = sc.world.node_tree.nodes['Background']; bg.inputs[0].default_value = (.5, .55, .6, 1); bg.inputs[1].default_value = .7
        sc.render.resolution_x, sc.render.resolution_y = 800, 450; sc.cycles.samples = 12
        sc.render.filepath = os.path.join(os.environ["LOOK"], name + ".png"); bpy.ops.render.render(write_still=True)
