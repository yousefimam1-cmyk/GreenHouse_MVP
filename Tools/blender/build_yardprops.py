"""Close-up yard and village props: cafe table, rush chair, bench, drum, water trough, lantern head. One 2K set each (phone 512), LOD0 + LOD1.
Rebuild: python3 Tools/blender/build_yardprops.py [name ...]. Fronts face -Y here (+Z in Unity)."""
import sys, os, math, random; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import mzlib

ONLY = sys.argv[1:]


def done(parts, name, use, place, ao=0.4, lo=0.3):
    ob = join(parts, name)
    finish(ob, name, "Props", size=2048, lods=(lo,), ao_dist=ao, far=6.0, use=use, place=place)
    d = os.path.join(mzlib.OUT, "Props")
    fbx_meta(os.path.join(d, name + ".fbx"), {name: mzlib.guid(os.path.relpath(os.path.join(d, "Materials", name + ".mat"), mzlib.ROOT).replace(os.sep, "/"))}, lod_pct=(0.09, 0.008))
    if os.environ.get("LOOK"):
        o = next(o for o in bpy.context.scene.objects if o.name == name + "_LOD0")
        render_views([o], os.path.join(os.environ["LOOK"], name), ((32, 22, 0.85),), res=(700, 600), samples=32, person_at=False)


def woods(a='8f6238', b='543620'):
    return {x: m_wood("w" + x + a, hexc(a), hexc(b), axis=x, bevel=0.006, bump=0.7) for x in 'XYZ'}


def want(n):
    if ONLY and n not in ONLY: return False
    reset(); return True


if want("TeaTable"):
    W = woods()
    brass = m_flat("brass", hexc('c79a45'), rough=0.34, metal=0.9, vary=0.1, scale=12, bevel=0.003)
    tin = m_flat("tray", hexc('b7b2a4'), rough=0.4, metal=0.85, vary=0.12, scale=7, bevel=0.003)
    tea = m_flat("tea", hexc('8a2f0c'), rough=0.15, vary=0.1, bevel=0.002)
    glass = m_flat("glass", hexc('d9d6c4'), rough=0.1, vary=0.05, bevel=0.002)
    p = [cyl("top", 0.43, 0.04, (0, 0, 0.7), W['X'], segs=20, bevel=0.008), cyl("edge", 0.4, 0.035, (0, 0, 0.665), W['Y'], segs=20)]
    for k in range(3):
        a = k * 2.094 + 0.5; c, s = math.cos(a), math.sin(a)
        p.append(tube("leg", [(c * 0.34, s * 0.34, 0.0), (c * 0.17, s * 0.17, 0.38), (c * 0.26, s * 0.26, 0.68)], [0.028, 0.034, 0.03], W['Z'], segs=6))
    p.append(cyl("hub", 0.2, 0.03, (0, 0, 0.36), W['Y'], segs=10))
    p.append(lathe("tray", [(0.24, 0), (0.26, 0.022), (0.245, 0.022), (0.23, 0.008), (0.001, 0.008)], (0.03, 0.02, 0.74), tin, segs=18))
    p.append(lathe("pot", [(0.05, 0), (0.085, 0.03), (0.088, 0.08), (0.06, 0.125), (0.035, 0.14), (0.04, 0.15), (0.012, 0.165), (0.02, 0.19), (0.001, 0.2)], (-0.04, 0.07, 0.748), brass, segs=12))
    p.append(tube("spout", [(0.035, 0.07, 0.79), (0.1, 0.07, 0.82), (0.125, 0.07, 0.875), (0.15, 0.07, 0.885)], [0.022, 0.015, 0.01, 0.009], brass, segs=6))
    p.append(tube("hand", [(-0.11, 0.07, 0.86), (-0.17, 0.07, 0.86), (-0.18, 0.07, 0.8), (-0.12, 0.07, 0.775)], 0.01, brass, segs=5))
    for gx, gy in ((0.13, -0.08), (-0.07, -0.13)):
        p.append(lathe("tea", [(0.026, 0), (0.024, 0.035), (0.028, 0.055), (0.001, 0.055)], (gx, gy, 0.749), tea, segs=8))
        p.append(lathe("rim", [(0.028, 0), (0.035, 0.028), (0.03, 0.028), (0.001, 0.004)], (gx, gy, 0.804), glass, segs=8, cap_bottom=False))
    done(p, "TeaTable", "Round cafe table with a tray, brass teapot and two glasses of tea", "Tea spots, yards, village squares (WorldPlaces.TeaTable)", lo=0.28)

