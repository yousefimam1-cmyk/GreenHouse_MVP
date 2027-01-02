"""The .meta of every house FBX maps the material names that are really in the file (DT2.001 is DT2) to our .mat files."""
import sys, os, re, glob; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mzlib import *
D = os.path.join(OUT, 'House')
for p in sorted(glob.glob(D + '/*.fbx')):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p); m = {}
    for o in bpy.data.objects:
        for x in o.data.materials: b = re.sub(r'\.\d+$', '', x.name); f = os.path.join(D, 'Materials', b + '.mat.meta'); m[x.name] = open(f).read().split('guid: ')[1].split()[0]
    t = open(p + '.meta').read(); a = t.index('  externalObjects:'); e = t.index('  materials:')
    t = t[:a] + '  externalObjects:\n' + ''.join("  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: %s\n    second: {fileID: 2100000, guid: %s, type: 2}\n" % kv for kv in m.items()) + t[e:]; open(p + '.meta', 'w').write(t); print(os.path.basename(p), list(m))
