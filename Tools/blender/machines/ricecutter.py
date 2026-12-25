"""Small tracked rice harvester for Delta fields: 1.6 m cut, open driver's stand under a canopy, bagging spout, light on wet soil."""
from mkit import *
import mfin
W, FB = 1.6, 1.30
def build():
    kit = Kit('RiceHarvesterSmall'); kit.meta.update(maker_en='Barseem', maker_ar='برسيم', model_en='Delta 160', model_ar='دلتا ١٦٠', cls='small tracked rice harvester', tool='Harvester', tank_kg=400); B = kit.part('Body')
    # rubber tracks
    for s, sd in ((1, 'L'), (-1, 'R')):
        x = s * .52; T = kit.part('Track_' + sd, (x, -.10, .30), 'Body', 'scroll the texture; lugs are part of the belt'); arc = lambda f, z, r, a0, a1, n=8: [(f + math.cos(math.radians(a)) * r, z + math.sin(math.radians(a)) * r) for a in frange(a0, a1, n)]; L_ = arc(.72, .24, .24, -90, 80) + arc(-.95, .32, .24, 90, 215) + [(-.82, .0)]; n = len(L_); hw = .17
        o = [[T.bm.verts.new(V(x + d, f, z)) for d in (-hw, hw)] for f, z in L_]; ic = [[T.bm.verts.new(V(x + d, f + (-.11 - f) * .055, z + (.27 - z) * .16)) for d in (-hw, hw)] for f, z in L_]
        for i in range(n): j = (i + 1) % n; [T.face([a[i][0], a[j][0], a[j][1], a[i][1]], 'rubber', fl) for a, fl in ((o, True), (ic, False))]; [T.face([o[i][k], o[j][k], ic[j][k], ic[i][k]], 'rubber', k == 1) for k in (0, 1)]
        P = [];  D_ = [math.dist(L_[i], L_[(i + 1) % n]) for i in range(n)]; tot = sum(D_); N = 30
        for q in range(N):
            d = tot * q / N; i = 0
            while d > D_[i]: d -= D_[i]; i += 1
            a, b = L_[i], L_[(i + 1) % n]; t = d / D_[i]; an = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])); box(T, (x, lerp(a[0], b[0], t), lerp(a[1], b[1], t)), (2 * hw - .01, .05, .05), 'rubber', .006, rot=(-an, 0, 0))
        for nm, f, z, r in (('Sprocket', -.95, .32, .19), ('Idler', .72, .24, .18)):
            w = kit.part(f'{nm}_{sd}', (x, f, z), 'Body', 'spin X'); cyl(w, (x - .05, f, z), (x + .05, f, z), r, 'steel', 20); cyl(w, (x - .10, f, z), (x + .10, f, z), r * .45, 'frame', 14); [cyl(w, (x + s * .05, f + math.cos(a) * r * .72, z + math.sin(a) * r * .72), (x + s * .062, f + math.cos(a) * r * .72, z + math.sin(a) * r * .72), .022, 'under', 8) for a in frange(0, 2 * math.pi, 6)[:-1]]
        for i, f in enumerate((-.60, -.30, 0, .30)): w = kit.part(f'Roller_{sd}{i + 1}', (x, f, .145), 'Body', 'spin X'); cyl(w, (x - .07, f, .145), (x + .07, f, .145), .10, 'steel', 14)
        box(B, (x, -.12, .30), (.10, 1.35, .09), 'frame', .012)
    box(B, (0, -.15, .56), (1.24, 2.1, .10), 'frame', .015); [box(B, (0, f, .40), (1.0, .10, .24), 'frame', .01) for f in (-.6, .35)]
    # threshing box on the right rear, straw outlet, engine behind the seat
    prism(B, [(.30, .62), (.30, 1.30), (.10, 1.52), (-1.10, 1.52), (-1.42, 1.30), (-1.42, .62)][::-1], -.64, .06, 'clay', .03); box(B, (-.655, -.55, 1.06), (.012, 1.3, .13), 'teal', .003); box(B, (-.66, -.95, 1.28), (.008, .20, .20), 'badge'); [box(B, (-.655, -.05 - .42 * i, .82), (.018, .38, .26), 'clay', .010) for i in range(3)]
    with detail(1): [box(B, (-.668, -.05, .74 + .03 * i), (.012, .30, .012), 'under') for i in range(6)]
    cyl(B, (-.29, .02, 1.50), (-.29, -1.02, 1.50), .20, 'clay', 20); plate3(B, [(-.60, -1.40, 1.24), (.02, -1.40, 1.24), (.06, -1.72, .98), (-.64, -1.72, .98)], .014, 'clay', .003); [plate3(B, [(x, -1.40, 1.24), (x2, -1.72, .98), (x2, -1.70, .74), (x, -1.40, .80)], .012, 'clay') for x, x2 in ((-.60, -.64), (.02, .06))]; kit.anchor('Anchor_Straw', (-.29, -1.72, .85))
    box(B, (.38, -.62, .88), (.56, .74, .54), 'cream', .04, seg=2); [box(B, (.664, -.42 - .08 * i, .88), (.012, .03, .34), 'under') for i in range(7)]; tube(B, [(.45, -.88, 1.14), (.45, -.88, 1.58), (.45, -.96, 1.66)], .025, 'steel', 10); cyl(B, (.45, -.88, 1.2), (.45, -.88, 1.46), .045, 'galv', 12); kit.anchor('Anchor_Exhaust', (.45, -.97, 1.67))
    # grain bin with level and bag spout, left rear
    bx, bf = .38, -1.18; [box(B, (bx + s * .27, bf, 1.18), (.02, .34, .64), 'cream', .004) for s in (1, -1)]; [box(B, (bx, bf + s * .17, 1.18), (.56, .02, .64), 'cream', .004) for s in (1, -1)]; F = kit.part('Fill', (bx, bf, .88), 'Body', 'scale Y 0..1 = bin level'); grid(F, [[V(bx + x * .255, bf + f * .155, .88 + .54 + .05 * (1 - x * x) * (1 - f * f)) for f in frange(-1, 1, 6)] for x in frange(-1, 1, 8)], 'grain', c=(bx, bf, .9)); box(B, (bx, bf, .85), (.54, .34, .04), 'cream'); tube(B, [(-.10, -1.0, 1.60), (.16, -1.12, 1.74), (.34, -1.17, 1.66)], .06, 'galv', 12); cyl(B, (bx, bf, .86), (bx, bf - .02, .70), .08, 'frame', 12, r1=.06); sweep(B, [(bx, bf, .70), (bx, bf - .24, .66)], .16, .12, 'frame', .01); box(B, (bx, bf - .20, .42), (.52, .36, .03), 'galv', .005); [sweep(B, [(bx + s * .2, -1.0, .54), (bx + s * .2, bf - .34, .42)], .03, .04, 'frame') for s in (1, -1)]; kit.anchor('Anchor_Unload', (bx, bf - .32, .62))
    # driver: seat, lever console, canopy
    box(B, (.36, .42, .63), (.62, .86, .04), 'galv', .006); box(B, (.36, -.10, .92), (.40, .38, .10), 'seat', .035, seg=2); box(B, (.36, -.29, 1.14), (.38, .08, .34), 'seat', .03, seg=2, rot=(-8, 0, 0)); box(B, (.36, .74, .90), (.44, .16, .52), 'cream', .03, seg=2); box(B, (.36, .72, 1.18), (.38, .18, .05), 'plastic', .012, rot=(-15, 0, 0)); [cyl(B, (.36 + d, .72, 1.19), (.36 + d, .70, 1.34), .010, 'steel', 6) for d in (-.12, 0, .12)]; [cyl(B, (.36 + d, .70, 1.34), (.36 + d, .695, 1.375), .020, k, 10) for d, k in ((-.12, 'red'), (0, 'plastic'), (.12, 'plastic'))]
    for x in (.08, .66): tube(B, [(x, -.40, .60), (x, -.40, 1.95), (x, .80, 2.02)], .018, 'frame', 8)
    CP = [[V(x, f, z + .05 * (1 - ((x - .37) / .42) ** 2)) for f, z in ((-.62, 1.93), (.1, 2.0), (.98, 2.02))] for x in frange(-.05, .79, 6)]; panel(B, CP, 'teal', c=(.37, .2, 1.4), t=.014); grid(B, [[p - Vector((0, 0, .015)) for p in r] for r in CP], 'cream', c=(.37, .2, 3.0)); kit.anchor('Anchor_Driver', (.36, -.10, 1.00)); kit.anchor('Anchor_CabCam', (.36, -.12, 1.62)); kit.anchor('Anchor_Exit', (1.4, .4, 0))
    # feeder on the right side and the header
    E = kit.part('Feeder', (-.29, .30, 1.10), 'Body', 'raise X 0..-20'); prism(E, [(.28, .78), (.28, 1.36), (FB + .06, .72), (FB + .06, .18), (FB - .16, .18)][::-1], -.56, -.02, 'clay', .02); ram(kit, 'Ram_Feeder', (-.10, .56, .52), (-.10, 1.14, .38), .035, 'Body', 'Feeder'); H = kit.part('Header', (0, FB, .45), 'Feeder', 'follows Feeder'); sweep(E, [(-.04, 1.0, .55), (.55, FB, .40)], .06, .07, 'frame', .008)
    box(H, (0, FB + .06, .48), (W + .04, .03, .62), 'clay', .006); box(H, (0, FB + .04, .80), (W + .06, .08, .08), 'clay', .01); box(H, (-.29, FB + .078, .42), (.46, .008, .38), 'under'); tr = [(FB + .07, .26), (FB + .14, .16), (FB + .28, .11), (FB + .56, .10)]; panel(H, [[V(x, f, z) for f, z in tr] for x in frange(-W / 2, W / 2, 3)], 'steel', c=(0, FB + .3, .6), inside=True, t=.02, bev=0); grid(H, [[V(x, f, z - .02) for f, z in tr] for x in frange(-W / 2, W / 2, 3)], 'clay', c=(0, FB + .3, .6)); au = kit.part('HeaderAuger', (0, FB + .27, .31), 'Header', 'spin X'); cyl(au, (-W / 2 + .02, FB + .27, .31), (W / 2 - .02, FB + .27, .31), .07, 'clay', 14); helix(au, (0, FB + .27, .31), .065, .16, W / 2 - .03, -.05, 4, 'soil', 1, 14); helix(au, (0, FB + .27, .31), .065, .16, -W / 2 + .03, -.52, 1.4, 'soil', -1, 14)
    kf = FB + .57; K = kit.part('Knife', (0, kf, .115), 'Header', 'slide X +-0.03 fast'); box(K, (0, kf, .115), (W - .04, .03, .01), 'steel')
    with detail(1): [plate3(K, [(x - .03, kf + .01, .118), (x + .03, kf + .01, .118), (x + .006, kf + .07, .118), (x - .006, kf + .07, .118)], .004, 'soil') for x in frange(-W / 2 + .05, W / 2 - .05, 24)]
    for s in (1, -1): prism(H, [(FB + .04, .14), (FB + .04, .78), (FB + .24, .74), (kf + .06, .34), (kf + .55, .10), (kf + .52, .06), (kf, .07)][::-1], s * (W / 2 + .015) - .02, s * (W / 2 + .015) + .02, 'clay', .008)
    A = kit.part('ReelArms', (0, FB + .06, .90), 'Header', 'raise X 0..-20'); [sweep(A, [(s * (W / 2 + .05), FB + .06, .86), (s * (W / 2 + .05), kf - .02, .72)], .035, .05, 'clay', .006) for s in (1, -1)]; cyl(A, (-W / 2 - .06, FB + .06, .86), (W / 2 + .06, FB + .06, .86), .02, 'frame', 8); R = kit.part('Reel', (0, kf - .02, .72), 'ReelArms', 'spin X (top forward)'); reel(R, W / 2 + .01, kf - .02, .72, .42, 5, (-1, 0, 1), 12)
    [box(kit.part('Lamp_Head_' + sd, (.36 + d, .83, 1.0), 'Body'), (.36 + d, .825, 1.02), (.11, .02, .09), 'lamp_head', .01) for d, sd in ((.13, 'L'), (-.13, 'R'))]
    width_marker(kit, W, kf, .1); kit.parents['Work_L'] = kit.parents['Work_R'] = 'Header'; kit.col('Col_Body', (0, -.3, .9), (1.4, 2.3, 1.1)); kit.col('Col_Header', (0, 1.65, .4), (1.7, .9, .7)); kit.poses = {'transport': {'Feeder': ('x', -17)}}
    def sc():
        import random; g = random.Random(2); p = Part('rice')
        for _ in range(1500):
            x, f = g.uniform(-4.2, 4.2), g.uniform(2.05, 5.6)
            h = g.uniform(.62, .82); a = g.uniform(0, 6.28); t = g.uniform(.02, .12); plate3(p, [(x, f, 0), (x + .012, f, 0), (x + math.cos(a) * t, f + math.sin(a) * t, h)], .002, 'straw'); 
            if g.random() < .6: plate3(p, [(x + math.cos(a) * t, f + math.sin(a) * t, h), (x + math.cos(a) * t + .02, f + math.sin(a) * t, h - .01), (x + math.cos(a) * t * 2.2, f + math.sin(a) * t * 2.2, h - .12)], .006, 'grain')
        for i in range(700): x, f = round(g.uniform(-4, .8) / .2) * .2 + g.uniform(-.03, .03), g.uniform(-6, .5); plate3(p, [(x, f, 0), (x + .02, f, 0), (x + .01, f + .01, g.uniform(.06, .12))], .008, 'straw') if abs(x) > .8 or f < -1.3 else None
        extra_objects([p])
    kit.scene = sc; return kit
VIEWS = {'front': ('transport', (4.4, 5.4, 1.9), (0, .4, .85), 44, (1.7, -.4, 0)), 'rear': (None, (3.9, -4.9, 1.9), (0, .0, .85), 44, (1.7, .5, 0)), 'work': (None, (-4.6, 3.9, 2.6), (0, .4, .75), 40, (1.5, -.8, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 7000, 1800)
