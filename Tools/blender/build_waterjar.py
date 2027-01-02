"""The zir: unglazed clay water jar in a wooden stand (about 1 m), damp below, lid and tin cup. One 512 set, LOD0 + LOD1.
Rebuild: python3 Tools/blender/build_waterjar.py"""
import sys, os, math; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import mzlib
from mathutils import noise, Vector

reset()


def m_clay(name, wet=True):
    """Thrown, unglazed clay: throwing rings, grit, darker damp belly with a pale salt tide line above it."""
    m, nt, p = mzlib._nodes(name)
    vec, tc = mzlib._coords(nt)
    big = mzlib._noise(nt, vec, 3.2, 4.0, 0.6, 0.4); fine = mzlib._noise(nt, vec, 55.0, 3.0, 0.7)
    c = mzlib._mixc(nt, mzlib._ramp(nt, big, [(0.34, 0.0), (0.66, 1.0)]), hexc('c4784a'), hexc('a95f38'))
    c = mzlib._mixc(nt, mzlib._ramp(nt, fine, [(0.56, 0.0), (0.72, 0.7)]), c, hexc('dda677'))      # sand grit
    c = mzlib._mixc(nt, mzlib._ramp(nt, fine, [(0.28, 0.6), (0.42, 0.0)]), c, hexc('7d4128'))
    sp = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], sp.inputs[0])
    z = sp.outputs[2]
    rings = mzlib._math(nt, 'SINE', mzlib._math(nt, 'ADD', mzlib._math(nt, 'MULTIPLY', z, 190.0), mzlib._math(nt, 'MULTIPLY', big, 5.0)))
    c = mzlib._mixc(nt, mzlib._math(nt, 'MULTIPLY', mzlib._math(nt, 'ADD', rings, 1.0), 0.07), c, hexc('8c4a2c'))
    rough = 0.9
    if wet:
        # height of the seeping water: uneven, with drips running down from it
        drip, tc2 = mzlib._coords(nt, (9.0, 9.0, 1.1))
        edge = mzlib._math(nt, 'ADD', z, mzlib._math(nt, 'ADD', mzlib._math(nt, 'MULTIPLY', mzlib._math(nt, 'SUBTRACT', big, 0.5), 0.2),
                                                   mzlib._math(nt, 'MULTIPLY', mzlib._math(nt, 'SUBTRACT', mzlib._noise(nt, drip, 1.0, 2.0), 0.5), 0.24)))
        damp = mzlib._ramp(nt, edge, [(0.6, 1.0), (0.635, 0.0)])
        c = mzlib._mixc(nt, mzlib._math(nt, 'MULTIPLY', damp, 0.9), c, hexc('47200f'))
        salt = mzlib._math(nt, 'MULTIPLY', mzlib._ramp(nt, edge, [(0.625, 0.0), (0.645, 0.75), (0.69, 0.0)]), mzlib._ramp(nt, mzlib._noise(nt, vec, 17.0, 4.0, 0.7), [(0.42, 0.0), (0.66, 0.65)]))
        c = mzlib._mixc(nt, salt, c, hexc('e8d3bc'))
        rough = mzlib._math(nt, 'SUBTRACT', 0.92, mzlib._math(nt, 'MULTIPLY', damp, 0.5))
    h = mzlib._math(nt, 'ADD', mzlib._math(nt, 'MULTIPLY', rings, 0.16), mzlib._math(nt, 'ADD', mzlib._math(nt, 'MULTIPLY', big, 0.5), mzlib._math(nt, 'MULTIPLY', fine, 0.22)))
    mzlib._finish(nt, p, c, rough, h, 0.7, 0.014, bevel=0.004)
    return m


clay = m_clay("zirclay"); clay["uv_scale"] = 1.35
lidm = m_wood("lidw", hexc('9a6c42'), hexc('5e3e24'), axis='X', planks=0.105, bevel=0.006, bump=0.6)
wood = m_wood("standw", hexc('8b6239'), hexc('4f3420'), axis='Z', bevel=0.006, bump=0.8)
woodx = m_wood("standx", hexc('8b6239'), hexc('4f3420'), axis='X', bevel=0.006, bump=0.8)
woody = m_wood("standy", hexc('855c35'), hexc('4a311e'), axis='Y', bevel=0.006, bump=0.8)
tin = m_flat("tin", hexc('b9bcb6'), rough=0.38, metal=0.9, vary=0.1, scale=9, bevel=0.003, col2=hexc('8d8a7e'))


