"""Rear disc mower, two folding wings, 5 m: twelve cutting discs, canvas hoods, wings fold upright for the road."""
from mkit import *
import mfin
W = 2.5; CF = -1.55
def build():
    kit = implement('MowerDisc', model_en='Scythe 500', model_ar='منجل ٥٠٠', cls='disc mower, two wings', tool='Mower'); B = kit.part('Body'); hitch3(kit, HZ, 0); PZ = .74
    box(B, (0, -.36, HZ + .02), (1.05, .14, .16), 'frame', .015); box(B, (0, -.56, HZ + .10), (.30, .34, .30), 'clay', .04, seg=2); cyl(B, (0, -.40, HZ + .10), (0, -.28, HZ + .10), .035, 'steel', 10); sweep(B, [(0, -.18, HZ + .60), (0, -.62, HZ + .30)], .08, .08, 'frame', .012); box(B, (0, -.80, HZ + .06), (.36, .40, .12), 'frame', .015)
    for s, sd in ((1, 'L'), (-1, 'R')):
        x0 = s * .34; sweep(B, [(s * .12, -.95, HZ + .05), (x0, CF + .28, PZ)], .10, .12, 'frame', .012); cyl(B, (x0, CF + .12, PZ), (x0, CF + .44, PZ), .05, 'steel', 12)
        A = kit.part('Wing_' + sd, (x0, CF + .28, PZ), 'Body', 'fold Z ' + ('' if s < 0 else '-') + '82 (up)'); sweep(A, [(x0, CF + .28, PZ), (s * 1.30, CF + .28, PZ + .02), (s * 1.55, CF + .28, PZ - .02)], .12, .12, 'clay', .015); box(A, (s * 1.42, CF + .16, PZ - .04), (.16, .24, .14), 'frame', .015)
        C = kit.part('Cutter_' + sd, (s * 1.42, CF + .06, PZ - .06), 'Wing_' + sd, 'follows the ground: Z +-8'); a, b = s * .03, s * 2.47
        box(C, ((a + b) / 2, CF, .085), (W - .10, .26, .07), 'frame', .015); box(C, (s * 1.42, CF + .04, .36), (.12, .12, .50), 'frame', .012); box(C, ((a + b) / 2, CF - .18, .46), (W - .12, .07, .07), 'clay', .010); box(C, ((a + b) / 2, CF + .30, .46), (W - .12, .06, .06), 'clay', .010)
        for x in (s * .10, s * 1.25, s * 2.40): sweep(C, [(x, CF - .10, .12), (x, CF - .18, .44), (x, CF + .30, .46)], .05, .05, 'clay', .008)
        # hood: sheet top and hanging canvas skirts
        X = frange(a, b, 4); panel(C, [[V(x, f, z) for f, z in ((CF + .52, .40), (CF + .46, .49), (CF + .10, .54), (CF - .30, .52), (CF - .46, .43))] for x in X], 'clay', c=(s * 1.25, CF, .2), t=.012); grid(C, [[V(x, f, z - .013) for f, z in ((CF + .52, .40), (CF + .46, .49), (CF + .10, .54), (CF - .30, .52), (CF - .46, .43))] for x in (a, b)], 'frame', c=(s * 1.25, CF, .2), inside=True)
        for f, z in ((CF + .52, .40), (CF - .46, .43)): 
            for i in range(10): xa, xb = lerp(a, b, i / 10) + s * .006, lerp(a, b, (i + 1) / 10) - s * .006; d = .03 * (1 if f > CF else -1); plate3(C, [(xa, f, z), (xb, f, z), (xb, f + d * (1 + i % 2), .14), (xa, f + d * (1 + (i + 1) % 2), .14)], .008, 'belt')
        for x in (a, b): plate3(C, [(x, CF + .50, .42), (x, CF - .44, .44), (x, CF - .46, .16), (x, CF + .52, .16)], .010, 'belt')
        box(C, (s * 1.25, CF + .10, .546), (1.5, .16, .008), 'teal'); box(C, (s * 2.25, CF + .08, .544), (.24, .24, .010), 'badge'); box(C, (s * 2.484, CF, .47), (.012, .22, .16), 'hazard')
        for i in range(6):
            x = s * (.24 + .404 * i); d = kit.part(f'Disc_{sd}{i + 1}', (x, CF + .05, .13), 'Cutter_' + sd, 'spin Y fast'); revolve(d, [(0, .175), (.06, .17), (.10, .145), (.17, .135), (.185, .12), (.17, .115), (0, .115)], 20, (x, CF + .05, 0), 'soil', 'z')
            for q in (0, math.pi): plate3(d, [(x + math.cos(q + e) * r, CF + .05 + math.sin(q + e) * r, .116) for r, e in ((.15, -.12), (.225, -.09), (.225, .06), (.15, .12))], .004, 'steel')
            with detail(1): box(C, (x, CF - .02, .035), (.16, .30, .03), 'soil', .008)
        ram(kit, 'Ram_Wing_' + sd, (s * .16, CF + .42, PZ + .36), (s * 1.0, CF + .30, PZ + .10), .035, 'Body', 'Wing_' + sd); sheet(B, [(CF + .50, PZ), (CF + .50, PZ + .42), (CF + .36, PZ + .42), (CF + .36, PZ)][::-1], s * .16, .05, 'frame', .008)
        D = kit.part('PTOShaft_' + sd, (s * .16, -.56, HZ + .10), 'Body', 'spin along its length; hide or stretch when folded'); q0, q1 = (s * .16, -.62, HZ + .10), (s * 1.36, CF + .10, .60); cyl(D, q0, q1, .035, 'plastic', 12)
        with detail(1): cyl(D, q0, tuple(lerp(u, v, .1) for u, v in zip(q0, q1)), .06, 'plastic', 12, r1=.045); cyl(D, q1, tuple(lerp(v, u, .1) for u, v in zip(q0, q1)), .06, 'plastic', 12, r1=.045)
    sweep(B, [(0, -.95, HZ + .06), (0, CF + .43, HZ + .06)], .40, .10, 'frame', .012); width_marker(kit, 5.0, CF, 0); kit.col('Col_Body', (0, -1.2, .6), (4.9, 1.4, .8)); kit.poses = {'folded': {'Wing_L': ('f', 82), 'Wing_R': ('f', -82), 'Body': ('f', 0, (0, 0, .15))}, 'raised': {'Wing_L': ('f', 14), 'Wing_R': ('f', -14), 'Body': ('f', 0, (0, 0, .30))}}
    def sc():   # cut fodder lying in two swaths, standing crop ahead
        import random; g = random.Random(3); p = Part('grass')
        for _ in range(2600): s = g.choice((-1, 1)); x, f, l = s * g.gauss(1.25, .38), g.uniform(-9, -2.2), g.uniform(.10, .24); a = g.uniform(0, 6.28); z = .02 + .13 * max(0, 1 - ((abs(x) - 1.25) / .8) ** 2) * g.random(); plate3(p, [(x, f, z), (x + math.cos(a) * l, f + math.sin(a) * l, z + g.uniform(-.01, .06)), (x + math.cos(a) * l - .012, f + math.sin(a) * l + .012, z + .02)], .003, 'green')
        extra_objects([p])
    kit.scene = sc; return kit
VIEWS = {'front': ('folded', (4.2, 5.4, 2.1), (0, -1.0, 1.45), 40, (-1.9, .2, 0)), 'rear': ('raised', (4.2, -6.8, 2.4), (0, -1.2, .85), 38, (3.1, -.4, 0)), 'work': (None, (-4.6, -6.6, 2.6), (0, -1.3, .35), 36, (-1.5, .5, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 7000, 1800)
