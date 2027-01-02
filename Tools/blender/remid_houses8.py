"""Far levels of the Delta houses and the street fronts: built again from plain boxes, the near model painted onto them. python3 remid_houses8.py NAME..."""
import sys, os; names = sys.argv[1:]; sys.argv = [sys.argv[0], 'none']; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_houses8 as H
from build_houses8 import *
H.soft_box = lambda name, size, loc=(0, 0, 0), mat=None, bevel=0, rot=(0, 0, 0), cuts=0: box(name, size, loc, mat, rot=rot)
_shell, _cyl, _lathe, _tube = H.shell, H.cyl, H.lathe, H.tube
def _coarse(*a, **k):
    a = list(a)
    if len(a) > 11: a[11] = 3.0
    else: k['cell'] = 3.0
    return _shell(*a, **k)
H.shell = _coarse
H.cyl = lambda n, r, h, loc=(0, 0, 0), mat=None, segs=12, **k: _cyl(n, r, h, loc, mat, min(segs, 8 if r > .2 else 5), **k)
H.lathe = lambda n, p, loc=(0, 0, 0), mat=None, segs=12, **k: _lathe(n, p, loc, mat, min(segs, 12 if n in ('zir', 'tk') else 6), **k)
H.tube = lambda n, p, r, mat=None, segs=6, **k: _tube(n, p, r, mat, 3, **k)


def built(name, top):
    c = dict(SPEC[name]); c['name'] = name; b, main = H.KINDS[c['kind']](c); P = [o for o in b.P if o.data.polygons and level(o) <= top]
    if top == 0: P = [o for o in P if o.name.split('.')[0] not in ('sk', 'bk', 'hay', 'col', 'bnd', 'cor', 'cap') or c['kind'] == 'delta']
    return join([dup(o) for o in P], name + '_LOD%d' % (2 - top))


for n in names:
    d = os.path.join(OUT, 'House'); T = os.path.join(d, 'Textures'); fx = os.path.join(d, n + '.fbx'); out = {}
    for lv, top in ((1, 1), (2, 0)):
        reset(); o = built(n, top)
        for x in list(bpy.data.objects):
            if x != o: bpy.data.objects.remove(x, do_unlink=True)
        out[lv] = (tuple(tuple(v.co) for v in o.data.vertices), [tuple(p.vertices) for p in o.data.polygons], [p.use_smooth for p in o.data.polygons])
    reset(); bpy.ops.import_scene.fbx(filepath=fx)
    for x in list(bpy.data.objects):
        if not x.name.endswith('_LOD0'): bpy.data.objects.remove(x, do_unlink=True)
    hi = bpy.data.objects[n + '_LOD0']; apply(hi); hi.data.materials.clear(); hm = final_material(n, [os.path.join(T, n + e) for e in ('_d.jpg', '_n.jpg', '_m.png')]); hi.data.materials.append(hm); hi.data.uv_layers[0].name = 'UVMap'
    mats = {n: guid(os.path.relpath(os.path.join(d, 'Materials', n + '.mat'), ROOT))}; L = [hi]; S = 1024 if n[0] in 'FB' else 2048
    for lv, z, cage, fn in ((1, S, .03, n + '_mid'), (2, S // 2, .2, n + '_far')):
        V, F, sm = out[lv]; me = bpy.data.meshes.new(n); me.from_pydata(V, [], F); me.materials.append(hm); o = bpy.data.objects.new(n + '_LOD%d' % lv, me); bpy.context.scene.collection.objects.link(o)
        if lv == 2 and tris(o) > 1200: sel([o]); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = 1200 / tris(o); bpy.ops.object.modifier_apply(modifier='d')
        g, p = save_textures(T, fn, *low_bake(o, hi, z, cage))
        for q in p: android(q + '.meta', z // 4)
        mats[fn] = mat_file(os.path.join(d, 'Materials', fn + '.mat'), fn, *g); o.data.materials.clear(); o.data.materials.append(final_material(fn, p)); L.append(o)
    for x in bpy.data.materials: x.name = 'old'
    for o, k in zip(L, ('', '_mid', '_far')): o.data.materials[0].name = n + k          # the names the .meta maps
    export_fbx(L, fx); fbx_meta(fx, mats, (.2, .06, .006)); print('REMID', n, [tris(o) for o in L], [tuple(round(v, 2) for v in (Vector(o.bound_box[6]) - Vector(o.bound_box[0]))) for o in L], flush=True)
    if os.environ.get('PIC'):
        for i, o in enumerate(L): o.location.x = i * 10.5
        H.stuff = lambda name, src, size, col, *a, **k: flat(name, col); studio('/tmp/h8/m_%s.jpg' % n, (10, -15, 2), (10.5, 0, 2.5 if n[0] == 'D' else 1.6), res=(1400, 480), spp=12)
