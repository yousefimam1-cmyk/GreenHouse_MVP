"""Finish a machine: LODs, shared-atlas UVs, FBX + JSON manifest, review renders."""
import bpy, bmesh, math, json, os, uuid, addon_utils
from mathutils import Vector, Matrix
from mkit import KINDS, KIND_IDS, V, person
import matlas
REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../..')); OUT = REPO + '/Assets/Resources/Models/Machines'; DOCS = REPO + '/docs/machines'
CELL = matlas.CELL; LOW = {'clay', 'teal', 'cream', 'frame'}; U = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); addon_utils.enable('cycles'); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'; s.render.threads_mode = 'FIXED'; s.render.threads = 2; s.unit_settings.system = 'METRIC'

def sharp(bm):
    bm.normal_update()
    for e in bm.edges:
        l = e.link_faces; e.smooth = not (len(l) != 2 or l[0].normal.angle(l[1].normal, 0) > math.radians(38))

def uv(bm, ground):
    """box projection into the atlas cells; faces are cut at cell borders so nothing is stretched. ground = z of the ground"""
    kl = bm.faces.layers.int.get('kind'); uvl = bm.loops.layers.uv.new('UVMap'); atlas_ = lambda f: KINDS[KIND_IDS[f[kl]]]['mat'] == 'MAtlas' and KIND_IDS[f[kl]] not in matlas.PAL
    if not bm.verts: return
    for ax in range(3):
        o = ground if ax == 2 else 0.0; lo = min(v.co[ax] for v in bm.verts); hi = max(v.co[ax] for v in bm.verts)
        for i in range(math.floor((lo - o) / CELL) + 1, math.ceil((hi - o) / CELL)):
            p = o + i * CELL; fs = [f for f in bm.faces if atlas_(f) and min(v.co[ax] for v in f.verts) < p - 1e-3 and max(v.co[ax] for v in f.verts) > p + 1e-3]
            if not fs: continue
            n = Vector((0, 0, 0)); n[ax] = 1; c = Vector((0, 0, 0)); c[ax] = p
            bmesh.ops.bisect_plane(bm, geom=list({v for f in fs for v in f.verts}) + list({e for f in fs for e in f.edges}) + fs, plane_co=c, plane_no=n, dist=1e-5)
    bm.normal_update()
    for f in bm.faces:
        k = KIND_IDS[f[kl]]
        if KINDS[k]['mat'] != 'MAtlas':
            for l in f.loops: l[uvl].uv = (l.vert.co.x, l.vert.co.y)
            continue
        n = f.normal; a = max(range(3), key=lambda i: abs(n[i])); c = f.calc_center_median(); h = c.z - ground
        def uvw(co): return (co.y, co.z - ground) if a == 0 else ((co.x, co.z - ground) if a == 1 else (co.x, co.y))
        pts = [uvw(l.vert.co) for l in f.loops]
        if k in matlas.PAL:
            cx, cy = matlas.PAL[k]; m = 1 / 16; bx, by = .75 + cx * m, .75 + cy * m; us = [p[0] for p in pts]; vs = [p[1] for p in pts]; pad = .003
            if k in ('badge', 'hazard'):
                w = max(us) - min(us) or 1; hh = max(vs) - min(vs) or 1
                if k == 'hazard' : w = max(w, hh); hh = w
                sgn = -1 if (a == 0 and n[0] > 0) or (a == 1 and n[1] < 0 and False) else 1
                q = [((u - min(us)) / w, (v - min(vs)) / hh) for u, v in pts]
            else:
                w = max(max(us) - min(us), max(vs) - min(vs), .42); q = [((u - min(us)) / w, (v - min(vs)) / w) for u, v in pts]
            for l, (u, v) in zip(f.loops, q): l[uvl].uv = (bx + pad + u * (m - 2 * pad), by + pad + v * (m - 2 * pad))
            continue
        name = k; cu, cv = uvw(c); fu = math.floor(cu / CELL) * CELL; fv = math.floor(cv / CELL) * CELL
        if k in LOW and h < CELL and (a != 2 or h < .75): name = k + '_low'
        gx, gy = matlas.CELLS[name]; pad = .0015
        for l, (u, v) in zip(f.loops, pts):
            uu = (u - fu) / CELL; vv = (v - fv) / CELL
            if name.endswith('_low') and a == 2: vv = max(.04, min(.9, h / CELL)) + .22 * (vv - .5) * (1 if h > .25 else .3)
            uu = min(max(uu, 0), 1); vv = min(max(vv, 0), 1); l[uvl].uv = (gx * .25 + pad + uu * (.25 - 2 * pad), gy * .25 + pad + vv * (.25 - 2 * pad))

