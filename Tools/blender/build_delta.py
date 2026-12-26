"""Nile Delta houses. Run: python3 build_delta.py [brick] [wash] [pigeon]"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import delta, najd


def brick():
    reset(); M = delta.mats(); P = []
    w, d = 7.4, 7.6
    G = delta.wall(M, 'wash', 'concrete', 0, 0, w, d, 3.2, parapet=0, roof=False)
    G.door('S', -1.6, w=1.25, h=2.25, mat='door', frame=False, step=True)
    G.window('S', 1.7, 1.1, w=1.0, h=1.3, mat='shut', frame=False)
    G.window('E', -1.5, 1.2, w=0.9, h=1.2, mat='shut2', frame=False); G.window('E', 1.8, 1.2, w=0.9, h=1.2, mat='shut2', frame=False)
    G.window('W', 0.0, 1.2, w=0.9, h=1.2, mat='shut2', frame=False)
    G.bench('S', 1.7, 1.8)
    P += G.all()
    P.append(box("slab1", (w + 0.24, d + 0.24, 0.26), (0, 0, 3.2), M['concrete'], bevel=0.02))
    U = delta.wall(M, 'brick', 'concrete', 0, 0, w, d, 3.0, parapet=0.7, z=3.46)
    U.pocket('S', -1.6, 0.0, 1.0, 2.1, 0.18); U.slab('S', -1.6, 0.02, 0.96, 2.06, M['door2'], out=-0.12)
    U.window('S', 1.7, 0.9, w=1.0, h=1.3, mat='shut', frame=False)
    U.window('E', -1.5, 0.9, w=0.9, h=1.2, mat='shut2', frame=False); U.window('W', 1.6, 0.9, w=0.9, h=1.2, mat='shut2', frame=False)
    U.window('N', 0.0, 0.9, w=0.9, h=1.2, mat='shut2', frame=False)
    for s in 'SNEW':
        L = U.frame(s)[3]
        for u in (-L / 2 + 0.18, L / 2 - 0.18):
            U.strip(s, u, 0, 0.36, 3.0, out=0.03)                    # concrete corner columns
        U.strip(s, 0, 3.0, L + 0.1, 0.24, out=0.05)                  # roof slab edge
    U.strip('S', 0.25, 0, 0.36, 3.0, out=0.03); U.strip('N', 0.0, 0, 0.36, 3.0, out=0.03)
    P += U.all()
    P += delta.balcony(M, U, 'S', -1.6, -0.14, w=2.7, d=1.05)
    P += delta.awning(M, G, 'S', -1.6, 2.75, w=2.4, d=1.4)
    zr = 3.46 + 3.0
    for (x, y) in ((-w / 2 + 0.2, -d / 2 + 0.2), (w / 2 - 0.2, -d / 2 + 0.2), (-w / 2 + 0.2, d / 2 - 0.2), (w / 2 - 0.2, d / 2 - 0.2), (0.25, -d / 2 + 0.2)):
        P.append(delta.stub(M, x, y, zr + 0.6))
    P.append(delta.cote(M, 2.2, 2.2, zr))
    P += delta.laundry(M, -2.9, -2.4, -2.9, 2.6, zr)
    P.append(tag(lathe("jar", [(0.1, 0), (0.2, 0.06), (0.3, 0.35), (0.3, 0.55), (0.2, 0.78), (0.13, 0.86), (0.17, 0.95), (0.12, 0.9)], (2.6, -2.6, zr), M['clay'], segs=9), 2))
    P.append(tag(box("straw", (1.8, 1.2, 0.6), (-0.4, 2.3, zr), M['thatch'], bevel=0.12), 1))
    P.append(najd.lantern(M, G.at('S', -0.55, 2.3, 0.0)))
    ob = join(P, "h")
    finish(ob, "DeltaHouse_Brick", "Delta", size=2048, ao_dist=1.6, lods='detail',
           use="Delta village / farm house: whitewashed ground floor, raw red-brick upper floor, balcony, rooftop life",
           place="Villages, neighbours' farms and the player's farm on the Delta map. Door faces +Z in Unity.",
           views=((30, 14, 1.0), (150, 22, 1.0), (215, 24, 1.0)), far=32.0, ground_col=(0.36, 0.30, 0.2))


def wash():
    reset(); M = delta.mats(); P = []
    w, d = 6.6, 4.8
    D = delta.wall(M, 'blue', 'plaster', 0, 0, w, d, 1.0, parapet=0, roof=False, batter=0.012)
    T = delta.wall(M, 'plaster', 'plaster', 0, 0, w - 0.024, d - 0.024, 2.3, parapet=0.35, z=1.0, batter=0.012)
    # door through both blocks
    D.pocket('S', -1.2, 0.0, 1.05, 1.0, 0.18); T.pocket('S', -1.2, 0.0, 1.05, 1.1, 0.18)
    D.slab('S', -1.2, 0.02, 1.0, 2.06, M['door2'], out=-0.12)
    o = box("step", (1.6, 0.5, 0.14), (0, 0, 0), M['mudp'], bevel=0.03); p = D.at('S', -1.2, 0, 0.22); P.append(tag(move(o, (p[0], p[1], 0)), 2))
    T.window('S', 1.4, 0.3, w=0.8, h=1.0, mat='shut', frame=False)
    T.window('E', 0.0, 0.3, w=0.8, h=1.0, mat='shut2', frame=False); T.window('N', -1.5, 0.3, w=0.8, h=1.0, mat='shut2', frame=False)
    T.beams('S', 2.05, step=0.55, r=0.07); T.beams('N', 2.05, step=0.55, r=0.07)
    T.vent_row('W', 1.6, 3, span=1.6)
    D.bench('S', 1.4, 1.9)
    P += D.all() + T.all()
    zr = 3.3
    P.append(tag(box("straw", (2.4, 1.6, 0.7), (1.2, 0.6, zr), M['thatch'], bevel=0.15), 1))
    P.append(tag(box("straw2", (1.4, 1.2, 0.45), (-1.6, 0.9, zr), M['thatch'], bevel=0.12), 1))
    P.append(delta.cote(M, -2.3, -1.2, zr))
    P.append(delta.oven(M, 4.6, -0.6))
    P += najd.porch(M, 1.5, -3.5, 3.4, 2.2, h=2.3, cols=3)
    P.append(tag(lathe("jar", [(0.1, 0), (0.2, 0.06), (0.3, 0.35), (0.3, 0.55), (0.2, 0.78), (0.13, 0.86), (0.17, 0.95), (0.12, 0.9)], (-2.6, -2.9, 0), M['clay'], segs=9), 2))
    ob = join(P, "h")
    finish(ob, "DeltaHouse_Wash", "Delta", size=2048, ao_dist=1.4, lods='detail',
           use="Older Delta farmhouse: whitewashed mud brick with a blue dado, reed porch, bread oven, rooftop straw",
           place="Player's first house on the Delta map and neighbours (Am Hassan). Door faces +Z in Unity.",
           views=((30, 14, 1.0), (150, 22, 1.0), (215, 24, 1.0)), far=30.0, ground_col=(0.36, 0.30, 0.2))


def pigeon():
    reset(); M = delta.mats(); P = []
    dots = m_dots("dots", hexc('e6dcc4'), hexc('c9b894'), hexc('2a2019'), n_around=12, row_h=0.62, r=0.2, z0=3.1, z1=8.9, ground=(hexc('8c7355'), 0.6))
    base = delta.wall(M, 'mudp', 'plaster', 0, 0, 3.6, 3.6, 2.6, parapet=0.3, batter=0.03)
    base.door('S', 0, w=0.9, h=1.8, mat='door2', frame=False)
    base.vent_row('E', 1.9, 3, span=1.4); base.vent_row('W', 1.9, 3, span=1.4)
    P += base.all()
    prof = [(1.55, 2.6), (1.5, 3.0), (1.15, 8.4), (1.2, 8.9), (1.05, 9.3), (0.7, 9.8), (0.3, 10.1), (0.01, 10.15)]
    P.append(lathe("pt", prof, (0, 0, 0), dots, segs=12, sharp=35))
    for r in range(9):
        z = 3.1 + 0.62 * r + 0.12
        rr = 1.5 + (1.15 - 1.5) * (z - 3.0) / 5.4
        for k in range(6):
            a = 2 * math.pi * (k + 0.5 * (r % 2)) / 6 + 0.26
            o = box("perch", (0.5, 0.05, 0.05), (0, 0, 0), M['woodX'])
            P.append(tag(move(o, ((rr + 0.15) * math.cos(a), (rr + 0.15) * math.sin(a), z), (0, 0, a)), 2))
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        P.append(tag(lathe("pin", [(0.16, 0), (0.2, 0.25), (0.1, 0.6), (0.14, 0.72), (0.01, 0.9)], (1.0 * math.cos(a), 1.0 * math.sin(a), 8.95), M['plaster'], segs=6), 1))
    P.append(lathe("fin", [(0.12, 0), (0.16, 0.2), (0.06, 0.5), (0.1, 0.6), (0.01, 0.75)], (0, 0, 10.1), M['plaster'], segs=6))
    ob = join(P, "h")
    finish(ob, "PigeonTower", "Delta", size=1024, ao_dist=1.4, lods='detail',
           use="Delta pigeon tower (burj hamam): landmark seen from far, pigeons circle it",
           place="One per Delta village and one buyable for the farm. Door faces +Z in Unity.",
           views=((30, 12, 1.0), (200, 18, 1.0)), far=40.0, ground_col=(0.36, 0.30, 0.2))


if __name__ == "__main__":
    for a in (sys.argv[1:] or ["brick", "wash", "pigeon"]):
        {"brick": brick, "wash": wash, "pigeon": pigeon}[a]()