def uneven(o, amp=1.0):
    """Hand thrown: slightly out of round and leaning."""
    for v in o.data.vertices:
        a = math.atan2(v.co.y, v.co.x); z = v.co.z
        k = 1 + amp * (0.022 * math.sin(a * 2 + z * 5 + 1.3) + 0.012 * math.sin(a * 3 - z * 11) + 0.03 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, z * 4))))
        v.co.x = v.co.x * k + 0.022 * (z - 0.55) * amp; v.co.y *= k
        v.co.z += amp * 0.007 * math.sin(a + 0.8) * max(0.0, z - 0.7) * 5
    return o


# jar: rounded point at the bottom, full shoulder, short neck, thick rolled rim
PROF = [(0.04, 0.165), (0.105, 0.19), (0.17, 0.26), (0.232, 0.36), (0.282, 0.47), (0.31, 0.575), (0.312, 0.66), (0.288, 0.74),
        (0.232, 0.805), (0.17, 0.842), (0.148, 0.868), (0.153, 0.888), (0.184, 0.902), (0.19, 0.924), (0.17, 0.94), (0.135, 0.932), (0.12, 0.885)]
parts = [uneven(lathe("jar", PROF, mat=clay, segs=22, sharp=65))]
# plank lid with a batten and a knob, the tin cup upside down beside it
parts.append(cyl("lid", 0.182, 0.028, (0.026, 0.004, 0.934), lidm, segs=16, bevel=0.007))
parts.append(box("batten", (0.25, 0.042, 0.024), (0.022, 0.07, 0.96), woodx, rot=(0, 0, 0.12)))
parts.append(lathe("knob", [(0.02, 0.0), (0.017, 0.02), (0.033, 0.035), (0.026, 0.055), (0.001, 0.062)], (0.026, -0.03, 0.96), woodx, segs=8, cap_bottom=False))
cx, cy = 0.105, -0.068
parts.append(lathe("cup", [(0.05, 0.0), (0.047, 0.006), (0.043, 0.085), (0.001, 0.088)], (cx, cy, 0.961), tin, segs=12))
parts.append(tube("handle", [(cx + 0.046, cy, 0.975), (cx + 0.08, cy - 0.004, 0.985), (cx + 0.08, cy - 0.004, 1.02), (cx + 0.043, cy, 1.032)], 0.007, tin, segs=4, caps=False))
# stand: four splayed legs, an upper frame that holds the belly, a low cross brace
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tube("leg", [(sx * 0.305, sy * 0.305, 0.0), (sx * 0.27, sy * 0.27, 0.3), (sx * 0.24, sy * 0.24, 0.52)], [0.04, 0.034, 0.03], wood, segs=5))
for z, half, t in ((0.405, 0.255, 0.05), (0.135, 0.285, 0.036)):
    if z > 0.3:
        for s in (-1, 1):
            parts.append(box("railx", (half * 2 + 0.12, 0.048, t), (s * 0.006, s * half, z + s * 0.004), woodx, bevel=0.01, rot=(0, 0.012 * s, 0)))
            parts.append(box("raily", (0.048, half * 2 + 0.1, t), (s * half, 0, z - 0.03), woody, bevel=0.01, rot=(0.014 * s, 0, 0)))
    else:
        parts.append(box("bx", (half * 2, 0.036, t), (0, 0, z), woodx))
        parts.append(box("by", (0.036, half * 2, t), (0, 0, z + 0.002), woody))
        for s in (-1, 1):
            parts.append(box("tx", (half * 2 + 0.02, 0.032, t), (0, s * half, z - 0.02), woodx))
# a shallow dish under the drip
parts.append(lathe("dish", [(0.07, 0.0), (0.125, 0.05), (0.11, 0.052), (0.06, 0.02), (0.001, 0.018)], mat=m_clay("dishclay", False), segs=14, loc=(0, 0, 0.0)))

ob = join(parts, "WaterJar")
finish(ob, "WaterJar", "Props", size=2048, lods=(0.28,), ao_dist=0.35, paint_ao=0.5, paint_edge=0.16, far=6.0,
       use="Zir: clay water jar in a wooden stand, lid and tin cup (MazraaModels.ZirTint for colour variants)", place="Yards, doorways, markets, wells, shop decor (fl_zir)")
objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name.startswith("WaterJar")]
l0 = next(o for o in objs if o.name.endswith("LOD0"))
folder = os.path.join(mzlib.OUT, "Props")
fbx_meta(os.path.join(folder, "WaterJar.fbx"), {"WaterJar": mzlib.guid(os.path.relpath(os.path.join(folder, "Materials", "WaterJar.mat"), mzlib.ROOT).replace(os.sep, "/"))}, lod_pct=(0.09, 0.008))
if os.environ.get("JAR_LOOK"):
    render_views([l0], "/tmp/jar/look", ((30, 14, 0.8), (200, 24, 0.8)), res=(900, 1000), samples=48, person_at=False)
