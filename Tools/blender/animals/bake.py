"""Builds the game files of an animal:  python bake.py mesh <ids>   (meshes, coats, rig; writes work files to /tmp/an)
then PoseDump (mono, the game's own AnimalPoser) writes the poses, then  python bake.py export <ids>  (still meshes + FBX).
See build.sh. Needs numpy, scipy, scikit-image, Pillow and bpy 5."""
import sys, os, json, hashlib, pickle, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sculpt import *; import species; from species import mix
from PIL import Image
from scipy import ndimage
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../..')); OUT = ROOT + '/Assets/Resources/Models/Animals'; WORK = '/tmp/an'
os.makedirs(WORK, exist_ok=True); os.makedirs(OUT + '/Textures', exist_ok=True)
TRIS = dict(horse=(7600, 2100, 420), camel=(8200, 2300, 460), cow=(7800, 2100, 420), buffalo=(7600, 2100, 420), donkey=(6800, 1900, 380), sheep=(6400, 1600, 300), goat=(6200, 1600, 300), dog=(6200, 1700, 240), cat=(5200, 1300, 200), fox=(5200, 1300, 200), gerbil=(2600, 700, 120), lizard=(3600, 900, 160),
            chicken=(2600, 1500, 200), pigeon=(1700, 1100, 150), hoopoe=(1700, 1100, 150), egret=(2000, 1200, 170), eagle=(2600, 1500, 220), fish=(1500, 600, 120))     # birds: body only for the first number, feathers come on top
SIZE = dict(gerbil=512, lizard=512, pigeon=512, hoopoe=512, fish=512, egret=512, cat=1024)
B2 = np.array([[-1, 0, 0], [0, 0, -1], [0, 1, 0]], float)      # game -> Blender

def tips(m):
    """Bones plus end points the poser needs (muzzle, toes)."""
    b = dict(m.bones); b['muzzle'] = (m.bones['head'][1], m.bones['head'][1] + (m.bones['head'][1] - m.bones['head'][0]) * .1, 'head')
    for t, h in (('foreT', 'foreH'), ('hindT', 'hindH'), ('legT', 'legF')):
        for s in 'LR':
            if h + s in m.bones: q = m.bones[h + s]; b[t + s] = (q[1], q[1] + (q[1] - q[0]) * .2, h + s)
    return b

def bmesh_obj(name, V, F, W=None, names=None, uv=None, mat=None, normals=None):
    import bpy
    me = bpy.data.meshes.new(name); me.from_pydata((V @ B2.T).tolist(), [], F[:, ::-1].tolist()); me.polygons.foreach_set('use_smooth', [True] * len(F))
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    if W is not None:
        for i, n in enumerate(names):
            ix = np.nonzero(W[:, i] > 1e-3)[0]
            if len(ix) == 0: continue
            g = ob.vertex_groups.new(name=n)
            for v in ix: g.add([int(v)], float(W[v, i]), 'REPLACE')
    if uv is not None: l = me.uv_layers.new(name='UVMap'); l.data.foreach_set('uv', uv[:, ::-1].reshape(-1))
    if mat is not None: me.polygons.foreach_set('material_index', mat)
    if normals is not None: me.normals_split_custom_set_from_vertices((normals @ B2.T).tolist())
    me.update(); return ob

def read(ob, names):
    """Evaluated mesh back to numpy: V, F, W, corner uv, material."""
    import bpy
    e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); me.calc_loop_triangles(); n = len(me.vertices)
    V = np.zeros(n * 3); me.vertices.foreach_get('co', V); V = V.reshape(-1, 3) @ B2
    T = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('vertices', T); T = T.reshape(-1, 3); L = np.zeros(len(T) * 3, int); me.loop_triangles.foreach_get('loops', L); L = L.reshape(-1, 3)
    mt = np.zeros(len(T), int); me.loop_triangles.foreach_get('material_index', mt); uv = None
    if me.uv_layers: u = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', u); uv = u.reshape(-1, 2)[L][:, ::-1]
    W = np.zeros((n, len(names))); gi = {g.index: names.index(g.name) for g in ob.vertex_groups if g.name in names}
    if W.shape[1] and gi:
        for v in me.vertices:
            for g in v.groups:
                if g.group in gi: W[v.index, gi[g.group]] = g.weight
        s = W.sum(1, keepdims=True); W = np.where(s > 0, W / np.maximum(s, 1e-9), 0)
    e.to_mesh_clear(); return V, T[:, ::-1], W, uv, mt