if want("TeaChair"):
    W = woods('96683a', '5a3a22')
    rush = m_wood("rush", hexc('d2ad62'), hexc('8f6e30'), axis='X', planks=0.045, bevel=0.004, bump=1.2, rough=0.95)
    p = []
    for sx in (-1, 1):
        p.append(tube("f", [(sx * 0.22, -0.22, 0), (sx * 0.19, -0.19, 0.46)], [0.024, 0.028], W['Z'], segs=6))
        p.append(tube("b", [(sx * 0.21, 0.22, 0), (sx * 0.19, 0.19, 0.46), (sx * 0.2, 0.25, 0.94)], [0.025, 0.03, 0.022], W['Z'], segs=6))
        p.append(box("sr", (0.035, 0.38, 0.045), (sx * 0.19, 0, 0.42), W['Y'], bevel=0.006))
        p.append(box("lr", (0.022, 0.41, 0.022), (sx * 0.207, 0, 0.14), W['Y']))
    for sy in (-0.19, 0.19): p.append(box("fr", (0.41, 0.035, 0.045), (0, sy, 0.42), W['X'], bevel=0.006))
    p.append(box("lf", (0.42, 0.022, 0.022), (0, -0.207, 0.2), W['X']))
    p.append(box("seat", (0.37, 0.37, 0.03), (0, 0, 0.445), rush, bevel=0.012))
    for z, y, h in ((0.86, 0.237, 0.085), (0.68, 0.217, 0.05)): p.append(box("slat", (0.4, 0.022, h), (0, y, z), W['X'], bevel=0.007, rot=(-0.12, 0, 0)))
    done(p, "TeaChair", "Cafe chair with a rush seat", "Round the tea tables (WorldPlaces.TeaTable)", lo=0.35)

if want("Bench"):
    W = woods('97693c', '57381f')
    p = []
    for sx in (-0.78, 0.78):
        p.append(box("lf", (0.09, 0.09, 0.42), (sx, -0.16, 0), W['Z'], bevel=0.01))
        p.append(tube("lb", [(sx, 0.2, 0), (sx, 0.18, 0.44), (sx, 0.27, 0.92)], [0.052, 0.05, 0.036], W['Z'], segs=6))
        p.append(box("arm", (0.09, 0.48, 0.045), (sx, 0.0, 0.62), W['Y'], bevel=0.01))
        p.append(box("armp", (0.06, 0.06, 0.2), (sx, -0.18, 0.42), W['Z'], bevel=0.008))
        p.append(box("side", (0.05, 0.36, 0.06), (sx, 0.02, 0.33), W['Y'], bevel=0.008))
    for i, y in enumerate((-0.17, -0.02, 0.13)): p.append(box("plank", (1.8 - i % 2 * 0.03, 0.135, 0.045), (i % 2 * 0.012, y, 0.42), W['X'], bevel=0.01, rot=(0, 0.003 * (i - 1), 0)))
    for z, y in ((0.6, 0.215), (0.78, 0.245)): p.append(box("back", (1.74, 0.035, 0.12), (0, y, z), W['X'], bevel=0.009, rot=(-0.17, 0, 0)))
    p.append(box("str", (1.56, 0.05, 0.06), (0, 0.04, 0.16), W['X'], bevel=0.008))
    done(p, "Bench", "Plank bench with back and arms", "Yards, squares, roadside shade (WorldPlaces.Bench)", lo=0.3)

