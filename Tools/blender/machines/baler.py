"""Round baler: wide tine pickup, drum-shaped press chamber, rear gate that opens upwards, net box, bale ramp."""
from mkit import *
import mfin
from bales import round_bale
CF, CZ, RC, HW = -2.72, 1.20, .80, .68
def build():
    kit = implement('BalerRound', model_en='Drum 120', model_ar='أسطوانة ١٢٠', cls='round baler', tool='Baler', bale='BaleRound'); B = kit.part('Body'); drawbar(kit, -1.62, .40); pto(kit, -.10, -1.30, .72, .86)
    box(B, (0, -1.46, .88), (.34, .34, .36), 'frame', .03); box(B, (0, -1.72, .56), (1.5, .12, .14), 'frame', .012); arc = lambda a0, a1, n, r=RC: [(CF + math.cos(math.radians(a)) * r, CZ + math.sin(math.radians(a)) * r) for a in frange(a0, a1, n)]
    fr = arc(93, 0, 8) + [(CF + RC, CZ - .28), (CF + .42, .50), (CF + .02, .44)]; gt = arc(94, 262, 13) + [(CF - .02, .44)]
    G = kit.part('Gate', (0, CF - .02, CZ + RC + .04), 'Body', 'open X 0..60')
    for P_, o, cc in ((B, fr, 'clay'), (G, gt, 'clay')):
        op = [(f + (.012 if P_ is B else -.012), z) for f, z in o]; panel(P_, [[V(x, f, z) for f, z in (o[:-2] if P_ is B else o[:-1])] for x in frange(-HW, HW, 3)], cc, c=(0, CF, CZ), t=.016); grid(P_, [[V(x, CF + (f - CF) * .97, CZ + (z - CZ) * .97) for f, z in (o[:-2] if P_ is B else o[:-1])] for x in (-HW, HW)], 'belt', c=(0, CF, CZ), inside=True)
        for s in (1, -1): sheet(P_, op[::-1], s * HW, .03, 'cream', .008)
        for x in (-.45, 0, .45):
            q = [V(x, f, z) for f, z in arc(*((88, 8) if P_ is B else (100, 250)), 8, RC + .02)]; [sweep(P_, [(x, a[0], a[1]), (x, b[0], b[1])], .06, .035, cc, .006) for a, b in zip(arc(*((88, 8) if P_ is B else (100, 250)), 8, RC + .014), arc(*((88, 8) if P_ is B else (100, 250)), 8, RC + .014)[1:])]
    # side structure: hoops, chain guards, stripes, badge
    for s in (1, -1):
        x = s * (HW + .03)
        for P_, a in ((B, (86, 4)), (G, (98, 256))): [sweep(P_, [(x, p[0], p[1]), (x, q[0], q[1])], .035, .06, 'clay', .006) for p, q in zip(arc(*a, 9, RC - .06), arc(*a, 9, RC - .06)[1:])]
        sheet(B, [(CF + .74, .60), (CF + .74, 1.36), (CF + .40, 1.66), (CF + .10, 1.66), (CF + .10, .60)][::-1], s * (HW + .06), .06, 'teal', .02); box(B, (s * (HW + .093), CF + .44, 1.28), (.006, .26, .26), 'badge'); box(G, (s * (HW + .022), CF - .40, 1.20), (.012, .50, .12), 'teal', .003)
        with detail(1): [cyl(G, (s * (HW + .01), CF + math.cos(math.radians(a)) * .62, CZ + math.sin(math.radians(a)) * .62), (s * (HW + .05), CF + math.cos(math.radians(a)) * .62, CZ + math.sin(math.radians(a)) * .62), .045, 'steel', 12) for a in (125, 155, 185, 215, 240)]
        cyl(B, (s * .5, CF - .02, CZ + RC + .04), (s * (HW + .08), CF - .02, CZ + RC + .04), .04, 'steel', 12); sweep(B, [(s * .60, -1.72, .56), (s * .80, CF, .46)], .08, .12, 'frame', .01); sweep(B, [(s * (HW + .05), CF + .06, .50), (s * (HW + .05), CF + .06, CZ + RC)], .05, .08, 'frame', .008)
        sd = 'L' if s > 0 else 'R'; wheel(kit, 'Wheel_' + sd, s * 1.02, CF, .46, .34, s, .23, 'dish', lugs=14, nuts=6, tread='road'); kit.parents['Wheel_' + sd] = 'Body'; kit.moves['Wheel_' + sd] = 'spin X'; farm_lugs(kit, 'Wheel_' + sd, s, 16); cyl(B, (s * .5, CF, .46), (s * .95, CF, .46), .05, 'frame', 10)
        guard(B, s * 1.02, CF, .46, .58, .38, 30, 150, 'teal'); box(B, (s * .85, CF, 1.02), (.30, .06, .04), 'frame', .005); ram(kit, 'Ram_Gate_' + sd, (s * (HW + .10), CF + .10, .92), (s * (HW + .10), CF - .40, 1.62), .035, 'Body', 'Gate')
    # press rollers seen through the open gate
    for i, a in enumerate((60, 35, 10, -15)): f, z = CF + math.cos(math.radians(a)) * .70, CZ + math.sin(math.radians(a)) * .70; r = kit.part('Roller_%d' % (i + 1), (0, f, z), 'Body', 'spin X'); cyl(r, (-HW + .03, f, z), (HW - .03, f, z), .085, 'soil', 14)
    box(B, (0, CF + .70, CZ + .64), (1.40, .32, .28), 'cream', .04, seg=2, rot=(-42, 0, 0)); box(B, (0, CF + .823, CZ + .755), (1.2, .006, .10), 'teal', rot=(-42, 0, 0)); [box(B, (x, CF + .60, CZ + .52), (.06, .20, .20), 'frame', .008, rot=(-42, 0, 0)) for x in (-.5, .5)]
    # pickup: 2.2 m of tines plus gathering wheels, swath up to 3 m
    pf, pz, pw = -1.92, .34, 1.10; U_ = kit.part('PickupFrame', (0, CF + .5, .62), 'Body', 'lift X 0..-14'); P = kit.part('Pickup', (0, pf, pz), 'PickupFrame', 'spin X (up at the front)')
    for s in (1, -1): sheet(U_, [(pf + .24, .20), (pf + .24, .50), (pf + .02, .62), (CF + .34, .74), (CF + .34, .46), (pf - .16, .14)][::-1], s * (pw + .03), .03, 'clay', .008)
    box(U_, (0, pf - .28, .34), (2 * pw, .05, .30), 'frame', .008); cyl(P, (-pw, pf, pz), (pw, pf, pz), .06, 'frame', 12)
    for i in range(4): a = i * math.pi / 2; f, z = pf + math.cos(a) * .15, pz + math.sin(a) * .15; cyl(P, (-pw, f, z), (pw, f, z), .014, 'steel', 6); [cyl(P, (x, f, z), (x, pf + math.cos(a - .25) * .29, pz + math.sin(a - .25) * .29), .005, 'steel', 4) for x in frange(-pw + .05, pw - .05, 21)]
    with detail(1): [panel(U_, [[V(x + d, pf + math.cos(t) * .20, pz + math.sin(t) * .20) for t in frange(-1.9, 2.4, 9)] for d in (-.03, .03)], 'clay', c=(x, pf, pz), t=.004, bev=0) for x in frange(-pw + .10, pw - .10, 20)]
    tube(U_, [(-pw - .03, pf + .02, .62), (-pw - .03, pf + .22, .74), (pw + .03, pf + .22, .74), (pw + .03, pf + .02, .62)], .018, 'frame', 8); 
    with detail(1): [tube(U_, [(x, pf + .22, .74), (x, pf - .05, .70), (x, pf - .30, .60)], .008, 'steel', 5) for x in frange(-1.0, 1.0, 14)]
    for s, sd in ((1, 'L'), (-1, 'R')):
        c = (s * (pw + .22), pf - .05, .17); w = kit.part('GaugeWheel_' + sd, c, 'PickupFrame', 'spin X'); revolve(w, [(0, -.05), (.12, -.05), (.17, -.035), (.17, .035), (.12, .05), (0, .05)], 18, c, 'rubber', 'x', flip=True); cyl(w, (c[0] - .055, c[1], c[2]), (c[0] + .055, c[1], c[2]), .06, 'cream', 12); sweep(U_, [(s * (pw + .04), pf - .2, .50), (s * (pw + .22), pf - .20, .46), (s * (pw + .22) , pf - .05, .36)], .04, .04, 'frame', .005); [sweep(U_, [(s * (pw + .22) + d, pf - .05, .36), (s * (pw + .22) + d, pf - .05, .17)], .02, .04, 'frame') for d in (-.075, .075)]
        g = (s * (pw + .26), pf + .42, .42); gw = kit.part('GatherWheel_' + sd, g, 'PickupFrame', 'spin with ground speed about its axle'); M = Matrix.Translation(V(*g)) @ Matrix.Rotation(math.radians(s * 38), 4, 'Z') @ Matrix.Translation(-V(*g)); q = Part('t'); cyl(q, (g[0] - .03, g[1], g[2]), (g[0] + .03, g[1], g[2]), .07, 'clay', 12); [cyl(q, g, (g[0] + .03, g[1] + math.cos(a) * .40, g[2] + math.sin(a) * .40), .006, 'steel', 4) for a in frange(0, 2 * math.pi, 20)[:-1]]; gw.merge(q.bm, None, M); sweep(U_, [(s * (pw + .03), pf + .1, .60), (s * (pw + .16), pf + .36, .62), (g[0], g[1], g[2])], .035, .035, 'frame', .005)
    # ramp
    for s in (1, -1): tube(B, [(s * .4, CF - .1, .42), (s * .4, CF - .7, .30), (s * .4, CF - 1.25, .06)], .025, 'frame', 8)
    for f, z in ((CF - .7, .30), (CF - 1.22, .07)): cyl(B, (-.62, f, z), (.62, f, z), .04, 'steel', 10)
    lamps(kit, .50, CF - RC - .05, 1.62, 'Gate'); [box(G, (s * .5, CF - .74, 1.62), (.08, .14, .06), 'frame', .006) for s in (1, -1)]
    kit.anchor('Anchor_Bale', (0, CF, CZ)); kit.anchor('Anchor_BaleOut', (0, CF - 2.1, .61)); width_marker(kit, 3.0, pf, 0); kit.col('Col_Body', (0, CF, 1.25), (1.6, 1.7, 1.6)); kit.col('Col_Pickup', (0, pf, .4), (2.3, .7, .5)); kit.poses = {'open': {'Gate': ('x', 58)}, 'transport': {'PickupFrame': ('x', -14)}}
    def sc(): p = Part('b'); round_bale(p, (0, CF - 2.35, .61)); round_bale(p, (3.4, CF - 6.5, .61), seed=5); extra_objects([p])
    kit.scene = sc; return kit
VIEWS = {'front': ('transport', (4.6, 2.9, 2.0), (0, -1.9, 1.0), 42, (-1.9, -1.0, 0)), 'rear': (None, (4.4, -9.0, 2.3), (.4, -2.9, 1.0), 40, (2.1, -1.9, 0)), 'work': ('open', (-5.4, -7.8, 2.2), (0, -3.1, 1.25), 38, (-2.0, -2.0, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 7000, 1800)