def decimate(ob, tris):
    ob.data.calc_loop_triangles(); n = len(ob.data.loop_triangles)
    if n > tris: d = ob.modifiers.new('d', 'DECIMATE'); d.ratio = tris / n; d.use_collapse_triangulate = True; d.use_symmetry = False

def reset():
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)

def vnormals(V, F):
    n = np.zeros_like(V); f = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    for i in range(3): np.add.at(n, F[:, i], f)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

def smart_uv(V, F, margin=.004, angle=70):
    import bpy
    ob = bmesh_obj('uv', V, F); bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=np.radians(angle), island_margin=margin, area_weight=.4, correct_aspect=True, scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
    me = ob.data; u = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', u); u = u.reshape(-1, 3, 2)[:, ::-1]; bpy.data.objects.remove(ob); return u

def mesh(name):
    t0 = time.time(); reset(); m = species.ALL[name](); names = m.order; bird = name in species.BIRDS
    L = max(np.ptp([b[0][2] for b in m.bones.values()]) * 1.15, .05); V, F = polygonise(m, L / (190 if not bird else 120)); print(name, 'surface', len(F), round(time.time() - t0, 1))
    ob = bmesh_obj('b', V, F); decimate(ob, TRIS[name][0]); V, F, _, _, _ = read(ob, []); 
    # pull the reduced mesh back onto the true surface
    for _ in range(2): V = V - m.grad(V) * np.clip(m.sdf(V), -L * .01, L * .01)[:, None]
    soft = .022 * m.meta['size'] + .0006
    parts = [dict(V=V, F=F, W=m.weights(V, soft), N=m.grad(V), tag='body')]
    for p in m.extra:
        Vp, Fp, b, tag = p; Fp = fix_winding(Vp, Fp); W = np.zeros((len(Vp), len(names))); W[:, names.index(b)] = 1
        if tag == 'mane': W = m.weights(Vp, soft * 2)
        if tag == 'wing' or tag == 'wingc': pass
        parts.append(dict(V=Vp, F=Fp, W=W, N=vnormals(Vp, Fp), tag=tag))
    e, r = m.eye
    for s in (1, -1): Ve, Fe, _, _ = ball(e * [s, 1, 1], r, 'head', 'eye', n=10); Fe = fix_winding(Ve, Fe); W = np.zeros((len(Ve), len(names))); W[:, names.index('head')] = 1; parts.append(dict(V=Ve, F=Fe, W=W, N=vnormals(Ve, Fe), tag='eye'))
    off, Vs, Fs, Ws, Ns, tg, tags = 0, [], [], [], [], [], []
    for i, p in enumerate(parts): Vs.append(p['V']); Fs.append(p['F'] + off); off += len(p['V']); Ws.append(p['W']); Ns.append(p['N']); tg.append(np.full(len(p['F']), i)); tags.append(p['tag'])
    V, F, W, N, tg = np.vstack(Vs), np.vstack(Fs), np.vstack(Ws), np.vstack(Ns), np.concatenate(tg); uv = smart_uv(V, F); print(' uv', len(F), round(time.time() - t0, 1))
    pickle.dump(dict(V=V, F=F, W=W, N=N, uv=uv, part=tg, tags=tags, names=names), open(f'{WORK}/{name}.pkl', 'wb'))
    rig = {k: dict(head=[round(float(x), 5) for x in h], tail=[round(float(x), 5) for x in t], parent=p or '') for k, (h, t, p) in tips(m).items()}; json.dump(rig, open(f'{WORK}/{name}.rig.json', 'w'))
    paint(m, name, V, F, W, N, uv, tg, tags, parts); print(' done', round(time.time() - t0, 1), flush=True)