def tris(bm): return sum(len(f.verts) - 2 for f in bm.faces)
def level(src, d, target=None):
    bm = src.copy(); dl = bm.faces.layers.int.get('det'); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[dl] > d], context='FACES')
    if target and tris(bm) > target:
        bmesh.ops.triangulate(bm, faces=bm.faces[:]); me = bpy.data.meshes.new('t'); bm.to_mesh(me); o = bpy.data.objects.new('t', me); bpy.context.scene.collection.objects.link(o)
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / max(1, len(bm.faces)); m2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bm.free(); bm = bmesh.new(); bm.from_mesh(m2); bpy.data.objects.remove(o)
    return bm

def umat(n):
    m = bpy.data.materials.get(n)
    if m: return m
    m = bpy.data.materials.new(n); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    if n == 'MAtlas':
        def tex(f, lin):
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{OUT}/Shared/Machines_{f}.png', check_existing=True)
            if lin: t.image.colorspace_settings.name = 'Non-Color'; t.image.alpha_mode = 'CHANNEL_PACKED'
            return t
        a, k, nn = tex('Albedo', 0), tex('Mask', 1), tex('Normal', 1); sp = nt.nodes.new('ShaderNodeSeparateColor'); inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs[0].default_value = .8
        L = nt.links.new; L(a.outputs[0], b.inputs['Base Color']); L(k.outputs[0], sp.inputs[0]); L(sp.outputs[0], b.inputs['Metallic']); L(k.outputs['Alpha'], inv.inputs[1]); L(inv.outputs[0], b.inputs['Roughness']); L(nn.outputs[0], nm.inputs['Color']); L(nm.outputs[0], b.inputs['Normal'])
    elif n == 'VGlass':
        out = nt.nodes.get('Material Output'); nt.nodes.remove(b); t = nt.nodes.new('ShaderNodeBsdfTransparent'); t.inputs[0].default_value = (.55, .66, .64, 1); g = nt.nodes.new('ShaderNodeBsdfGlossy'); g.inputs['Roughness'].default_value = .03; x = nt.nodes.new('ShaderNodeMixShader'); x.inputs[0].default_value = .16
        nt.links.new(t.outputs[0], x.inputs[1]); nt.links.new(g.outputs[0], x.inputs[2]); nt.links.new(x.outputs[0], out.inputs['Surface'])
    else:
        c = dict(VLampHead=(.85, .85, .8), VLampTail=(.5, .03, .02), VLampAmber=(.8, .35, .03)).get(n, (.5, .5, .5)); b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = .12
    return m

def add(bm, name, piv, parent, ground):
    uv(bm, ground); sharp(bm); kl = bm.faces.layers.int.get('kind'); mats = []
    for v in bm.verts: v.co -= piv
    for f in bm.faces:
        mn = KINDS[KIND_IDS[f[kl]]]['mat']
        if mn not in mats: mats.append(mn)
        f.material_index = mats.index(mn); f.smooth = True
    n = tris(bm); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); [me.materials.append(umat(m)) for m in mats]; o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = parent; return o, n

def meta(path, linear=False, normal=False, size=2048):
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'mazraa-machines/' + os.path.relpath(path, OUT)).hex; x = ''
    if path.endswith('.png'): x = 'TextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    sRGBTexture: %d\n    enableMipMap: 1\n  textureType: %d\n  maxTextureSize: %d\n' % (0 if linear else 1, 1 if normal else 0, size)
    with open(path + '.meta', 'w') as fh: fh.write(f'fileFormatVersion: 2\nguid: {g}\n{x}')

