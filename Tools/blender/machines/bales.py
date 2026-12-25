"""Round straw bale (1.25 m x 1.2 m) and small square bale."""
from mkit import *
import mfin
def round_bale(p, c, r=.62, w=1.2, seed=1):
    """axis along x, resting at c = centre"""
    import random; g = random.Random(seed); n = 32; prof = [(0, -w / 2 - .005), (r * .3, -w / 2 - .02), (r * .62, -w / 2 - .012), (r * .90, -w / 2 + .01), (r * .985, -w / 2 + .05), (r, -w / 4), (r * .995, 0), (r, w / 4), (r * .985, w / 2 - .05), (r * .90, w / 2 - .01), (r * .62, w / 2 + .012), (r * .3, w / 2 + .02), (0, w / 2 + .005)]; nz = [[1 + g.uniform(-.012, .012) for _ in prof] for _ in range(n)]
    revolve(p, prof, n, c, 'straw', 'x', lambda i, j: nz[i][j] * (.985 if .6 < abs(math.sin(math.pi * i / n + 1.3)) < .62 else 1), flip=True)
    with detail(1): [revolve(p, [(r * 1.012, x - .006), (r * 1.018, x), (r * 1.012, x + .006)], n, c, 'net', 'x', flip=True) for x in frange(-w / 2 + .07, w / 2 - .07, 9)]
    with detail(2):
        for i in range(46):
            a = g.uniform(0, 6.28); s = g.choice((-1, 1)); q = r * g.uniform(.86, 1.0); x = c[0] + s * (w / 2 - .02); l = g.uniform(.04, .10); f, z = c[1] + math.cos(a) * q, c[2] + math.sin(a) * q; plate3(p, [(x, f, z), (x + s * l, f + g.uniform(-.05, .05), z + g.uniform(-.04, .05)), (x + s * l * .9, f + g.uniform(-.05, .05) + .012, z + .012)], .003, 'straw')
def build_round():
    kit = Kit('BaleRound'); kit.meta.update(cls='round straw bale', mass=250, diameter=1.24, width=1.2); round_bale(kit.part('Body'), (0, 0, .61)); kit.origin = (0, 0, .61); kit.col('Col_Body', (0, 0, .61), (1.2, 1.1, 1.1)); return kit
def build_square():
    kit = Kit('BaleSquare'); kit.meta.update(cls='small square bale', mass=18); p = kit.part('Body'); import random; g = random.Random(4); L, W, H = .90, .46, .36; nf, nx, nz = 12, 5, 4
    def pt(x, f, z): return V(x * W / 2 + g.uniform(-.006, .006), f * L / 2, H / 2 + z * H / 2 + (g.uniform(-.006, .006) if z > -1 else 0))
    for s in (1, -1): grid(p, [[pt(s, f, z) for z in frange(-1, 1, nz)] for f in frange(-1, 1, nf)], 'straw', c=(0, 0, H / 2)); grid(p, [[pt(x, f, s) for x in frange(-1, 1, nx)] for f in frange(-1, 1, nf)], 'straw', c=(0, 0, H / 2)); grid(p, [[pt(x, s, z) for x in frange(-1, 1, nx)] for z in frange(-1, 1, nz)], 'straw', c=(0, 0, H / 2))
    for x in (-.11, .11): h = .004; tube(p, [(x, -L / 2 - h, H / 2), (x, -L / 2 - h, H + h), (x, L / 2 + h, H + h), (x, L / 2 + h, -h + .006), (x, -L / 2 - h, -h + .006), (x, -L / 2 - h, H / 2)], .005, 'rope', 5)
    weld(p, .013); kit.col('Col_Body', (0, 0, H / 2), (W, L, H)); return kit
if __name__ == '__main__':
    import sys; q = 'quick' in sys.argv
    for b, L1, L2, V_ in ((build_round, 900, 300, {'front': (None, (2.6, 2.6, 1.5), (0, 0, .6), 45, (-1.3, -.2, 0))}), (build_square, 300, 80, {'front': (None, (1.5, 1.6, 1.0), (0, 0, .2), 45, (-.9, -.6, 0))})):
        mfin.reset(); k = b(); mfin.finish(k, 0, L1, L2); mfin.renders(k, V_, 0, (1, 0, 0), q, '/tmp/mac' if q else None)
