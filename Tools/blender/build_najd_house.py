"""Najd farmhouse in 4 growth stages (the player's house). Run: python3 build_najd_house.py [1..4]"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import najd


def build(stage):
    reset()
    M = najd.mats(3.8 if stage < 3 else 7.0)
    P = []
    # ---- room A: the first room, same place in every stage (door faces -Y)
    two = stage >= 3
    hA = 6.3 if two else 3.3
    A = najd.Wall(M, 0, 1.0, 5.2, 4.2, hA)
    A.door('S', -0.6)
    A.vents('S', -0.6, 2.75, rows=3)
    A.window('S', 1.45, 1.25)
    A.beams('S', 3.02); A.beams('N', 3.02)
    A.spout('E' if stage < 2 else 'N', 1.0)
    A.bench('S', 1.45)
    A.vent_row('W', 2.6, 4); A.vent_row('N', 2.6, 5)
    if two:
        A.window('S', -1.2, 4.2, mat='shut2'); A.window('S', 1.2, 4.2, mat='shut2')
        A.vents('S', 0.0, 5.3, rows=2)
        A.beams('S', hA - 0.28); A.beams('N', hA - 0.28)
        A.vent_row('W', 5.3, 4); A.vent_row('N', 5.3, 5); A.vent_row('E', 5.3, 3)
        A.window('E', 0.6, 4.1, mat='shut2')
    A.band(hA + 0.14, 0.2)
    A.merlons(step=0.7)
    P += A.all()
    if stage >= 2:
        # ---- room B: kitchen / store wing to the east, lower
        B = najd.Wall(M, 4.75, 1.8, 4.3, 3.6, 2.9, parapet=0.45)
        B.door('S', 0.3, w=0.95, h=1.95, frame=(stage >= 3))
        B.vent_row('S', 2.35, 3, span=1.2)
        B.beams('S'); B.spout('E', -0.6)
        B.window('E', 0.4, 1.2, mat='shut2', frame=(stage >= 3))
        B.vent_row('N', 2.3, 4)
        B.merlons(step=0.8, corners=True)
        P += B.all()
        # ---- yard wall with gate (front yard)
        x0, x1, yF = -3.6, 7.4, -5.2
        if stage == 3: yF = -6.6
        if stage >= 4: x0, x1, yF = -6.6, 8.2, -6.4
        gx = 1.4
        P.append(najd.gate(M, (gx, yF, 0), w=2.0 if stage < 4 else 2.6, h=2.3 if stage < 4 else 2.7, mat='door2'))
        gw = (2.0 if stage < 4 else 2.6) / 2 + 0.7
        ms = 0.0 if stage < 3 else 1.1
        P.append(najd.yard_wall(M, (x0, yF), (gx - gw, yF), merlon_step=ms))
        P.append(najd.yard_wall(M, (gx + gw, yF), (x1, yF), merlon_step=ms))
        P.append(najd.yard_wall(M, (x0, yF), (x0, 2.6 if stage < 4 else 5.6), merlon_step=ms))
        P.append(najd.yard_wall(M, (x1, yF), (x1, 0.2), merlon_step=ms))
        for cx, cy in ((x0, yF), (x1, yF)):
            P.append(box("cp", (0.6, 0.6, 2.35), (cx, cy, 0), M['mud'], taper=0.85))
            P.append(najd.finial(M, (cx, cy, 2.33), 0.9))
        # water jar stand in the yard
        clay = m_flat("clay", hexc('b5673c'), rough=0.8, vary=0.15, scale=4, bevel=0.02)
        P.append(lathe("zeer", [(0.1, 0), (0.17, 0.05), (0.27, 0.3), (0.28, 0.48), (0.2, 0.68), (0.13, 0.76), (0.16, 0.84), (0.11, 0.8)], (-2.9, -1.2, 0.0), clay, segs=9))
        P.append(lathe("zeer", [(0.1, 0), (0.17, 0.05), (0.27, 0.3), (0.28, 0.48), (0.2, 0.68), (0.13, 0.76), (0.16, 0.84), (0.11, 0.8)], (-2.9, -1.95, 0.0), clay, segs=9))
    if stage >= 3:
        # ---- shade porch in front of room B, outside stair to the upper floor of A on the west side
        P += najd.porch(M, 4.75, -1.25, 4.2, 2.5, h=2.45)
        P.append(najd.stairs(M, -2.6 - 0.55, 3.1, 1.0, 3.3, 4.4, rot_z=-math.pi / 2))
        A2 = None
        P.append(najd.lantern(M, A.at('S', -1.45, 2.3, 0.0)))
    if stage >= 4:
        # ---- majlis wing to the west (tall single storey with big shutters) and the corner tower
        C = najd.Wall(M, -5.1, -2.6, 4.4, 6.2, 4.3, parapet=0.55)
        C.door('E', -0.8, w=1.2, h=2.2, mat='door2')
        for u in (-1.9, 0.0, 1.9):
            C.window('W', u, 1.3, w=0.75, h=1.25, mat='shut')
        C.window('S', 0.0, 1.3, w=0.9, h=1.3, mat='shut')
        C.window('E', 1.5, 1.3, w=0.75, h=1.25, mat='shut')
        C.vents('S', 0.0, 3.1, rows=3); C.vent_row('W', 3.5, 6); C.vent_row('E', 3.5, 6)
        C.beams('W', 4.0); C.beams('E', 4.0)
        C.band(4.3 + 0.16, 0.22); C.merlons(step=0.7)
        C.spout('W', 2.2)
        P += C.all()
        P += najd.tower(M, 7.2, 4.6, r=1.8, h=8.4)
        P.append(najd.lantern(M, C.at('E', -1.75, 2.3, 0.0)))
    ob = join(P, "house")
    name = "NajdHouse_%d" % stage
    finish(ob, name, "NajdHouse", size=1024 if stage == 1 else 2048, ao_dist=1.6,
           use="Player farmhouse, growth stage %d of 4 (Najd map)" % stage,
           place="Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place.",
           lods='detail', views=((30, 14, 1.0), (150, 20, 1.0), (215, 24, 1.0)), far=32.0)


if __name__ == "__main__":
    for s in ([int(a) for a in sys.argv[1:]] or [1, 2, 3, 4]):
        build(s)