def atlas():
    matlas.build(OUT + '/Shared')
    for k in ('Albedo', 'Mask', 'Tint', 'Normal'):
        for s in ('', '_2K'): meta(f'{OUT}/Shared/Machines_{k}{s}.png', k != 'Albedo', k == 'Normal', 2048 if s else 1024)

def U3(v): return [round(-v[0], 3), round(v[2], 3), round(v[1], 3)]
def pose_mat(p):
    """p = (axis 'x' left / 'f' forward / 'z' up, degrees, optional (x,f,z) shift). Returns Blender rotation, shift"""
    ax = {'x': Vector((1, 0, 0)), 'f': Vector((0, -1, 0)), 'z': Vector((0, 0, 1))}[p[0]]; return Matrix.Rotation(math.radians(p[1]), 3, ax), V(*(p[2] if len(p) > 2 else (0, 0, 0)))
def pose_json(p):
    R, d = pose_mat(p); q = (U @ R @ U.transposed()).to_quaternion(); a, w = q.to_axis_angle(); return dict(axis=[round(c, 3) + 0. for c in a], degrees=round(math.degrees(w), 2), offset=[round(c, 3) + 0. for c in U @ d])

def finish(kit, ground=0.0, lod1=6000, lod2=1500):
    outdir = f'{OUT}/{kit.id}'; os.makedirs(outdir, exist_ok=True); os.makedirs(DOCS, exist_ok=True)
    if not os.path.exists(OUT + '/Shared/Machines_Albedo.png'): atlas()
    org = tuple(getattr(kit, 'origin', (0, 0, 0))); OV = V(*org); rel = lambda p: tuple(a - b for a, b in zip(p, org))
    parts = {n: p for n, p in kit.parts.items() if p.bm.faces}; root = bpy.data.objects.new(kit.id, None); bpy.context.scene.collection.objects.link(root)
    obs, total = {}, [0, 0, 0]; lods = []
    for p in parts.values(): bmesh.ops.remove_doubles(p.bm, verts=p.bm.verts, dist=2e-5)
    cnt = {n: (tris(level(p.bm, 1)), tris(level(p.bm, 0))) for n, p in parts.items()}; s1, s2 = (max(1, sum(c[i] for c in cnt.values())) for i in (0, 1))
    for n, p in parts.items():
        o, t = add(p.bm.copy(), n, p.pivot, root, ground); obs[n] = o; total[0] += t; o.location = p.pivot - OV
        for i, (d, T, s) in enumerate(((1, lod1, s1), (0, lod2, s2)), 1):
            tg = int(cnt[n][i - 1] * min(1, T / s))
            if tg < 8: continue
            b = level(p.bm, d, tg if T < s else None)
            if not b.faces: continue
            l, t = add(b, f'{n}_L{i}', p.pivot, o, ground); total[i] += t; lods.append(l)
    for n, o in obs.items():
        pn = kit.parents.get(n)
        if pn and pn in obs: o.parent = obs[pn]; o.location = parts[n].pivot - parts[pn].pivot
    for n, pos in kit.anchors.items():
        e = bpy.data.objects.new(n, None); bpy.context.scene.collection.objects.link(e); pn = kit.parents.get(n); e.parent = obs.get(pn, root); e.location = V(*pos) - (parts[pn].pivot if pn in obs else OV)
    cols = []
    for n, c, s in kit.cols:
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts: v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        me = bpy.data.meshes.new(n); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(n, me); bpy.context.scene.collection.objects.link(o); o.location = V(*c) - OV; o.parent = root; o.hide_render = True; cols.append(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in [root] + list(root.children_recursive): o.select_set(True)
    bpy.context.view_layer.objects.active = root; fbx = f'{outdir}/{kit.id}.fbx'
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False, path_mode='STRIP', use_mesh_modifiers=False)
    P = [o.matrix_world @ Vector(c) for o in obs.values() for c in o.bound_box] if not bpy.context.view_layer.update() else []; lo = [min(p[i] for p in P) for i in range(3)]; hi = [max(p[i] for p in P) for i in range(3)]
    root.location = OV; bpy.context.view_layer.update()
    man = dict(id=kit.id, **kit.meta, size=[round(hi[0] - lo[0], 2), round(hi[2] - lo[2], 2), round(hi[1] - lo[1], 2)], ground_y=round(ground - org[2], 3) + 0., triangles=dict(lod0=total[0], lod1=total[1], lod2=total[2]),
               parts={n: dict(parent=kit.parents.get(n, kit.id), pivot=U3(rel((p.pivot.x, -p.pivot.y, p.pivot.z))), move=kit.moves.get(n, 'fixed')) for n, p in parts.items()}, anchors={n: U3(rel(v)) for n, v in kit.anchors.items()},
               poses={k: {n: pose_json(p) for n, p in d.items()} for k, d in kit.poses.items()}, colliders=[dict(name=n, center=U3(rel(c)), size=[s[0], s[2], s[1]]) for n, c, s in kit.cols],
               materials=dict(MAtlas='Shared/Machines_{Albedo,Mask,Normal,Tint}', others='VGlass VLampHead VLampTail VLampAmber as in VEHICLES.md'), lod='nodes ending _L1 / _L2; Col_* not rendered', axes='x right, y up, z forward (Unity), metres; rest pose of the FBX = working; pose = localRotation about axis, localPosition += offset')
    with open(f'{outdir}/{kit.id}.json', 'w') as fh: json.dump(man, fh, indent=1, ensure_ascii=False)
    meta(fbx); meta(f'{outdir}/{kit.id}.json')
    for d in (OUT, outdir, OUT + '/Shared'): open(d + '.meta', 'w').write(f'fileFormatVersion: 2\nguid: {uuid.uuid5(uuid.NAMESPACE_URL, "mazraa-machines-dir/" + os.path.relpath(d, REPO)).hex}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n')
    print(f'[{kit.id}] tris {total} size {man["size"]}', flush=True)
    kit.obs = obs; kit.root = root; kit.rest = {n: o.location.copy() for n, o in obs.items()}; kit.lods = lods
    for o in lods: o.hide_render = True
    return man

