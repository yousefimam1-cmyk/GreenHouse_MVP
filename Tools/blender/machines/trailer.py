"""Tipping grain trailer, about 8 m3, tandem axle, telescopic lift ram, free-swinging tailgate, grain level."""
from mkit import *
import mfin
F0, F1, Z0, Z1, HW = -1.45, -5.45, 1.06, 1.94, 1.06
def build():
    kit = implement('TrailerTipper', model_en='Haul 8', model_ar='نقّال ٨', cls='tipping grain trailer', tool='', volume_m3=8.0, tank_kg=6000); B = kit.part('Body'); drawbar(kit, -1.55, .42)
    for s in (1, -1): box(B, (s * .42, -3.45, .72), (.10, 3.9, .18), 'frame', .012); box(B, (s * .42, -5.36, .90), (.12, .16, .24), 'frame', .015)
    for f in (-1.6, -2.35, -3.8, -5.2): box(B, (0, f, .70), (.84, .10, .12), 'frame', .01)
    for i, f in enumerate((-3.30, -4.28)):
        box(B, (0, f, .43), (1.5, .10, .10), 'frame', .012)
        for s, sd in ((1, 'L'), (-1, 'R')):
            n = f'Wheel_{("Front", "Back")[i]}_{sd}'; wheel(kit, n, s * .90, f, .43, .30, s, .24, 'dish', lugs=16, nuts=6, tread='road'); kit.parents[n] = 'Body'; kit.moves[n] = 'spin X'; farm_lugs(kit, n, s, 16)
            if i == 0:   # rocking beam between the two axles
                sweep(B, [(s * .55, -3.30, .46), (s * .55, -3.79, .60), (s * .55, -4.28, .46)], .06, .10, 'clay', .01); cyl(B, (s * .46, -3.79, .60), (s * .60, -3.79, .60), .06, 'steel', 12)
            guard(B, s * .92, f, .43, .53, .34, 28, 152, 'teal'); box(B, (s * .74, f, .93), (.05, .06, .16), 'frame', .005)
    box(B, (0, -5.52, .62), (1.9, .06, .16), 'frame', .012); lamps(kit, .78, -5.56, .62); box(B, (0, -5.555, .62), (.40, .01, .13), 'hazard')
    # bed: floor, ribbed walls, top rail
    pv = (0, -5.36, .98); D = kit.part('Bed', pv, 'Body', 'tip X 0..-48'); fm = (F0 + F1) / 2; L = F0 - F1
    box(D, (0, fm, Z0 - .02), (2 * HW, L, .04), 'steel', .005)
    for s in (1, -1): box(D, (s * .42, fm + .06, Z0 - .10), (.09, L - .3, .12), 'frame', .01)
    for f in frange(F0 - .15, F1 + .2, 7): box(D, (0, f, Z0 - .07), (2 * HW - .06, .06, .07), 'frame', .006)
    for s in (1, -1):
        box(D, (s * HW, fm, (Z0 + Z1) / 2), (.025, L, Z1 - Z0), 'clay', .004); box(D, (s * (HW + .02), fm, Z1), (.09, L + .04, .07), 'clay', .012); box(D, (s * (HW + .02), fm, Z0), (.08, L, .09), 'clay', .012); box(D, (s * (HW + .018), fm, Z0 + .52), (.012, L - .1, .10), 'teal', .003)
        for f in frange(F0 - .05, F1 + .06, 8): box(D, (s * (HW + .036), f, (Z0 + Z1) / 2), (.05, .07, Z1 - Z0 - .06), 'clay', .010)
        with detail(1): [tube(D, [(s * (HW + .06), f - .04, Z0 + .02), (s * (HW + .10), f - .04, Z0 - .02), (s * (HW + .10), f + .04, Z0 - .02), (s * (HW + .06), f + .04, Z0 + .02)], .007, 'steel', 5) for f in frange(F0 - .3, F1 + .3, 5)]
        box(D, (s * (HW + .032), F0 - .30, Z0 + .28), (.008, .20, .20), 'badge')
    box(D, (0, F0, (Z0 + Z1) / 2 + .05), (2 * HW, .025, Z1 - Z0 + .10), 'clay', .004); box(D, (0, F0 + .01, Z1 + .10), (2 * HW + .1, .08, .06), 'clay', .012); box(D, (0, F0 + .02, Z0 + .52), (2 * HW - .1, .012, .10), 'teal', .003)
    for x in (-.9, -.3, .3, .9): box(D, (x, F0 + .03, (Z0 + Z1) / 2), (.07, .05, Z1 - Z0), 'clay', .010)
    with detail(1): [cyl(D, (.45, F0 + .10, z), (.80, F0 + .10, z), .013, 'frame', 6) for z in frange(Z0 + .05, Z1, 3)]; [cyl(D, (x, F0 + .10, Z0 - .05), (x, F0 + .10, Z1 + .08), .015, 'frame', 6) for x in (.45, .80)]
    cyl(D, (HW + .10, F0 - .05, Z1 + .08), (HW + .10, F1 + .05, Z1 + .08), .055, 'green', 12)       # rolled cover
    with detail(1): [box(D, (HW + .07, f, Z1 + .06), (.10, .04, .05), 'frame', .006) for f in frange(F0 - .4, F1 + .4, 3)]
    # tailgate hung from the top
    G = kit.part('Tailgate', (0, F1 - .03, Z1 + .06), 'Bed', 'hangs: X = -tip angle (0..48)'); box(G, (0, F1 - .025, (Z0 + Z1) / 2 - .01), (2 * HW + .02, .03, Z1 - Z0 + .06), 'clay', .005)
    for z in (Z0 + .02, Z0 + .44, Z1 - .02): box(G, (0, F1 - .055, z), (2 * HW + .02, .05, .07), 'clay', .010)
    for s in (1, -1): box(G, (s * .70, F1 - .055, (Z0 + Z1) / 2), (.07, .055, Z1 - Z0 + .10), 'clay', .010); sweep(G, [(s * .98, F1 - .05, Z1 - .03), (s * .98, F1 - .03, Z1 + .08)], .05, .03, 'frame', .005); cyl(D, (s * (HW - .16), F1 - .03, Z1 + .06), (s * (HW + .06), F1 - .03, Z1 + .06), .022, 'steel', 10); sweep(D, [(s * (HW + .02), F1 + .08, Z1), (s * (HW + .02), F1 - .03, Z1 + .06)], .04, .05, 'frame', .006)
    box(G, (0, F1 - .045, Z0 + .22), (.42, .02, .28), 'frame', .008); tube(G, [(-.12, F1 - .06, Z0 + .22), (-.12, F1 - .10, Z0 + .25), (.12, F1 - .10, Z0 + .25), (.12, F1 - .06, Z0 + .22)], .012, 'steel', 6)
    F = kit.part('Fill', (0, fm, Z0 + .005), 'Bed', 'scale Y 0..1 = load level, hide when empty'); H = Z1 - Z0 - .03; hz = lambda x, f: H * (.90 + .20 * math.exp(-(x * x * 2.2 + f * f * 1.6)) + .025 * math.sin(7 * f + 3 * x)); grid(F, [[V(x * (HW - .018), fm + f * (L / 2 - .02), Z0 + hz(x, f)) for f in frange(-1, 1, 20)] for x in frange(-1, 1, 12)], 'grain', c=(0, fm, Z0))
    tele(kit, 'Ram_Tip', 0, -2.05, .56, .98, .08, 'Bed'); [box(B, (s * .14, -2.05, .58), (.04, .7, .14), 'frame', .008) for s in (1, -1)]; tube(B, [(.05, -.2, .60), (.10, -.9, .74), (.10, -1.7, .62), (.10, -2.0, .60)], .014, 'hose', 6)
    kit.anchor('Anchor_Unload', (0, F1 - .10, Z0)); kit.parents['Anchor_Unload'] = 'Bed'; kit.anchor('Anchor_Bed', (0, fm, Z0)); kit.parents['Anchor_Bed'] = 'Bed'; kit.col('Col_Bed', (0, fm, 1.45), (2.25, 4.1, 1.0)); kit.col('Col_Chassis', (0, -3, .6), (1.0, 4.5, .4)); kit.poses = {'tipped': {'Bed': ('x', -48), 'Tailgate': ('x', 48)}, 'half': {'Bed': ('x', -24), 'Tailgate': ('x', 24)}}; return kit
VIEWS = {'front': (None, (5.6, 4.2, 2.7), (0, -2.9, 1.05), 42, (-2.0, -.6, 0)), 'rear': (None, (5.2, -10.6, 2.5), (0, -3.2, 1.05), 42, (2.0, -2.4, 0)), 'work': ('tipped', (8.4, -10.6, 2.8), (0, -3.4, 2.15), 36, (2.4, -2.2, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 6000, 1500)
