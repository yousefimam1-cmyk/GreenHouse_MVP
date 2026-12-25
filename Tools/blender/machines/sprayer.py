"""Mounted boom sprayer: 1000 l poly tank, 12 m boom in five sections, 24 nozzles at 0.5 m, folds upright."""
from mkit import *
import mfin
ZB, BF = .62, -1.52
def truss(p, x0, x1, taper=1.0):
    s = 1 if x1 > x0 else -1; h = .30; n = max(3, int(abs(x1 - x0) / .40)); X = frange(x0, x1, n); hh = lambda x: h * lerp(1, taper, (x - x0) / (x1 - x0))
    sweep(p, [(x0, BF, ZB), (x1, BF, ZB)], .045, .045, 'clay', .005); sweep(p, [(x0, BF, ZB + h), (x1, BF, ZB + h * taper)], .040, .040, 'clay', .005)
    for i in range(n): a, b = X[i], X[i + 1]; sweep(p, [(a, BF, ZB if i % 2 else ZB + hh(a)), (b, BF, ZB + hh(b) if i % 2 else ZB)], .020, .020, 'clay')
    for x in (X[0] + s * .02, X[-1] - s * .02): sweep(p, [(x, BF, ZB), (x, BF, ZB + hh(x))], .04, .04, 'clay', .004)
def nozzles(p, xs):
    a, b = min(xs), max(xs); cyl(p, (a - .12, BF - .06, ZB - .03), (b + .12, BF - .06, ZB - .03), .013, 'steel', 8)
    for x in xs: cyl(p, (x, BF - .06, ZB - .03), (x, BF - .06, ZB - .10), .017, 'plastic', 8); cyl(p, (x, BF - .06, ZB - .10), (x, BF - .06, ZB - .125), .012, 'green', 6, r1=.008)
    with detail(2):
        for x in xs: box(p, (x, BF - .06, ZB - .03), (.05, .04, .045), 'plastic', .006)