def aim(kit):
    """turn hydraulic barrels and rods towards each other after a pose"""
    vl = bpy.context.view_layer; vl.update()
    for n, o in kit.obs.items():
        if not n.endswith('_Barrel'): continue
        r = kit.obs[n[:-7] + '_Rod']; d0 = (kit.parts[r.name].pivot - kit.parts[n].pivot).normalized(); d1 = (r.matrix_world.translation - o.matrix_world.translation).normalized(); q = d0.rotation_difference(d1).to_matrix()
        for a in (o, r): pr = a.parent.matrix_world.to_3x3(); a.rotation_mode = 'QUATERNION'; a.rotation_quaternion = (pr.inverted() @ q @ Matrix.Identity(3)).to_quaternion()
        if n[:-7] in getattr(kit, 'tele', ()): r.scale = (1, 1, (r.matrix_world.translation - o.matrix_world.translation).length / (kit.parts[r.name].pivot - kit.parts[n].pivot).length)
    vl.update()

def pose(kit, name):
    for n, o in kit.obs.items(): o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = (1, 0, 0, 0); o.location = kit.rest[n]; o.scale = (1, 1, 1)
    for n, p in (kit.poses.get(name) or {}).items(): R, d = pose_mat(p); o = kit.obs[n]; o.rotation_quaternion = R.to_quaternion(); o.location = kit.rest[n] + d
    aim(kit)

