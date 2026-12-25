"""carsb_check <Id> ...: reads the exported FBX back; checks names, clean transforms, sizes, wheel positions, triangles, texture files."""
import bpy, sys, json, os, math
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..')) + '/Assets/Resources/Models/Vehicles'
bad = 0
for id in sys.argv[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{ROOT}/{id}/{id}.fbx'); m = json.load(open(f'{ROOT}/{id}/{id}.json')); e = []
    root = bpy.data.objects.get(id); w = {}
    if root is None: e.append('no root')
    for o in bpy.data.objects:
        if o is root: continue
        if max(abs(a) for a in o.rotation_euler) > 1e-3 or max(abs(s - 1) for s in o.scale) > 1e-3: e.append(f'{o.name} has rotation or scale {tuple(o.rotation_euler)} {tuple(o.scale)}')
        if o.name.startswith('Wheel_'): w[o.name] = o.matrix_world.translation
        if o.type == 'MESH' and any(math.isnan(c) for v in o.data.vertices for c in v.co): e.append(o.name + ' NaN')
    vs = [o.matrix_world @ v.co for o in bpy.data.objects if o.type == 'MESH' and o.name.endswith('LOD0') for v in o.data.vertices]
    zmin = min(v.z for v in vs); L = max(v.y for v in vs) - min(v.y for v in vs)
    if abs(zmin) > .02: e.append(f'lowest point {zmin:.3f}')
    for k, p in m['wheels'].items():
        q = w.get('Wheel_' + k)
        if q is None or (q - type(q)((-p[0], -p[2], p[1]))).length > .005: e.append(f'wheel {k} at {q} manifest {p}')
    for t in m['liveries'].values():
        for s in ('Albedo', 'Mask', 'Tint'):
            for r in ('', '_1K'):
                if not os.path.exists(f'{ROOT}/{id}/{t}_{s}{r}.png'): e.append(f'missing {t}_{s}{r}')
    mats = sorted({s.material.name for o in bpy.data.objects if o.type == 'MESH' for s in o.material_slots if s.material}); print(id, 'length %.2f' % L, 'tris', m['triangles'], mats, 'OK' if not e else 'PROBLEMS'); bad += len(e)
    for x in e[:12]: print('   -', x)
sys.exit(1 if bad else 0)
