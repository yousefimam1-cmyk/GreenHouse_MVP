"""Mounted spring tine cultivator, 3 m: 13 tines in three rows, crumbler roller, wings fold up to 1.9 m."""
from mkit import *
import mfin
FOLD = 180
def tine(p, x, f, zt):
    path = [(x, f, zt), (x, f - .10, zt - .02), (x, f - .24, zt - .12), (x, f - .28, zt - .28), (x, f - .20, zt - .46), (x, f - .04, zt - .62), (x, f + .03, zt - .72)]; sweep(p, path, .045, .016, 'frame'); arrow_share(p, x, f + .05, zt - .74); 
    with detail(2): box(p, (x, f - .02, zt + .01), (.07, .11, .05), 'frame', .006); cyl(p, (x, f + .03, zt + .02), (x, f + .03, zt + .10), .009, 'steel', 6)
def build():
    kit = implement('Cultivator', model_en='Tine 13', model_ar='حرّاث ١٣', cls='spring tine cultivator with roller', tool='Cultivator'); B = kit.part('Body'); hitch3(kit, HZ, 0); Z = .60; rows = (-.38, -.86, -1.34)
    Wg = {s: kit.part('Wing_' + n, (s * .92, 0, Z + .10), 'Body', 'fold Z by 180 onto the centre frame (hand folded, pin locked)') for s, n in ((1, 'L'), (-1, 'R'))}
    for r in rows:
        box(B, (0, r, Z), (1.80, .08, .08), 'clay', .010)
        for s in (1, -1): box(Wg[s], (s * 1.21, r, Z), (.54, .08, .08), 'clay', .010)
    for x in (-.80, -.40, .40, .80): box(B, (x, -.86, Z + .02), (.06, .98, .10), 'frame', .008)
    for s in (1, -1):
        box(Wg[s], (s * 1.44, -.86, Z + .01), (.06, .98, .09), 'frame', .008); box(Wg[s], (s * 1.02, -.86, Z + .03), (.06, .98, .10), 'frame', .008)
        for r in (rows[0], rows[2]): cyl(B, (s * .92, r - .07, Z + .10), (s * .92, r + .07, Z + .10), .035, 'steel', 12); sheet(B, [(r + .05, Z - .04), (r + .05, Z + .14), (r - .05, Z + .14), (r - .05, Z - .04)][::-1], s * .89, .03, 'frame', .004)
        with detail(1): cyl(B, (s * .80, -.86, Z + .06), (s * .80, -.86, Z + .20), .012, 'chrome', 8); tube(Wg[s], [(s * 1.02, -.60, Z + .07), (s * 1.02, -.60, Z + .22), (s * 1.02, -.86, Z + .22), (s * 1.02, -.86, Z + .07)], .014, 'steel', 6)
        sweep(B, [(s * .41, -.17, HZ), (s * .40, -.38, Z + .05)], .06, .08, 'frame', .008); sweep(B, [(s * .06, -.18, HZ + .58), (s * .38, -1.30, Z + .06)], .05, .05, 'frame', .008)
        box(Wg[s], (s * 1.475, -.42, Z + .02), (.012, .20, .20), 'hazard')
    xs = [-1.44 + .24 * i for i in range(13)]
    for i, x in enumerate(xs): p = B if abs(x) < .92 else Wg[1 if x > 0 else -1]; tine(p, x, rows[(i * 2) % 3], Z - .02)
    # crumbler roller on two arms
    ar = kit.part('RollerArm', (0, -1.34, Z), 'Body', 'depth X +-12'); rf, rz, rr = -1.95, .19, .20; ro = kit.part('Roller', (0, rf, rz), 'RollerArm', 'spin X')
    for s in (1, -1): sweep(ar, [(s * .80, -1.34, Z), (s * .80, -1.72, Z - .02), (s * .92, rf, rz)], .05, .08, 'clay', .01); cyl(ar, (s * .90, rf, rz), (s * .955, rf, rz), .05, 'frame', 12)
    box(ar, (0, -1.72, Z - .02), (1.7, .07, .07), 'clay', .01); cyl(ro, (-.90, rf, rz), (.90, rf, rz), .022, 'steel', 8)
    for x in (-.88, -.44, 0, .44, .88): cyl(ro, (x - .005, rf, rz), (x + .005, rf, rz), rr - .02, 'steel', 20)
    for i in range(10):
        a = i * math.pi / 5; n = 9; pts = [(lerp(-.89, .89, j / n), rf + math.cos(a + .7 * j / n) * rr, rz + math.sin(a + .7 * j / n) * rr) for j in range(n + 1)]; tube(ro, pts, .012, 'soil', 6)
    box(B, (0, -.20, HZ + .30), (.22, .02, .22), 'teal', .006); box(B, (0, -.215, HZ + .30), (.16, .008, .16), 'badge'); width_marker(kit, 3.0, -.86, 0); kit.col('Col_Body', (0, -1.0, .5), (3.0, 1.9, .7)); kit.scene = lambda: tilled(-1.5, 1.5, -9, -1.9, .045, .24, .005, 5)
    kit.poses = {'raised': {'Body': ('f', 0, (0, 0, .42)), 'Wing_L': ('f', FOLD), 'Wing_R': ('f', -FOLD)}}; return kit
VIEWS = {'front': ('raised', (3.4, 3.4, 1.8), (0, -.9, .95), 46, (-1.9, -1.4, 0)), 'rear': ('raised', (3.8, -6.5, 2.1), (.35, -.9, .95), 44, (1.9, -.3, 0)), 'work': (None, (-3.6, -5.4, 2.1), (0, -1.0, .40), 46, (2.0, .1, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2.0, -.6, 0), 5000, 1500)
