"""carsb_out: atlas packing, texture painting (paint, dust, mud, rust, AO), FBX + manifest + metas, review renders."""
import bpy, os, sys, json, math, uuid, time
import numpy as np
from scipy import ndimage
from carsb_kit import *

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
RES = 'Assets/Resources/Models/Vehicles'
FBX_SPACE = [False]
def B(V):
    """car space -> Blender space (front -Y); while exporting -> FBX space (y up, front +Z), so every node is exported without rotation or scale"""
    V = np.asarray(V, float); b = V * [-1, -1, 1]
    return np.stack([b[..., 0], b[..., 2], -b[..., 1]], -1) if FBX_SPACE[0] else b
def lin(c): c = np.asarray(c, float); return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)

# ------------------------------------------------------------------ atlas
def labels(c): return c.UV[:, 2].astype(int) if c.UV.shape[1] > 2 else np.zeros(len(c.UV), int)
def pack(cars, size):
    isl = {}
    for car in cars[:1]:
        for c in car.chunks:
            if car.looks[c.look][0] not in ATLAS: continue
            lb = labels(c)
            for l in np.unique(lb):
                u = c.UV[lb == l, :2]; k = (c.key, l); a, b = u.min(0), u.max(0)
                if k in isl: a0, b0, d = isl[k]; a, b = np.minimum(a, a0), np.maximum(b, b0)
                isl[k] = (a, b, c.den)
    keys = list(isl); wh0 = np.array([(isl[k][1] - isl[k][0]) * isl[k][2] for k in keys]); rot = wh0[:, 1] > wh0[:, 0]
    wh0[rot] = wh0[rot][:, ::-1]
    def tryp(s):
        pad = 5 * size / 2048 + 1; wh = np.ceil(wh0 * s + pad * 2).astype(int)
        if (wh > size).any(): return None
        order = np.lexsort((-wh[:, 0], -wh[:, 1])); g = 4; W = size // g; sky = np.zeros(W, int); out = np.zeros((len(keys), 2), int)
        for i in order:
            w = -(-wh[i, 0] // g); h = wh[i, 1]
            if w > W: return None
            m = np.lib.stride_tricks.sliding_window_view(sky, w).max(1); x = int(m.argmin()); y = m[x]
            if y + h > size: return None
            sky[x:x + w] = y + h; out[i] = x * g + pad, y + pad
        return out
    lo, hi, best = 20.0, 2500.0, None
    for _ in range(14):
        m = (lo * hi) ** 0.5; r = tryp(m)
        if r is None: hi = m
        else: lo, best = m, (m, r)
    s, pos = best
    tab = {}
    for i, k in enumerate(keys):
        a, b, d = isl[k]; tab[k] = (a, b, d * s, bool(rot[i]), pos[i])
    sw = {}
    for car in cars[:1]:
        for c in car.chunks:
            if c.look not in sw and (c.key, 0) in tab: sw[c.look] = c.key
    for car in cars:
        miss = 0
        for c in car.chunks:
            uv = np.zeros((len(c.V), 2))
            if car.looks[c.look][0] in ATLAS:
                lb = labels(c)
                for l in np.unique(lb):
                    m = lb == l; t = tab.get((c.key, l)); u = c.UV[m, :2]
                    if t is None:
                        miss += 1; t = tab.get((sw.get(c.look) or next(iter(sw.values())), 0)); a, b, d, r, o = t; u = np.clip(u * 0, 0, 0) + (a + b) / 2
                    a, b, d, r, o = t; u = np.clip(u, a, b); q = (u - a) * d
                    if r: q = q[:, ::-1]
                    uv[m] = (o + q) / size
            else:
                a, b = c.UV[:, :2].min(0), c.UV[:, :2].max(0); uv = (c.UV[:, :2] - a) / np.maximum(b - a, 1e-6)
            c.UV = np.c_[uv]
        if miss: print(f'  lod{car.lod}: {miss} chunks use a colour swatch')
    return s

def raster(car, size, names):
    pos = np.zeros((size, size, 3), np.float32); nrm = np.zeros_like(pos); edge = np.zeros((size, size), np.float32)
    lk = np.full((size, size), -1, np.int16); nm = np.full((size, size), -1, np.int16)
    for c in car.chunks:
        if car.looks[c.look][0] not in ATLAS: continue
        li, ni = names[0].setdefault(c.look, len(names[0])), names[1].setdefault(c.name.split(':')[0].split('.')[0].rstrip('+-'), len(names[1]))
        T = c.UV[c.F] * size - 0.5
        for f, t in zip(c.F, T):
            x0, y0 = np.floor(t.min(0) - 0.7).astype(int); x1, y1 = np.ceil(t.max(0) + 0.7).astype(int) + 1
            x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, size), min(y1, size)
            d = (t[1, 0]-t[0, 0])*(t[2, 1]-t[0, 1]) - (t[2, 0]-t[0, 0])*(t[1, 1]-t[0, 1])
            if abs(d) < 1e-6 or x1 <= x0 or y1 <= y0: continue
            X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
            b1 = ((X - t[0, 0])*(t[2, 1]-t[0, 1]) - (t[2, 0]-t[0, 0])*(Y - t[0, 1])) / d
            b2 = ((t[1, 0]-t[0, 0])*(Y - t[0, 1]) - (X - t[0, 0])*(t[1, 1]-t[0, 1])) / d
            b0 = 1 - b1 - b2; w = -0.7 / max(abs(d) ** 0.5, 1); m = (b0 >= w) & (b1 >= w) & (b2 >= w)
            if not m.any(): continue
            bb = np.stack([b0[m], b1[m], b2[m]], 1).astype(np.float32); yy, xx = Y[m], X[m]
            pos[yy, xx] = bb @ c.V[f]; nrm[yy, xx] = bb @ c.N[f]; edge[yy, xx] = bb @ c.E[f]; lk[yy, xx] = li; nm[yy, xx] = ni
    cov = lk >= 0; dist, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
    fill = dist < 8 * size / 2048 + 2
    for a in (pos, nrm, edge, lk, nm): a[...] = a[iy, ix]
    nrm /= np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)
    return pos, nrm, edge, lk, nm, cov | fill

