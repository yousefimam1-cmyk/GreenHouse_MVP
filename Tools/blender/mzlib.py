"""Mazraa Blender asset pipeline (bpy as a Python module, Cycles CPU, headless).

Every asset script builds low-poly meshes with procedural materials, then calls finish():
  unique UVs -> bake albedo / normal (OpenGL, with shader bevels) / AO / roughness / metal -> painted albedo,
  HDRP mask map (R metal, G AO, B detail, A smoothness) -> LOD1/LOD2 -> FBX (Y up, metres, origin on the ground)
  -> Unity .mat + .meta files with stable GUIDs -> contact sheet beside a 1.8 m person.
Rebuild one asset:  python3 Tools/blender/build_<asset>.py     (use flock /tmp/heavy.lock on the shared machine)
"""
import bpy, bmesh, math, os, hashlib, json, sys
import numpy as np
from mathutils import Vector, Matrix
from PIL import Image, ImageFilter, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Models", "Mazraa")
RES = "Models/Mazraa"
SHEETS = os.path.join(ROOT, "docs", "art", "sheets")
TPL = os.path.join(os.path.dirname(__file__), "templates")
REG = os.path.join(os.path.dirname(__file__), "models.json")
FAST = os.environ.get("MZ_FAST") == "1"      # quick look: small bakes, few samples


# ----------------------------------------------------------------------------------------------- scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 16
    sc.cycles.use_denoising = False
    sc.cycles.transparent_max_bounces = 64      # many leaf cards behind each other
    sc.render.threads_mode = 'FIXED'
    sc.render.threads = 2
    sc.unit_settings.system = 'METRIC'
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    return sc


def _link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def _obj(name, bm, mat=None, smooth=True, sharp=40.0):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = _link(bpy.data.objects.new(name, me))
    if mat is not None:
        me.materials.append(mat)
    shade(ob, smooth, sharp)
    return ob


def shade(ob, smooth=True, sharp=40.0):
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    lim = math.radians(sharp)
    for e in bm.edges:
        if len(e.link_faces) == 2:
            e.smooth = smooth and e.calc_face_angle(0.0) < lim
        else:
            e.smooth = False
    for f in bm.faces:
        f.smooth = smooth
    bm.to_mesh(me); bm.free()


def _place(bm, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    m = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(rot[2], 4, 'Z') @ Matrix.Rotation(rot[1], 4, 'Y') @ Matrix.Rotation(rot[0], 4, 'X') @ Matrix.Diagonal(Vector((*scale, 1)))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)


def box(name, size, loc=(0, 0, 0), mat=None, bevel=0.0, taper=1.0, taper_y=None, rot=(0, 0, 0), seg=1, sharp=40.0):
    """Box standing on loc (loc is the centre of its base). taper scales the top (battered walls)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    ty = taper if taper_y is None else taper_y
    for v in bm.verts:
        top = v.co.z > 0
        v.co.x *= sx * (taper if top else 1.0)
        v.co.y *= sy * (ty if top else 1.0)
        v.co.z = (v.co.z + 0.5) * sz
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=seg, affect='EDGES', profile=0.5)
    _place(bm, loc, rot)
    return _obj(name, bm, mat, sharp=sharp)


def cyl(name, r, h, loc=(0, 0, 0), mat=None, segs=12, r_top=None, bevel=0.0, rot=(0, 0, 0), caps=True, sharp=40.0):
    """Cylinder / cone standing on loc."""
    bm = bmesh.new()
    rt = r if r_top is None else r_top
    bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=segs, radius1=r, radius2=max(rt, 1e-4), depth=h)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, h / 2))
    if rt <= 1e-4:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-3)
    if bevel > 0:
        es = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(50)]
        bmesh.ops.bevel(bm, geom=es, offset=bevel, segments=1, affect='EDGES', profile=0.5)
    _place(bm, loc, rot)
    return _obj(name, bm, mat, sharp=sharp)


def lathe(name, profile, loc=(0, 0, 0), mat=None, segs=12, rot=(0, 0, 0), cap_top=False, cap_bottom=True, sharp=50.0):
    """Revolve a list of (radius, z) around Z."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        ring = [bm.verts.new((r * math.cos(2 * math.pi * i / segs), r * math.sin(2 * math.pi * i / segs), z)) for i in range(segs)]
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap_bottom:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top:
        bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    _place(bm, loc, rot)
    return _obj(name, bm, mat, sharp=sharp)


def prism(name, pts, depth, loc=(0, 0, 0), mat=None, rot=(0, 0, 0), bevel=0.0, sharp=40.0):
    """Extrude a 2D polygon (x, z) along Y by depth (centred on Y)."""
    bm = bmesh.new()
    a = [bm.verts.new((x, -depth / 2, z)) for x, z in pts]
    b = [bm.verts.new((x, depth / 2, z)) for x, z in pts]
    n = len(pts)
    bm.faces.new(a)
    bm.faces.new(list(reversed(b)))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[j], a[i], b[i], b[j]))
    if bevel > 0:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5)
    _place(bm, loc, rot)
    return _obj(name, bm, mat, sharp=sharp)


def raw(name, verts, faces, mat=None, loc=(0, 0, 0), rot=(0, 0, 0), smooth=True, sharp=40.0):
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    _place(bm, loc, rot)
    return _obj(name, bm, mat, smooth, sharp)


def tube(name, path, radius, mat=None, segs=6, caps=True, sharp=50.0):
    """Tube along a list of points; radius is a number or a list per point."""
    bm = bmesh.new()
    rings = []
    n = len(path)
    for k, p in enumerate(path):
        p = Vector(p)
        d = (Vector(path[min(k + 1, n - 1)]) - Vector(path[max(k - 1, 0)])).normalized()
        up = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
        a = d.cross(up).normalized(); b = d.cross(a).normalized()
        r = radius[k] if isinstance(radius, (list, tuple)) else radius
        rings.append([bm.verts.new(p + (a * math.cos(2 * math.pi * i / segs) + b * math.sin(2 * math.pi * i / segs)) * r) for i in range(segs)])
    for a, b in zip(rings, rings[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if caps:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return _obj(name, bm, mat, sharp=sharp)


def sel(objs, active=None):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def join(objs, name):
    objs = [o for o in objs if o is not None]
    if len(objs) > 1:
        sel(objs)
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active if len(objs) > 1 else objs[0]
    ob.name = name; ob.data.name = name
    return ob


def dup(ob, name=None, loc=None, rot_z=None, scale=None):
    d = ob.copy(); d.data = ob.data.copy(); _link(d)
    if name: d.name = name
    if loc is not None: d.location = Vector(loc)
    if rot_z is not None: d.rotation_euler = (0, 0, rot_z)
    if scale is not None: d.scale = Vector(scale) if not isinstance(scale, (int, float)) else Vector((scale,) * 3)
    return d


def apply(ob):
    sel([ob])
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return ob


def move(ob, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    ob.location = Vector(loc); ob.rotation_euler = rot; ob.scale = Vector(scale)
    return apply(ob)


def cut(ob, cutter, keep=False):
    """Boolean difference (exact)."""
    m = ob.modifiers.new("cut", 'BOOLEAN')
    m.operation = 'DIFFERENCE'; m.object = cutter; m.solver = 'EXACT'
    sel([ob])
    bpy.ops.object.modifier_apply(modifier=m.name)
    if not keep:
        bpy.data.objects.remove(cutter, do_unlink=True)
    return ob


def tag(ob, level):
    """Detail level of a part: 0 stays in every LOD (default), 1 is dropped in LOD2, 2 is dropped in LOD1 and LOD2."""
    a = ob.data.attributes.get("detail") or ob.data.attributes.new("detail", 'INT', 'FACE')
    a.data.foreach_set("value", [level] * len(ob.data.polygons))
    return ob


def lod_detail(ob, name, drop_from, planar=None):
    """Copy of ob without the faces whose detail tag is >= drop_from."""
    d = dup(ob, name)
    bm = bmesh.new(); bm.from_mesh(d.data)
    lay = bm.faces.layers.int.get("detail")
    if lay is not None:
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] >= drop_from], context='FACES')
    bm.to_mesh(d.data); bm.free()
    if planar:
        sel([d])
        m = d.modifiers.new("p", 'DECIMATE'); m.decimate_type = 'DISSOLVE'; m.angle_limit = math.radians(planar); m.delimit = {'UV', 'SHARP'}
        bpy.ops.object.modifier_apply(modifier=m.name)
    return d


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def size_of(objs):
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


