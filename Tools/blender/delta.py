"""Nile Delta village buildings (original designs): red-brick house with a concrete frame, whitewashed ground floor,
wooden balcony and louvred shutters; an older whitewashed mud-brick farmhouse; a pigeon tower."""
import math
from mzlib import *
import patterns, najd

BRICK, BRICK2, MORTAR = 'a8472f', '86382a', 'b8a388'


def mats():
    M = {}
    M['brick'] = m_brick("brick", hexc(BRICK), hexc(BRICK2), hexc(MORTAR), ground=(hexc('7a5a45'), 0.5)); M['brick']["edge_r"] = 0.06
    M['wash'] = m_brick("wash", hexc(BRICK), hexc(BRICK2), hexc(MORTAR), wash=(hexc('ece6d6'), 0.9), ground=(hexc('8a745c'), 0.6))
    M['plaster'] = m_plaster("plaster", hexc('ece5d3'), hexc('d2c5a6'), patch=0.8, grain=18, finger=0.2, bump=0.3, ground=(hexc('8c7355'), 0.7), streak=(3.4, 0.35))
    M['blue'] = m_plaster("blue", hexc('4a86ad'), hexc('35688c'), patch=0.9, grain=18, finger=0.2, bump=0.3, ground=(hexc('7b6a55'), 0.45))
    M['concrete'] = m_flat("concrete", hexc('aaa398'), rough=0.9, vary=0.1, scale=2.0, bevel=0.03, bump=0.35, col2=hexc('8e877c'))
    M['woodX'] = m_wood("woodX", hexc('7a5232'), axis='X'); M['woodY'] = m_wood("woodY", hexc('7a5232'), axis='Y'); M['woodZ'] = m_wood("woodZ", hexc('7a5232'), axis='Z')
    M['green'] = m_wood("green", hexc('3f7a5c'), hexc('2d5a45'), axis='Z', paint=None)
    M['void'] = m_flat("void", hexc('2a2019'), vary=0.0, bevel=0.0, bump=0.0)
    M['door'] = m_image("ddoor", patterns.delta_door("ddoor")); M['door']["uv_scale"] = 2.6
    M['door2'] = m_image("ddoor2", patterns.delta_door("ddoor2", seed=11, col=(64, 122, 84))); M['door2']["uv_scale"] = 2.6
    M['shut'] = m_image("dshut", patterns.delta_shutter("dshut")); M['shut']["uv_scale"] = 2.4
    M['shut2'] = m_image("dshut2", patterns.delta_shutter("dshut2", seed=8, col=(70, 110, 150))); M['shut2']["uv_scale"] = 2.4
    M['awning'] = m_image("awning", patterns.stripe_cloth("awning", palette=[(190, 60, 48), (232, 224, 204), (232, 224, 204), (190, 60, 48), (190, 60, 48)],
                                                         rows=[("plain", 0, 40), ("plain", 1, 40)] * 4), rough=0.95); M['awning']["uv_scale"] = 1.5
    M['cloth1'] = m_flat("cloth1", hexc('d9b13a'), rough=0.95, vary=0.08); M['cloth2'] = m_flat("cloth2", hexc('c0483c'), rough=0.95, vary=0.08)
    M['cloth3'] = m_flat("cloth3", hexc('e9e2d0'), rough=0.95, vary=0.08); M['cloth4'] = m_flat("cloth4", hexc('4f86b0'), rough=0.95, vary=0.08)
    M['iron'] = m_flat("iron", hexc('4a3a30'), rough=0.7, vary=0.2)
    M['clay'] = m_flat("clay", hexc('b5673c'), rough=0.8, vary=0.15, scale=4, bevel=0.02)
    M['thatch'] = m_wood("thatch", hexc('d0a659'), hexc('8f6a2c'), axis='Y', planks=0.07, bump=1.0, rough=0.95)
    M['mudp'] = m_plaster("mudp", hexc('a98058'), hexc('86603f'), patch=0.5, finger=0.15, straw=0.5, bump=0.4, ground=(hexc('6d5038'), 0.6))
    M['trunk'] = m_wood("trunk", hexc('8a6a48'), hexc('5c4127'), axis='Z', bump=0.9, bevel=0.02)
    M['roofc'] = m_flat("roofc", hexc('b3a58c'), rough=0.95, vary=0.14, scale=1.2, bevel=0.03, bump=0.4, col2=hexc('8f8068'))
    M['lamp'] = m_flat("lamp", hexc('f6c860'), rough=0.5, vary=0.05)
    return M


def wall(M, body, trim, *a, **k):
    M2 = dict(M); M2['mud'] = M[body]; M2['white'] = M[trim]; M2['roof'] = M['roofc']
    k.setdefault('batter', 0.0)
    return najd.Wall(M2, *a, **k)


