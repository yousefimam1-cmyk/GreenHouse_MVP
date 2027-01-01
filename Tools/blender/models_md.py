"""Rewrite docs/art/MODELS.md's table from Tools/blender/models.json (run after a build)."""
import json, os
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."); d = json.load(open(os.path.join(R, "Tools/blender/models.json"))); p = os.path.join(R, "docs/art/MODELS.md")
s = open(p).read().split("\n"); a = next(i for i, l in enumerate(s) if l.startswith("|---")); b = next(i for i in range(a, len(s)) if not s[i].startswith("|")); rows = []
for k in sorted(d, key=lambda k: (d[k]["path"].rsplit("/", 1)[0], k)):
    v = d[k]; rows.append("| %s | %s | %s | %s | %s | %s | %s |" % (k.replace("Crop_", ""), v["path"], " x ".join("%g" % q for q in v["size"]), "/".join(map(str, v["tris"])), v["tex"], v.get("use", ""), v.get("place", "")))
open(p, "w").write("\n".join(s[:a + 1] + rows + s[b:]))