_rng = np.random.default_rng(11); _lat = _rng.random((32, 32, 32)).astype(np.float32)
def noise(P, f, oct=3):
    out = 0; a = 1; t = 0
    for i in range(oct):
        q = (P.reshape(-1, 3) * f * 2 ** i + 7.3 * i).T
        out = out + a * ndimage.map_coordinates(_lat, q, order=1, mode='grid-wrap'); t += a; a *= 0.5
    return (out / t).reshape(P.shape[:-1])

DUST = {'najd': (0.74, 0.60, 0.43), 'delta': (0.46, 0.38, 0.29)}
def paint(car, R, ao, names, wear, art=None):
    """returns albedo (sRGB float), mask, tint images"""
    pos, nrm, edge, lk, nm, cov = R; H = pos.shape[:2]
    inv = list(names[0]); L = np.array([[*lin(car.looks[k][1]), car.looks[k][2], car.looks[k][3], car.looks[k][4]] for k in inv], np.float32)
    v = L[np.clip(lk, 0, None)]; alb, met, smo, tint = v[..., :3].copy(), v[..., 3].copy(), v[..., 4].copy(), v[..., 5].copy()
    n1 = noise(pos, 1.7); n2 = noise(pos, 9); n3 = noise(pos, 60, 2); z = pos[..., 2]; up = nrm[..., 2]
    if art is not None:
        art(dict(pos=pos, nrm=nrm, alb=alb, met=met, smo=smo, tint=tint, look=lambda *k: np.isin(lk, [names[0][a] for a in k if a in names[0]]),
                 part=lambda *k: np.isin(nm, [i for a, i in names[1].items() if any(a.startswith(b) for b in k)]), n1=n1, n2=n2, n3=n3))
    isp = np.isin(lk, [i for k, i in names[0].items() if car.looks[k][0] == 'VPaint'])
    ism = met > 0.5
    # bleached tops, slightly uneven panels
    bl = isp * np.clip(up, 0, 1) ** 1.5 * wear.get('bleach', 0.3) * (0.6 + 0.8 * n1); g = alb.mean(2, keepdims=True)
    alb += (g * 0.35 + alb * 0.65 + 0.05 - alb) * bl[..., None]; smo -= bl * 0.25
    alb *= (0.96 + 0.08 * n1)[..., None]; smo += (n2 - 0.5) * 0.10
    # rust: lower sills, edges, chips
    ru = wear.get('rust', 0.3); low = np.clip(1 - (z - 0.28) / 0.5, 0, 1)
    r = np.clip((n2 * 0.65 + n3 * 0.35 - (0.80 - 0.20 * low * ru - 0.10 * edge * ru - 0.05 * ru)) * 14, 0, 1) * (isp | (np.isin(lk, [names[0].get(k, -9) for k in ('steel', 'iron', 'chassis', 'wheelpaint')]))) * min(1, ru * 2)
    chip = np.clip((n3 - (0.80 - 0.16 * edge * ru)) * 12, 0, 1) * isp * edge * min(1, ru * 1.6)
    rc = lin((0.36, 0.20, 0.12)) * (0.6 + 0.8 * n3)[..., None]
    k = np.maximum(r, chip * 0.7)[..., None]; alb += (rc - alb) * k; smo += (0.12 - smo) * k[..., 0]; met *= 1 - k[..., 0]
    # dust and mud
    d = wear.get('dust', 0.5) * 1.25; dc = lin(DUST[wear.get('region', 'najd')]); out = np.clip(np.abs(pos[..., 0]) / 0.5, 0.35, 1)
    du = np.clip(up, 0, 1) ** 2 * 0.42 * (0.5 + n1) + np.clip(1.05 - z / 1.15, 0, 1) ** 1.8 * 0.95 * (0.5 + n2) + np.clip(-nrm[..., 1], 0, 1) * 0.28 * (0.4 + n1)
    du = du + (1 - ao) * 0.35 * (0.4 + n2)
    st = noise(np.stack([pos[..., 0] * 22, pos[..., 1] * 22, z * 0.9], -1), 1, 2); du *= 0.75 + 0.5 * st
    mud = np.zeros(H, np.float32)
    for wy, wr in wear.get('wheels', ()):
        rr = np.hypot(pos[..., 1] - wy, z - wr) / wr; mud = np.maximum(mud, np.clip(1.9 - rr, 0, 1) * (rr > 0.9))
    mud = np.clip((mud * 0.9 + low * 0.5) * (0.35 + n2) - 0.30 + (n3 - 0.5) * 0.35, 0, 1) * wear.get('mud', 0.2) * 2.4
    ins = np.isin(lk, [names[0].get(q, -9) for q in ('inner', 'seat', 'seat2', 'dash', 'carpet', 'cloth', 'cloth2', 'cloth3')])
    G = np.clip(np.maximum(du * d, mud), 0, 0.95) * np.where(ins, 0.35, np.where(np.isin(lk, [names[0].get('rubber', -9)]), 0.6, 1))
    a = (G * np.where(ism, 0.75, 0.9))[..., None]; alb += (dc * (0.85 + 0.3 * n3)[..., None] - alb) * a; smo += (0.08 - smo) * a[..., 0]; met *= 1 - a[..., 0] * 0.8
    alb *= (0.72 + 0.28 * ao)[..., None]                    # a little baked shade so it reads without AO
    alb = np.clip(alb, 0.004, 0.80)
    t = (tint * (1 - k[..., 0]))
    A = srgb(alb); A[~cov] = 0.4
    return A, np.stack([np.clip(met, 0, 1), ao, met * 0, np.clip(smo, 0.02, 0.95)], -1), np.stack([t, G, k[..., 0]], -1)