def build():
    kit = implement('SprayerBoom', model_en='Mist 12', model_ar='رذاذ ١٢', cls='mounted boom sprayer', tool='Sprayer', tank_l=1000, nozzles=24); B = kit.part('Body'); hitch3(kit, HZ, 0)
    for s in (1, -1): sweep(B, [(s * .41, -.18, HZ + .02), (s * .41, -.18, .42), (s * .41, -1.20, .42)], .07, .07, 'frame', .01); sweep(B, [(s * .06, -.18, HZ + .60), (s * .41, -.24, .46)], .05, .05, 'frame', .008); ST = kit.part('Stand', (0, -.62, .42), 'Body', 'parking feet: show only when parked'); box(ST, (s * .41, -.62, .20), (.06, .10, .40), 'frame', .008); box(ST, (s * .41, -.62, .015), (.16, .22, .03), 'frame', .005)
    box(B, (0, -.30, .42), (.84, .07, .07), 'frame', .01); box(B, (0, -1.16, .42), (.84, .07, .07), 'frame', .01)
    # tank: rounded moulded body, ring of sections along x
    T = kit.part('Tank', (0, -.72, .46), 'Body'); cf, cz, hw = -.72, .98, .76; sec = lambda k: [(cf + math.copysign(abs(math.cos(a)) ** .55, math.cos(a)) * .44 * k, cz + math.copysign(abs(math.sin(a)) ** .55, math.sin(a)) * .50 * k) for a in frange(0, 2 * math.pi, 24)]
    xs = [(-hw, .86), (-hw + .015, .93), (-hw + .06, .985), (-hw + .14, 1), (-.30, 1), (-.27, .97), (-.21, .97), (-.18, 1), (.18, 1), (.21, .97), (.27, .97), (.30, 1), (hw - .14, 1), (hw - .06, .985), (hw - .015, .93), (hw, .86)]; grid(T, [[V(x, f, z) for f, z in sec(k)] for x, k in xs], 'poly', c=(0, cf, cz))
    for s in (1, -1): q = [V(s * hw, f, z) for f, z in sec(.86)[:-1]]; vs = [T.bm.verts.new(v) for v in q]; T.face(vs, 'poly', flip=(s < 0))
    weld(T, 1e-4); cyl(T, (0, cf + .05, cz + .49), (0, cf + .05, cz + .55), .21, 'plastic', 24); cyl(T, (0, cf + .05, cz + .55), (0, cf + .05, cz + .575), .235, 'plastic', 24); box(T, (0, cf + .05, cz + .59), (.26, .05, .03), 'plastic', .008)
    for x in (-.24, .24): sweep(B, [(x, cf + .458, .46), (x, cf + .458, cz + .42), (x, cf + .38, cz + .50), (x, cf - .38, cz + .50), (x, cf - .458, cz + .42), (x, cf - .458, .46)], .05, .012, 'galv')
    # level tube on the left end, clear and readable
    lx = hw + .03; cyl(B, (lx, cf + .22, .60), (lx, cf + .22, 1.40), .022, 'poly', 10); L = kit.part('Fill', (lx, cf + .22, .60), 'Body', 'scale Y 0..1 = tank level'); cyl(L, (lx, cf + .22, .60), (lx, cf + .22, 1.36), .0245, 'green', 10); box(T, (hw + .004, cf - .06, cz), (.008, .30, .30), 'badge'); [box(T, (hw + .006, cf + .30, .62 + .09 * i), (.006, .06 if i % 2 else .10, .010), 'plastic') for i in range(9)]
    box(T, (-hw - .10, cf, .98), (.18, .42, .34), 'poly', .05, seg=2); cyl(T, (-hw - .10, cf, 1.15), (-hw - .10, cf, 1.20), .07, 'plastic', 14)           # clean water
    # pump, valves, filter, hoses
    cyl(B, (0, -.12, .50), (0, -.32, .50), .12, 'red', 16); [cyl(B, (0, -.22, .50), (math.cos(a) * .19, -.22, .50 + math.sin(a) * .19), .055, 'red', 12) for a in (0, 1.05, 2.09, 3.14)]; box(B, (.62, -.24, 1.02), (.30, .14, .30), 'plastic', .02); [cyl(B, (.53 + .09 * i, -.17, 1.06), (.53 + .09 * i, -.12, 1.06), .028, 'red' if i else 'dial', 12) for i in range(3)]; sweep(B, [(.41, -.20, .60), (.62, -.24, .90)], .04, .05, 'frame', .006); cyl(B, (-.60, -.22, .55), (-.60, -.22, .85), .055, 'green', 14); cyl(B, (-.60, -.22, .85), (-.60, -.22, .91), .065, 'plastic', 14); sweep(B, [(-.41, -.2, .70), (-.60, -.22, .70)], .03, .04, 'frame')
    tube(B, [(.12, -.22, .56), (.40, -.20, .66), (.58, -.22, .90)], .018, 'hose', 6); tube(B, [(-.12, -.22, .50), (-.40, -.18, .48), (-.60, -.20, .54)], .024, 'hose', 6); tube(B, [(-.60, -.22, .90), (-.55, -.24, 1.05), (-.30, -.30, .54), (-.05, -.5, .45)], .022, 'hose', 6); tube(B, [(.70, -.28, .92), (.95, -.6, .62), (.92, -1.2, .52), (.5, BF + .08, .72)], .018, 'hose', 6); tube(B, [(.62, -.28, .90), (.86, -.6, .52), (.80, -1.2, .46), (.1, BF + .08, .66)], .018, 'hose', 6)
    # mast and boom
    for s in (1, -1): sweep(B, [(s * .30, -1.32, .38), (s * .30, -1.32, 1.86)], .06, .08, 'frame', .008); sweep(B, [(s * .41, -1.16, .42), (s * .30, -1.32, .42)], .06, .06, 'frame', .008); sweep(B, [(s * .30, -1.30, 1.50), (s * .24, cf - .40, cz + .49)], .03, .04, 'frame', .005)
    box(B, (0, -1.32, 1.86), (.72, .07, .07), 'frame', .01); C = kit.part('Boom', (0, BF, ZB), 'Body', 'height Y 0..0.9'); 
    for s in (1, -1): sweep(C, [(s * .36, -1.38, ZB - .02), (s * .36, -1.38, ZB + .42)], .05, .09, 'clay', .008); box(C, (s * .33, -1.44, ZB + .15), (.08, .12, .30), 'clay', .008)
    cyl(B, (0, -1.32, 1.86), (0, -1.32, 1.30), .045, 'clay', 12); R = kit.part('BoomRam', (0, -1.32, ZB + .34), 'Boom', 'moves with Boom'); cyl(R, (0, -1.32, ZB + .34), (0, -1.32, ZB + 1.2), .024, 'chrome', 10); box(C, (0, -1.38, ZB + .34), (.70, .06, .06), 'clay', .008)
    truss(C, -1.17, 1.17); nozzles(C, [-.75, -.25, .25, .75]); I1, I2 = 1.20, 3.60
    for s, sd in ((1, 'L'), (-1, 'R')):
        A = kit.part('Boom1_' + sd, (s * I1, BF, ZB + .15), 'Boom', 'fold Z 90 (up)'); Z_ = kit.part('Boom2_' + sd, (s * I2, BF, ZB + .36), 'Boom1_' + sd, 'fold Z 180 (over the inner section)'); truss(A, s * 1.23, s * 3.56, .85); truss(Z_, s * 3.64, s * 5.95, .35); nozzles(A, [s * (1.25 + .5 * i) for i in range(5)]); nozzles(Z_, [s * (3.75 + .5 * i) for i in range(5)])
        for P_, x, z in ((C, I1 - .05, ZB + .15), (A, I2 - .06, ZB + .32)): box(P_, (s * x, BF, z), (.10, .10, .16), 'frame', .008); cyl(P_, (s * (x + .05), BF - .09, z + (.0 if P_ is C else .04)), (s * (x + .05), BF + .09, z + (.0 if P_ is C else .04)), .025, 'steel', 10)
        for P_, x, z in ((A, I1 + .06, ZB + .15), (Z_, I2 + .07, ZB + .30)): box(P_, (s * x, BF, z), (.10, .07, .14), 'frame', .008)
        ram(kit, 'Ram_Boom1_' + sd, (s * .55, BF + .12, ZB + .30), (s * 1.55, BF + .12, ZB + .36), .028, 'Boom', 'Boom1_' + sd); cyl(Z_, (s * 5.95, BF - .02, ZB - .05), (s * 5.95, BF - .02, ZB + .14), .05, 'hazard', 10); tube(A, [(s * 1.0, BF - .05, ZB + .06), (s * 1.2, BF - .11, ZB + .02), (s * 1.4, BF - .06, ZB)], .012, 'hose', 6)
    kit.moves['Tank'] = 'fixed'; width_marker(kit, 12.0, BF, 0); kit.anchor('Anchor_Fill', (0, cf + .05, cz + .60)); kit.col('Col_Body', (0, -.8, 1.0), (1.7, 1.3, 1.3)); fo = {f'Boom{i}_{d}': ('f', (90 if i == 1 else 180) * (1 if d == 'L' else -1)) for i in (1, 2) for d in 'LR'}
    kit.poses = {'folded': fo, 'half': {k: ('f', v[1] / 2) for k, v in fo.items()}, 'raised': dict(fo, Body=('f', 0, (0, 0, .35)))}; return kit
VIEWS = {'front': ('folded', (4.6, 5.2, 2.2), (0, -.8, 1.55), 40, (-2.1, .1, 0)), 'rear': ('folded', (4.4, -8.0, 2.4), (0, -.8, 1.6), 40, (2.1, -.2, 0)), 'work': (None, (-5.2, -9.6, 2.9), (-.35, -1.2, .75), 28, (-1.9, .2, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 6000, 1500)
