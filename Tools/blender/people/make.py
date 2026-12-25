"""Builds the people of Mazraa: parts (head, hands, feet, robes, headwear, hair, beards, work clothes, shoes), bodies (faces, ages), clips and texture atlases
-> Assets/Resources/People/people.bytes + PNG atlases, read by Scripts/People/PeopleData.cs.
Sources: MakeHuman base mesh, morphs, skins, hair, two shirts, shoes (CC0) and Quaternius' Universal Animation Library (CC0); clothes and farm clips are ours.
python3 make.py garments|textures|write   (each step caches in WORK)"""
import sys, os, pickle, struct, json
import numpy as np
from PIL import Image, ImageFilter
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter, map_coordinates
import mh, rig, cloth, view, anim
from mh import B, BONES, PARENT

WORK = os.environ.get('WORK', '/tmp/people/work'); S = mh.S
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..')); OUT = ROOT + '/Assets/Resources/People'
AT = 2048
norm = rig.norm

base = mh.Base(); bi = np.array(sorted({i for f in base.body for i in base.f[f]})); mp = np.full(len(base.v), -1); mp[bi] = np.arange(len(bi))
T = view.tri([[mp[i] for i in base.f[f]] for f in base.body]); Tuv = view.tri([base.ft[f] for f in base.body]); W = base.w[bi]


def body(**k):
    """Posed body in metres, feet on y = 0: all base verts, joints."""
    v = base.relax_hands(base.morph(**k)) / 10; j = base.rest(v * 10) / 10; y0 = v[bi, 1].min(); v[:, 1] -= y0; j[:, 1] -= y0; raw = v.copy(), j.copy(); v, j = rig.to_rest(v, base.w_all, j); y0 = v[bi, 1].min(); v[:, 1] -= y0; j[:, 1] -= y0; return v, mh.skirt_joints(j)


# helper vertices (eyes, lashes...) carry no weights in the default file: give them the weights of the nearest body vertex
_t = cKDTree(base.v[bi]); _k = _t.query(base.v)[1]; base.w_all = np.where(base.w.sum(1, keepdims=True) > .5, base.w, W[_k])

REF = {'M': dict(sex='male', age=.3), 'F': dict(sex='female', age=.25)}


# ---------------------------------------------------------------- thinning
def decimate(v, t, luv, target):
    """Blender's collapse decimation, keeps UV seams. luv per corner (nt,3,2)."""
    import bpy
    if len(t) <= target: return v, t, luv
    me = bpy.data.meshes.new('d'); me.from_pydata(v.tolist(), [], t.tolist()); l = me.uv_layers.new(name='u'); l.data.foreach_set('uv', luv.reshape(-1).astype(np.float32)); o = bpy.data.objects.new('d', me); bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / len(t); m.use_collapse_triangulate = True
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); q = e.to_mesh(); V = np.zeros(len(q.vertices) * 3, np.float32); q.vertices.foreach_get('co', V); I = np.zeros(len(q.loops), np.int32); q.loops.foreach_get('vertex_index', I); U = np.zeros(len(q.loops) * 2, np.float32); q.uv_layers[0].data.foreach_get('uv', U)
    assert len(I) == 3 * len(q.polygons); r = V.reshape(-1, 3).astype(float), I.reshape(-1, 3).astype(np.int32), U.reshape(-1, 3, 2).astype(float); e.to_mesh_clear(); bpy.data.objects.remove(o); bpy.data.meshes.remove(me); return r


def unweld(v, t, luv):
    """Corner UVs -> one vertex per (position, uv). Returns v, t, uv, weld ids."""
    key = np.concatenate([t.reshape(-1, 1).astype(float), np.round(luv.reshape(-1, 2), 5)], 1); u, inv = np.unique(key, axis=0, return_inverse=True); w = u[:, 0].astype(int); return v[w], inv.reshape(-1, 3).astype(np.int32), u[:, 1:], w


def near(q, k, src, soft): d, i = src.query(q, k); w = 1 / (d ** 2 + soft ** 2) ** (2 if soft < .01 else 1.5); return i, w / w.sum(1, keepdims=True)


def smooth_vals(a, t, n, k=.5):
    e, _ = cloth.edges(t); c = np.maximum(np.bincount(e.ravel(), minlength=len(a)), 1)[:, None]
    for _ in range(n): s = np.zeros_like(a); np.add.at(s, e[:, 0], a[e[:, 1]]); np.add.at(s, e[:, 1], a[e[:, 0]]); a = a + (s / c - a) * k
    return a