def save(path, a):
    from PIL import Image
    a = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)[::-1]; Image.fromarray(a).save(path)
    im = Image.open(path); im.resize((im.width // 2, im.height // 2), Image.BOX).save(path[:-4] + '_1K.png')

# ------------------------------------------------------------------ blender objects
PREV = {}
def material(name):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; m.use_backface_culling = True; return m

def mesh_obj(name, chunks, looks, pivot, coll):
    mats, V, N, F, U, MI = [], [], [], [], [], []; b = 0
    for c in chunks:
        mn = looks[c.look][0]
        if mn not in mats: mats.append(mn)
        V.append(B(c.V - pivot)); N.append(B(c.N)); F.append(c.F + b); U.append(c.UV[:, :2]); MI += [mats.index(mn)] * len(c.F); b += len(c.V)
    V, N, F, U = map(np.concatenate, (V, N, F, U)); me = bpy.data.meshes.new(name)
    me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel()); me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.astype(np.int32).ravel())
    me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, 3, dtype=np.int32))
    me.update(calc_edges=True); me.polygons.foreach_set('material_index', np.array(MI, np.int32)); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
    uv = me.uv_layers.new(name='UVMap'); uv.data.foreach_set('uv', U[F.ravel()].astype(np.float32).ravel())
    for m in mats: me.materials.append(material(m))
    me.normals_split_custom_set_from_vertices(N.astype(np.float32))
    o = bpy.data.objects.new(name, me); o.location = Vector(B(pivot)); coll.objects.link(o); return o

