"""Mounted seed drill, 3 m, 20 rows at 0.15 m: hopper with seed level, metering, disc openers, press wheels, finger harrow, row markers."""
from mkit import *
import mfin
W = 3.0; N = 20
def build():
    kit = implement('SeedDrill', model_en='Row 20', model_ar='بذّار ٢٠', cls='seed drill, 20 rows', tool='Seeder', rows=N, row_spacing=.15); B = kit.part('Body'); hitch3(kit, HZ, 0)
    xs = [-W / 2 + .075 + .15 * i for i in range(N)]
    for f, z in ((-.42, .62), (-1.02, .72)): box(B, (0, f, z), (W + .10, .09, .09), 'frame', .012)
    for s in (1, -1):
        for x in (.40, 1.42): sweep(B, [(s * x, -.38, .62), (s * x, -1.06, .72)], .06, .08, 'frame', .01)
        sweep(B, [(s * .06, -.18, HZ + .58), (s * .40, -.42, .68)], .05, .06, 'frame', .008); sweep(B, [(s * .41, -.17, HZ), (s * .40, -.42, .64)], .06, .08, 'frame', .008)
    # hopper: outer shell with a real inside; ribs, lid, level
    f0, f1, zt, zb = -.40, -1.16, 1.50, .92; fm = -.80; hw = W / 2 - .02
    sec = [(f0, zt), (f0, zt - .22), (fm + .11, zb), (fm - .11, zb), (f1, zt - .22), (f1, zt)]
    grid(B, [[V(x, f, z) for f, z in sec] for x in frange(-hw, hw, 6)], 'clay', c=(0, fm, 1.3)); inn = [(f + (.012 if f < fm else -.012), z + .01) for f, z in sec]; grid(B, [[V(x, f, z) for f, z in inn] for x in frange(-hw, hw, 6)], 'galv', c=(0, fm, 1.3), inside=True)
    for s in (1, -1): prism(B, sec[::-1], s * hw - .012, s * hw + .012, 'clay', .004); box(B, (s * (hw + .02), fm, 1.30), (.012, .22, .22), 'badge')
    for x in (-1.48, -.74, 0, .74, 1.48):
        for i in (0, 1, 3, 4):
            a, b = sec[i], sec[i + 1]; o = .014 if a[0] > fm or b[0] > fm else -.014; sweep(B, [(x, a[0] + o, a[1]), (x, b[0] + o, b[1])], .05, .022, 'clay', .005)
    for f in (f0 + .012, f1 - .012): box(B, (0, f, zt - .02), (W, .035, .05), 'frame', .008)
    box(B, (0, f0 + .016, 1.38), (W - .1, .008, .09), 'teal', .002); box(B, (0, f1 - .016, 1.38), (W - .1, .008, .09), 'teal', .002)
    Fl = kit.part('Fill', (0, fm, zt - .22), 'Body', 'move Y -0.20..0 = seed level (hide when empty)'); grid(Fl, [[V(x, lerp(f0 - .014, f1 + .014, j / 6), zt - .07 + .025 * math.sin(x * 9) * math.sin(j) - .05 * abs(j / 3 - 1)) for j in range(7)] for x in frange(-hw + .014, hw - .014, 16)], 'grain', c=(0, fm, .5))
    L = kit.part('Lid', (0, f0 + .03, zt + .015), 'Body', 'open X 0..-105'); panel(L, [[V(x, f, z) for f, z in ((f0 + .04, zt - .01), (f0 + .03, zt + .02), (fm, zt + .065), (f1 - .03, zt + .02), (f1 - .04, zt - .01))] for x in frange(-W / 2 - .01, W / 2 + .01, 4)], 'clay', c=(0, fm, zt - .2), t=.012); grid(L, [[V(x, f, z - .013) for f, z in ((f0 + .03, zt + .02), (fm, zt + .065), (f1 - .03, zt + .02))] for x in frange(-W / 2, W / 2, 2)], 'frame', c=(0, fm, zt - .2), inside=False, flip=True)
    for s in (1, -1): tube(L, [(s * .7, f1 - .03, zt + .02), (s * .7, f1 - .07, zt + .05), (s * .5, f1 - .07, zt + .05), (s * .5, f1 - .03, zt + .02)], .010, 'steel', 6)
    for s in (1, -1): prism(L, [(f0 + .035, zt - .008), (fm, zt + .058), (f1 - .035, zt - .008)], s * (W / 2 - .002) - .008, s * (W / 2 - .002) + .008, 'clay')
    # agitator shaft, metering units, seed tubes
    ms = kit.part('MeterShaft', (0, fm, .86), 'Body', 'spin X with the ground wheel'); cyl(ms, (-W / 2 - .08, fm, .86), (W / 2 + .02, fm, .86), .016, 'steel', 8)
    for i, x in enumerate(xs):
        box(B, (x, fm, .872), (.075, .13, .10), 'plastic', .010); r = -1.26 if i % 2 else -.94
        tube(B, [(x, fm - .01, .83), (x, fm - .06, .70), (x, r + .10, .48), (x, r - .02, .22)], .017, 'hose', 6)
    with detail(1): [cyl(ms, (x - .02, fm, .86), (x + .02, fm, .86), .035, 'steel', 8) for x in xs[::2]]
    # openers: arms on the front beam, double row of discs, press wheels
    O = kit.part('Openers', (0, -.42, .56), 'Body', 'coulter pressure X +-8'); box(O, (0, -.42, .54), (W, .05, .05), 'steel', .008)
    D = [kit.part('Discs_Front', (0, -.94, .13), 'Openers', 'spin X'), kit.part('Discs_Rear', (0, -1.26, .13), 'Openers', 'spin X')]; Pw = [kit.part('PressWheels_Front', (0, -1.30, .12), 'Openers', 'spin X'), kit.part('PressWheels_Rear', (0, -1.62, .12), 'Openers', 'spin X')]
    for i, x in enumerate(xs):
        j = i % 2; r = (-.94, -1.26)[j]; sweep(O, [(x, -.42, .54), (x, r + .12, .30), (x, r, .135)], .028, .05, 'clay', .005); disc(D[j], (x + .018, r, .13), .175, 'soil', .005, .012, 1, 18); cyl(D[j], (x - .012, r, .13), (x + .034, r, .13), .034, 'frame', 8)
        plate3(O, [(x - .012, r + .02, .26), (x - .012, r - .12, .24), (x - .012, r - .10, -.02), (x - .012, r - .02, -.04)], .018, 'steel', .003); sweep(O, [(x, r, .20), (x, r - .20, .22), (x, r - .36, .12)], .018, .03, 'frame'); revolve(Pw[j], [(0, -.022), (.085, -.022), (.115, -.012), (.115, .012), (.085, .022), (0, .022)], 14, (x, r - .36, .12), 'rubber', 'x', flip=True)
        with detail(1): cyl(O, (x, -.46, .60), (x, r + .16, .35), .015, 'steel', 6)
    # finger harrow
    H = kit.part('Harrow', (0, -1.06, .70), 'Body', 'lift X 0..-25'); box(H, (0, -1.80, .40), (W, .04, .04), 'frame', .006)
    for x in (-1.1, 0, 1.1): sweep(H, [(x, -1.06, .70), (x, -1.50, .58), (x, -1.80, .42)], .04, .06, 'clay', .008)
    with detail(1): [tube(H, [(x + .075, -1.80, .40), (x + .075, -1.86, .30), (x + .075, -1.90, .14), (x + .075, -2.02, .005)], .006, 'steel', 4) for x in xs]
    # ground wheels, one drives the metering shaft through a chain case
    for s, sd in ((1, 'L'), (-1, 'R')):
        x = s * (W / 2 + .19); w = kit.part('Wheel_' + sd, (x, -.80, .38), 'Body', 'spin X'); wheel(kit, 'Wheel_' + sd, x, -.80, .38, .18, s, .20, 'steel', lugs=12, nuts=5, tread='road'); farm_lugs(kit, 'Wheel_' + sd, s, 14); w.pivot = V(x, -.80, .38); sweep(B, [(s * (W / 2 + .03), -.44, .62), (s * (W / 2 + .05), -.80, .38)], .05, .09, 'frame', .01); cyl(B, (s * (W / 2 + .03), -.80, .38), (x, -.80, .38), .03, 'steel', 10)
    sheet(B, [(-.70, .33), (-.70, .92), (-.90, .92), (-.90, .33)], W / 2 + .035, .035, 'teal', .012)
    # loading step and rail behind the hopper, clear of the harrow
    box(B, (0, -1.46, .86), (W - .5, .30, .035), 'galv', .006)
    for s in (1, -1): sweep(B, [(s * 1.0, -1.04, .74), (s * 1.0, -1.58, .84)], .04, .05, 'frame', .008); tube(B, [(s * 1.24, -1.60, .87), (s * 1.24, -1.60, 1.62), (s * 1.24, -1.18, 1.62)], .016, 'clay', 8)
    with detail(1): [box(B, (x, -1.46, .882), (.02, .28, .012), 'galv') for x in frange(-1.2, 1.2, 12)]
    tube(B, [(1.24, -1.60, 1.62), (-1.24, -1.60, 1.62)], .016, 'clay', 8); tube(B, [(1.24, -1.60, 1.25), (-1.24, -1.60, 1.25)], .012, 'clay', 6)
    # row markers: rest pose = left one down, right one up
    for s, sd in ((1, 'L'), (-1, 'R')):
        x0 = s * (W / 2 + .06); M = kit.part('Marker_' + sd, (x0, -.36, .70), 'Body', 'fold Z 0..' + ('' if s < 0 else '-') + '90'); box(B, (x0, -.38, .66), (.08, .12, .16), 'frame', .01); sweep(M, [(x0, -.36, .70), (s * 2.35, -.36, .56), (s * 3.0, -.40, .19)], .04, .05, 'clay', .006); k = (s * 3.0, -.44, .15); disc(M, k, .19, 'soil', .005, .04, s, 18); cyl(M, (k[0], -.38, .17), (k[0], -.46, .15), .02, 'frame', 6)
    for s, sd in ((1, 'L'), (-1, 'R')): box(B, (s * 1.42, -1.085, .72), (.12, .02, .10), 'hazard')
    width_marker(kit, W, -.94, 0); kit.col('Col_Body', (0, -1.0, .9), (3.4, 1.4, 1.3)); kit.scene = lambda: tilled(-1.5, 1.5, -9, -1.75, .018, .15, 0, 7)
    kit.poses = {'folded': {'Marker_L': ('f', 88), 'Marker_R': ('f', -88)}, 'raised': {'Body': ('f', 0, (0, 0, .35)), 'Marker_L': ('f', 88), 'Marker_R': ('f', -88)}, 'loading': {'Lid': ('x', -105), 'Marker_L': ('f', 88), 'Marker_R': ('f', -88)}, 'working': {'Marker_R': ('f', -88)}}; return kit
VIEWS = {'front': ('raised', (4.3, 4.6, 2.1), (0, -.8, 1.2), 40, (-2.5, .6, 0)), 'rear': ('loading', (4.0, -6.4, 3.0), (.2, -.9, 1.0), 40, (2.5, -.4, 0)), 'work': ('working', (-4.2, -6.0, 2.3), (.5, -.9, .75), 38, (-2.3, -.2, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2.4, 0, 0), 6000, 1500)