# ---------------------------------------------------------------- atlas layout (pixels from the top left of a 2048 atlas)
R = {  # part image: (atlas, x, y, w, h)
    'thobe': ('a', 0, 0, 1365, 682), 'galabeya': ('a', 0, 683, 1365, 682), 'abaya': ('a', 0, 1366, 1365, 682), 'bisht': ('a', 1366, 0, 682, 682), 'hijab': ('a', 1366, 683, 682, 480), 'tarha': ('a', 1366, 1164, 682, 620), 'collar': ('a', 1366, 1790, 256, 64), 'plain': ('a', 1640, 1790, 64, 64),
    'shemagh': ('b', 0, 0, 1024, 512), 'ghutra': ('b', 1024, 0, 1024, 512), 'suit01': ('b', 0, 512, 768, 768), 'suit03': ('b', 768, 512, 768, 768), 'shoes04': ('b', 1536, 512, 384, 384), 'shoes01': ('b', 1536, 896, 384, 384),
    'turban': ('b', 0, 1280, 1024, 320), 'taqiyah': ('b', 0, 1600, 400, 400), 'wrap': ('b', 1024, 1280, 1024, 320), 'eyes': ('b', 1920, 512, 128, 128), 'eyes2': ('b', 1920, 640, 128, 128), 'straw': ('b', 400, 1600, 400, 400),
    'swatch': ('b', 1024, 1600, 512, 256)}