def empty(name, at, coll, parent=None):
    o = bpy.data.objects.new(name, None); o.empty_display_size = 0.1; o.location = Vector(B(at)); coll.objects.link(o); o.parent = parent; return o

def meta(path, tex=None):
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'mazraa/' + os.path.relpath(path, ROOT)).hex
    if os.path.exists(path + '.meta'): return
    t = f'fileFormatVersion: 2\nguid: {g}\n'
    if os.path.isdir(path): t += 'folderAsset: yes\n'
    if tex: t += f'TextureImporter:\n  mipmaps:\n    mipMapMode: 0\n    enableMipMap: 1\n    sRGBTexture: {1 if tex == "srgb" else 0}\n'
    open(path + '.meta', 'w').write(t)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def bake_ao(objs, size, samples=20):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = samples; sc.cycles.device = 'CPU'
    w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = 0.9
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0)); pl = bpy.context.object
    im = bpy.data.images.new('ao', size, size, float_buffer=True)
    for m in bpy.data.materials:
        nt = m.node_tree; n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; nt.nodes.active = n
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join(); o = bpy.context.object; sc.render.bake.margin = 6
    bpy.ops.object.bake(type='AO')
    a = np.array(im.pixels[:], np.float32).reshape(size, size, 4)[..., 0]
    bpy.data.objects.remove(o); bpy.data.objects.remove(pl); return a

