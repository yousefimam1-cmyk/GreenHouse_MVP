"""Mounted spring tine cultivator, 3 m: 13 tines in three rows, crumbler roller, wings fold up to 1.9 m."""
from mkit import *
import mfin
def tine(p, x, f, zt):
    path = [(x, f, zt), (x, f - .10, zt - .02), (x, f - .24, zt - .12), (x, f - .28, zt - .28), (x, f - .20, zt - .46), (x, f - .04, zt - .62), (x, f + .03, zt - .72)]; sweep(p, path, .045, .014, 'steel'); arrow_share(p, x, f + .05, zt - .74); 
    with detail(2): box(p, (x, f - .02, zt + .01), (.07, .11, .05), 'frame', .006); cyl(p, (x, f + .03, zt + .02), (x, f + .03, zt + .10), .009, 'steel', 6)
def build():
    kit = implement('Cultivator', model_en='Tine 13', model_ar='حرّاث ١٣', cls='spring tine cultivator with roller', tool='Cultivator'); B = kit.part('Body'); hitch3(kit, HZ, 0); Z = .60; rows = (-.38, -.86, -1.34)
    Wg = {s: kit.part('Wing_' + n, (s * .92, 0, Z + .05), 'Body', 'fold Z 0..' + ('-' if s > 0 else '') + '95') for s, n in ((1, 'L'), (-1, 'R'))}
    for r in rows:
        box(B, (0, r, Z), (1.80, .08, .08), 'clay', .010)
        for s in (1, -1): box(Wg[s], (s * 1.21, r, Z), (.54, .08, .08), 'clay', .010)
    for x in (-.80, -.40, .40, .80): box(B, (x, -.86, Z + .02), (.06, 1.04, .10), 'frame', .008)
    for s in (1, -1):
        box(Wg[s], (s * 1.44, -.86, Z + .01), (.06, 1.04, .09), 'frame', .008); box(Wg[s], (s * 1.02, -.86, Z + .03), (.06, 1.04, .10), 'frame', .008)
        for r in (rows[0], rows[2]): cyl(B, (s * .92, r - .07, Z + .05), (s * .92, r + .07, Z + .05), .035, 'steel', 12); sheet(B, [(r + .05, Z - .04), (r + .05, Z + .09), (r - .05, Z + .09), (r - .05, Z - .04)][::-1], s * .89, .03, 'frame', .004)
        ram(kit, 'Ram_Wing_' + 'LR'[s < 0], (s * .30, -.86, Z + .34), (s * 1.02, -.86, Z + .16), .035, 'Body', Wg[s].name); sheet(B, [(-.92, Z + .04), (-.92, Z + .40), (-.80, Z + .40), (-.80, Z + .04)][::-1], s * .30, .05, 'frame', .008); sheet(Wg[s], [(-.92, Z + .06), (-.92, Z + .22), (-.80, Z + .22), (-.80, Z + .06)][::-1], s * 1.02, .05, 'frame', .008)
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
    box(B, (0, -.20, HZ + .30), (.22, .02, .22), 'teal', .006); box(B, (0, -.215, HZ + .30), (.16, .008, .16), 'badge'); width_marker(kit, 3.0, -.86, 0); kit.col('Col_Body', (0, -1.0, .5), (3.0, 1.9, .7)); kit.scene = lambda: clods(1500, -1.6, 1.6, -9, -2.2, 5, (.015, .05))
    kit.poses = {'raised': {'Body': ('f', 0, (0, 0, .42)), 'Wing_L': ('f', 95), 'Wing_R': ('f', -95)}}; return kit
VIEWS = {'front': ('raised', (3.4, 3.4, 1.8), (0, -.9, .85), 46), 'rear': ('raised', (3.0, -5.6, 1.9), (0, -.9, .85), 46), 'work': (None, (-3.6, -5.4, 2.1), (0, -1.0, .35), 46)}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2.0, -.6, 0), 5000, 1500)