# ----------------------------------------------------------------------------------------------- materials
def _nodes(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    p = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(p.outputs[0], out.inputs[0])
    return m, nt, p


def _n(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items():
        if k.startswith("i_"):
            key = k[2:].replace("_", " ")
            n.inputs[int(key) if key.isdigit() else key].default_value = v
        else:
            setattr(n, k, v)
    return n


def _rgb(c):
    return (c[0], c[1], c[2], 1.0)


def hexc(h):
    """sRGB hex -> linear tuple."""
    h = h.lstrip('#')
    def lin(u):
        u /= 255.0
        return u / 12.92 if u <= 0.04045 else ((u + 0.055) / 1.055) ** 2.4
    return tuple(lin(int(h[i:i + 2], 16)) for i in (0, 2, 4))


def _mixc(nt, fac, a, b, mode='MIX'):
    n = nt.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = mode
    for sock, v in ((0, fac), (6, a), (7, b)):
        if hasattr(v, 'is_output') or hasattr(v, 'links'):
            nt.links.new(v, n.inputs[sock])
        else:
            n.inputs[sock].default_value = v if sock == 0 else _rgb(v)
    return n.outputs[2]


def _ramp(nt, sock, stops):
    r = nt.nodes.new('ShaderNodeValToRGB')
    el = r.color_ramp.elements
    while len(el) < len(stops):
        el.new(0.5)
    for e, (p, c) in zip(el, stops):
        e.position = p
        e.color = _rgb(c) if isinstance(c, (tuple, list)) else (c, c, c, 1)
    nt.links.new(sock, r.inputs[0])
    return r.outputs[0]


def _math(nt, op, a, b=None, clamp=False):
    n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None: continue
        if hasattr(v, 'links'): nt.links.new(v, n.inputs[i])
        else: n.inputs[i].default_value = v
    return n.outputs[0]


def _coords(nt, scale=(1, 1, 1), world=True):
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = scale
    nt.links.new(tc.outputs['Object'], mp.inputs[0])
    return mp.outputs[0], tc


def _noise(nt, vec, scale, detail=3.0, rough=0.55, dist=0.0):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist
    nt.links.new(vec, n.inputs['Vector'])
    return n.outputs[0]


def _finish(nt, p, color, rough, bump=None, bump_strength=0.3, bump_dist=0.02, metal=0.0, bevel=0.02, ground=None, top=None):
    """Common tail: dirt near the ground, sun-bleach towards the top, bump + shader bevel into the normal."""
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], sep.inputs[0])
    z = sep.outputs[2]
    if ground is not None:
        col, height = ground
        wob = _noise(nt, tc.outputs['Object'], 3.0, 2.0)
        zz = _math(nt, 'ADD', z, _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', wob, 0.5), height * 0.9))
        f = _ramp(nt, _math(nt, 'DIVIDE', zz, height), [(0.0, 0.85), (1.0, 0.0)])
        color = _mixc(nt, f, color, col)
    if top is not None:
        col, z0, z1 = top
        f = _ramp(nt, _math(nt, 'DIVIDE', _math(nt, 'SUBTRACT', z, z0), max(z1 - z0, 1e-3)), [(0.0, 0.0), (1.0, 0.6)])
        color = _mixc(nt, f, color, col)
    if hasattr(color, 'links'): nt.links.new(color, p.inputs['Base Color'])
    else: p.inputs['Base Color'].default_value = _rgb(color)
    if hasattr(rough, 'links'): nt.links.new(rough, p.inputs['Roughness'])
    else: p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    nrm = None
    if bevel > 0:
        bv = nt.nodes.new('ShaderNodeBevel'); bv.samples = 6; bv.inputs['Radius'].default_value = bevel
        nrm = bv.outputs[0]
    if bump is not None:
        b = nt.nodes.new('ShaderNodeBump')
        b.inputs['Strength'].default_value = bump_strength; b.inputs['Distance'].default_value = bump_dist
        nt.links.new(bump, b.inputs['Height'])
        if nrm is not None: nt.links.new(nrm, b.inputs['Normal'])
        nrm = b.outputs[0]
    if nrm is not None:
        nt.links.new(nrm, p.inputs['Normal'])


def m_plaster(name, col, col2=None, patch=0.6, grain=14.0, bump=0.35, finger=0.0, rough=0.92, bevel=0.04, ground=None, top=None, straw=0.0, streak=None):
    """Hand-applied mud / lime plaster: large soft patches, fine grain, optional finger sweeps and straw flecks."""
    m, nt, p = _nodes(name)
    col2 = col2 or tuple(c * 0.78 for c in col)
    vec, tc = _coords(nt)
    big = _noise(nt, vec, patch, 3.0, 0.5, 0.6)
    fine = _noise(nt, vec, grain, 4.0, 0.7)
    c = _mixc(nt, _ramp(nt, big, [(0.32, 0.0), (0.68, 1.0)]), col, col2)
    c = _mixc(nt, _math(nt, 'MULTIPLY', _ramp(nt, fine, [(0.35, 0.0), (0.75, 1.0)]), 0.22), c, tuple(x * 1.25 for x in col))
    h = _math(nt, 'ADD', _math(nt, 'MULTIPLY', big, 0.5), _math(nt, 'MULTIPLY', fine, 0.25))
    if finger > 0:
        # sweeping arcs left by the plasterer's hand: distorted bands
        w = nt.nodes.new('ShaderNodeTexWave'); w.wave_type = 'BANDS'; w.bands_direction = 'DIAGONAL'
        w.inputs['Scale'].default_value = 2.4; w.inputs['Distortion'].default_value = 9.0
        w.inputs['Detail'].default_value = 2.0; w.inputs['Detail Scale'].default_value = 0.35
        nt.links.new(vec, w.inputs[0])
        h = _math(nt, 'ADD', h, _math(nt, 'MULTIPLY', w.outputs[0], finger))
        c = _mixc(nt, _math(nt, 'MULTIPLY', w.outputs[0], finger * 0.12), c, tuple(x * 0.8 for x in col))
    if straw > 0:
        v2, _ = _coords(nt, (1.0, 1.0, 9.0))
        s = _noise(nt, v2, 60.0, 1.0, 0.5, 2.0)
        sm = _ramp(nt, s, [(0.70, 0.0), (0.74, 1.0)])
        c = _mixc(nt, _math(nt, 'MULTIPLY', sm, straw), c, hexc('e4c98a'))
        h = _math(nt, 'ADD', h, _math(nt, 'MULTIPLY', sm, 0.15))
    if streak is not None:
        # rain runs under the parapet and spouts: dark vertical streaks, stronger towards the top
        z_top, amt = streak
        v3, tc3 = _coords(nt, (5.0, 5.0, 0.16))
        sn = _ramp(nt, _noise(nt, v3, 1.0, 2.0, 0.5), [(0.52, 0.0), (0.72, 1.0)])
        sp = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc3.outputs['Object'], sp.inputs[0])
        hm = _ramp(nt, _math(nt, 'DIVIDE', sp.outputs[2], z_top), [(0.25, 0.0), (1.0, 1.0)])
        c = _mixc(nt, _math(nt, 'MULTIPLY', _math(nt, 'MULTIPLY', sn, hm), amt), c, tuple(x * 0.52 for x in col))
    _finish(nt, p, c, rough, h, bump, 0.03, bevel=bevel, ground=ground, top=top)
    return m