def stage(ground, soil=((.30, .215, .13), (.20, .14, .085))):
    s = bpy.context.scene; w = bpy.data.worlds.new('W'); s.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes['Background']; geo = nt.nodes.new('ShaderNodeNewGeometry'); sep = nt.nodes.new('ShaderNodeSeparateXYZ'); mp = nt.nodes.new('ShaderNodeMapRange'); mp.inputs[1].default_value = .06; mp.inputs[2].default_value = -.5; rp = nt.nodes.new('ShaderNodeValToRGB'); rp.color_ramp.elements[0].color = (.78, .70, .56, 1); rp.color_ramp.elements[1].color = (.24, .42, .74, 1)
    L = nt.links.new; L(geo.outputs['Incoming'], sep.inputs[0]); L(sep.outputs['Z'], mp.inputs[0]); L(mp.outputs[0], rp.inputs[0]); L(rp.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = .8
    l = bpy.data.lights.new('Sun', 'SUN'); l.energy = 4.2; l.angle = .025; l.color = (1, .94, .84); o = bpy.data.objects.new('Sun', l); s.collection.objects.link(o); o.rotation_euler = (math.radians(48), 0, math.radians(-38)); kit_sun[0] = o
    me = bpy.data.meshes.new('Ground'); bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=80); bm.to_mesh(me); bm.free(); g = bpy.data.objects.new('Ground', me); g.location.z = ground; s.collection.objects.link(g)
    m = bpy.data.materials.new('G'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF'); b.inputs['Roughness'].default_value = .97; L = nt.links.new; co = nt.nodes.new('ShaderNodeNewGeometry')
    a = nt.nodes.new('ShaderNodeTexNoise'); a.inputs['Scale'].default_value = 1.2; a.inputs['Detail'].default_value = 9; L(co.outputs['Position'], a.inputs[0]); x = nt.nodes.new('ShaderNodeMixRGB'); x.inputs[1].default_value = (*soil[0], 1); x.inputs[2].default_value = (*soil[1], 1); L(a.outputs[0], x.inputs[0]); L(x.outputs[0], b.inputs['Base Color'])
    c = nt.nodes.new('ShaderNodeTexNoise'); c.inputs['Scale'].default_value = 14; c.inputs['Detail'].default_value = 7; L(co.outputs['Position'], c.inputs[0]); u = nt.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value = .8; u.inputs['Distance'].default_value = .05; L(c.outputs[0], u.inputs['Height']); L(u.outputs[0], b.inputs['Normal']); me.materials.append(m)
    s.view_settings.view_transform = 'AgX'
    try: s.view_settings.look = 'AgX - Medium High Contrast'
    except Exception: pass
kit_sun = [None]

def shot(path, eye, target, lens=45, res=(1100, 620), samples=20):
    s = bpy.context.scene; cam = bpy.data.objects.get('Cam')
    if not cam: cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); s.collection.objects.link(cam); s.camera = cam
    cam.data.lens = lens; e, t = V(*eye), V(*target); cam.location = e; cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler(); s.render.resolution_x, s.render.resolution_y = res; s.cycles.samples = samples; s.cycles.use_denoising = True; s.cycles.max_bounces = 4; s.render.image_settings.file_format = 'JPEG'; s.render.image_settings.quality = 88; s.render.filepath = path; bpy.ops.render.render(write_still=True)

def renders(kit, views, ground=0.0, at=(1.9, 0, 0), quick=False, outdir=None):
    """views: {name: (pose, eye, target, lens)}"""
    stage(ground); p = person(1.8, (at[0], at[1], ground)); p.name = 'Person'; ex = getattr(kit, 'scene', None); ex and ex()
    for n, v in views.items(): pose(kit, v[0]); p.location = V(*(v[4] if len(v) > 4 else at)); shot(f'{outdir or DOCS}/{kit.id}_{n}.jpg', v[1], v[2], v[3] if len(v) > 3 else 45, (820, 462) if quick else (1100, 620), 10 if quick else 20)
    pose(kit, None)

def main(build, views, ground=0.0, at=(1.9, 0, 0), lod1=6000, lod2=1500):
    """python3 <machine>.py [quick] [view ...]: quick = small pictures in /tmp/mac"""
    import sys, time; t = time.time(); a = sys.argv[1:]; q = 'quick' in a; w = [x for x in a if x != 'quick']; reset(); kit = build(); finish(kit, ground, lod1, lod2); print('built %.0f s' % (time.time() - t), flush=True)
    renders(kit, {k: v for k, v in views.items() if not w or k in w}, ground, at, q, '/tmp/mac' if q else None); print('all %.0f s' % (time.time() - t), flush=True)