# ------------------------------------------------------------------ build everything
def build(id, fn, *, wheels, wear, variants=None, info=None, anchors=None, cols=(), size=2048, quick=False, art=None, tiny=False):
    """fn(car) fills a Car. wheels: {'Front_L': (x, y, z), ...} (or 'Front'); wheel chunks use obj 'WheelR' / 'WheelL'."""
    t0 = time.time(); cars = []
    for l in (0, 1, 2): c = Car(id, l); fn(c); cars.append(c)
    print(id, 'tris', [c.tris() + sum(sum(len(k.F) for k in c.chunks if k.obj == wheel_obj(c.chunks, n, p)) for n, p in wheels.items()) - sum(len(k.F) for k in c.chunks if k.obj.startswith('Wheel')) for c in cars])
    if quick: size = 1024
    if tiny: size = 512
    s = pack(cars, size); print(f'  texels/m {s:.0f}  ({time.time()-t0:.0f}s)')
    reset(); names = ({}, {}); R = raster(cars[0], size, names)
    coll = bpy.context.scene.collection
    at = [c for c in cars[0].chunks if cars[0].looks[c.look][0] in ATLAS]
    zero = np.zeros(3); bo = []
    seen = set()
    for wn, wp in wheels.items():
        k = wheel_obj(at, wn, wp)
        if k in seen: continue
        seen.add(k)
        for c in at:
            if c.obj == k: c2 = Chunk(**{q: getattr(c, q) for q in Chunk.__slots__}); c2.V = c.V + np.array(wp); bo.append(c2)
    ob = mesh_obj('bake', [c for c in at if not c.obj.startswith('Wheel')] + bo, cars[0].looks, zero, coll)
    asz = 128 if tiny else 512 if quick else 1024; ao = bake_ao([ob], asz, 2 if tiny else 8 if quick else 24); ao = ndimage.gaussian_filter(np.clip(ao, 0, 1), 0.8)
    ao = np.clip(ndimage.zoom(ao, size / asz, order=1), 0, 1).astype(np.float32); print(f'  baked {time.time()-t0:.0f}s')
    # wheel positions for dust: raster position is wheel-local, lift it to road height
    for n, i in names[1].items():
        if n.startswith('w_'): m = R[4] == i; R[0][m] += np.array([0.7, 0, next(iter(wheels.values()))[2]], np.float32)
    d = f'{ROOT}/{RES}/{id}'; os.makedirs(d, exist_ok=True); files = {}
    for vn, vart, vlooks, vwear in (variants or [('', art, {}, {})]):
        save_l = dict(cars[0].looks)
        for k, rgb in vlooks.items(): cars[0].look(k, rgb)
        A, M, T = paint(cars[0], R, ao, names, {**wear, **vwear}, vart or art); cars[0].looks = save_l
        tag = f'{id}_{vn}' if vn else id
        for kind, a, cs in (('Albedo', A, 'srgb'), ('Mask', M, 'linear'), ('Tint', T, 'linear')):
            p = f'{d}/{tag}_{kind}.png'; save(p, a); meta(p, cs); meta(p[:-4] + '_1K.png', cs)
        files[vn] = tag
    print(f'  painted {time.time()-t0:.0f}s')
    # scene for export
    FBX_SPACE[0] = True; reset(); coll = bpy.context.scene.collection; root = empty(id, (0, 0, 0), coll); piv = cars[0].pivots; obs = {}
    W = {k: empty('Wheel_' + k, v, coll, root) for k, v in wheels.items()}
    for car in cars:
        g = {}
        for c in car.chunks: g.setdefault(c.obj, []).append(c)
        if car.lod:
            for k in list(g):
                if k in ('Body', 'Glass') or k.startswith('Wheel'): continue
                g.setdefault('Glass' if k.endswith('_Glass') else 'Body', []).extend(g.pop(k))
            gl = [c for c in g.get('Body', []) if c.look == 'glass']
            if gl: g.setdefault('Glass', []).extend(gl); g['Body'] = [c for c in g['Body'] if c.look != 'glass']
        for k, ch in g.items():
            if k.startswith('Wheel'): continue
            nm = f'{k}_LOD{car.lod}' if k in ('Body', 'Glass') else k
            p = np.array(piv.get(k.replace('_Glass', ''), (0, 0, 0)), float); o = mesh_obj(nm, ch, car.looks, p, coll); obs[nm] = (o, p)
        for wn, wp in wheels.items():
            ch = g.get(wheel_obj(car.chunks, wn, wp))
            if ch: o = mesh_obj(f'Tyre_{wn}_LOD{car.lod}', ch, car.looks, np.zeros(3), coll); o.parent = W[wn]; o.location = (0, 0, 0)
    for nm, (o, p) in obs.items():
        base = nm[:-6] if nm.endswith('_Glass') and nm[:-6] in obs else None
        if base: o.parent = obs[base][0]; o.location = (0, 0, 0)
        else: o.parent = root
    for k, v in (anchors or {}).items(): empty('Anchor_' + k, v, coll, root)
    for k, c, sz in cols:
        v = np.array([[x, y, z] for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]) * sz
        me = bpy.data.meshes.new('Col_' + k); me.from_pydata([tuple(q) for q in B(v)], [], [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)])
        o = bpy.data.objects.new('Col_' + k, me); o.location = Vector(B(c)); o.hide_render = True; coll.objects.link(o); o.parent = root
    bpy.context.view_layer.update(); fbx = f'{d}/{id}.fbx'
    from io_scene_fbx import export_fbx_bin; from mathutils import Matrix
    class Op:
        def report(s, a, b): print('  fbx:', b)
    export_fbx_bin.save(Op(), bpy.context, filepath=fbx, use_selection=False, use_visible=False, use_active_collection=False, collection='', global_matrix=Matrix(), axis_up='Y', axis_forward='-Z',
                        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=False, object_types={'EMPTY', 'MESH'}, use_mesh_modifiers=False, mesh_smooth_type='OFF',
                        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False, use_custom_props=False)
    FBX_SPACE[0] = False; root.rotation_euler[0] = math.pi / 2      # stand it up again for the review renders
    meta(fbx); meta(d); meta(f'{ROOT}/{RES}')
    LT = lambda l: {k: sum(len(o.data.polygons) for o in bpy.data.objects if o.type == 'MESH' and not o.name.startswith('Col_') and (o.name.endswith(f'LOD{l}') or (l == 0 and 'LOD' not in o.name))) for k in ['t']}['t']
    allv = np.concatenate([c.V for c in cars[0].chunks if not c.obj.startswith('Wheel')]); ws = list(wheels.values())
    wv = np.concatenate([c.V for c in cars[0].chunks if c.obj in ('WheelR', 'WheelF')] or [np.zeros((1, 3))])
    man = dict(id=id, **(info or {}), size=dict(length=round(float(np.ptp(allv[:, 1])), 3), width=round(float(np.ptp(allv[:, 0])), 3), height=round(float(allv[:, 2].max()), 3)),
               wheelbase=round(max(w[1] for w in ws) - min(w[1] for w in ws), 3), track=round(max(w[0] for w in ws) - min(w[0] for w in ws), 3),
               wheelRadius=round(float(np.abs(wv[:, 2]).max()), 3), wheelWidth=round(float(np.ptp(wv[:, 0])), 3),
               wheels={k: [round(v[0], 3), round(v[2], 3), round(v[1], 3)] for k, v in wheels.items()},
               anchors={k: [round(v[0], 3), round(v[2], 3), round(v[1], 3)] for k, v in (anchors or {}).items()}, triangles=[LT(0), LT(1), LT(2)], liveries=files,
               note='Vectors are Unity root space (x right, y up, z forward). The wheel nodes are empties; their meshes are Tyre_*_LOD0..2 children.')
    json.dump(man, open(f'{d}/{id}.json', 'w'), indent=1, ensure_ascii=False); meta(f'{d}/{id}.json')
    print(f"  tris {man['triangles']} size {man['size']} fbx {os.path.getsize(fbx)//1024} KB {time.time()-t0:.0f}s"); return man