def balcony(M, W, side, u, zz, w=2.6, d=1.0):
    """Concrete slab on wooden brackets with a slatted wooden rail, in front of face `side` of wall W."""
    P = []
    rz = W.rz(side)
    def put(o, du, dn, dz, detail=0):
        p = W.at(side, u + du, zz + dz, dn)
        if detail: tag(o, detail)
        P.append(move(o, p, (0, 0, rz)))
    put(box("bslab", (w, d, 0.14), (0, 0, 0), M['concrete'], bevel=0.02), 0, d / 2, 0)
    for sx in (-1, 1):
        put(prism("brk", [(0, 0), (0, -0.5), (0.7, 0)], 0.12, rot=(0, 0, -math.pi / 2), mat=M['woodY']), sx * (w / 2 - 0.25), 0.0, 0.0, 2)
    n = int(w / 0.16)
    for i in range(n + 1):
        put(box("slat", (0.05, 0.04, 0.85), (0, 0, 0), M['green']), -w / 2 + 0.04 + i * (w - 0.08) / n, d - 0.05, 0.14, 2)
    for du in (-w / 2 + 0.03, w / 2 - 0.03):
        for j in range(int(d / 0.2)):
            put(box("slat", (0.04, 0.05, 0.85), (0, 0, 0), M['green']), du, 0.12 + j * 0.2, 0.14, 2)
    put(box("rail", (w + 0.04, 0.09, 0.07), (0, 0, 0), M['green']), 0, d - 0.05, 0.98, 2)
    put(box("rail", (0.09, d, 0.07), (0, 0, 0), M['green']), -w / 2 + 0.03, d / 2, 0.98, 2)
    put(box("rail", (0.09, d, 0.07), (0, 0, 0), M['green']), w / 2 - 0.03, d / 2, 0.98, 2)
    # a solid low panel behind the slats keeps the silhouette in the far LODs
    return P


def awning(M, W, side, u, zz, w=2.2, d=1.3):
    P = []
    rz = W.rz(side)
    o = box("awn", (w, d, 0.04), (0, 0, 0), M['awning'], rot=(math.radians(-16), 0, 0)); uv_planar(o, 'Z', rot90=True)
    p = W.at(side, u, zz, d / 2 * 0.96)
    P.append(move(o, (p[0], p[1], p[2] - 0.18), (0, 0, rz)))
    for sx in (-1, 1):
        q = W.at(side, u + sx * (w / 2 - 0.05), 0, d * 0.93)
        P.append(tag(cyl("pole", 0.035, zz - 0.36, (q[0], q[1], W.z), M['woodZ'], segs=5), 2))
    return P


def laundry(M, x0, y0, x1, y1, z, h=1.7):
    P = []
    for (x, y) in ((x0, y0), (x1, y1)):
        P.append(cyl("lp", 0.035, h, (x, y, z), M['woodZ'], segs=5))
    L = math.hypot(x1 - x0, y1 - y0); a = math.atan2(y1 - y0, x1 - x0)
    P.append(move(box("line", (L, 0.015, 0.015), (0, 0, 0), M['iron']), ((x0 + x1) / 2, (y0 + y1) / 2, z + h - 0.06), (0, 0, a)))
    cols = ['cloth1', 'cloth2', 'cloth3', 'cloth4']
    n = max(2, int(L / 0.8))
    for i in range(n):
        t = (i + 0.5) / n
        ww = 0.5 + 0.15 * (i % 2); hh = 0.7 + 0.25 * ((i * 3) % 2)
        c = box("cl", (ww, 0.02, hh), (0, 0, -hh), M[cols[i % 4]])
        P.append(move(c, (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z + h - 0.07), (0.06 * ((i % 3) - 1), 0, a)))
    return [tag(join(P, "laundry"), 2)]


def stub(M, x, y, z, h=0.8):
    """Unfinished concrete column stub with rebar: the house can always grow another floor."""
    P = [box("stub", (0.32, 0.32, h), (x, y, z), M['concrete'])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(box("rb", (0.025, 0.025, 0.55), (x + sx * 0.1, y + sy * 0.1, z + h - 0.02), M['iron'], rot=(0.12 * sy, 0.14 * sx, 0)))
    return tag(join(P, "stub"), 1)


def oven(M, x, y):
    """Clay bread oven dome on a low base."""
    d = lathe("oven", [(0.95, 0), (0.95, 0.35), (0.9, 0.7), (0.7, 1.1), (0.4, 1.35), (0.15, 1.45), (0.14, 1.75), (0.08, 1.75), (0.01, 1.42)], (x, y, 0), M['mudp'], segs=10)
    c = cyl("c", 0.28, 1.0, (x, y - 0.9, 0.45), M['void'], segs=8, rot=(math.pi / 2, 0, 0)); c = move(c, (0, 0.5, 0.28))
    cut(d, c)
    return d


def cote(M, x, y, z):
    """Small wooden pigeon cote on stilts."""
    P = [box("cote", (0.9, 0.7, 0.7), (x, y, z + 0.8), M['woodX'], bevel=0.02),
         prism("croof", [(-0.6, 0), (0.6, 0), (0, 0.35)], 0.9, (x, y, z + 1.5), M['green'])]
    b = P[0]
    for i in range(3):
        for j in range(2):
            c = box("c", (0.14, 0.3, 0.16), (x - 0.27 + i * 0.27, y - 0.35, z + 0.9 + j * 0.3), M['void']); cut(b, c)
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(box("leg", (0.06, 0.06, 0.82), (x + sx * 0.36, y + sy * 0.26, z), M['woodZ']))
    return tag(join(P, "cote"), 1)