def flowdir(m, W, P, N):
    f = np.zeros_like(P)
    for i, n in enumerate(m.order):
        h, t, _ = m.bones[n]; d = (t - h) / max(np.linalg.norm(t - h), 1e-6)
        if n in ('body', 'hips', 'chest'): d = np.array([0, -.45, -1.0])
        elif n.startswith('neck'): d = -d + [0, -.5, -.1]
        elif n in ('head', 'jaw'): d = -d
        elif n.startswith('foreU') or n.startswith('hindU'): d = np.array([0, -1, -.35])
        f += W[:, i:i + 1] * d
    f -= N * (f * N).sum(1, keepdims=True); return f / np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-6)

def lic(P, f, freq, length, seed, steps=11):
    s = 0
    for t in np.linspace(-.5, .5, steps): s = s + noise(P + f * (t * length), freq, seed)
    s = s / steps; return np.clip(.5 + (s - s.mean()) / (s.std() * 3.4 + 1e-9), 0, 1)

def paint(m, name, V, F, W, N, uv, part, tags, parts):
    S = SIZE.get(name, 1024); idx = np.full((S, S), -1); BC = np.zeros((S, S, 2))
    px = uv * [S, S]; px[..., 1] = S - px[..., 1]
    for f in range(len(F)):                                                     # rasterise the unwrap, one texel fatter than the triangle
        t = px[f]; x0, x1 = max(0, int(t[:, 0].min()) - 1), min(S - 1, int(t[:, 0].max()) + 1); y0, y1 = max(0, int(t[:, 1].min()) - 1), min(S - 1, int(t[:, 1].max()) + 1)
        a = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[1, 1] - t[0, 1]) * (t[2, 0] - t[0, 0])
        if abs(a) < 1e-9 or x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        w1 = ((gx - t[0, 0]) * (t[2, 1] - t[0, 1]) - (gy - t[0, 1]) * (t[2, 0] - t[0, 0])) / a; w2 = ((t[1, 0] - t[0, 0]) * (gy - t[0, 1]) - (t[1, 1] - t[0, 1]) * (gx - t[0, 0])) / a
        e = .7 / np.sqrt(abs(a)); inside = (w1 >= -1e-6) & (w2 >= -1e-6) & (w1 + w2 <= 1 + 1e-6); fat = (w1 >= -e) & (w2 >= -e) & (w1 + w2 <= 1 + e) & (idx[y0:y1 + 1, x0:x1 + 1] < 0); q = inside | fat
        idx[y0:y1 + 1, x0:x1 + 1][q] = f; BC[y0:y1 + 1, x0:x1 + 1][q] = np.stack([w1, w2], -1)[q]
    yy, xx = np.nonzero(idx >= 0); f = idx[yy, xx]; b1, b2 = BC[yy, xx].T; b = np.stack([1 - b1 - b2, b1, b2], 1)
    P = np.einsum('ij,ijk->ik', b, V[F[f]]); Nn = np.einsum('ij,ijk->ik', b, N[F[f]]); Nn /= np.maximum(np.linalg.norm(Nn, axis=1, keepdims=True), 1e-9); Wp = np.einsum('ij,ijk->ik', b, W[F[f]]); pt = part[f]; tagarr = np.array(tags)[pt]
    body = tagarr == 'body'; size = m.meta['size']; fl = flowdir(m, Wp, P, Nn)
    for i, q in enumerate(parts):                                               # feathers, ears and horns: along the part
        s = pt == i
        if tags[i] in ('body', 'eye') or not s.any(): continue
        c = q['V'] - q['V'].mean(0); a = np.linalg.svd(c, full_matrices=False)[2][0]; a = a if a @ (q['V'][len(q['V']) // 2 - 1] - q['V'][0]) > 0 else -a; d = a - Nn[s] * (Nn[s] @ a)[:, None]; fl[s] = d / np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-6)
    h = np.zeros(len(P)); tone = np.ones(len(P)); ln, freq = m.fur
    if freq: 
        a = lic(P, fl, freq * 2.6 / max(size, .06) ** .55, .035 * size ** .7, 3); b_ = lic(P, fl, freq * 1.5 / max(size, .06) ** .55, .05 * size ** .7, 7); clump = lic(P, fl, freq * .35 / max(size, .06) ** .55, .07 * size ** .7, 9)
        h = (a * .5 + b_ * .5) * ln * .5 + clump * ln * .25; k = min(1, .45 + ln * 110); tone = 1 + ((a - .5) * .20 + (b_ - .5) * .16 + (clump - .5) * .08) * k
    if getattr(m, 'feather', 0):
        # overlapping contour feathers: rows of rounded tips, darker where one slides under the next, fine barbs along them
        q = m.feather; u = (P[:, 2] - .35 * P[:, 1]) * -q; v = np.arctan2(P[:, 0], P[:, 1] - .55 * m.eye[0][1]) * (5 + 26 * size); best = np.zeros(len(P))
        for r_ in (0, 1):
            r = np.floor(u) - r_; vv = v + (r % 2) * .5; cu = u - r - .55; cv = vv - np.floor(vv) - .5; e = np.sqrt((cu / 1.05)**2 + (cv / .62)**2); inside = (e < 1) & (best == 0); best = np.where(inside, 1 - .75 * e**3 + .25 * np.clip(cu, 0, 1), best)
        a = lic(P, fl, 520 / max(size, .2) ** .3, .010, 3); head = Wp[:, m.order.index('head')]; bodyf = np.where(body, 1 - sstep(.3, .7, head), 0); f_ = np.clip(best, 0, 1.2)
        tone = 1 + (a - .5) * .12 + bodyf * (f_ - .72) * .30; h = bodyf * f_ * .0011 * size / .3 + a * .00022
    if getattr(m, 'scales', 0):
        q = m.scales; u = P[:, 2] * q; v = np.arctan2(P[:, 0], P[:, 1]) * 26; r = np.floor(u); v = v + (r % 2) * .5; d = np.hypot(u - r - .5, v - np.floor(v) - .5); s_ = sstep(.62, .30, d); tone = .84 + .20 * s_ + .06 * noise(P, q, 4); h = s_ * .0006
    ao = np.ones(len(P))
    for d in (.03, .075, .16): s_ = m.sdf(P + Nn * d * size * .8); ao *= 1 - .42 * np.clip(1 - s_ / (d * size * .8), 0, 1) * (1.0 if d > .05 else .8)
    ao = np.clip(ao, .30, 1); resid = np.where(body, np.clip(-m.sdf(P), -.01 * size, .01 * size), 0); h = h + resid * .8
    img = np.zeros((S, S)); mask = idx >= 0
    # normal map from the height, in the unwrap's own axes
    H = np.zeros((S, S)); H[yy, xx] = h; Pm = np.zeros((S, S, 3)); Pm[yy, xx] = P
    dist, (iy, ix) = ndimage.distance_transform_edt(~mask, return_indices=True); H = H[iy, ix]
    def dd(A, ax): return (np.roll(A, -1, ax) - np.roll(A, 1, ax)) * .5
    same = lambda ax: (np.roll(idx, -1, ax) >= 0) & (np.roll(idx, 1, ax) >= 0) & mask
    du, dv = dd(Pm, 1), dd(Pm, 0); lu, lv = np.linalg.norm(du, axis=2), np.linalg.norm(dv, axis=2); med = np.median(np.r_[lu[same(1)], lv[same(0)]]); lu = np.clip(lu, med * .4, med * 3); lv = np.clip(lv, med * .4, med * 3)
    jump = (np.linalg.norm(np.roll(Pm, -1, 1) - np.roll(Pm, 1, 1), axis=2) > med * 8) | (np.linalg.norm(np.roll(Pm, -1, 0) - np.roll(Pm, 1, 0), axis=2) > med * 8) | ~same(0) | ~same(1)
    nx = np.where(jump, 0, -dd(H, 1) / lu); ny = np.where(jump, 0, dd(H, 0) / lv); nx, ny = np.clip(nx, -1.1, 1.1), np.clip(ny, -1.1, 1.1); nz = 1 / np.sqrt(nx**2 + ny**2 + 1); nm = np.stack([nx * nz, ny * nz, nz], 2) * .5 + .5; nm = nm[iy, ix]
    Image.fromarray((nm * 255 + .5).astype('uint8')).save(f'{OUT}/Textures/{name}_n.jpg', quality=90)
    WD = {n: Wp[:, i] for i, n in enumerate(m.order)}
    for v in getattr(m, 'variants', ['']):
        c = np.zeros((len(P), 3))
        for tag in set(tags):
            s = tagarr == tag
            if tag == 'eye': continue
            c[s] = m.coat(P[s], Nn[s], {k: q[s] for k, q in WD.items()}, tag, v)
        s = tagarr == 'eye'; e, r = m.eye; out = (np.abs(P[s, 0]) - e[0]) / r; iris = np.array(getattr(m, 'iris', [.13, .07, .035])); side = np.hypot(P[s, 1] - e[1], P[s, 2] - e[2]) / r; pup = side * (1 if not getattr(m, 'slit', 0) else 1) ; slit = np.hypot((P[s, 1] - e[1]) * .55, (P[s, 2] - e[2]) * 2.0) / r if getattr(m, 'slit', 0) else np.hypot((P[s, 1] - e[1]) * 2.1, (P[s, 2] - e[2]) * .8) / r if getattr(m, 'bar', 0) else side      # cats: upright slit, sheep and goats: lying bar
        small = .52 if name in species.BIRDS else .50 if name in ('cat', 'dog', 'fox') else .62; ec = mix(np.tile(iris, (s.sum(), 1)), [.012, .010, .010], sstep(small, small - .09, slit)); ec = mix(ec, [.06, .045, .035], sstep(.86, .97, side)); c[s] = ec
        c = c * np.where(tagarr == 'eye', 1, tone)[:, None]; dark = np.where(tagarr == 'eye', 1, ao)[:, None]; c = c * (.45 + .55 * dark) ** np.array([.9, 1.0, 1.08])
        I = np.zeros((S, S, 3)); I[yy, xx] = np.clip(c, 0, 1); I = I[iy, ix]; Image.fromarray((I * 255 + .5).astype('uint8')).save(f'{OUT}/Textures/{name}{"_" + v if v else ""}_d.jpg', quality=91)

# ------------------------------------------------------------------------------------------------ poses, far meshes, FBX
def quat(q):
    x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def skin(V, W, names, pose, rig, N=None):
    """pose[bone] = [px, py, pz, qx, qy, qz, qw]: rotation from rest and position of the joint, game space."""
    out = np.zeros_like(V); no = np.zeros_like(V)
    for i, n in enumerate(names):
        w = W[:, i:i + 1]
        if w.max() <= 0: continue
        p = np.array(pose[n]); R = quat(p[3:]); out += w * ((V - rig[n]['head']) @ R.T + p[:3])
        if N is not None: no += w * (N @ R.T)
    return out if N is None else (out, no / np.maximum(np.linalg.norm(no, axis=1, keepdims=True), 1e-9))

def groups(d):
    """Which triangles go into which object: near (body + eyes), folded wings, spread wings."""
    t = np.array(d['tags'])[d['part']]; bird = np.isin(t, ['wing', 'wingc']).any()
    if not bird: return dict(near=np.ones(len(t), bool))
    return dict(near=~np.isin(t, ['wing', 'wingc', 'wingf']), wings=np.isin(t, ['wing', 'wingc']), folded=t == 'wingf')

def sub(d, sel):
    F = d['F'][sel]; u, inv = np.unique(F, return_inverse=True); return d['V'][u], inv.reshape(-1, 3), d['W'][u], d['uv'][sel], d['N'][u], (np.array(d['tags'])[d['part'][sel]] == 'eye').astype(int)

def meta(path, kind):
    g = hashlib.md5(('mazraa-animals/' + os.path.basename(path)).encode()).hexdigest()
    if os.path.exists(path + '.meta'): return
    if kind == 'fbx':
        src = open(ROOT + '/Assets/Resources/Models/cow.fbx.meta').read().replace('materialImportMode: 2', 'materialImportMode: 0')   # animations stay 'imported' though there are none: without that Unity drops the skin
    else: src = open(ROOT + '/Assets/Resources/Look/Textures/' + ('sand_n.jpg.meta' if path.endswith('_n.jpg') else 'sand_d.jpg.meta')).read()
    import re; open(path + '.meta', 'w').write(re.sub(r'guid: \w+', 'guid: ' + g, src, count=1))

def export(name):
    import bpy
    reset(); d = pickle.load(open(f'{WORK}/{name}.pkl', 'rb')); rig = json.load(open(f'{WORK}/{name}.rig.json')); poses = json.load(open(f'{WORK}/{name}.poses.json')); names = d['names']; bn = ['b_' + n for n in names]
    mats = [bpy.data.materials.new('fur'), bpy.data.materials.new('eye')]; arm = bpy.data.armatures.new('Rig'); ao = bpy.data.objects.new('Rig', arm); bpy.context.scene.collection.objects.link(ao); bpy.context.view_layer.objects.active = ao; bpy.ops.object.mode_set(mode='EDIT')
    for k, q in rig.items():
        e = arm.edit_bones.new('b_' + k); e.head = B2 @ np.array(q['head']); t = B2 @ np.array(q['tail']); e.tail = t if np.linalg.norm(t - np.array(e.head)) > 1e-4 else np.array(e.head) + [0, 0, .01]
    for k, q in rig.items():
        if q['parent']: arm.edit_bones['b_' + k].parent = arm.edit_bones['b_' + q['parent']]
    bpy.ops.object.mode_set(mode='OBJECT'); count = {}
    def put(ob, skinned, two=False):
        ob.data.materials.append(mats[0]); 
        if two: ob.data.materials.append(mats[1])
        ob.parent = ao
        if skinned: md = ob.modifiers.new('Armature', 'ARMATURE'); md.object = ao
        ob.data.calc_loop_triangles(); count[ob.name] = len(ob.data.loop_triangles)
    G = groups(d); bird = len(G) > 1; far_src = None
    for g, sel in G.items():
        V, F, W, uv, N, mt = sub(d, sel); put(bmesh_obj(f'{name}_{g}', V, F, W, bn, uv, mt, N), True, g == 'near')
    def lod(sel, tris, label):
        V, F, W, uv, N, mt = sub(d, sel); ob = bmesh_obj('t_' + label, V, F, W, bn, uv); decimate(ob, tris); r = read(ob, bn); bpy.data.objects.remove(ob); return r
    t = np.array(d['tags'])[d['part']]
    V, F, W, uv, _ = lod(G['near'], TRIS[name][1], 'mid'); put(bmesh_obj(f'{name}_mid', V, F, W, bn, uv), True)
    groundsel = ~np.isin(t, ['wing', 'wingc']); stand = lod(groundsel, TRIS[name][2], 'far'); air = lod(~np.isin(t, ['wingf', 'wingc']), int(TRIS[name][2] * 1.4), 'air') if bird else None
    for pn, pose in poses.items():
        if not pn.startswith('far_'): continue
        V, F, W, uv, _ = air if 'fly' in pn else stand; Vp = skin(V, W, names, pose, rig); put(bmesh_obj(f'{name}_far{pn[4:]}', Vp, F, None, None, uv), False)
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}.fbx', use_selection=False, object_types={'ARMATURE', 'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_anim=False, add_leaf_bones=False, mesh_smooth_type='OFF', use_mesh_modifiers=False, use_tspace=False, path_mode='STRIP')
    meta(f'{OUT}/{name}.fbx', 'fbx')
    for f in os.listdir(OUT + '/Textures'):
        if f.startswith(name + '_') and f.endswith('.jpg'): meta(f'{OUT}/Textures/{f}', 'tex')
    rp = ROOT + '/Tests/Headless/AnimalRigs.json'; R = json.load(open(rp)) if os.path.exists(rp) else {}; R[name] = rig; json.dump(R, open(rp, 'w'), indent=0, sort_keys=True)
    print(name, count, os.path.getsize(f'{OUT}/{name}.fbx') // 1024, 'KB', flush=True)

if __name__ == '__main__':
    todo = sys.argv[2:] or list(species.ALL)
    for n in todo:
        try: (mesh if sys.argv[1] == 'mesh' else export)(n)
        except Exception: import traceback; traceback.print_exc(); print('FAILED', n)
