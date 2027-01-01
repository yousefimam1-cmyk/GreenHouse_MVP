"""Farm well with a turning windlass (child "Handle" turns about its local X) and the Delta saqia water wheel."""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import najd


def well():
    reset(); M = najd.mats(2.5); P = []
    stone = m_brick("stone", hexc('b89a74'), hexc('96795a'), hexc('6e5a44'), bw=0.42, bh=0.2, gap=0.03, bump=0.9, bevel=0.05, ground=(hexc('6d5038'), 0.35))
    water = m_flat("water", hexc('2f6f8a'), rough=0.15, vary=0.1, bevel=0.0, bump=0.0)
    rope = m_wood("rope", hexc('c9a86a'), hexc('8a6c3a'), axis='Z', bump=0.8)
    leather = m_flat("leather", hexc('6a4630'), rough=0.7, vary=0.2)
    ring = lathe("ring", [(1.18, 0), (1.12, 0.12), (1.05, 0.78), (1.1, 0.86), (0.78, 0.86), (0.76, 0.3), (0.01, 0.3)], (0, 0, 0), stone, segs=14, sharp=35)
    body = [ring, cyl("water", 0.76, 0.02, (0, 0, 0.31), water, segs=14)]
    for sx in (-1, 1):
        body.append(cyl("post", 0.12, 2.5, (sx * 1.32, 0, 0), M['trunk'], segs=7, r_top=0.1))
        body.append(tag(box("fork", (0.3, 0.26, 0.1), (sx * 1.32, 0, 1.62), M['woodY']), 2))
    body.append(box("top", (3.1, 0.16, 0.16), (0, 0, 2.5), M['woodX'], bevel=0.02))
    # little shade roof of palm fronds
    body.append(tag(box("roofL", (3.0, 1.0, 0.07), (0, -0.42, 2.6), M['thatch'], rot=(math.radians(28), 0, 0)), 1))
    body.append(tag(box("roofR", (3.0, 1.0, 0.07), (0, 0.42, 2.6), M['thatch'], rot=(math.radians(-28), 0, 0)), 1))
    body.append(tag(tube("rope", [(0.1, 0, 1.75), (0.1, 0, 0.95)], 0.02, rope, segs=4), 2))
    body.append(tag(lathe("bucket", [(0.13, 0), (0.17, 0.26), (0.15, 0.26), (0.12, 0.03)], (0.1, 0, 0.7), leather, segs=8, cap_bottom=True), 1))
    # stone trough fed by the well
    tr = box("trough", (1.7, 0.7, 0.45), (2.6, 0.5, 0), stone, bevel=0.04)
    cut(tr, box("c", (1.45, 0.48, 0.4), (2.6, 0.5, 0.18), stone))
    body += [tr, box("tw", (1.44, 0.47, 0.02), (2.6, 0.5, 0.34), water)]
    b = piece(join(body, "body"), 1)
    # windlass: drum on an axle between the posts, crank on the +X end. Pivot on the axle.
    hz = 1.75
    h = [cyl("drum", 0.15, 1.7, (-0.85, 0, hz), M['woodX'], segs=8, rot=(0, math.pi / 2, 0)),
         cyl("axle", 0.045, 3.0, (-1.5, 0, hz), M['iron'], segs=6, rot=(0, math.pi / 2, 0)),
         box("crank", (0.07, 0.07, 0.5), (1.55, 0, hz), M['iron']),
         cyl("grip", 0.045, 0.32, (1.55, 0, hz + 0.47), M['woodX'], segs=6, rot=(0, math.pi / 2, 0))]
    for k in range(5):
        h.append(tag(lathe("coil", [(0.17, 0), (0.185, 0.04), (0.17, 0.08)], (-0.2 + k * 0.085, 0, hz), rope, segs=8, rot=(0, math.pi / 2, 0), cap_bottom=False), 2))
    hd = piece(join(h, "handle"), 2)
    ob = join([b, hd], "well")
    finish_kit(ob, "Well", "Well", [
        dict(id=1, name="Well", origin=(0, 0, 0), use="Farm well: stone ring, palm posts, shade roof, bucket, trough", place="Farm core, the first goal (scene object Well); also villages"),
        dict(id=2, name="Handle", origin=(0, 0, hz), lods=False, use="Windlass + crank, child of Well; turn about local X while the well runs", place="-"),
    ], size=1024, ao_dist=0.8, single="Well", views=((30, 18, 1.0), (140, 24, 1.0)))


if __name__ == "__main__":
    well()
