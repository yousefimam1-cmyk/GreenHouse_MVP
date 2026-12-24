"""Najd mud-brick kit: one 2K atlas, separate models (wall, corner, gate, tower, store room, bench + jars)."""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
import najd

reset(); M = najd.mats(4.5); P = []; S = 9.0
def add(objs, pid, x):
    o = join(objs, "p%d" % pid); move(o, (x, 0, 0)); piece(o, pid); P.append(o)

add([najd.yard_wall(M, (-2, 0), (2, 0), merlon_step=1.0)], 1, 0)
add([box("cp", (0.62, 0.62, 2.35), (0, 0, 0), M['mud'], taper=0.85), tag(najd.finial(M, (0, 0, 2.33), 0.9), 1)], 2, S * 0.5)
add([najd.gate(M, (0, 0, 0), w=2.6, h=2.7)], 3, S)
add(najd.tower(M, 0, 0, r=1.8, h=8.4), 4, S * 2)
R = najd.Wall(M, 0, 0, 3.8, 3.2, 2.8, parapet=0.45)
R.door('S', -0.5, w=0.95, h=1.95); R.vents('S', -0.5, 2.3, rows=2); R.window('S', 1.1, 1.2); R.beams('S'); R.beams('N'); R.vent_row('E', 2.2, 3, span=1.4); R.vent_row('W', 2.2, 3, span=1.4)
R.band(2.8 + 0.12, 0.18); R.merlons(step=0.75); R.spout('E', 0.6)
add(R.all(), 5, S * 3)
clay = m_flat("clay", hexc('b5673c'), rough=0.8, vary=0.15, scale=4, bevel=0.02)
prof = [(0.1, 0), (0.17, 0.05), (0.27, 0.3), (0.28, 0.48), (0.2, 0.68), (0.13, 0.76), (0.16, 0.84), (0.11, 0.8)]
add([box("bench", (2.0, 0.55, 0.45), (0, 0, 0), M['mud'], bevel=0.06), lathe("z", prof, (-0.55, 0.05, 0.45), clay, segs=9), lathe("z", prof, (0.3, 0, 0.45), clay, segs=9),
     box("mat", (0.5, 0.45, 0.03), (0.75, 0, 0.45), M['thatch'])], 6, S * 3.7)
ob = join(P, "kit")
place = "Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint."
finish_kit(ob, "NajdKit", "NajdKit", [
    dict(id=1, name="NajdWall_4m", origin=(0, 0, 0), use="Yard wall segment 4 m long, 2.1 m high, runs along X", place=place),
    dict(id=2, name="NajdWall_Corner", origin=(S * 0.5, 0, 0), use="Corner / end pier with stepped finial", place=place),
    dict(id=3, name="NajdGate", origin=(S, 0, 0), use="Gate with two piers and a painted two-leaf door, 4 m wide overall, opening faces +Z", place=place),
    dict(id=4, name="NajdTower", origin=(S * 2, 0, 0), use="Round watch tower (marqab), landmark", place="Najd map: hill tops, village corner, late farm upgrade"),
    dict(id=5, name="NajdRoom", origin=(S * 3, 0, 0), use="Small mud store room / village house, door faces +Z", place="Najd villages, neighbours, farm store"),
    dict(id=6, name="NajdBench", origin=(S * 3.7, 0, 0), use="Mud bench (dakka) with two water jars and a mat", place="Beside doors, village square, market"),
], size=2048, ao_dist=1.5, far=38.0)