# ------------------------------------------------------------------ review renders
def person(at=(1.6, 0, 0), h=1.8):
    c = Car('p', 0); c.looks['skin'] = ('PSkin', 0, 0, 0, 0); c.looks['robe'] = ('PRobe', 0, 0, 0, 0); c.looks['pdark'] = ('PDark', 0, 0, 0, 0)
    c.tube([(0, 0, .05), (0, 0, .5), (0, 0, 1.0), (0, 0, 1.3), (0, 0, 1.45), (0, 0, 1.5)], [.17, .165, .17, .20, .17, .06], 'robe', n=16)
    c.tube([(0, 0, 1.45), (0, 0, 1.58)], .055, 'skin', n=10)
    c.tube([(0, .0, 1.555), (0, 0, 1.58), (0, 0, 1.63), (0, 0, 1.70), (0, 0, 1.76), (0, 0, 1.79), (0, 0, 1.8)], [.03, .07, .095, .10, .08, .045, .005], 'skin', n=14)
    for x in (-1, 1): c.tube([(x*.17, 0, 1.40), (x*.25, 0, 1.12), (x*.25, .05, .85)], [.06, .055, .045], 'robe', n=8); c.box((x*.09, .05, .04), (.09, .27, .08), 'pdark', r=.02); c.tube([(x*.25, .05, .85), (x*.25, .07, .74)], .035, 'skin', n=6)
    o = mesh_obj('person', c.chunks, c.looks, np.zeros(3), bpy.context.scene.collection); o.location = Vector(B(at)); return o

def shade(id, tag=None):
    """preview materials that read the exported atlas"""
    d = f'{ROOT}/{RES}/{id}/{tag or id}'
    def tex(nt, f, cs):
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(f, check_existing=True); n.image.colorspace_settings.name = cs; return n
    for m in bpy.data.materials:
        m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled'); m.use_backface_culling = False
        L = nt.links.new; L(b.outputs[0], o.inputs[0]); I = b.inputs; nm = m.name.split('.')[0]
        if nm in ATLAS:
            a = tex(nt, d + '_Albedo.png', 'sRGB'); k = tex(nt, d + '_Mask.png', 'Non-Color'); s = nt.nodes.new('ShaderNodeSeparateColor'); inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
            L(a.outputs[0], I['Base Color']); L(k.outputs[0], s.inputs[0]); L(s.outputs[0], I['Metallic']); L(k.outputs[1], inv.inputs[1]); L(inv.outputs[0], I['Roughness'])
        elif nm in ('VGlass', 'VLampHead', 'VLampWhite', 'VLampTail', 'VLampAmber'):
            col, al, ro = {'VGlass': ((.05, .07, .07), .30, .03), 'VLampHead': ((.9, .92, .9), .05, .03), 'VLampWhite': ((.8, .8, .78), .6, .12), 'VLampTail': ((.42, .012, .012), .88, .08), 'VLampAmber': ((.80, .26, .02), .85, .08)}[nm]
            I['Base Color'].default_value = (*col, 1); I['Roughness'].default_value = ro; I['Specular IOR Level'].default_value = .5
            tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader'); fr = nt.nodes.new('ShaderNodeFresnel'); ad = nt.nodes.new('ShaderNodeMath'); ad.operation = 'ADD'; ad.use_clamp = True; ad.inputs[1].default_value = al; fr.inputs[0].default_value = 1.5
            geo = nt.nodes.new('ShaderNodeNewGeometry'); mu = nt.nodes.new('ShaderNodeMix'); mu.inputs[2].default_value = 1.0; mu.inputs[3].default_value = al
            L(fr.outputs[0], ad.inputs[0]); L(geo.outputs['Backfacing'], mu.inputs[0]); L(ad.outputs[0], mu.inputs[2]); L(mu.outputs[0], mx.inputs[0]); L(tr.outputs[0], mx.inputs[1]); L(b.outputs[0], mx.inputs[2]); L(mx.outputs[0], o.inputs[0])
        elif nm == 'VPlate':
            a = tex(nt, plate_file(), 'sRGB'); L(a.outputs[0], I['Base Color']); I['Roughness'].default_value = .5
        else:
            I['Base Color'].default_value = {'PSkin': (.32, .18, .11, 1), 'PRobe': (.68, .67, .62, 1), 'PDark': (.05, .04, .03, 1)}.get(nm, (.5, .5, .5, 1)); I['Roughness'].default_value = .8