def m_wood(name, col, col2=None, axis='Z', planks=0.0, rough=0.8, bevel=0.012, bump=0.4, ground=None, paint=None):
    """Stylised wood: long grain streaks along an axis, optional plank gaps (plank width in m), optional worn paint."""
    m, nt, p = _nodes(name)
    col2 = col2 or tuple(c * 0.6 for c in col)
    sc = {'X': (1.2, 14, 14), 'Y': (14, 1.2, 14), 'Z': (14, 14, 1.2)}[axis]
    vec, tc = _coords(nt, sc)
    g = _noise(nt, vec, 2.2, 4.0, 0.6, 0.8)
    c = _mixc(nt, _ramp(nt, g, [(0.3, 0.0), (0.7, 1.0)]), col, col2)
    h = g
    if paint is not None:
        v3, _ = _coords(nt)
        wear = _noise(nt, v3, 2.5, 4.0, 0.7)
        c = _mixc(nt, _ramp(nt, wear, [(0.38, 0.0), (0.5, 1.0)]), c, paint)
    if planks > 0:
        v2, tc2 = _coords(nt)
        sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc2.outputs['Object'], sep.inputs[0])
        a = {'X': 2, 'Y': 2, 'Z': 0}[axis]
        t = _math(nt, 'FRACT', _math(nt, 'DIVIDE', sep.outputs[a], planks))
        gap = _ramp(nt, _math(nt, 'ABSOLUTE', _math(nt, 'SUBTRACT', t, 0.5)), [(0.44, 0.0), (0.49, 1.0)])
        c = _mixc(nt, gap, c, tuple(x * 0.25 for x in col))
        h = _math(nt, 'SUBTRACT', h, _math(nt, 'MULTIPLY', gap, 1.5))
    _finish(nt, p, c, rough, h, bump, 0.012, bevel=bevel, ground=ground)
    return m


def m_brick(name, col, col2, mortar, bw=0.25, bh=0.07, gap=0.012, rough=0.88, bevel=0.03, bump=0.6, ground=None, wash=None):
    """Fired or mud brick courses on vertical faces (box-mapped on object X/Y against Z). wash = (colour, amount)."""
    m, nt, p = _nodes(name)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    sp = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], sp.inputs[0])
    sn = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(geo.outputs['True Normal'], sn.inputs[0])
    # horizontal coordinate: x on faces looking along y, y on faces looking along x
    ax = _math(nt, 'ABSOLUTE', sn.outputs[0])
    facing_x = _math(nt, 'GREATER_THAN', ax, 0.7)
    u = nt.nodes.new('ShaderNodeMix'); u.data_type = 'FLOAT'
    nt.links.new(facing_x, u.inputs[0]); nt.links.new(sp.outputs[0], u.inputs[2]); nt.links.new(sp.outputs[1], u.inputs[3])
    cmb = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(u.outputs[0], cmb.inputs[0]); nt.links.new(sp.outputs[2], cmb.inputs[1])
    br = nt.nodes.new('ShaderNodeTexBrick')
    br.inputs['Scale'].default_value = 1.0
    br.inputs['Mortar Size'].default_value = gap; br.inputs['Mortar Smooth'].default_value = 0.3
    br.inputs['Brick Width'].default_value = bw; br.inputs['Row Height'].default_value = bh
    br.inputs['Color1'].default_value = _rgb(col); br.inputs['Color2'].default_value = _rgb(col2)
    br.inputs['Mortar'].default_value = _rgb(mortar); br.inputs['Bias'].default_value = 0.0
    nt.links.new(cmb.outputs[0], br.inputs['Vector'])
    vec, _ = _coords(nt)
    big = _noise(nt, vec, 0.9, 3.0, 0.55, 0.4)
    c = _mixc(nt, _math(nt, 'MULTIPLY', big, 0.45), br.outputs['Color'], tuple(x * 0.62 for x in col), 'MIX')
    h = _math(nt, 'SUBTRACT', _math(nt, 'MULTIPLY', _noise(nt, vec, 22.0, 3.0), 0.25), br.outputs['Fac'])
    if wash is not None:
        wc, amt = wash
        wn = _noise(nt, vec, 0.7, 4.0, 0.65, 0.5)
        tcw = nt.nodes.new('ShaderNodeTexCoord'); spw = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tcw.outputs['Object'], spw.inputs[0])
        low = _ramp(nt, spw.outputs[2], [(0.0, 0.22), (0.9, 0.0)])          # the wash wears off near the ground
        wm = _ramp(nt, _math(nt, 'ADD', wn, low), [(0.2 + amt * 0.45, 1.0), (0.36 + amt * 0.45, 0.0)])
        c = _mixc(nt, wm, c, wc)
        h = _math(nt, 'ADD', _math(nt, 'MULTIPLY', h, _math(nt, 'SUBTRACT', 1.0, _math(nt, 'MULTIPLY', wm, 0.8))), _math(nt, 'MULTIPLY', wm, 0.4))
    _finish(nt, p, c, rough, h, bump, 0.02, bevel=bevel, ground=ground)
    return m