if want("Drum"):
    body = m_plaster("paint", hexc('e3ddd0'), hexc('b9b0a0'), patch=3.0, grain=34, bump=0.15, rough=0.55, bevel=0.008, ground=(hexc('8a5a36'), 0.16), streak=(0.9, 0.5))
    rim = m_flat("rim", hexc('8d8272'), rough=0.45, metal=0.5, vary=0.25, scale=11, bevel=0.005, col2=hexc('7a4a2c'))
    prof = [(0.285, 0.0), (0.285, 0.27), (0.305, 0.29), (0.305, 0.31), (0.285, 0.33), (0.285, 0.57), (0.305, 0.59), (0.305, 0.61), (0.285, 0.63), (0.285, 0.875)]
    p = [lathe("body", prof, mat=body, segs=22, sharp=60)]
    for z in (0.0, 0.868): p.append(lathe("hoop", [(0.286, 0), (0.302, 0.004), (0.302, 0.028), (0.278, 0.032), (0.268, 0.012)], (0, 0, z), rim, segs=22, cap_bottom=False))
    p.append(cyl("lid", 0.27, 0.012, (0, 0, 0.865), body, segs=22))
    p.append(cyl("bung", 0.045, 0.022, (0.14, -0.05, 0.875), rim, segs=8, bevel=0.005))
    p.append(cyl("bung2", 0.025, 0.018, (-0.13, 0.09, 0.875), rim, segs=8))
    done(p, "Drum", "Steel drum with rolled hoops; pale paint, tinted in game", "Yards, workshops, depots (WorldPlaces.Barrel)", lo=0.4)

if want("WaterTrough"):
    stone = m_plaster("tr", hexc('b9ab92'), hexc('8d7f68'), patch=2.4, grain=18, bump=0.9, bevel=0.018, ground=(hexc('6d5238'), 0.18), streak=(0.6, 0.6))
    wat = m_flat("wat", hexc('2f565a'), rough=0.06, vary=0.18, scale=2.5, bevel=0.0, bump=0.4, col2=hexc('3f6a66'))
    rnd = random.Random(4); p = []
    for sy in (-0.37, 0.37):
        x = -1.75
        for w in (0.9, 1.25, 0.75, 0.6):
            p.append(box("wall", (w - 0.012, 0.14, 0.56 + rnd.uniform(-0.025, 0.02)), (x + w / 2, sy + rnd.uniform(-0.008, 0.008), 0), stone, bevel=0.022, rot=(0, 0, rnd.uniform(-0.008, 0.008))))
            x += w
    for sx in (-1.69, 1.69): p.append(box("end", (0.14, 0.62, 0.59), (sx, 0, 0), stone, bevel=0.025))
    p.append(box("water", (3.28, 0.62, 0.05), (0, 0, 0.4), wat))
    p.append(box("foot", (3.62, 0.96, 0.05), (0, 0, 0), stone, bevel=0.015))
    done(p, "WaterTrough", "Stone water trough, 3.5 m", "Wells, pens, markets (WorldPlaces.Trough)", lo=0.4)

if want("Lantern"):
    iron = m_flat("lir", hexc('4a3f34'), rough=0.55, metal=0.6, vary=0.25, scale=14, bevel=0.005, col2=hexc('6b4a2e'))
    brass = m_flat("lbr", hexc('b28a3c'), rough=0.35, metal=0.9, vary=0.15, scale=14, bevel=0.004)
    p = [cyl("base", 0.16, 0.05, (0, 0, 0), iron, segs=8, r_top=0.27), cyl("plate", 0.3, 0.025, (0, 0, 0.05), iron, segs=8)]
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4; c, s = math.cos(a), math.sin(a)
        p.append(tube("rod", [(c * 0.31, s * 0.31, 0.07), (c * 0.345, s * 0.345, 0.25), (c * 0.31, s * 0.31, 0.38)], 0.016, iron, segs=4, caps=False))
    p.append(cyl("eave", 0.37, 0.025, (0, 0, 0.375), brass, segs=8))
    p.append(lathe("roof", [(0.35, 0), (0.24, 0.07), (0.12, 0.11), (0.07, 0.15), (0.035, 0.16), (0.05, 0.19), (0.001, 0.23)], (0, 0, 0.4), iron, segs=8))
    done(p, "Lantern", "Iron and brass lantern cage; the lit glass is drawn in code", "Every lamp post and gate lamp (WorldPlaces.Lamp)", lo=0.4)
