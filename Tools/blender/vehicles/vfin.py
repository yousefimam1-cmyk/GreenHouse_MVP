"""Finish a vehicle built with vkit: objects, UV atlas, baked wear textures, LODs, FBX, review renders."""
import bpy, bmesh, math, json, os, uuid, addon_utils
import numpy as np
from mathutils import Vector, Matrix
from vkit import KINDS, KIND_IDS, V, ATLAS_MATS, person
from PIL import Image

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    addon_utils.enable('cycles')
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'; s.render.threads_mode = 'FIXED'; s.render.threads = 2
    s.unit_settings.system = 'METRIC'

def kmat(name):
    m = bpy.data.materials.get('K_' + name)
    if m: return m
    k = KINDS[name]; m = bpy.data.materials.new('K_' + name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*k['rgb'], 1); b.inputs['Metallic'].default_value = k['metal']; b.inputs['Roughness'].default_value = 1 - k['smooth']
    if name == 'glass':
        out = nt.nodes.get('Material Output'); nt.nodes.remove(b)
        tr = nt.nodes.new('ShaderNodeBsdfTransparent'); tr.inputs['Color'].default_value = (0.62, 0.72, 0.70, 1)
        gl = nt.nodes.new('ShaderNodeBsdfGlossy'); gl.inputs['Roughness'].default_value = 0.02
        fr = nt.nodes.new('ShaderNodeFresnel'); fr.inputs['IOR'].default_value = 1.5
        mx = nt.nodes.new('ShaderNodeMixShader'); mth = nt.nodes.new('ShaderNodeMath'); mth.operation = 'ADD'; mth.inputs[1].default_value = 0.06
        nt.links.new(fr.outputs[0], mth.inputs[0]); nt.links.new(mth.outputs[0], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(gl.outputs[0], mx.inputs[2])
        nt.links.new(mx.outputs[0], out.inputs['Surface'])
    else:
        out = nt.nodes.get('Material Output'); geo = nt.nodes.new('ShaderNodeNewGeometry'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(geo.outputs['Backfacing'], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs['Surface'])
    if name.startswith('lamp'):
        b.inputs['Roughness'].default_value = 0.08
        try: b.inputs['Coat Weight'].default_value = 1.0
        except Exception: pass
        if name == 'lamp_head':
            b.inputs['Base Color'].default_value = (0.85, 0.85, 0.82, 1); b.inputs['Metallic'].default_value = 0.6; b.inputs['Roughness'].default_value = 0.18
    return m

def make_objects(kit, weld=True):
    """one object per part, per-kind materials, sharp edges by angle"""
    objs = {}
    for name, p in kit.parts.items():
        bm = p.bm
        if not bm.faces: continue
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
        bm.normal_update()
        for e in bm.edges:
            lf = e.link_faces
            e.smooth = not (len(lf) == 2 and lf[0].normal.angle(lf[1].normal, 0) > math.radians(38))
        kl = bm.faces.layers.int.get('kind')
        used = sorted({f[kl] for f in bm.faces})
        for f in bm.faces: f.material_index = used.index(f[kl])
        me = bpy.data.meshes.new(name); bm.to_mesh(me)
        for i in used: me.materials.append(kmat(KIND_IDS[i]))
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        objs[name] = ob
    return objs

def tri_count(objs): return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH')

# ---------------------------------------------------------------- render
def stage(ground=(0.58, 0.44, 0.27), sun=(50, 20), strength=4.0):
    s = bpy.context.scene
    w = bpy.data.worlds.new('W'); s.world = w; w.use_nodes = True
    nt = w.node_tree; bg = nt.nodes['Background']
    # soft two-tone sky: gradient by the view direction
    tc = nt.nodes.new('ShaderNodeTexCoord'); sep = nt.nodes.new('ShaderNodeSeparateXYZ'); ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.45; ramp.color_ramp.elements[0].color = (0.80, 0.72, 0.58, 1)
    ramp.color_ramp.elements[1].position = 0.75; ramp.color_ramp.elements[1].color = (0.32, 0.52, 0.85, 1)
    mp = nt.nodes.new('ShaderNodeMapRange'); mp.inputs[1].default_value = -1; mp.inputs[2].default_value = 1
    nt.links.new(nt.nodes.new('ShaderNodeNewGeometry').outputs['Incoming'], sep.inputs[0]); nt.links.new(sep.outputs['Z'], mp.inputs[0]); nt.links.new(mp.outputs[0], ramp.inputs[0]); nt.links.new(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 0.85
    L = bpy.data.lights.new('Sun', 'SUN'); L.energy = strength; L.angle = math.radians(1.5); L.color = (1, 0.95, 0.86)
    lo = bpy.data.objects.new('Sun', L); s.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(sun[0]), 0, math.radians(sun[1]))
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=60)
    me = bpy.data.meshes.new('Ground'); bm.to_mesh(me); bm.free()
    g = bpy.data.objects.new('Ground', me); s.collection.objects.link(g)
    m = bpy.data.materials.new('GroundMat'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3.0; nz.inputs['Detail'].default_value = 8
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.inputs[1].default_value = (*ground, 1); mix.inputs[2].default_value = (ground[0] * 0.75, ground[1] * 0.72, ground[2] * 0.68, 1)
    nt.links.new(nz.outputs[0], mix.inputs[0]); nt.links.new(mix.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.95
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.25
    nz2 = nt.nodes.new('ShaderNodeTexNoise'); nz2.inputs['Scale'].default_value = 60.0
    nt.links.new(nz2.outputs[0], bump.inputs['Height']); nt.links.new(bump.outputs[0], b.inputs['Normal'])
    me.materials.append(m)
    s.view_settings.view_transform = 'Filmic' if 'Filmic' in [i.identifier for i in s.view_settings.bl_rna.properties['view_transform'].enum_items] else 'AgX'
    try: s.view_settings.look = 'AgX - Medium High Contrast'
    except Exception: pass

def render(path, eye, target, lens=50, res=(1100, 620), samples=28):
    s = bpy.context.scene
    cam = bpy.data.objects.get('Cam')
    if not cam:
        cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); s.collection.objects.link(cam); s.camera = cam
    cam.data.lens = lens; cam.data.sensor_width = 36
    e, t = V(*eye), V(*target)
    cam.location = e; cam.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler()
    s.render.resolution_x, s.render.resolution_y = res; s.render.resolution_percentage = 100
    s.cycles.samples = samples; s.cycles.use_denoising = True; s.cycles.max_bounces = 5; s.cycles.use_adaptive_sampling = True
    s.render.image_settings.file_format = 'JPEG'; s.render.image_settings.quality = 88
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)

def views(kit, outdir, tag, L=5.0, H=1.8, which=('front', 'rear', 'side'), res=(1000, 562), samples=24):
    d = max(L * 1.55, 6.0); tz = H * 0.42
    cams = {'front': ((d * 0.62, d * 0.80, 1.55), (0.0, 0.1, tz)), 'rear': ((-d * 0.66, -d * 0.78, 1.6), (0, -0.1, tz)),
            'side': ((d * 1.12, 0.0, 1.45), (0, 0, tz)), 'cab': None}
    for w in which:
        if w in cams and cams[w]:
            render(os.path.join(outdir, f'{kit.id}_{tag}_{w}.jpg'), cams[w][0], cams[w][1], 50 if w != 'side' else 60, res, samples)

# ---------------------------------------------------------------- UV + bake
def join_atlas(objs):
    """one mesh of all atlas faces with face attributes part / kind. Returns object + list of part names."""
    bm = bmesh.new(); pl = bm.faces.layers.int.new('part'); kl = bm.faces.layers.int.new('kind')
    names = []
    for name, ob in objs.items():
        src = bmesh.new(); src.from_mesh(ob.data); skl = src.faces.layers.int.get('kind')
        vm = {}
        for f in src.faces:
            kn = KIND_IDS[f[skl]]
            if KINDS[kn]['mat'] not in ATLAS_MATS: continue
            vs = []
            for v in f.verts:
                if v not in vm: vm[v] = bm.verts.new(v.co); vm[v].normal = v.normal
                vs.append(vm[v])
            try: nf = bm.faces.new(vs)
            except ValueError: continue
            nf[pl] = len(names); nf[kl] = f[skl]; nf.smooth = True
            for e, se in zip(nf.edges, f.edges): pass
        # sharp edges: recompute by angle
        names.append(name); src.free()
    bm.normal_update()
    for e in bm.edges:
        lf = e.link_faces
        e.smooth = not (len(lf) == 2 and lf[0].normal.angle(lf[1].normal, 0) > math.radians(38))
    me = bpy.data.meshes.new('ATLAS'); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new('ATLAS', me); bpy.context.scene.collection.objects.link(ob)
    return ob, names

def unwrap(ob, margin=0.0025):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')

def bake_maps(ob, S=2048, ao_s=1024, ao_samples=24):
    """returns dict of float arrays (S,S,*) with row 0 = bottom (Blender order)"""
    me = ob.data; s = bpy.context.scene
    fa = me.attributes.new('kindf', 'FLOAT', 'FACE'); kd = me.attributes['kind'].data
    for i, d in enumerate(kd): fa.data[i].value = (d.value + 1) / 64.0
    m = bpy.data.materials.new('BAKE'); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission'); nt.links.new(em.outputs[0], out.inputs['Surface'])
    at = nt.nodes.new('ShaderNodeAttribute'); at.attribute_name = 'kindf'
    geo = nt.nodes.new('ShaderNodeNewGeometry'); img = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = img
    me.materials.clear(); me.materials.append(m)
    for p in me.polygons: p.material_index = 0
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    s.cycles.samples = 1; s.cycles.use_denoising = False; s.render.bake.margin = 6; s.render.bake.use_clear = True
    res = {}
    def run(name, sock, size, typ='EMIT', samples=1):
        im = bpy.data.images.new('bk_' + name, size, size, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
        img.image = im; s.cycles.samples = samples
        if sock is not None:
            for l in list(em.inputs[0].links): nt.links.remove(l)
            nt.links.new(sock, em.inputs[0])
        bpy.ops.object.bake(type=typ, margin=6, use_clear=True)
        a = np.empty(size * size * 4, dtype=np.float32); im.pixels.foreach_get(a)
        bpy.data.images.remove(im)
        return a.reshape(size, size, 4)[:, :, :3]
    res['kind'] = np.rint(run('kind', at.outputs['Fac'], S)[:, :, 0] * 64).astype(np.int16) - 1
    res['pos'] = run('pos', geo.outputs['Position'], S)
    res['nrm'] = run('nrm', geo.outputs['Normal'], S)
    res['pnt'] = run('pnt', geo.outputs['Pointiness'], S)[:, :, 0]
    ao = run('ao', None, ao_s, 'AO', ao_samples)[:, :, 0]
    if ao_s != S:
        ao = np.asarray(Image.fromarray((np.clip(ao, 0, 1) * 255).astype(np.uint8)).resize((S, S), Image.BILINEAR), dtype=np.float32) / 255
    res['ao'] = ao
    return res

def vnoise(p, scale, seed=0):
    q = p / np.float32(scale); i = np.floor(q).astype(np.int64); f = (q - i).astype(np.float32); f = f * f * (3 - 2 * f)
    def h(dx, dy, dz):
        n = (i[..., 0] + dx) * 374761393 + (i[..., 1] + dy) * 668265263 + (i[..., 2] + dz) * 1274126177 + seed * 144665
        n = (n ^ (n >> 13)) * 1103515245; n = n ^ (n >> 16)
        return ((n & 0xffff) / 65535.0).astype(np.float32)
    x0 = h(0, 0, 0) * (1 - f[..., 0]) + h(1, 0, 0) * f[..., 0]; x1 = h(0, 1, 0) * (1 - f[..., 0]) + h(1, 1, 0) * f[..., 0]
    x2 = h(0, 0, 1) * (1 - f[..., 0]) + h(1, 0, 1) * f[..., 0]; x3 = h(0, 1, 1) * (1 - f[..., 0]) + h(1, 1, 1) * f[..., 0]
    return (x0 * (1 - f[..., 1]) + x1 * f[..., 1]) * (1 - f[..., 2]) + (x2 * (1 - f[..., 1]) + x3 * f[..., 1]) * f[..., 2]

def fbm(p, scale, seed=0, oct=3):
    a = 0; w = 0; amp = 1.0
    for o in range(oct):
        a = a + vnoise(p, scale / (2 ** o), seed + o * 17) * amp; w += amp; amp *= 0.5
    return a / w

def sstep(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def compose(maps, style, decor=None):
    """wear painting in car space. style: dust (0..1), dust_rgb, rust (0..1), mud (0..1), paint_rgb. Returns albedo, mask, tint (uint8, top row first)."""
    K = maps['kind']; cov = K >= 0; S = K.shape[0]
    idx = np.nonzero(cov)
    k = K[idx]; P = maps['pos'][idx]; N = maps['nrm'][idx]; ao = np.clip(maps['ao'][idx], 0, 1); pnt = maps['pnt'][idx]
    x, f, z = P[:, 0], -P[:, 1], P[:, 2]; up = np.clip(N[:, 2], 0, 1)
    n = len(k)
    base = np.zeros((n, 3), np.float32); metal = np.zeros(n, np.float32); sm = np.zeros(n, np.float32); tint = np.zeros(n, np.float32)
    wear = np.empty(n, dtype=object)
    wc = np.zeros(n, np.int8); WC = ['plain', 'paint', 'under', 'chassis', 'rubber', 'cloth', 'chrome', 'steel', 'wood', 'boards', 'bed']
    for name, kd in KINDS.items():
        m = k == kd['id']
        if not m.any(): continue
        base[m] = style.get('rgb', {}).get(name, kd['rgb']); metal[m] = kd['metal']; sm[m] = kd['smooth']; tint[m] = kd['tint']; wc[m] = WC.index(kd['wear'])
    n1 = fbm(P, 0.7, 1); n2 = fbm(P, 0.16, 2); n3 = fbm(P, 0.035, 3); n4 = vnoise(P, 0.008, 4)
    if decor: base, sm, metal = decor(dict(k=k, x=x, f=f, z=z, up=up, N=N, P=P, n1=n1, n2=n2, n3=n3, n4=n4, ao=ao), base, sm, metal)
    edge = sstep(0.515, 0.56, pnt)
    is_paint = (wc == 1) | (wc == 9)
    # painted metal: chips on edges and low down, rust blooms, bleaching on top faces
    R = style.get('rust', 0.5)
    low = 1 - sstep(0.3, 1.0, z)
    zone = np.clip(sstep(0.50, 0.70, n1) + low * 0.6, 0, 1)
    chip = np.clip(edge * sstep(0.61 - 0.2 * R, 0.84, n3) * zone + sstep(0.875 - 0.16 * R - 0.10 * low, 0.93 - 0.08 * low, n2 * 0.6 + n3 * 0.4) * (0.25 + 0.75 * low) * zone, 0, 1) * is_paint
    rustc = np.stack([0.30 + 0.12 * n4, 0.13 + 0.05 * n4, 0.055 + 0.02 * n4], 1).astype(np.float32)
    primer = np.array([0.50, 0.47, 0.42], np.float32)
    woodc = np.stack([0.42 + 0.1 * n3, 0.30 + 0.07 * n3, 0.19 + 0.04 * n3], 1).astype(np.float32)
    under = np.where((wc == 9)[:, None], woodc, np.where((chip > 0.55)[:, None], rustc, primer[None, :]))
    bleach = up * (0.35 + 0.4 * n1) * style.get('bleach', 0.5) * is_paint
    col = base * (1 - 0.10 * (n1 - 0.5)[:, None] * is_paint[:, None])
    col = col + (np.array([0.80, 0.78, 0.72], np.float32)[None] - col) * (bleach * 0.45)[:, None]
    # rust streaks running down from chips: stretched noise in z
    Ps = P.copy(); Ps[:, 2] *= 0.12
    streak = sstep(0.62, 0.8, fbm(Ps, 0.02, 9, 2)) * sstep(0.45, 0.7, n2) * low * R * is_paint
    col = col * (1 - streak[:, None] * 0.5) + rustc * (streak[:, None] * 0.5)
    col = col * (1 - chip[:, None]) + under * chip[:, None]
    sm = sm * (1 - 0.6 * bleach) * (1 - 0.85 * chip); metal = metal + 0.0 * chip
    # wood grain / boards
    wd = (wc == 8) | (wc == 9)
    if wd.any():
        Pg = P.copy(); Pg[:, 1] *= 0.06
        g = fbm(Pg, 0.012, 21, 2)
        col[wd] = col[wd] * (0.80 + 0.4 * g[wd, None])
    cl = wc == 5
    col[cl] = col[cl] * (0.85 + 0.3 * n4[cl, None]) * (0.9 + 0.2 * n2[cl, None])
    ch = (wc == 6) | (wc == 7)
    pit = sstep(0.78 - 0.1 * R, 0.9, n4 * 0.5 + n3 * 0.5) * ch
    col = col * (1 - pit[:, None]) + rustc * pit[:, None]; sm = sm * (1 - 0.7 * pit) ; metal = metal * (1 - 0.8 * pit)
    bd = wc == 10
    if bd.any():
        Pg = P.copy(); Pg[:, 0] *= 0.05
        sc = fbm(Pg, 0.015, 31, 2)
        col[bd] = col[bd] * (0.7 + 0.6 * sc[bd, None]) * 0.9 + rustc[bd] * (sstep(0.5, 0.8, n2[bd]) * 0.5)[:, None]
        sm[bd] *= 0.6 + 0.5 * sc[bd]
    # dust: low parts, top faces, crevices, behind the wheels; mud lower and wetter in the Delta
    D = style.get('dust', 0.6)
    crev = 1 - sstep(0.35, 0.95, ao)
    dust = np.clip((low * 1.05 + up * 0.30 + crev * 0.55) * (0.45 + 0.9 * n2) * (0.7 + 0.6 * n1), 0, 1) * D
    dust = np.where((wc == 2) | (wc == 3), np.clip(dust + 0.45 * D, 0, 1), dust)
    dust = np.where(wc == 4, np.clip(0.08 * D + 0.22 * D * n2 + crev * 0.25 * D, 0, 1), dust)
    dust = np.where(wc == 5, dust * 0.35, dust)
    dc = np.array(style.get('dust_rgb', (0.66, 0.56, 0.42)), np.float32)
    col = col + (dc[None] * (0.85 + 0.3 * n3[:, None]) - col) * (dust * 0.80)[:, None]
    sm = sm * (1 - 0.8 * dust)
    M = style.get('mud', 0.0)
    if M > 0:
        mud = np.clip(sstep(0.75, 0.25, z) * sstep(0.35, 0.65, n2 * 0.6 + n3 * 0.4) * 1.4, 0, 1) * M * (wc != 5)
        mc = np.array(style.get('mud_rgb', (0.20, 0.15, 0.10)), np.float32)
        col = col * (1 - mud[:, None]) + mc[None] * mud[:, None]; sm = sm * (1 - mud) + 0.12 * mud; dust = np.maximum(dust, mud)
    aoc = 0.55 + 0.45 * ao
    col = np.clip(col * (0.80 + 0.20 * ao)[:, None], 0.02, 0.90)
    alb = np.zeros((S, S, 3), np.float32); alb[:] = (0.3, 0.27, 0.22); alb[idx] = col
    mask = np.zeros((S, S, 4), np.float32); mask[..., 1] = 1; mask[..., 3] = 0.2
    mask[idx] = np.stack([np.clip(metal, 0, 1), aoc, np.zeros(n, np.float32), np.clip(sm, 0.02, 0.95)], 1)
    tn = np.zeros((S, S, 3), np.float32); tn[idx] = np.stack([tint * (1 - chip) , np.clip(dust, 0, 1), np.clip(chip + streak, 0, 1)], 1)
    srgb = lambda a: np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(np.maximum(a, 1e-6), 1 / 2.4) - 0.055)
    to8 = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)[::-1]
    return to8(srgb(alb)), to8(mask), to8(tn)

def save_tex(outdir, vid, alb, mask, tint):
    os.makedirs(outdir, exist_ok=True); paths = {}
    for nm, a, mode in (('Albedo', alb, 'RGB'), ('Mask', mask, 'RGBA'), ('Tint', tint, 'RGB')):
        im = Image.fromarray(a, mode); p = os.path.join(outdir, f'{vid}_{nm}.png'); im.save(p); paths[nm] = p
        im.resize((im.width // 2, im.height // 2), Image.BOX).save(os.path.join(outdir, f'{vid}_{nm}_1K.png'))
    return paths

def atlas_material(paths):
    m = bpy.data.materials.new('ATLASMAT'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    a = nt.nodes.new('ShaderNodeTexImage'); a.image = bpy.data.images.load(paths['Albedo'], check_existing=False)
    k = nt.nodes.new('ShaderNodeTexImage'); k.image = bpy.data.images.load(paths['Mask'], check_existing=False); k.image.colorspace_settings.name = 'Non-Color'
    k.image.alpha_mode = 'CHANNEL_PACKED'
    sp = nt.nodes.new('ShaderNodeSeparateColor'); inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    if 'Normal' in paths:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(paths['Normal'], check_existing=False); t.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(t.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], b.inputs['Normal'])
    nt.links.new(a.outputs[0], b.inputs['Base Color']); nt.links.new(k.outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[0], b.inputs['Metallic'])
    nt.links.new(k.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs['Roughness'])
    out = nt.nodes.get('Material Output'); geo = nt.nodes.new('ShaderNodeNewGeometry'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(geo.outputs['Backfacing'], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs['Surface'])
    return m

# ---------------------------------------------------------------- split, LOD, export
def split_parts(atlas, names, objs, kit):
    """atlas mesh (with UVs) back into the part objects; non-atlas faces (glass, lamps) are kept from the originals"""
    bm = bmesh.new(); bm.from_mesh(atlas.data); pl = bm.faces.layers.int.get('part'); kl = bm.faces.layers.int.get('kind'); uvl = bm.loops.layers.uv.active
    out = {}
    per = {}
    for f in bm.faces: per.setdefault(f[pl], []).append(f)
    for name, ob in objs.items():
        nb = bmesh.new(); nkl = nb.faces.layers.int.new('kind'); nuv = nb.loops.layers.uv.new('UVMap')
        piv = kit.parts[name].pivot
        if name in names:
            vm = {}
            for f in per.get(names.index(name), []):
                vs = []
                for v in f.verts:
                    if v not in vm: vm[v] = nb.verts.new(v.co - piv)
                    vs.append(vm[v])
                nf = nb.faces.new(vs); nf[nkl] = f[kl]; nf.smooth = True
                for l, sl in zip(nf.loops, f.loops): l[nuv].uv = sl[uvl].uv
        src = bmesh.new(); src.from_mesh(ob.data); skl = src.faces.layers.int.get('kind'); vm = {}
        for f in src.faces:
            if KINDS[KIND_IDS[f[skl]]]['mat'] in ATLAS_MATS: continue
            vs = []
            for v in f.verts:
                if v not in vm: vm[v] = nb.verts.new(v.co - piv)
                vs.append(vm[v])
            try: nf = nb.faces.new(vs)
            except ValueError: continue
            nf[nkl] = f[skl]; nf.smooth = True
            # plate: full 0..1 quad uv; others tiny
            for i, l in enumerate(nf.loops): l[nuv].uv = ((0, 0), (1, 0), (1, 1), (0, 1))[i % 4] if KIND_IDS[f[skl]] == 'plate' else (0.002, 0.002)
        src.free()
        nb.normal_update()
        for e in nb.edges:
            lf = e.link_faces
            e.smooth = not (len(lf) == 2 and lf[0].normal.angle(lf[1].normal, 0) > math.radians(38))
        out[name] = (nb, piv)
    bm.free()
    return out

def umat(name):
    m = bpy.data.materials.get(name)
    if not m: m = bpy.data.materials.new(name); m.use_nodes = True
    return m

def bm_to_obj(nb, name, piv, parent, atlasmat=None, collection=None):
    kl = nb.faces.layers.int.get('kind')
    mats = []
    for f in nb.faces:
        mn = KINDS[KIND_IDS[f[kl]]]['mat']
        if mn not in mats: mats.append(mn)
        f.material_index = mats.index(mn)
    me = bpy.data.meshes.new(name); nb.to_mesh(me)
    for mn in mats: me.materials.append(umat(mn))
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.location = piv; ob.parent = parent
    try:
        md = ob.modifiers.new('wn', 'WEIGHTED_NORMAL'); md.keep_sharp = True; md.weight = 60
        dg = bpy.context.evaluated_depsgraph_get(); me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg)); ob.modifiers.clear(); ob.data = me2; me2.name = name
    except Exception as e: print('weighted normal skipped', e)
    return ob

def decimated(nbs, target, drop_kinds=(), name='L'):
    """join several (bmesh, pivot) into one mesh without some kinds and collapse to about target triangles"""
    bm = bmesh.new(); kl = bm.faces.layers.int.new('kind'); uvl = bm.loops.layers.uv.new('UVMap')
    drop = {KINDS[k]['id'] for k in drop_kinds}
    for nb, piv in nbs:
        skl = nb.faces.layers.int.get('kind'); suv = nb.loops.layers.uv.active; vm = {}
        for f in nb.faces:
            if f[skl] in drop: continue
            vs = []
            for v in f.verts:
                if v not in vm: vm[v] = bm.verts.new(v.co + piv)
                vs.append(vm[v])
            try: nf = bm.faces.new(vs)
            except ValueError: continue
            nf[kl] = f[skl]; nf.smooth = True
            for l, sl in zip(nf.loops, f.loops): l[uvl].uv = sl[suv].uv
    bmesh.ops.triangulate(bm, faces=bm.faces)
    mats = []
    for f in bm.faces:
        mn = KINDS[KIND_IDS[f[kl]]]['mat']
        if mn in ('VLampHead', 'VLampTail', 'VLampAmber', 'VLampWhite', 'VPlate') and False: pass
        if mn not in mats: mats.append(mn)
        f.material_index = mats.index(mn)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); n0 = len(bm.faces); bm.free()
    for mn in mats: me.materials.append(umat(mn))
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    if n0 > target:
        md = ob.modifiers.new('d', 'DECIMATE'); md.ratio = target / n0; md.use_collapse_triangulate = True
        dg = bpy.context.evaluated_depsgraph_get(); me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        ob.modifiers.clear(); ob.data = me2; me2.name = name
    for p in ob.data.polygons: p.use_smooth = True
    return ob

def meta_file(path, extra=''):
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'mazraa-vehicles/' + os.path.basename(os.path.dirname(path)) + '/' + os.path.basename(path)).hex
    if os.path.exists(path + '.meta'): return
    with open(path + '.meta', 'w') as fh: fh.write(f'fileFormatVersion: 2\nguid: {g}\n{extra}')