def m_flat(name, col, rough=0.85, metal=0.0, vary=0.12, scale=3.0, bevel=0.015, bump=0.15, ground=None, col2=None):
    """Plain painted / fired / metal surface with soft colour variation."""
    m, nt, p = _nodes(name)
    vec, _ = _coords(nt)
    n = _noise(nt, vec, scale, 3.0, 0.6, 0.3)
    c = _mixc(nt, _ramp(nt, n, [(0.3, 0.0), (0.7, 1.0)]), col, col2 or tuple(x * (1 - vary * 2) for x in col))
    _finish(nt, p, c, rough, n, bump, 0.01, metal=metal, bevel=bevel, ground=ground)
    return m


def m_image(name, img_path, uv="src", rough=0.85, bevel=0.01, bump=0.25, tint=None):
    """Painted pattern from a generated image, mapped through the 'src' UV layer (see uv_planar)."""
    m, nt, p = _nodes(name)
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = uv
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(img_path)
    nt.links.new(uvn.outputs[0], t.inputs[0])
    vec, _ = _coords(nt)
    n = _noise(nt, vec, 9.0, 3.0, 0.6)
    c = _mixc(nt, _math(nt, 'MULTIPLY', n, 0.14), t.outputs[0], (0.35, 0.26, 0.2), 'MULTIPLY')
    lum = nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(t.outputs[0], lum.inputs[0])
    h = _math(nt, 'ADD', _math(nt, 'MULTIPLY', lum.outputs[0], 0.6), _math(nt, 'MULTIPLY', n, 0.3))
    _finish(nt, p, c, rough, h, bump, 0.008, bevel=bevel)
    return m


def uv_planar(ob, axis='Y', rect=None, layer="src", rot90=False):
    """Project the 'src' UV layer along an axis so that the object's bounds (or rect=(u0,v0,u1,v1) in metres) fill 0..1."""
    me = ob.data
    uvl = me.uv_layers.get(layer) or me.uv_layers.new(name=layer)
    ia, ib = {'X': (1, 2), 'Y': (0, 2), 'Z': (0, 1)}[axis]
    cs = [v.co for v in me.vertices]
    if rect is None:
        rect = (min(c[ia] for c in cs), min(c[ib] for c in cs), max(c[ia] for c in cs), max(c[ib] for c in cs))
    u0, v0, u1, v1 = rect
    for l in me.loops:
        c = me.vertices[l.vertex_index].co
        u, v = (c[ia] - u0) / max(u1 - u0, 1e-6), (c[ib] - v0) / max(v1 - v0, 1e-6)
        uvl.data[l.index].uv = (v, u) if rot90 else (u, v)
    return ob


# ----------------------------------------------------------------------------------------------- UV + bake
def unwrap(ob, margin=0.012, angle=66.0):
    me = ob.data
    for l in list(me.uv_layers):
        if l.name == "bake":
            me.uv_layers.remove(l)
    uvl = me.uv_layers.new(name="bake")
    me.uv_layers.active = uvl
    uvl.active_render = True
    sel([ob])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    # more texels for materials that carry detail (painted doors, cloth): material["uv_scale"]
    uvd = me.uv_layers["bake"].data
    for p in me.polygons:
        k = me.materials[p.material_index].get("uv_scale", 1.0) if me.materials else 1.0
        if k != 1.0:
            for li in p.loop_indices:
                uvd[li].uv = uvd[li].uv * k
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    try:
        bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    except Exception as e:
        print("pack_islands:", e)
    bpy.ops.object.mode_set(mode='OBJECT')


def _img(name, size, color=(0, 0, 0, 1), data=True):
    im = bpy.data.images.new(name, size, size, alpha=True, float_buffer=False)
    im.colorspace_settings.name = 'Non-Color'   # we convert to sRGB ourselves
    im.generated_color = color
    return im


def _np(im):
    w, h = im.size
    a = np.empty(w * h * 4, dtype=np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1]       # top row first


def _bake_target(ob, im):
    made = []
    for s in ob.material_slots:
        nt = s.material.node_tree
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; n.name = "__bake"
        uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = "bake"; uvn.name = "__bakeuv"
        nt.links.new(uvn.outputs[0], n.inputs[0])
        for x in nt.nodes: x.select = False
        n.select = True; nt.nodes.active = n
        made.append((nt, n, uvn))
    return made


def _bake_clean(made):
    for nt, n, uvn in made:
        nt.nodes.remove(n); nt.nodes.remove(uvn)


def _emit_from(ob, which):
    """Rewire each material so the surface emits the Principled input `which` (or a custom socket made by fn)."""
    saved = []
    for s in ob.material_slots:
        nt = s.material.node_tree
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        p = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        em = nt.nodes.new('ShaderNodeEmission')
        extra = [em]
        if which == 'EDGE':
            bv = nt.nodes.new('ShaderNodeBevel'); bv.samples = 8; bv.inputs['Radius'].default_value = s.material.get("edge_r", 0.05)
            geo = nt.nodes.new('ShaderNodeNewGeometry')
            d = nt.nodes.new('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'
            nt.links.new(bv.outputs[0], d.inputs[0]); nt.links.new(geo.outputs['Normal'], d.inputs[1])
            e = _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', 1.0, d.outputs['Value']), 4.0, clamp=True)
            nt.links.new(e, em.inputs[0])
            extra += [bv, geo, d]
        else:
            inp = p.inputs[which]
            if inp.is_linked:
                nt.links.new(inp.links[0].from_socket, em.inputs[0])
            else:
                v = inp.default_value
                em.inputs[0].default_value = (v, v, v, 1) if isinstance(v, float) else tuple(v)
        nt.links.new(em.outputs[0], out.inputs[0])
        saved.append((nt, out, p, extra))
    return saved


def _emit_restore(saved):
    for nt, out, p, extra in saved:
        nt.links.new(p.outputs[0], out.inputs[0])
        for n in extra:
            nt.nodes.remove(n)


def _do_bake(ob, kind, size, samples, margin, others=()):
    sc = bpy.context.scene
    sc.cycles.samples = samples
    data = kind != 'ALBEDO'
    im = _img("bake_" + kind, size, (0.5, 0.5, 1, 1) if kind == 'NORMAL' else (0, 0, 0, 1), data)
    made = _bake_target(ob, im)
    saved = None
    btype = {'NORMAL': 'NORMAL', 'AO': 'AO'}.get(kind, 'EMIT')
    if btype == 'EMIT':
        saved = _emit_from(ob, {'ALBEDO': 'Base Color', 'ROUGH': 'Roughness', 'METAL': 'Metallic', 'EDGE': 'EDGE', 'ALPHA': 'Alpha'}[kind])
    for o in bpy.context.scene.objects:
        o.hide_render = not (o == ob or o in others)
    sel([ob])
    bpy.ops.object.bake(type=btype, margin=margin, use_clear=True, target='IMAGE_TEXTURES',
                        normal_space='TANGENT', uv_layer="bake")
    if saved: _emit_restore(saved)
    _bake_clean(made)
    a = _np(im).copy()
    bpy.data.images.remove(im)
    return a


def _srgb(lin):
    lin = np.clip(lin, 0, 1)
    return np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(lin, 1 / 2.4) - 0.055)


def _blur(a, r):
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), dtype=np.float32) / 255.0


