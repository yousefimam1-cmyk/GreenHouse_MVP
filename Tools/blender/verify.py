"""Re-import every exported FBX and check what Unity will get: LOD names, size, UVs, materials, and files with .meta.
Also writes MODELS.md (plan folder and docs/art). Run: python3 Tools/blender/verify.py"""
import sys, os, json, glob; sys.path.insert(0, os.path.dirname(__file__))
import bpy
from mzlib import OUT, ROOT, REG, size_of

bad = []
reg = json.load(open(REG))
rows = []
for name, info in sorted(reg.items()):
    fbx = os.path.join(ROOT, "Assets", "Resources", info["path"] + ".fbx")
    if not os.path.exists(fbx): bad.append("missing " + fbx); continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    names = sorted(o.name for o in obs)
    for o in obs:
        if not o.data.uv_layers: bad.append("%s: %s has no UVs" % (name, o.name))
        if not o.data.materials: bad.append("%s: %s has no material" % (name, o.name))
        if abs(o.scale.x - 1) > 1e-3: bad.append("%s: %s scale %.3f" % (name, o.name, o.scale.x))
    lo, hi = size_of(obs)
    if abs(lo.z) > 0.06: bad.append("%s: lowest point %.2f m (should stand on the ground)" % (name, lo.z))
    if "/" not in name and not any(n.endswith("_LOD0") for n in names): bad.append("%s: no LOD0 (%s)" % (name, names))
    rows.append((name, info))
for f in glob.glob(os.path.join(OUT, "**", "*"), recursive=True):
    if not f.endswith(".meta") and not os.path.exists(f + ".meta"): bad.append("no meta: " + f)
total = sum(os.path.getsize(f) for f in glob.glob(os.path.join(OUT, "**", "*"), recursive=True) if os.path.isfile(f)) / 1e6
L = ["# MODELS (blender agent): our own models, made by Tools/blender (rebuild: `python3 Tools/blender/build_<x>.py`)", "",
     "Load: `MazraaModels.Spawn(\"Group/Name\", parent, fallbackId)` or `Build.TryModel(\"Mazraa/Group/Name\", parent)` (Resources path `Models/Mazraa/Group/Name`).",
     "All: real metres, origin on the ground at the centre of the first room / base, front faces +Z, LOD0-2 in a LODGroup (LOD1 below 15 % screen height, LOD2 below 5 %), one HDRP/Lit material with albedo, normal (OpenGL) and mask map (metal, AO, detail 0.5, smoothness). No colliders: add a BoxCollider of the size below.",
     "Original designs, no third-party art: nothing to add to CREDITS.md. Total on disk: %.1f MB. Sheets: docs/art/sheets/." % total, "",
     "| Name | Resources path | Size w x d x h (m) | Tris LOD0/1/2 | Tex | Use | Place |", "|---|---|---|---|---|---|---|"]
for name, i in rows:
    L.append("| %s | %s | %s | %s | %s | %s | %s |" % (name, i["path"], " x ".join("%g" % v for v in i["size"]), "/".join(map(str, i["tris"])), i["tex"], i["use"], i["place"]))
L += ["", "Well: `MazraaModels.DressWell(wellTransform)` hides the old renderers, adds our well and returns the windlass `Handle` (turns about local X). WellController already calls it.",
      "Farmhouse: NajdHouse_1..4 keep the first room at the same spot: swap the model in place when the house is upgraded.",
      "Palms: two materials (PalmTrunk lit, PalmFrond alpha cutout, double sided); vertex colour R = sway weight, G = phase, B = frond.",
      "Not checked inside Unity yet: import, materials, LOD distances, the handle turning. Ask qa for a robot run after merging."]
txt = "\n".join(L) + "\n"
for p in ("/home/claude/plan/mazraa-aaa/MODELS.md", os.path.join(ROOT, "docs", "art", "MODELS.md")):
    open(p, "w").write(txt)
print("models %d, %.1f MB, problems %d" % (len(rows), total, len(bad)))
for b in bad: print("  ", b)