def export_fbx(root, path):
    bpy.ops.object.select_all(action='DESELECT')
    def sel(o):
        o.select_set(True)
        for c in o.children: sel(c)
    sel(root); bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', add_leaf_bones=False,
                             bake_anim=False, use_custom_props=False, path_mode='STRIP', use_mesh_modifiers=False)

LOD0_ONLY_DROP = ('seat', 'dash', 'liner', 'dial')

def finish(kit, repo, style, decor=None, L=5.0, H=1.8, lod1=6000, lod2=1500, S=2048, renders=True, tag='final', variants=(), wt1=260, l1_drop=None, normal=None):
    """full pipeline. Call after the kit is built and reset() was called before building."""
    import time; T0 = time.time()
    vid = kit.id
    outdir = os.path.join(repo, 'Assets/Resources/Models/Vehicles', vid); os.makedirs(outdir, exist_ok=True)
    docs = os.path.join(repo, 'docs/vehicles'); os.makedirs(docs, exist_ok=True)
    objs = make_objects(kit)
    atlas, names = join_atlas(objs)
    unwrap(atlas)
    maps = bake_maps(atlas, S)
    alb, mask, tint = compose(maps, style, decor)
    paths = save_tex(outdir, vid, alb, mask, tint)
    if normal is not None:
        im = Image.fromarray(normal(maps), 'RGB'); p = os.path.join(outdir, f'{vid}_Normal.png'); im.save(p); paths['Normal'] = p
        im.resize((S // 2, S // 2), Image.BOX).save(os.path.join(outdir, f'{vid}_Normal_1K.png'))
    parts = split_parts(atlas, names, objs, kit)
    for o in list(objs.values()) + [atlas]: bpy.data.objects.remove(o)
    root = bpy.data.objects.new(vid, None); bpy.context.scene.collection.objects.link(root)
    final = {}
    for name, (nb, piv) in parts.items():
        par = root
        final[name] = bm_to_obj(nb, name, piv, par)
    for name, ob in final.items():   # door glass under its door
        if name.endswith('_Glass') and name[:-6] in final:
            ob.parent = final[name[:-6]]; ob.location = ob.location - final[name[:-6]].location
    tri0 = tri_count(final.values())
    # LOD1: body shell without interior, wheels apart; LOD2: one mesh
    wheel_names = [n for n in parts if n.startswith('Wheel_')]
    rest = [parts[n] for n in parts if n not in wheel_names and n != 'SteeringWheel' and n not in variants]
    b1 = decimated(rest, lod1 - wt1 * len(wheel_names), LOD0_ONLY_DROP if l1_drop is None else l1_drop, 'Body_L1'); b1.parent = root
    l1 = [b1]
    for wn in wheel_names:
        nb, piv = parts[wn]
        w1 = decimated([(nb, Vector((0, 0, 0)))], wt1, (), 'Tyre' + wn[5:] + '_L1'); w1.parent = final[wn]; l1.append(w1)
    b2 = decimated([parts[n] for n in parts if n not in variants], lod2, LOD0_ONLY_DROP + ('glass',), 'Body_L2'); b2.parent = root
    l2 = [b2]
    for vn in variants:
        v1 = decimated([parts[vn]], 700, (), vn + '_L1'); v1.parent = root; l1.append(v1)
        v2 = decimated([parts[vn]], 250, (), vn + '_L2'); v2.parent = root; l2.append(v2)
    tri1, tri2 = tri_count(l1), tri_count(l2)
    if variants: man_var = len(variants)
    for name, pos in kit.anchors.items():
        e = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(e); e.location = V(*pos); e.parent = root; e.empty_display_size = 0.1
    cols = []
    for name, c, size in kit.cols:
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.location = V(*c); o.parent = root; cols.append(o)
    fbx = os.path.join(outdir, vid + '.fbx'); export_fbx(root, fbx)
    man = dict(kit.meta); man.update(id=vid, triangles=dict(lod0=tri0, lod1=tri1, lod2=tri2),
                                     anchors={k: [round(-v[0], 3), round(v[2], 3), round(v[1], 3)] for k, v in kit.anchors.items()},
                                     colliders=[dict(name=n, center=[round(-c[0], 3), round(c[2], 3), round(c[1], 3)], size=[s[0], s[2], s[1]]) for n, c, s in kit.cols],
                                     lod=dict(rule='nodes ending _L1 / _L2 are LOD1 / LOD2, all other renderers are LOD0; Col_* are not rendered', screen=[0.25, 0.08, 0.015]),
                                     textures=dict(albedo=vid + '_Albedo', mask=vid + '_Mask', tint=vid + '_Tint'), axes='x right, y up, z forward (Unity), metres')
    with open(os.path.join(outdir, vid + '.json'), 'w') as fh: json.dump(man, fh, indent=1, ensure_ascii=False)
    lin = 'TextureImporter:\n  sRGBTexture: 0\n'
    meta_file(fbx); meta_file(os.path.join(outdir, vid + '.json'))
    for nm in ('Albedo', 'Mask', 'Tint'):
        for sfx in ('', '_1K'): meta_file(os.path.join(outdir, f'{vid}_{nm}{sfx}.png'), '' if nm == 'Albedo' else lin)
    print(f'[{vid}] tris LOD0 {tri0} LOD1 {tri1} LOD2 {tri2}  built in {time.time() - T0:.0f} s', flush=True)
    if renders:
        for o in l1 + l2 + cols: o.hide_render = True
        for vn in variants[1:]: final[vn].hide_render = True
        pm = kmat('plate'); pb = pm.node_tree.nodes.get('Principled BSDF'); pt = pm.node_tree.nodes.new('ShaderNodeTexImage'); pt.image = bpy.data.images.load(os.path.join(repo, 'Assets/Resources/Models/Vehicles/Plates', style.get('plate', 'Plate_Najd') + '.png')); pm.node_tree.links.new(pt.outputs[0], pb.inputs['Base Color'])
        am = atlas_material(paths)
        for o in final.values():
            for i, m in enumerate(o.data.materials):
                if m.name in ATLAS_MATS: o.data.materials[i] = am
                else:
                    kn = {'VGlass': 'glass', 'VLampHead': 'lamp_head', 'VLampTail': 'lamp_tail', 'VLampAmber': 'lamp_amber', 'VLampWhite': 'lamp_white', 'VPlate': 'plate'}[m.name]
                    o.data.materials[i] = kmat(kn)
        stage(); person(1.8, (-0.95, L / 2 + 0.7, 0))
        views(kit, docs, tag, L, H)
        if len(variants) > 1:
            final[variants[0]].hide_render = True; final[variants[1]].hide_render = False
            views(kit, docs, tag + '_' + variants[1], L, H, which=('rear',))
        if renders == 'lods':
            for o in final.values(): o.hide_render = True
            for o in l1: o.hide_render = False
            for o in l1:
                for i, m in enumerate(o.data.materials):
                    if m.name in ATLAS_MATS: o.data.materials[i] = am
            views(kit, docs, 'lod1', L, H, which=('front',), res=(700, 400), samples=16)
    return dict(tris=(tri0, tri1, tri2), paths=paths)

def preview(kit, outdir, tag, L=5.0, H=1.8, which=('front', 'rear', 'side'), res=(1000, 560), samples=20):
    """fast look at the shapes with flat kind colours (no bake)"""
    objs = make_objects(kit)
    stage(); person(1.8, (-0.95, L / 2 + 0.7, 0))
    views(kit, outdir, tag, L, H, which, res, samples)
    n = tri_count(objs.values()); print(f'[{kit.id}] preview tris {n}')
    return objs