SW = {n: (i % 4, i // 4) for i, n in enumerate(('agal', 'leather', 'sole', 'wood', 'metal', 'cream', 'jute', 'plastic'))}


def place(name, uv):
    """0..1 in the part image (v up) -> atlas uv."""
    a, x, y, w, h = R[name]; q = np.clip(uv, .002, .998); return np.stack([(x + q[..., 0] * w) / AT, 1 - (y + (1 - q[..., 1]) * h) / AT], -1)


def swatch(n, uv): c, r = SW[n]; return place('swatch', np.stack([(c + .06 + .88 * (uv[..., 0] % 1.0001)) / 4, 1 - (r + .06 + .88 * (1 - uv[..., 1] % 1.0001)) / 2], -1))


def panels(rest, t, wide, y0, tall, two=True):
    """Front and back pattern pieces: planar UV, front on the left. wide / tall metres of one piece."""
    n = np.cross(rest[t[:, 1]] - rest[t[:, 0]], rest[t[:, 2]] - rest[t[:, 0]]); z = n[:, 2] / np.maximum(np.linalg.norm(n, axis=1), 1e-12)
    adj = {}; c = rest[t].mean(1); k = cKDTree(c); _, i = k.query(c, 12); front = z[i].mean(1) > 0
    u = rest[t][:, :, 0] / wide + .5; vv = (rest[t][:, :, 1] - y0) / tall; u = np.where(front[:, None], u * .5, (1 - u) * .5 + .5); return np.stack([u, vv], -1), front


# ---------------------------------------------------------------- garments on the two reference bodies
def arms_down(neck):
    """The dressed man with hanging arms: the head cloth is dropped over him, so its ends hang and do not stand off like wings."""
    keep = rig.ARM; rig.ARM = np.array([.21, -.977, .03]); v, j = body(**REF['M']); rig.ARM = keep; sd = cloth.Sdf(v[bi], T); sd.soften(neck - .04)
    return cloth.over(sd, cloth.robe(sd, j, B, neck=neck + .004, neck_r=.060, sleeve=(.078, .050), ease=.02, skirt=.180, flare=.262, steps=1))


def garments():
    out = {}; refs = {}
    for r in 'MF':
        v, j = body(**REF[r]); refs[r] = (v, j); vb = v[bi]; hv = vb[W[:, 5] > .5]; top = hv[:, 1].max(); zc = (hv[:, 2].min() + hv[:, 2].max()) / 2; front = hv[(hv[:, 1] > top - .09) & (hv[:, 1] < top - .05), 2].max(); sd = cloth.Sdf(vb, T); neck = j[B['Neck']][1]; raw = cloth.over(sd, dict(field=np.full_like(sd.g, 9)), 0); sd.soften(neck - .04)
        sheet = lambda g, name, wide, y0, tall: out.__setitem__(name, dict(ref=r, v=g['v'], t=g['t'], rest=g['rest'], luv=panels(g['rest'], g['t'], wide, y0, tall)[0], img=name))
        if r == 'M':
            tob = cloth.robe(sd, j, B, neck=neck + .004, neck_r=.060, sleeve=(.078, .050), ease=.015, skirt=.180, flare=.262, bend=.03, size=1.03, armk=.018, foldk=.018); sheet(tob, 'thobe', 1.5, 0, 1.56)
            gal = cloth.robe(sd, j, B, neck=neck - .002, neck_r=.066, flare=.35, skirt=.215, ease=.022, sleeve=(.092, .105), wrist=.03, size=1.03, bend=.03, vneck=.085, foldk=.026, armk=.03, seed=4); sheet(gal, 'galabeya', 1.5, 0, 1.56)
            o1 = cloth.over(sd, tob); o1.g = np.minimum(o1.g, cloth.over(sd, gal, .0).g + .012)
            o = cloth.over(sd, tob, .012); bs = cloth.robe(o, j, B, hem=.07, neck=neck + .0, neck_r=.095, flare=.37, skirt=.25, ease=.02, sleeve=(.13, .16), wrist=.10, size=1.02, bend=.03, foldk=.022, armk=.05, seed=8, steps=1)
            c = bs['v'][bs['t']].mean(1); gapw = .055 + .10 * np.clip((1.45 - c[:, 1]) / 1.4, 0, 1); bs_ = dict(field=bs['field'] + .010); k = ~((abs(c[:, 0]) < gapw) & (c[:, 2] > 0)); v2, t2, u = cloth.clean(bs['v'], bs['t'][k]); v2 = cloth.relax(cloth.even(v2, t2), t2, 2, .4, np.unique(cloth.boundary(t2))); rs = v2.copy(); be = cloth.boundary(t2); bd = np.unique(be)
            pin = bd[(v2[bd, 1] > neck - .06)]; x = cloth.sim(v2, t2, o, pin=pin, size=1.01, bend=.03, steps=110, thick=.008, fric=.6); x = cloth.level(x, np.array([0, 0, j[0][2]]), .075); bs = dict(v=x, t=t2, rest=rs); sheet(bs, 'bisht', 1.7, 0, 1.56)
            o1 = cloth.over(o1, bs_); ac = np.array([0, top - .058, zc - .010]); an = norm(np.array([0, 1, -.15])); sc = cloth.triangle_scarf(arms_down(neck), j, B, top, front + .026, agal=(ac, an, None)); P = sc['flat']
            out['scarf'] = dict(ref=r, v=sc['v'], t=sc['t'], rest=sc['rest'], luv=np.stack([P[:, 0] / 1.32 + .5, 1 - P[:, 1] / .67], 1)[sc['t']], img='ghutra', two=True)
            ag = cloth.ring(raw, ac, an, .0125, r=.0062); out['agal'] = dict(ref=r, v=ag['v'], t=ag['t'], luv=ag['uv'][ag['t']], img='sw:agal')
            tc = np.array([0, top - .066, zc - .012]); tn = norm(np.array([0, 1, -.24])); tu = cloth.turban(raw, tc, tn, thick=.034, height=.10, wraps=4.6, seg=64, rows=24); out['turban'] = dict(ref=r, v=tu['v'], t=tu['t'], luv=tu['uv'][tu['t']], img='turban')
            cp = cloth.cap(raw, tc - tn * .012, tn, off=.016, puff=.020); capuv = lambda g, c: np.stack([(g['v'][:, 0]) / .24 + .5, -(g['v'][:, 2] - c[2]) / .24 + .5], 1)[g['t']]; out['turbancap'] = dict(ref=r, v=cp['v'], t=cp['t'], luv=capuv(cp, tc), img='taqiyah')
            kc = np.array([0, top - .070, zc]); kn = norm(np.array([0, 1, -.26])); cp = cloth.cap(raw, kc, kn, off=.0095, puff=.004); out['taqiyah'] = dict(ref=r, v=cp['v'], t=cp['t'], luv=capuv(cp, kc), img='taqiyah')
        else:
            ab = cloth.robe(sd, j, B, neck=neck + .004, neck_r=.058, flare=.35, skirt=.205, ease=.022, sleeve=(.080, .098), wrist=.0, size=1.03, bend=.03, foldk=.024, armk=.02); sheet(ab, 'abaya', 1.4, 0, 1.45); o1 = cloth.over(sd, ab, .006)
            f = hv[(abs(hv[:, 0]) < .012) & (hv[:, 2] > hv[:, 2].max() - .05)]; chin = f[:, 1].min(); fc = (np.array([0, chin + .078, zc - .012]), .062, .086)
            for n, ln, wd in (('hijab', .20, .75), ('tarha', .36, 1.0)):
                g = cloth.veil(o1, j, B, top, chin, fc, length=ln, width=wd); y1 = top + .03; y0 = neck - ln - .06; sheet(g, n, .56, y0, y1 - y0)
    # collar of the thobe: a stand-up band
    v, j = refs['M']; g = out['thobe']; be = np.unique(cloth.boundary(g['t'])); p = g['v'][be]; nk = j[B['Neck']]; k = (np.hypot(p[:, 0], p[:, 2] - nk[2]) < .10) & (p[:, 1] > nk[1] - .09); p = p[k]; th = np.arctan2(p[:, 0], p[:, 2] - nk[2] - .0); o = np.argsort(th); seg = 28; q = np.linspace(-np.pi, np.pi, seg + 1); f = lambda c: np.interp(q, np.r_[th[o] - 2 * np.pi, th[o], th[o] + 2 * np.pi], np.r_[c[o], c[o], c[o]])
    ring_ = np.stack([f(p[:, 0]), f(p[:, 1]), f(p[:, 2])], 1); 
    for _ in range(4): ring_[1:-1] = ring_[1:-1] * .5 + (ring_[:-2] + ring_[2:]) * .25; ring_[0] = ring_[-1] = (ring_[1] + ring_[-2]) / 2
    ce = np.array([0, 0, nk[2] + .004]); rows = []; prof = [(-.010, .001, 0), (.0, .003, .15), (.030, -.004, .85), (.031, -.008, 1)]
    for dy, dr, vv in prof: d = ring_ - ce; d[:, 1] = 0; d = norm(d); rows.append(ring_ + d * dr + [0, dy, 0])
    V = np.concatenate(rows); idx = np.arange(len(V)).reshape(len(prof), seg + 1); t = np.concatenate([np.stack([idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel()], 1), np.stack([idx[:-1, :-1].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()], 1)]); uv = np.stack([np.tile(np.arange(seg + 1) / seg, len(prof)), np.repeat([p_[2] for p_ in prof], seg + 1)], 1)
    out['collar'] = dict(ref='M', v=V, t=t.astype(np.int32), luv=uv[t], img='collar')
    pickle.dump((out, refs), open(WORK + '/garments.pkl', 'wb')); return out, refs


# ---------------------------------------------------------------- parts made from the base mesh and MakeHuman assets
def base_faces(sel): return T[sel], base.vt[Tuv[sel]]


SKIN_HEAD = (.625, .143, .372, .69); SKIN_HF = (.015, .002, .755, .20)   # u0, v0, du, dv in the MakeHuman layout
HEAD_PX, HF_PX = (0, 0, 456, 836), (0, 838, 512, 186)


def skin_uv(uv, head):
    """MakeHuman uv -> uv inside one 512 x 1024 skin tile (tile 0 of the 4 x 2 atlas)."""
    r, p = (SKIN_HEAD, HEAD_PX) if head else (SKIN_HF, HF_PX); a = (uv[..., 0] - r[0]) / r[2]; b = 1 - (uv[..., 1] - r[1]) / r[3]; return np.stack([(p[0] + a * p[2]) / AT, 1 - (p[1] + b * p[3]) / AT], -1)


def asset(path, v):
    """Fitted MakeHuman asset: verts, triangles, corner uv."""
    pos, vt, f, ft, idx, w = mh.fit(path, v * 10); return pos / 10, view.tri(f), vt[view.tri(ft)], idx, w


def body_parts(refs):
    v, j = refs['M']; vb = v[bi]; n = view.vnormals(vb, T); vis = cloth.ao(vb, T, n, dirs=60, res=900); w = W[T].mean(1); c = vb[T].mean(1); out = {}
    hw = w[:, 4] + w[:, 5]; seen = vis[T].max(1) > .02; ny = j[B['Neck']][1]
    s = np.nonzero((hw > .5) & seen & (c[:, 1] > ny - .035) & ((np.hypot(c[:, 0], c[:, 2] - j[B["Neck"]][2]) < .11) | (w[:, 5] > .5)))[0]; t, u = base_faces(s)
    # the skin in the neck opening of a galabeya: breast bone and collar, painted with the tone of the neck beside it
    nz = j[B['Neck']][2]; ch = np.nonzero((c[:, 1] <= ny - .035) & (c[:, 1] > ny - .19) & (abs(c[:, 0]) < .105) & (c[:, 2] > nz - .02) & seen)[0]; tc = T[ch]; lowv = np.unique(t[(vb[t][:, :, 1].mean(1) < ny) & (vb[t][:, :, 2].mean(1) > nz)]); uvv = np.zeros((len(vb), 2)); uvv[t.reshape(-1)] = u.reshape(-1, 2); q = vb[tc].reshape(-1, 3) * [1, 0, 0] + [0, vb[lowv][:, 1].mean() + .012, vb[lowv][:, 2].max()]; uc = uvv[lowv][cKDTree(vb[lowv]).query(q)[1]].reshape(-1, 3, 2)
    out['head'] = dict(t=np.concatenate([t, tc]), luv=skin_uv(np.concatenate([u, uc]), True))
    for side in ('Left', 'Right'):
        a = [B[side + x] for x in ('Hand', 'Fingers', 'Thumb')]; el, wr = j[B[side + 'LowerArm']], j[B[side + 'Hand']]; d = norm(wr - el); k = (w[:, a].sum(1) > .5) | ((w[:, B[side + 'LowerArm']] > .3) & ((c - wr) @ d > -.052)); out.setdefault('_h', []).append(np.nonzero(k & seen)[0])
        k = (w[:, B[side + 'Foot']] + w[:, B[side + 'Toes']] > .5) | ((w[:, B[side + 'LowerLeg']] > .3) & (c[:, 1] < .34)); out.setdefault('_f', []).append(np.nonzero(k & seen)[0])
    for k, n_ in (('_h', 'hands'), ('_f', 'feet')): t, u = base_faces(np.concatenate(out.pop(k))); out[n_] = dict(t=t, luv=skin_uv(np.where(u[..., 1:] > .5, .1, u), False))
    for n_, p in out.items():
        x, t, u = cloth.clean(vb, p['t'], False)[:3]
        if n_ == 'hands':   # the wrist narrows inside the sleeve, so the skin never comes through a cuff
            for side in ('Left', 'Right'): el, wr = j[B[side + 'LowerArm']], j[B[side + 'Hand']]; d = norm(wr - el); al = (x - wr) @ d; m = (x[:, 0] * wr[0] > 0); ax = wr + np.outer(al, d); k_ = 1 - .42 * np.clip(-al / .045, 0, 1); x = np.where(m[:, None], ax + (x - ax) * k_[:, None], x)
        if n_ == 'feet':   # and the shin narrows under the hem
            for side in ('Left', 'Right'): f_ = j[B[side + 'Foot']]; m = (x[:, 0] * f_[0] > 0); k_ = 1 - .22 * np.clip((x[:, 1] - .13) / .06, 0, 1); ax = np.stack([np.full(len(x), f_[0]), x[:, 1], np.full(len(x), f_[2])], 1); x = np.where(m[:, None], ax + (x - ax) * k_[:, None], x)
        p.update(ref='M', v=x, t=t, img='skin')
    return out


def beard_region(refs):
    """Face area for beards: density 0..1 per texel is painted in the head uv; the patch is every face with some density."""
    v, j = refs['M']; vb = v[bi]; return vb


def face_marks(vb):
    """Landmarks on the shared rest pose from the vertex groups: chin, mouth, nose base, ear height."""
    c = vb[(abs(vb[:, 0]) < .004) & (W[:, 5] > .6)]; c = c[c[:, 2] > c[:, 2].max() - .06]; tip = c[c[:, 2].argmax()]; return tip


# ---------------------------------------------------------------- textures
def uvmap(t, uv, attr, w, h):
    """Raster per-vertex-corner attributes in uv space -> image (h, w, k), mask."""
    sv = np.stack([uv[..., 0] * w, (1 - uv[..., 1]) * h, np.zeros(uv.shape[:-1]), np.ones(uv.shape[:-1])], -1).reshape(-1, 4); tt = np.arange(len(sv)).reshape(-1, 3); z, i, b = view.raster(sv, tt, w, h); s = i >= 0; A = attr.reshape(len(tt), 3, -1); k = i[s]; b1 = b[0::2][s][:, None]; b2 = b[1::2][s][:, None]
    o = np.zeros((w * h, A.shape[2])); o[s] = A[k, 0] * (1 - b1 - b2) + A[k, 1] * b1 + A[k, 2] * b2; return o.reshape(h, w, -1), s.reshape(h, w)


def spread(img, mask, n=8):
    """Grow colours past the uv edges so mip maps do not bleed."""
    from scipy.ndimage import distance_transform_edt
    if mask.all(): return img
    ix = distance_transform_edt(~mask, return_distances=False, return_indices=True); return img[tuple(ix)]


if __name__ == '__main__':
    st = sys.argv[1]
    if st == 'garments':
        import time; t0 = time.time(); g, r = garments(); print(time.time() - t0, {k: (len(x['v']), len(x['t'])) for k, x in g.items()})
    else:
        import build; getattr(build, st)()