def bake_all(ob, size=1024, ao_dist=1.0, ao_samples=32, ground=True, paint_ao=0.45, paint_edge=0.22, cutout=False, margin=None):
    """Bake the procedural materials of `ob` into painted albedo, normal and HDRP mask arrays (uint8)."""
    if FAST:
        size = max(256, size // 2); ao_samples = 12
    margin = margin if margin is not None else max(4, size // 128)
    bpy.context.scene.world.light_settings.distance = ao_dist
    gp = None
    if ground:
        lo, hi = size_of([ob])
        gp = box("__ground", (60, 60, 0.2), (0, 0, lo.z - 0.2 + 0.002))
        gm, nt, p = _nodes("__gm"); gp.data.materials.append(gm)
    alb = _do_bake(ob, 'ALBEDO', size, 4, margin)[..., :3]
    rough = _do_bake(ob, 'ROUGH', size, 2, margin)[..., 0]
    metal = _do_bake(ob, 'METAL', size, 1, margin)[..., 0]
    edge = _blur(_do_bake(ob, 'EDGE', size, 8 if FAST else 16, margin)[..., 0], 1.2)
    nrm = _do_bake(ob, 'NORMAL', size, 8 if FAST else 24, margin)[..., :3]
    ao = _do_bake(ob, 'AO', size, ao_samples, margin, others=[gp] if gp else [])[..., 0]
    alpha = _do_bake(ob, 'ALPHA', size, 4, 0)[..., 0] if cutout else None
    if gp: bpy.data.objects.remove(gp, do_unlink=True)
    ao = _blur(ao, max(1.0, size / 700.0))
    ao = np.clip((ao - 0.08) / 0.84, 0, 1) ** 0.9
    # painted look: warm occlusion shadow and sun-worn edges go into the colour, so it reads without any lighting
    shadow = np.array([0.42, 0.30, 0.30], dtype=np.float32)       # warm plum, never black
    k = (1.0 - ao)[..., None] * paint_ao
    col = alb * (1 - k) + alb * shadow * k
    e = (edge * np.clip(ao * 1.6 - 0.5, 0, 1))[..., None] * paint_edge
    col = col + (1.0 - col) * e * np.array([1.0, 0.93, 0.8], dtype=np.float32)
    col8 = (np.clip(_srgb(np.clip(col, 0, 0.9)), 0, 1) * 255 + 0.5).astype(np.uint8)
    nrm8 = (np.clip(nrm, 0, 1) * 255 + 0.5).astype(np.uint8)
    mask = np.stack([metal, np.clip(ao * 0.75 + 0.25, 0, 1), np.full_like(ao, 0.5), 1.0 - rough], -1)
    mask8 = (np.clip(mask, 0, 1) * 255 + 0.5).astype(np.uint8)
    a8 = None
    if alpha is not None:
        a8 = (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)
    return col8, nrm8, mask8, a8


# ----------------------------------------------------------------------------------------------- Unity files
def guid(key):
    return hashlib.md5(("mazraa-blender:" + key).encode()).hexdigest()


def _w(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", newline="\n") as f:
        f.write(text)


def folder_meta(d):
    """Folder .meta files from OUT down to d."""
    d = os.path.abspath(d)
    while len(d) >= len(OUT):
        rel = os.path.relpath(d, ROOT).replace(os.sep, "/")
        mp = d + ".meta"
        if not os.path.exists(mp):
            _w(mp, "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(rel))
        d = os.path.dirname(d)


def tex_meta(path, srgb, normal, maxsize, alpha=False, wrap=1):
    rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
    t = open(os.path.join(TPL, "tex.meta.tpl")).read()
    g = guid(rel)
    t = t.replace("0bbaf67ce6e0433fa5a09a3e2057f028", g)
    t = t.replace("sRGBTexture: 0", "sRGBTexture: %d" % (1 if srgb else 0))
    t = t.replace("textureType: 1", "textureType: %d" % (1 if normal else 0))
    t = t.replace("maxTextureSize: 1024", "maxTextureSize: %d" % maxsize)
    t = t.replace("wrapU: 0", "wrapU: %d" % wrap).replace("wrapV: 0", "wrapV: %d" % wrap)
    if alpha:
        t = t.replace("mipMapsPreserveCoverage: 0", "mipMapsPreserveCoverage: 1").replace("alphaIsTransparency: 0", "alphaIsTransparency: 1")
    i = t.index("    buildTarget: Standalone"); i = t.index("  spriteSheet:", i)       # phone: 4K -> 1024, 2K and 1K -> 512
    t = t[:i] + "  - serializedVersion: 4\n    buildTarget: Android\n    maxTextureSize: %d\n    resizeAlgorithm: 0\n    textureFormat: -1\n    textureCompression: 1\n    compressionQuality: 50\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: 1\n    ignorePlatformSupport: 0\n    androidETC2FallbackOverride: 0\n    forceMaximumCompressionQuality_BC6H_BC7: 0\n" % (1024 if maxsize > 2048 else min(maxsize, 512)) + t[i:]
    _w(path + ".meta", t)
    return g


def mat_file(path, name, g_alb, g_nrm, g_mask, cutout=False, smooth_max=1.0):
    rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
    t = open(os.path.join(TPL, "cutout.mat.tpl" if cutout else "lit.mat.tpl")).read()
    old = {"lit": ("oil_drum", "e27a9e4b35124b809e7897cfc4e7f9c3", "8e926f09d68647aeace59a19438de64e", "0bbaf67ce6e0433fa5a09a3e2057f028"),
           "cut": ("shrub", "18bfb50e3a794cf18b2b36c9e3017b60", "11102e62b0a44b6eb8659c3ae7adae04", "48e45a4b050b41aa8f72da48936e0364")}["cut" if cutout else "lit"]
    t = t.replace("m_Name: " + old[0], "m_Name: " + name).replace(old[1], g_alb).replace(old[2], g_mask).replace(old[3], g_nrm)
    t = t.replace("_SmoothnessRemapMax: 1", "_SmoothnessRemapMax: %g" % smooth_max)
    _w(path, t)
    g = guid(rel)
    _w(path + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % g)
    return g


def fbx_meta(path, mats, lod_pct=(0.15, 0.05, 0.008), readable=False):
    """mats: {material name in the FBX: guid of the .mat}. lod_pct: screen heights where LOD1, LOD2 and culling start."""
    rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
    t = open(os.path.join(TPL, "fbx.meta.tpl")).read()
    a = t.index("  externalObjects:"); b = t.index("  materials:")
    ext = "  externalObjects:\n" + "".join(
        "  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: %s\n    second: {fileID: 2100000, guid: %s, type: 2}\n" % (n, g) for n, g in mats.items())
    t = t[:a] + ext + t[b:]
    t = t.replace("cba09cac3a024a94b7480471986175cd", guid(rel))
    if readable: t = t.replace("    isReadable: 0\n", "    isReadable: 1\n", 1)      # merged at run time (far tree cards)
    if lod_pct:
        t = t.replace("    lODScreenPercentages: []\n", "    lODScreenPercentages:\n" + "".join("    - %g\n" % v for v in lod_pct))
    _w(path + ".meta", t)


def save_textures(folder, name, col8, nrm8, mask8, a8=None, size=None, wrap=1):
    """Write <name>_d (jpg, or png with alpha), _n.png, _m.png + metas. Returns guids."""
    os.makedirs(folder, exist_ok=True)
    folder_meta(folder)
    s = col8.shape[0]
    if a8 is not None:
        pa = os.path.join(folder, name + "_d.png")
        Image.fromarray(np.dstack([col8, a8])).save(pa)
    else:
        pa = os.path.join(folder, name + "_d.jpg")
        Image.fromarray(col8).save(pa, quality=90, subsampling=0)
    if s > 1024:
        pn = os.path.join(folder, name + "_n.jpg"); Image.fromarray(nrm8).save(pn, quality=93, subsampling=0)
        mk = Image.fromarray(mask8).resize((s // 2, s // 2), Image.LANCZOS)
    else:
        pn = os.path.join(folder, name + "_n.png"); Image.fromarray(nrm8).save(pn, optimize=False)
        mk = Image.fromarray(mask8)
    pm = os.path.join(folder, name + "_m.png"); mk.save(pm)
    return (tex_meta(pa, True, False, s, alpha=a8 is not None, wrap=wrap), tex_meta(pn, False, True, s, wrap=wrap), tex_meta(pm, False, False, mk.size[0], wrap=wrap)), (pa, pn, pm)


# ----------------------------------------------------------------------------------------------- final material, LODs, export
def final_material(name, paths, cutout=False):
    pa, pn, pm = paths
    m, nt, p = _nodes(name)
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = "UVMap"
    ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = bpy.data.images.load(pa, check_existing=False)
    tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = bpy.data.images.load(pn, check_existing=False); tn.image.colorspace_settings.name = 'Non-Color'
    tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = bpy.data.images.load(pm, check_existing=False); tm.image.colorspace_settings.name = 'Non-Color'
    nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = "UVMap"
    for t in (ta, tn, tm): nt.links.new(uvn.outputs[0], t.inputs[0])
    nt.links.new(ta.outputs[0], p.inputs['Base Color'])
    nt.links.new(tn.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], p.inputs['Normal'])
    sp = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tm.outputs[0], sp.inputs[0])
    nt.links.new(sp.outputs[0], p.inputs['Metallic'])
    nt.links.new(_math(nt, 'SUBTRACT', 1.0, tm.outputs[1]), p.inputs['Roughness'])
    if cutout:
        nt.links.new(_math(nt, 'GREATER_THAN', ta.outputs[1], 0.45), p.inputs['Alpha'])
    return m


def to_final(ob, mat):
    """Keep only the bake UVs (renamed UVMap) and one material."""
    me = ob.data
    for l in [l for l in me.uv_layers if l.name != "bake"]:
        me.uv_layers.remove(l)
    me.uv_layers[0].name = "UVMap"
    me.materials.clear(); me.materials.append(mat)
    for p in me.polygons: p.material_index = 0


def lod(ob, ratio, name, planar=None, weld=0.0):
    d = dup(ob, name)
    sel([d])
    if weld > 0:
        m = d.modifiers.new("w", 'WELD'); m.merge_threshold = weld
        bpy.ops.object.modifier_apply(modifier=m.name)
    if planar:
        m = d.modifiers.new("p", 'DECIMATE'); m.decimate_type = 'DISSOLVE'; m.angle_limit = math.radians(planar); m.delimit = {'UV'}
        bpy.ops.object.modifier_apply(modifier=m.name)
    if ratio < 1.0:
        m = d.modifiers.new("d", 'DECIMATE'); m.ratio = ratio; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
    return d


def export_fbx(objs, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    folder_meta(os.path.dirname(path))
    for o in bpy.context.scene.objects: o.hide_render = False
    sel(objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='OFF', use_tspace=False,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False,
                             axis_forward='-Z', axis_up='Y', colors_type='SRGB')


# ----------------------------------------------------------------------------------------------- preview
def person(loc=(0, 0, 0)):
    """1.8 m reference figure."""
    m, nt, p = _nodes("__person"); p.inputs['Base Color'].default_value = (0.9, 0.35, 0.1, 1); p.inputs['Roughness'].default_value = 0.8
    x, y, z = loc
    parts = [cyl("p1", 0.2, 0.85, (x, y, z), m, 10, 0.17), cyl("p2", 0.24, 0.65, (x, y, z + 0.85), m, 10, 0.2),
             lathe("p3", [(0.01, 1.52), (0.12, 1.56), (0.14, 1.66), (0.12, 1.76), (0.01, 1.8)], (x, y, z), m, 10)]
    return join(parts, "__person")


def _look_at(cam, target):
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()


def render_views(objs, path, views=((35, 18, 1.0), (215, 18, 1.0)), res=(640, 480), samples=24, person_at=None, ground_col=(0.62, 0.45, 0.30), far=None, sun=(50, 35)):
    """Render objs (others hidden) from (azimuth deg, elevation deg, distance factor) and return the image paths."""
    sc = bpy.context.scene
    for o in sc.objects: o.hide_render = o not in objs
    lo, hi = size_of(objs)
    extra = []
    if person_at is None:
        person_at = (hi.x + 0.55, (lo.y + hi.y) / 2, lo.z)
    if person_at:
        extra.append(person(person_at))
        if (hi - lo).length < 6:
            l2, h2 = size_of([extra[0]]); lo2 = Vector(map(min, lo, l2)); hi2 = Vector(map(max, hi, h2))
        else:
            lo2, hi2 = lo, hi
    else:
        lo2, hi2 = lo, hi
    c = (lo2 + hi2) / 2; rad = max((hi2 - lo2).length / 2, 0.6)
    gm, nt, p = _nodes("__g"); p.inputs['Base Color'].default_value = _rgb(ground_col); p.inputs['Roughness'].default_value = 1.0
    g = box("__gp", (400, 400, 0.1), (0, 0, lo.z - 0.1), gm); extra.append(g)
    w = sc.world; w.use_nodes = True
    bg = w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground')
    wo = next((n for n in w.node_tree.nodes if n.type == 'OUTPUT_WORLD'), None) or w.node_tree.nodes.new('ShaderNodeOutputWorld')
    w.node_tree.links.new(bg.outputs[0], wo.inputs[0])
    bg.inputs[0].default_value = (0.42, 0.58, 0.9, 1); bg.inputs[1].default_value = 0.55
    sl = bpy.data.lights.new("__sun", 'SUN'); sl.energy = 2.6; sl.color = (1.0, 0.93, 0.82); sl.angle = math.radians(2)
    so = _link(bpy.data.objects.new("__sun", sl)); so.rotation_euler = (math.radians(90 - sun[1]), 0, math.radians(sun[0])); extra.append(so)
    cd = bpy.data.cameras.new("__cam"); cd.lens = 50
    cam = _link(bpy.data.objects.new("__cam", cd)); extra.append(cam)
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.cycles.samples = 8 if FAST else samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.cycles.transparent_max_bounces = 64
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'JPEG'
    outs = []
    fov = 2 * math.atan(18 / 50)       # vertical-ish
    views = list(views)
    if far: views.append((35, 8, -far))
    for i, (az, el, k) in enumerate(views):
        dist = -k if k < 0 else rad / math.sin(fov / 2) * 1.02 * k
        a, e = math.radians(az), math.radians(el)
        cam.location = c + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
        _look_at(cam, c)
        sc.render.filepath = "%s_%d.jpg" % (path, i)
        bpy.ops.render.render(write_still=True)
        outs.append(sc.render.filepath)
    for o in extra:
        bpy.data.objects.remove(o, do_unlink=True)
    sc.cycles.use_denoising = False
    return outs


def sheet(paths, out, cols=3, label=None):
    ims = [Image.open(p) for p in paths]
    w, h = ims[0].size
    rows = (len(ims) + cols - 1) // cols
    S = Image.new("RGB", (cols * w, rows * h + (26 if label else 0)), (24, 22, 20))
    for i, im in enumerate(ims):
        S.paste(im, ((i % cols) * w, (i // cols) * h + (26 if label else 0)))
    if label:
        ImageDraw.Draw(S).text((8, 6), label, fill=(240, 220, 180))
    os.makedirs(os.path.dirname(out), exist_ok=True)
    S.save(out, quality=88)
    for p in paths:
        os.remove(p)
    return out


def register(name, **info):
    d = json.load(open(REG)) if os.path.exists(REG) else {}
    d[name] = info
    json.dump(d, open(REG, "w"), indent=1, sort_keys=True)


def finish(ob, name, group, size=1024, use="", place="", lods=(0.5, 0.22), ao_dist=1.0, views=None, far=30.0, planar=None,
           lod_pct=(0.15, 0.05, 0.008), paint_ao=0.45, paint_edge=0.22, extra_lod0=None, person_at=None, sun=(50, 35), ground_col=(0.62, 0.45, 0.30)):
    """Bake, write textures + Unity files, make LODs, export FBX, render the sheet, register. Returns LOD0."""
    folder = os.path.join(OUT, group)
    apply(ob)
    t0 = tris(ob)
    unwrap(ob)
    col8, nrm8, mask8, _ = bake_all(ob, size, ao_dist=ao_dist, paint_ao=paint_ao, paint_edge=paint_edge)
    guids, paths = save_textures(os.path.join(folder, "Textures"), name, col8, nrm8, mask8)
    gm = mat_file(os.path.join(folder, "Materials", name + ".mat"), name, guids[0], guids[1], guids[2], smooth_max=0.6)
    folder_meta(os.path.join(folder, "Materials"))
    fm = final_material(name, paths)
    to_final(ob, fm)
    ob.name = name + "_LOD0"; ob.data.name = ob.name
    objs = [ob]
    if lods == 'detail':
        objs.append(lod_detail(ob, name + "_LOD1", 2))
        objs.append(lod_detail(ob, name + "_LOD2", 1, planar=planar or 4.0))
    else:
        for i, r in enumerate(lods):
            objs.append(lod(ob, r, "%s_LOD%d" % (name, i + 1), planar=planar))
    fbx = os.path.join(folder, name + ".fbx")
    export_fbx(objs, fbx)
    fbx_meta(fbx, {name: gm}, lod_pct=lod_pct if len(objs) == 3 else None)
    lo, hi = size_of([ob])
    dims = hi - lo
    # sheet: LOD0 two sides + far view, then LOD1, LOD2
    shots = render_views([ob], os.path.join(SHEETS, name), views or ((35, 16, 1.0), (215, 16, 1.0)), far=far, person_at=person_at, sun=sun, ground_col=ground_col)
    for o in objs[-1:] if len(objs) > 1 else []:
        shots += render_views([o], os.path.join(SHEETS, o.name), ((35, 16, 1.0),), person_at=person_at, sun=sun, ground_col=ground_col)
    tl = [tris(o) for o in objs]
    sh = sheet(shots, os.path.join(SHEETS, name + ".jpg"), cols=3,
               label="%s  %.1f x %.1f x %.1f m (w d h)  tris LOD0/1/2 %s  tex %d" % (name, dims.x, dims.y, dims.z, "/".join(map(str, tl)), size))
    kb = sum(os.path.getsize(p) for p in list(paths) + [fbx]) // 1024
    register(name, path="%s/%s/%s" % (RES, group, name), size=[round(dims.x, 2), round(dims.y, 2), round(dims.z, 2)], tris=tl, tex=size,
             use=use, place=place, kb=kb, sheet=os.path.relpath(sh, ROOT))
    print("DONE %s tris %s size %.2f %.2f %.2f  %d KB  sheet %s" % (name, tl, dims.x, dims.y, dims.z, kb, sh))
    return ob


def m_dots(name, col, col2, hole, n_around=14, row_h=0.6, r=0.16, z0=0.0, z1=99.0, rough=0.92, bevel=0.03, ground=None, bump=0.4):
    """Plaster on a round tower with rows of dark nest holes (cylindrical cells around the object's Z axis)."""
    m, nt, p = _nodes(name)
    vec, tc = _coords(nt)
    sp = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], sp.inputs[0])
    ang = _math(nt, 'ARCTAN2', sp.outputs[1], sp.outputs[0])
    row = _math(nt, 'DIVIDE', _math(nt, 'SUBTRACT', sp.outputs[2], z0), row_h)
    rowi = _math(nt, 'FLOOR', row)
    u = _math(nt, 'ADD', _math(nt, 'MULTIPLY', ang, n_around / (2 * math.pi)), _math(nt, 'MULTIPLY', rowi, 0.5))
    fu = _math(nt, 'SUBTRACT', _math(nt, 'FRACT', u), 0.5)
    fv = _math(nt, 'SUBTRACT', _math(nt, 'FRACT', row), 0.5)
    d = _math(nt, 'SQRT', _math(nt, 'ADD', _math(nt, 'MULTIPLY', fu, fu), _math(nt, 'MULTIPLY', _math(nt, 'MULTIPLY', fv, fv), 1.0)))
    inside = _math(nt, 'MULTIPLY', _math(nt, 'LESS_THAN', d, r), _math(nt, 'MULTIPLY', _math(nt, 'GREATER_THAN', sp.outputs[2], z0), _math(nt, 'LESS_THAN', sp.outputs[2], z1)))
    rim = _math(nt, 'MULTIPLY', _math(nt, 'LESS_THAN', d, r * 1.5), _math(nt, 'MULTIPLY', _math(nt, 'GREATER_THAN', sp.outputs[2], z0), _math(nt, 'LESS_THAN', sp.outputs[2], z1)))
    big = _noise(nt, vec, 0.7, 3.0, 0.5, 0.5)
    c = _mixc(nt, _ramp(nt, big, [(0.3, 0.0), (0.7, 1.0)]), col, col2)
    c = _mixc(nt, _math(nt, 'MULTIPLY', rim, 0.5), c, tuple(x * 0.7 for x in col2))
    c = _mixc(nt, inside, c, hole)
    h = _math(nt, 'SUBTRACT', _math(nt, 'ADD', _math(nt, 'MULTIPLY', big, 0.5), _math(nt, 'MULTIPLY', rim, 0.5)), _math(nt, 'MULTIPLY', inside, 2.0))
    _finish(nt, p, c, rough, h, bump, 0.04, bevel=bevel, ground=ground)
    return m


# ----------------------------------------------------------------------------------------------- kits: one bake, many models
def piece(ob, pid):
    """Mark every face of ob as belonging to kit piece pid (>= 1)."""
    a = ob.data.attributes.get("piece") or ob.data.attributes.new("piece", 'INT', 'FACE')
    a.data.foreach_set("value", [pid] * len(ob.data.polygons))
    return ob


def _only_piece(ob, pid, name, origin, keep_origin=False):
    d = dup(ob, name)
    bm = bmesh.new(); bm.from_mesh(d.data)
    lay = bm.faces.layers.int.get("piece")
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] != pid], context='FACES')
    bmesh.ops.translate(bm, verts=bm.verts, vec=-Vector(origin))
    bm.to_mesh(d.data); bm.free()
    d.location = Vector(origin) if keep_origin else Vector((0, 0, 0))
    return d


def finish_kit(ob, atlas, group, pieces, size=2048, ao_dist=1.2, single=None, views=((25, 16, 1.0), (205, 20, 1.0)), ground_col=(0.62, 0.45, 0.30), far=None, closeups=True):
    """One atlas for several models. pieces: [dict(id, name, origin, use, place, lods=True)].
    single = FBX name: all pieces go into one FBX (piece 1 gets the LODs, the others are children with their own pivots)."""
    folder = os.path.join(OUT, group)
    apply(ob); unwrap(ob)
    col8, nrm8, mask8, _ = bake_all(ob, size, ao_dist=ao_dist)
    guids, paths = save_textures(os.path.join(folder, "Textures"), atlas, col8, nrm8, mask8)
    gm = mat_file(os.path.join(folder, "Materials", atlas + ".mat"), atlas, guids[0], guids[1], guids[2], smooth_max=0.6)
    folder_meta(os.path.join(folder, "Materials"))
    to_final(ob, final_material(atlas, paths))
    shots = render_views([ob], os.path.join(SHEETS, atlas), views, ground_col=ground_col, far=far)
    sh = sheet(shots, os.path.join(SHEETS, atlas + ".jpg"), cols=len(shots), label="%s kit  tex %d" % (atlas, size))
    tex_kb = sum(os.path.getsize(p) for p in paths) // 1024
    allobjs = []; close = []
    for i, pc in enumerate(pieces):
        nm = pc['name']
        base = _only_piece(ob, pc['id'], nm, pc.get('origin', (0, 0, 0)), keep_origin=bool(single))
        if pc.get('lods', True):
            base.name = nm + "_LOD0"
            objs = [base, lod_detail(base, nm + "_LOD1", 2), lod_detail(base, nm + "_LOD2", 1, planar=4.0)]
            for q, ratio in ((objs[1], 0.45), (objs[2], 0.16)):         # round things: thin them out as well
                if tris(q) > 700: sel([q]); m = q.modifiers.new("t", 'DECIMATE'); m.ratio = ratio; bpy.ops.object.modifier_apply(modifier="t")
        else:
            objs = [base]
        lo, hi = size_of([base]); dims = hi - lo
        tl = [tris(o) for o in objs]
        if closeups and not single:
            close += render_views([base], os.path.join(SHEETS, atlas + "_" + nm), ((28, 20, 1.0),), res=(384, 288), samples=14, ground_col=ground_col)
        if single:
            allobjs += objs
        else:
            fbx = os.path.join(folder, nm + ".fbx")
            export_fbx(objs, fbx); fbx_meta(fbx, {atlas: gm}, lod_pct=(0.15, 0.05, 0.008) if len(objs) == 3 else None)
        register(nm if not single else single + "/" + nm, path="%s/%s/%s" % (RES, group, single or nm), size=[round(dims.x, 2), round(dims.y, 2), round(dims.z, 2)], tris=tl, tex=size,
                 use=pc.get('use', ''), place=pc.get('place', ''), kb=(tex_kb if i == 0 else 0), sheet=os.path.relpath(sh, ROOT))
        print("PIECE", nm, tl, [round(v, 2) for v in dims])
    if close:
        sheet(close, os.path.join(SHEETS, atlas + "_pieces.jpg"), cols=5, label=atlas + " pieces, each beside a 1.8 m person")
    if single:
        fbx = os.path.join(folder, single + ".fbx")
        export_fbx(allobjs, fbx); fbx_meta(fbx, {atlas: gm}, lod_pct=(0.2, 0.06, 0.008))
    print("DONE kit", atlas, sh)


# ----------------------------------------------------------------------------------------------- leaf cards
def card_textures(folder, name, rgba, fill=(70, 110, 50), smooth=56):
    """Write <name>_d.png (alpha), _n.png (from the painted brightness), _m.png for an alpha-cut leaf atlas. Returns guids, paths."""
    a = np.asarray(rgba).copy()
    m = a[..., 3] < 8
    a[m, 0], a[m, 1], a[m, 2] = fill                         # no pale halo in the mips
    os.makedirs(folder, exist_ok=True); folder_meta(folder)
    s = a.shape[0]
    pa = os.path.join(folder, name + "_d.png"); Image.fromarray(a).save(pa)
    alpha = a[..., 3].astype(np.float32) / 255
    lum = a[..., :3].mean(-1).astype(np.float32) / 255
    hgt = np.asarray(Image.fromarray((lum * alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), dtype=np.float32) / 255
    gy, gx = np.gradient(hgt)
    nx, ny = -gx * 6, gy * 6
    nz = np.ones_like(nx); ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], -1)
    pn = os.path.join(folder, name + "_n.png"); Image.fromarray((nrm * 255).astype(np.uint8)).save(pn)
    mask = np.zeros((s, s, 4), np.uint8); mask[..., 1] = (np.clip(0.55 + lum * 0.9, 0, 1) * 255).astype(np.uint8); mask[..., 2] = 128; mask[..., 3] = smooth
    pm = os.path.join(folder, name + "_m.png"); Image.fromarray(mask).save(pm)
    return (tex_meta(pa, True, False, s, alpha=True), tex_meta(pn, False, True, s), tex_meta(pm, False, False, s)), (pa, pn, pm)


def rock(name, r, seed, mat, squash=0.7, loc=(0, 0, 0), rough=0.28, sub=2, stretch=(1, 1)):
    """Faceted boulder sitting on the ground."""
    import random as _r
    rnd = _r.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    for v in bm.verts:
        k = 1.0 + rnd.uniform(-rough, rough)
        v.co = Vector((v.co.x * k * stretch[0], v.co.y * k * stretch[1], v.co.z * k * squash))
        if v.co.z < -r * squash * 0.45: v.co.z = -r * squash * 0.45
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, r * squash * 0.45))
    _place(bm, loc)
    return _obj(name, bm, mat, sharp=24.0)