_pl = [None]
def plate_file(which='Najd'):
    p = f'{ROOT}/{RES}/Plates/Plate_{which}.png'
    if os.path.exists(p): return p
    from PIL import Image, ImageDraw, ImageFont
    im = Image.new('RGB', (512, 228), (232, 226, 206)); dr = ImageDraw.Draw(im); dr.rectangle((0, 0, 34, 228), (196, 160, 104)); dr.rounded_rectangle((3, 3, 508, 224), 14, outline=(40, 38, 34), width=6)
    try: f = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 96)
    except OSError: f = ImageFont.load_default(96)
    dr.text((62, 88), 'MZ 407 K', (30, 30, 30), font=f); p = '/tmp/carsb_plate.png'; im.save(p); return p

def stage():
    sc = bpy.context.scene; w = bpy.data.worlds.new('sky'); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes['Background']
    tc = nt.nodes.new('ShaderNodeTexCoord'); sp = nt.nodes.new('ShaderNodeSeparateXYZ'); rp = nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs[2], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0])
    e = rp.color_ramp.elements; e[0].position = 0.0; e[0].color = (.42, .33, .22, 1); e[1].position = 1; e[1].color = (.10, .22, .48, 1)
    x = e.new(.02); x.color = (.80, .74, .64, 1); x = e.new(.25); x.color = (.32, .48, .72, 1); bg.inputs[1].default_value = 1.0
    l = bpy.data.lights.new('sun', 'SUN'); l.energy = 4.0; l.angle = .012; l.color = (1, .93, .82); s = bpy.data.objects.new('sun', l); s.rotation_euler = (math.radians(48), math.radians(8), math.radians(-38)); sc.collection.objects.link(s)
    me = bpy.data.meshes.new('ground'); R = 120; me.from_pydata([(-R, -R, 0), (R, -R, 0), (R, R, 0), (-R, R, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new('ground', me); sc.collection.objects.link(g)
    m = bpy.data.materials.new('G'); m.use_nodes = True; n = m.node_tree; b = n.nodes['Principled BSDF']; ns = n.nodes.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value = 1.3; ns.inputs['Detail'].default_value = 9; c = n.nodes.new('ShaderNodeValToRGB'); tc = n.nodes.new('ShaderNodeTexCoord')
    n.links.new(tc.outputs['Object'], ns.inputs[0]); n.links.new(ns.outputs[0], c.inputs[0]); n.links.new(c.outputs[0], b.inputs['Base Color']); c.color_ramp.elements[0].color = (.36, .25, .15, 1); c.color_ramp.elements[0].position = .3; c.color_ramp.elements[1].color = (.52, .39, .25, 1); c.color_ramp.elements[1].position = .7
    b.inputs['Roughness'].default_value = .95; bp = n.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .4; bp.inputs['Distance'].default_value = .03; n.links.new(ns.outputs[0], bp.inputs['Height']); n.links.new(bp.outputs[0], b.inputs['Normal']); me.materials.append(m)
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.use_denoising = True; sc.cycles.denoiser = 'OPENIMAGEDENOISE'; sc.cycles.max_bounces = 6; sc.cycles.transparent_max_bounces = 12
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = -0.35; sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 88

def shoot(id, L, tag=None, out=None, views=('front', 'rear', 'side'), spp=40, res=(1200, 675), zc=0.8, lod=0, scale=1.0, person_x=None, W=1.8):
    from mathutils import Matrix
    for o in list(bpy.data.objects):
        if o.name.startswith('Col_') or (o.type == 'MESH' and '_LOD' in o.name and not o.name.endswith(f'LOD{lod}')) or (lod and o.type == 'MESH' and '_LOD' not in o.name): o.hide_render = True
    shade(id, tag); man = person(); 
    for m in ('PSkin', 'PRobe', 'PDark'):
        b = material(m).node_tree.nodes['Principled BSDF'].inputs; b[0].default_value = {'PSkin': (.32, .18, .11, 1), 'PRobe': (.68, .67, .62, 1), 'PDark': (.05, .04, .03, 1)}[m]; b['Roughness'].default_value = .85
    stage(); sc = bpy.context.scene; sc.render.resolution_x, sc.render.resolution_y = res; sc.cycles.samples = spp
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50; D = max(L * 1.75, 4.2) * scale; od = f'{ROOT}/docs/vehicles'; os.makedirs(od, exist_ok=True); fs = []
    for v in views:
        p, tg = {'front': ((D * .60, D * .86, 1.6), (0.12, 0.05, zc)), 'rear': ((D * .60, -D * .86, 1.6), (0.12, -.05, zc)), 'side': ((D * 1.12, 0, 1.6), (0, 0, zc)),
                 'top': ((D * .5, D * .7, D * .75), (0, 0, zc)), 'face': ((D * .16, D * .72, 1.25), (0, L * .3, zc)), 'cab': ((D * .5, D * .05, 1.75), (0, L * .06, zc + .15)),
                 'left': ((-D * .60, D * .86, 1.6), (0, 0.05, zc)), 'low': ((D * .42, D * .55, .55), (.3, L * .22, zc * .7))}[v]
        man.location = Vector(B(np.array({'rear': (W / 2 + .75, L * .40, 0), 'side': (.2, L / 2 + .65, 0), 'left': (-W / 2 - .75, -L * .4, 0)}.get(v, (W / 2 + .75, -L * .40, 0)))))
        cam.location = Vector(B(p)); cam.rotation_euler = (Vector(B(tg)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        f = f'{od}/{tag or id}_{v}{"" if not lod else f"_LOD{lod}"}.jpg' if out is None else f'{out}/{tag or id}_{v}{"" if not lod else f"_LOD{lod}"}.jpg'
        sc.render.filepath = f; t = time.time(); bpy.ops.render.render(write_still=True); fs.append(f); print(f'  {f} {time.time()-t:.0f}s')
    return fs

def run(main):
    """python3 <id>.py [test|quick|full] [views] [livery tags]   test: tiny smoke run; quick: 1K atlas, renders to /tmp/cb; full: final files and docs/vehicles"""
    a = sys.argv[1:]; mode = a[0] if a else 'full'; views = a[1].split(',') if len(a) > 1 else ('front', 'rear', 'side')
    k = main(mode, **({'tiny': True} if mode == 'test' else {})); L = k.pop('L'); id = k.pop('id'); tags = a[2].split(',') if len(a) > 2 else [k.pop('tag', None)]
    o = dict(test=dict(out='/tmp/cb', spp=2, res=(240, 135)), quick=dict(out='/tmp/cb', spp=20, res=(960, 540)), full=dict(spp=20, res=(1280, 720)))[mode]; k.pop('tag', None)
    os.makedirs('/tmp/cb', exist_ok=True); bpy.ops.wm.save_as_mainfile(filepath=f'/tmp/cb/{id}.blend'); json.dump(dict(L=L, **k), open(f'/tmp/cb/{id}.kw', 'w'))
    if not views[0]: return
    for i, t in enumerate(tags):
        if i: bpy.ops.wm.open_mainfile(filepath=f'/tmp/cb/{id}.blend')
        shoot(id, L, tag=t, views=views, **k, **o)

if __name__ == '__main__':      # carsb_out.py <Id> <views> [livery tags]: renders only, from the last build
    os.makedirs('/tmp/cb', exist_ok=True); id, views = sys.argv[1], sys.argv[2].split(','); tags = sys.argv[3].split(',') if len(sys.argv) > 3 else [None]; k = json.load(open(f'/tmp/cb/{id}.kw')); L = k.pop('L')
    for t in tags: bpy.ops.wm.open_mainfile(filepath=f'/tmp/cb/{id}.blend'); shoot(id, L, tag=t, views=views, spp=20, res=(1280, 720), **k)
