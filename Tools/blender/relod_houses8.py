"""Fewer triangles in the far levels of finished houses, same sheets: python3 relod_houses8.py NAME lod1 lod2 ..."""
import sys, os, shutil; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mzlib import *
from mathutils import kdtree
import statistics
a = sys.argv[1:]


def shutters(obs):
    """The slats are gone in the far levels: their dark backing takes the paint of the stile beside it."""
    bm = bmesh.new(); bm.from_mesh(obs[0].data); L = bm.loops.layers.uv.active; seen = set(); backs = []; stiles = []
    for v0 in bm.verts:
        if v0 in seen: continue
        st = [v0]; seen.add(v0); isl = []
        while st:
            v = st.pop(); isl.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in seen: seen.add(w); st.append(w)
        fs = {f for v in isl for f in v.link_faces}; e = [x.calc_length() for v in isl for x in v.link_edges]
        if len(isl) == 8 and abs(min(e) - .006) < .0008 and max(e) > .6: backs += [(f.calc_center_median().copy(), f.normal.copy(), v0.co.copy()) for f in fs if f.calc_area() > .05]
        elif 16 <= len(isl) <= 30 and .9 < max((p.co - q.co).length for p in isl[:6] for q in isl) < 2.3:
            big = max(fs, key=lambda f: f.calc_area()); w = big.calc_area() / max(x.calc_length() for x in big.edges)
            if w < .06: stiles.append((big.calc_center_median().copy(), sum((l[L].uv for l in big.loops), big.loops[0][L].uv * 0) / len(big.loops)))
    n = 0
    if backs and stiles:
        bf = [f for f in bm.faces]
        ks = kdtree.KDTree(len(stiles)); [ks.insert(c, i) for i, (c, u) in enumerate(stiles)]; ks.balance(); kb = kdtree.KDTree(len(backs)); [kb.insert(c, i) for i, (c, *_ ) in enumerate(backs)]; kb.balance()
        for o in obs[1:]:
            uv = o.data.uv_layers.active.data
            for p in o.data.polygons:
                c, i, d = kb.find(p.center)
                if d is None or d > .6: continue
                q = [o.data.vertices[v].co for v in p.vertices]
                if max(abs((x - backs[i][0]).dot(backs[i][1])) for x in q) < .009 and abs(p.normal.dot(backs[i][1])) > .95:
                    u = stiles[ks.find(p.center)[1]][1]; n += 1
                    for l in p.loop_indices: uv[l].uv = u
    bm.free(); print('shutters', len(backs), 'stiles', len(stiles), 'faces', n)


for n, g1, g2 in zip(a[::3], a[1::3], a[2::3]):
    bpy.ops.wm.read_factory_settings(use_empty=True); p = os.path.join(OUT, 'House', n + '.fbx'); bpy.ops.import_scene.fbx(filepath=p); obs = sorted(bpy.data.objects, key=lambda o: o.name); [apply(o) for o in obs]; shutters(obs)
    for o, g in zip(obs[1:], (int(g1), int(g2))):
        apply(o); t = tris(o)
        if t > g: m = o.modifiers.new('d', 'DECIMATE'); m.ratio = g / t; m.use_collapse_triangulate = True; sel([o]); bpy.ops.object.modifier_apply(modifier='d')
    apply(obs[0]); meta = open(p + '.meta').read(); export_fbx(obs, p); open(p + '.meta', 'w').write(meta); print(n, [tris(o) for o in obs], [o.name for o in obs], [m.name for m in obs[0].data.materials])
