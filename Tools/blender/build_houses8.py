"""LOOK 8 houses. python3 build_houses8.py <name|all> [draft|final]   draft: pictures of the unbaked model only."""
import sys, os, random, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, noise, Matrix
from mzlib import *
import patterns
from house8 import *


class B:
    """A house being put together."""
    def __init__(s, seed): s.r = random.Random(seed); s.P = []; s.seed = seed; s.M = {}; s.spots = []
    def add(s, ob, lvl=0):
        for o in (ob if isinstance(ob, (list, tuple)) else [ob]): tag(o, lvl); s.P.append(o)
        return ob


# ================================================================================================================ NAJD
def najd_mats(b, c):
    M = b.M
    M['gyp'] = gypsum('gyp', c.get('trim', 'e6dcc6'), c['mud']); M['old'] = wood('old', '7a5a3e', 1.3, worn=.6); M['beam'] = stuff('beam', 'bark_brown_02', 0.7, '77583d', bump=.02, rot=(0, R(90), 0))
    M['end'] = stuff('end', 'weathered_planks', 0.5, 'a5835a', rot=(R(90), 0, 0)); M['roof'] = stuff('roof', 'coral_mud_01', 2.0, 'b5936a', bump=.03, dirt=.25); M['straw'] = stuff('straw', 'reed_roof_03', 1.2, 'c2a468', bump=.03, keep=.7)
    M['iron'] = iron(); M['room'] = room(); M['clay'] = stuff('clay', 'clay_plaster', .8, '9a5f40', .85, .012, .5, dirt=.6, dark='c9ab88'); M['brass'] = flat('brass', 'a8843e', .4, .3, .8)
    M['cur'] = cloth('cur', c.get('curtain', ['8c2f26', 'd9c7a0', '8c2f26', '27423f', 'd9c7a0'])); M['rug'] = cloth('rug', ['8a1f1c', '1d1a18', 'd8c39a', '8a1f1c', '5c1512', 'c98a2c'], .05)
    M['glow'] = flat('glow', 'e8c07a', .3, .1); M['plastic'] = flat('plastic', 'd9d2c0', .45, .12); M['tank'] = flat('tank', '2e3331', .4, .2); M['stone'] = stuff('stone', 'rough_plaster_broken', .9, '9c8465', bump=.03)
    M['gwood'] = wood('gwood', '7a5a3e', .8, paint=c.get('paint', '2f6f68'), worn=.6)
    for k, (f, a) in enumerate(c.get('doors', [(1, patterns.RED)])):
        M['door%d' % k] = painted('door%d' % k, patterns.najdi_door('h8d%s%d' % (c['name'], k), w=768, h=1536, seed=f + c.get('dseed', 0), accent=a, leaves=c.get('leaves', 1))); M['door%d' % k]['uv_scale'] = 2.0
    M['shut'] = painted('shut', patterns.najdi_shutter('h8s' + c['name'], w=512, h=512, seed=c.get('dseed', 0) + 3, accent=c.get('sacc', patterns.BLU))); M['shut']['uv_scale'] = 1.8


def najd_door(b, F, u, w=1.15, h=2.1, mat='door0', cuts=None, arch=True):
    M, r = b.M, b.r; cuts.append(F.pocket(u, 0.02, w, h, 0.34, 0.07))
    leaf = soft_box('leaf', (w - .02, .06, h - .03), (0, .2, .03), M[mat], .006); uv_planar(leaf); b.add(F.put(leaf, u, 0))
    for z in (.42, 1.1, 1.78): b.add(F.put(soft_box('bat', (w * .92, .035, .1), (0, .165, z), M['old'], .01), u, 0), 1)
    for z in (.47, 1.15, 1.83):
        for k in range(5): b.add(F.put(lathe('nail', [(.0, .02), (.016, .012), (.02, 0)][::-1], (-w * .41 + k * w * .205, .148, z), M['iron'], 5, rot=(R(90), 0, 0)), u, 0), 2)
    b.add(F.put(tube('ring', [(.06 * math.cos(a * .7854), 0, .06 * math.sin(a * .7854)) for a in range(9)], .008, M['iron'], 5), u + w * .3, 1.28, -.14), 2)
    b.add(F.put(soft_box('lock', (.2, .05, .09), (0, 0, 0), M['old'], .01), u + w * .3, .98, -.155), 2)
    for s in (-1, 1): b.add(F.put(soft_box('jamb', (.1, .12, h), (s * (w / 2 - .02), .12, 0), M['old'], .012), u, 0), 1)
    b.add(F.put(soft_box('head', (w + .1, .12, .12), (0, .12, h - .1), M['old'], .012), u, 0), 1)
    # lintel: two split trunks in the mud, white frame modelled by hand
    for k in range(2): b.add(F.put(cyl('lint', .075, w + .75, (-(w + .75) / 2, 0, 0), M['beam'], 9, rot=(0, R(90), 0)), u + r.uniform(-.04, .04), h + .17 + k * .14, .0), 1)
    fr = [soft_box('fr', (.17, .05, h + .36), (s * (w / 2 + .2), -.005, 0), M['gyp'], .018, cuts=2) for s in (-1, 1)] + [soft_box('fr', (w + .57, .05, .15), (0, -.005, h + .33), M['gyp'], .018, cuts=2)]
    for k in range(7): fr.append(prism('tooth', [(-.09, 0), (.09, 0), (.0, .15)], .05, (-(w + .4) / 2 + .0 + k * (w + .4) / 6, -.005, h + .475), M['gyp'], bevel=.01))
    for o in fr: rough(o, .018, b.seed); b.add(F.put(o, u, 0))
    # worn threshold and two low steps
    st = [soft_box('st', (w + .7, .55, .16), (0, -.24, -.02), M['stone'], .04, cuts=2), soft_box('st', (w + .2, .36, .1), (0, .05, .02), M['stone'], .03, cuts=2)]
    for o in st: rough(o, .03, b.seed); b.add(F.put(o, u, 0))


def najd_window(b, F, u, v, w=.56, h=.72, cuts=None, kind=0, frame=True):
    M, r = b.M, b.r; cuts.append(F.pocket(u, v, w, h, 0.34, 0.055))
    b.add(F.put(soft_box('pane', (w + .04, .01, h + .04), (0, .3, -.02), M['room'], 0), u, v))
    if kind != 2: b.add(F.put(two('cur', *curtain(w * .62, h * .9, r), M['cur'], (-w * .19, .27, .02)), u, v), 1)
    for s in (-1, 1): b.add(F.put(box('j', (.05, .07, h), (s * (w / 2 - .02), .19, 0), M['old']), u, v), 1)
    for z in (-.01, h - .05): b.add(F.put(box('j', (w, .07, .055), (0, .19, z), M['old']), u, v), 1)
    if kind == 0:      # iron bars, leaf folded back on the wall
        for k in range(4): b.add(F.put(cyl('bar', .009, h, (-w / 2 + w * (k + 1) / 5, .15, 0), M['iron'], 5), u, v), 2)
        for z in (.33, .66): b.add(F.put(soft_box('bar', (w, .012, .022), (0, .15, h * z), M['iron'], 0), u, v), 2)
        o = soft_box('leaf', (w * .98, .035, h * .98), (w * .49, 0, 0), M['shut'], .006); uv_planar(o); o.data.transform(Matrix.Rotation(R(-14), 4, 'Z')); b.add(F.put(o, u + w / 2 + .06, v, .055), 0)
    elif kind == 1:    # one leaf shut, one ajar
        for s, a in ((-1, 0), (1, 62)):
            o = soft_box('leaf', (w * .49, .035, h * .97), (-s * w * .245, 0, 0), M['shut'], .006); uv_planar(o); o.data.transform(Matrix.Translation((s * w * .49, .14, .015)) @ Matrix.Rotation(R(s * a), 4, 'Z')); b.add(F.put(o, u, v), 0)
    else:              # turned lattice
        n = 6
        for k in range(1, n): b.add(F.put(tube('lat', [(-w / 2 + w * k / n, .14, h * i / 8) for i in range(9)], [.008 if i % 2 else .02 for i in range(9)], M['gwood'], 4, caps=False), u, v), 2)
        for k in range(1, 5): b.add(F.put(tube('lat', [(-w / 2, .14, h * k / 5), (w / 2, .14, h * k / 5)], .009, M['gwood'], 4, caps=False), u, v), 2)
    if frame:
        fr = [soft_box('fr', (.11, .045, h + .2), (s * (w / 2 + .12), -.0, -.1), M['gyp'], .015, cuts=1) for s in (-1, 1)] + [soft_box('fr', (w + .35, .045, .11), (0, 0, z), M['gyp'], .015, cuts=1) for z in (-.16, h + .07)]
        for k in range(3): fr.append(prism('t', [(-.085, 0), (.085, 0), (0, .13)], .045, ((k - 1) * (w + .15) / 2.4, 0, h + .175), M['gyp']))
        for o in fr: rough(o, .018, b.seed); b.add(F.put(o, u, v))
    b.spots.append((('x' if F.side in 'SN' else 'y'), (F.at(u, v).x if F.side in 'SN' else F.at(u, v).y), v - .12))


def curtain(w, h, r, n=9):
    V = [(-w / 2 + w * i / n, .018 * math.sin(i * 2.1 + r.random() * .5), z) for z in (0, h) for i in range(n + 1)]
    return V, [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)]


def merlon(b, x, y, z, rot, k=1.0, mat='mud'):
    """Stepped Najdi tooth, white tip."""
    p = [(-.3, -.12), (.3, -.12), (.29, .17), (.19, .2), (.17, .36), (0, .6), (-.17, .36), (-.19, .2), (-.29, .17)]
    o = prism('mer', [(a * k, c * k) for a, c in p], .25 * k, (x, y, z), b.M[mat], rot=(0, 0, rot), bevel=.028); rough(o, .035, b.seed); b.add(o)
    t = prism('tip', [(-.115 * k, .44 * k), (.115 * k, .44 * k), (0, .66 * k)], .28 * k, (x, y, z), b.M['gyp'], rot=(0, 0, rot), bevel=.02); rough(t, .035, b.seed); b.add(t, 1)


def finial(b, x, y, z, k=1.0):
    for i, (w, h) in enumerate(((.72, .3), (.5, .28), (.3, .26))):
        o = soft_box('fin', (w * k, w * k, h * k + .08), (x, y, z + sum((.3, .28, .26)[:i]) * k - .06), b.M['mud'], .05); rough(o, .04, b.seed); b.add(o)
    o = cyl('fin', .15 * k, .42 * k, (x, y, z + .8 * k), b.M['gyp'], 9, r_top=.015); rough(o, .03, b.seed); b.add(o)


def crown(b, F, h, span, step=.95, skip=()):
    n = max(2, round(span / step))
    for i in range(n):
        u = -span / 2 + span * (i + .5) / n
        if any(a < u < c for a, c in skip): continue
        p = F.at(u, h, -.17); merlon(b, p.x, p.y, h - .03, F.rot[2], b.r.uniform(.84, .96))


def beams(b, F, v, us):
    for u in us:
        k = b.r.uniform(.85, 1.15); o = cyl('bm', .07 * k, .75, (0, .4, 0), b.M['beam'], 8, r_top=.062 * k, rot=(R(90 + b.r.uniform(-5, 5)), 0, R(b.r.uniform(-5, 5)))); b.add(F.put(o, u, v + b.r.uniform(-.02, .02)), 1)
        # fresh-cut look of the end
        b.add(F.put(cyl('be', .05 * k, .012, (0, 0, 0), b.M['end'], 6, rot=(R(90), 0, 0)), u, v, .343), 2)


def spout(b, F, u, v):
    M = b.M
    for s in (-1, 1): b.add(F.put(soft_box('sp', (.03, 1.1, .12), (s * .07, -.1, 0), M['old'], .006, rot=(R(4), 0, 0)), u, v, .1), 1)
    b.add(F.put(soft_box('sp', (.16, 1.1, .035), (0, -.1, -.01), M['old'], .006, rot=(R(4), 0, 0)), u, v, .1), 1)
    q = F.at(u, v); b.spots.append((('x' if F.side in 'SN' else 'y'), q.x if F.side in 'SN' else q.y, v - .1))


def zir(b, x, y, k=1.0):
    M = b.M
    for s in (-1, 1):
        for t in (-1, 1): b.add(soft_box('leg', (.06, .06, .42), (x + s * .22 * k, y + t * .22 * k, 0), M['old'], .008), 1)
    for s in (-1, 1): b.add(soft_box('leg', (.52 * k, .05, .05), (x, y + s * .22 * k, .36), M['old'], .008), 1); b.add(soft_box('leg', (.05, .52 * k, .05), (x + s * .22 * k, y, .31), M['old'], .008), 2)
    b.add(lathe('zir', [(a * k, c * k) for a, c in [(.05, 0), (.15, .08), (.25, .25), (.29, .42), (.27, .58), (.19, .72), (.145, .78), (.15, .84), (.18, .87), (.165, .885), (.12, .86)]], (x, y, .28), M['clay'], 18))
    b.add(cyl('lid', .17 * k, .03, (x, y, .28 + .885 * k), M['old'], 12), 2); b.add(lathe('cup', [(.03, 0), (.045, .03), (.045, .09)], (x + .05, y, .31 + .885 * k), M['brass'], 8), 2)


def lantern(b, F, u, v):
    M = b.M; b.add(F.put(tube('arm', [(0, .05, 0), (0, -.25, .03), (0, -.3, -.03)], .012, M['iron'], 5), u, v), 2)
    b.add(F.put(cyl('lb', .07, .2, (0, -.3, -.3), M['glow'], 6, r_top=.085), u, v), 1); b.add(F.put(cyl('lt', .11, .1, (0, -.3, -.1), M['iron'], 6, r_top=.01), u, v), 1); b.add(F.put(cyl('lf', .085, .02, (0, -.3, -.32), M['iron'], 6), u, v), 1)


def roof_things(b, x, y, z, w, d, tank=True, dish=False):
    M, r = b.M, b.r
    for _ in range(3):
        k = r.uniform(.6, 1.0); o = lathe('hp', [(.9 * k, 0), (.7 * k, .16), (.35 * k, .28), (.02, .32)], (x + r.uniform(-.3, .3) * w, y + r.uniform(-.3, .3) * d, z - .02), M['straw'], 11); rough(o, .12, r.random() * 9); b.add(o, 1)
    if tank:
        b.add(lathe('tk', [(.5, 0), (.53, .05), (.52, .3), (.54, .33), (.52, .36), (.52, .65), (.54, .68), (.52, .71), (.5, .95), (.3, 1.06), (.17, 1.08), (.17, 1.14), (.02, 1.15)], (x + w * .24, y + d * .2, z + .18), M['tank'], 18)); b.add(soft_box('tb', (1.15, 1.15, .2), (x + w * .24, y + d * .2, z), M['stone'], .03), 1)
        b.add(tube('pipe', [(x + w * .24 - .5, y + d * .2, z + .3), (x + w * .1, y + d * .2, z + .28), (x + w * .1, y + d * .5 + .1, z + .3), (x + w * .1, y + d * .5 + .12, z + .6)], .02, M['plastic'], 5), 2)
    b.add(cyl('mast', .018, 2.3, (x - w * .28, y + d * .2, z), M['iron'], 5), 1)
    for k in range(5): b.add(tube('ant', [(x - w * .28 - .28 + k * .04, y + d * .2 - .3 + k * .13, z + 2.2), (x - w * .28 + .28 - k * .04, y + d * .2 - .3 + k * .13, z + 2.2)], .007, M['iron'], 4), 2)
    b.add(tube('ant', [(x - w * .28, y + d * .2 - .34, z + 2.2), (x - w * .28, y + d * .2 + .3, z + 2.2)], .01, M['iron'], 4), 2)


def bench(b, F, u, w=2.2):
    o = soft_box('mas', (w, .62, .46), (0, -.2, -.04), b.M['mud'], .06, cuts=4); rough(o, .05, b.seed); b.add(F.put(o, u, 0))
    o = soft_box('rug', (w * .62, .5, .025), (0, -.22, .425), b.M['rug'], .008, cuts=4); rough(o, .05, b.seed); b.add(F.put(o, u, 0), 1)
    o = soft_box('cush', (.5, .16, .3), (-w * .2, .02, .44), b.M['rug'], .05, rot=(R(-14), 0, 0)); b.add(F.put(o, u, 0), 1)


def wire(b, a, c, sag=.25):
    a, c = Vector(a), Vector(c); b.add(tube('wire', [a.lerp(c, t / 7) - Vector((0, 0, sag * 4 * (t / 7) * (1 - t / 7))) for t in range(8)], .008, b.M['iron'], 4), 2)


def wallpiece(c):
    """4 m of yard wall, both faces different; the ends meet the next piece."""
    b = B(c['seed']); M = b.M; M['mud'] = flat('mudtmp', 'b98a5e'); najd_ = c['najd']; H = 2.0; o = soft_box('wl', (4.0, .44 if najd_ else .3, H + .3), (0, 0, -.3), M['mud'], 0, cuts=10 if najd_ else 6)
    M['gyp'] = gypsum('gyp', 'e6dcc6', 'b98a5e'); M['conc'] = stuff('conc', 'rough_concrete', 1.8, '9c958a', .92, .012, .4, dirt=.5)
    def hand(q, amp):
        for v in q.data.vertices:
            e = min(1, max(0, 2 - abs(v.co.x)) * 2.5); v.co += lump(v.co, amp, b.seed) * e
            if najd_ and v.co.z > -.1 and q is o: v.co.y *= 1.22 - .2 * v.co.z + .25 * math.exp(-v.co.z * 4)
    hand(o, .1 if najd_ else .03); b.add(o)
    if najd_:
        cap = soft_box('cp', (4.0, .5, .13), (0, 0, H - .05), M['mud'], .0, cuts=5); hand(cap, .07); b.add(cap)
        for k in range(4): merlon(b, -1.5 + k, 0, H + .1, 0, .72)
    else:
        cap = soft_box('cp', (4.0, .42, .09), (0, 0, H - .02), M['conc'], .0, cuts=5); hand(cap, .03); b.add(cap); b.add(soft_box('pl', (.42, .42, H + .1), (0, 0, -.1), M['conc'] if c['seed'] > 42 else M['mud'], .015, cuts=2)); b.add(soft_box('pc', (.52, .52, .1), (0, 0, H), M['conc'], .015))
    return b, {M['mud']: mud('mud8', 'b98a5e', top=2.2, seed=b.seed, crumble=1.0, base=.4) if najd_ else plaster('wall8', 'cfc6b0', 'cfc6b0', 'cfc6b0', 2.2, -.5, b.seed, 1.0) }


def ruin(c):
    """A house the rain is taking back: broken walls, rubble, two fallen trunks."""
    b = B(c['seed']); M = b.M; w, d = c['size']; M['mud'] = flat('mudtmp', 'b98a5e'); M['beam'] = stuff('beam', 'bark_brown_02', 0.7, '77583d', bump=.02, rot=(0, R(90), 0)); parts = []
    def wall(x0, y0, x1, y1, hi):
        L = math.hypot(x1 - x0, y1 - y0); o = soft_box('ru', (L, .58, 1.0), (0, 0, 0), M['mud'], .05); bm = bmesh.new(); bm.from_mesh(o.data)
        for ax, step, n0 in ((0, .3, L), (2, .16, 1.0)):
            for k in range(1, int(n0 / step)):
                co = [0, 0, 0]; no = [0, 0, 0]; no[ax] = 1; co[ax] = -L / 2 + k * step if ax == 0 else k * step; bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
        a = math.atan2(y1 - y0, x1 - x0); m = Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, 0)) @ Matrix.Rotation(a, 4, 'Z')
        for v in bm.verts:
            x = v.co.x; p = m @ Vector((x, 0, 0)); q = noise.noise(Vector((p.x * .55, p.y * .55, b.seed))) * .5 + .5; e = noise.noise(Vector((p.x * 2.1, p.y * 2.1, b.seed + 4))) * .28; top = max(.35, hi * (.25 + q * .9) + e); z = v.co.z
            v.co.z = -.2 + z * (top + .2); v.co.y *= 1.25 - .5 * z * min(1, top / 2.4)
        bm.to_mesh(o.data); bm.free(); o.data.transform(m); rough(o, .09, b.seed); b.add(o)
    wall(w / 2, d / 2 - .3, -w / 2, d / 2 - .3, 3.0); wall(-w / 2 + .3, d / 2, -w / 2 + .3, -d / 2, 2.6); wall(w / 2 - .3, -d / 2, w / 2 - .3, d / 2, 3.2); wall(.8, -d / 2 + .3, w / 2, -d / 2 + .3, 2.2); wall(-.4, d / 2, -.4, .6, 1.9)
    for k in range(34):
        t = b.r.random(); x, y = b.r.uniform(-w * .45, w * .45), b.r.uniform(-d * .45, d * .45); z = b.r.uniform(.25, .75); o = soft_box('rb', (z, z * b.r.uniform(.6, 1), z * b.r.uniform(.4, .7)), (x, y, -.1), M['mud'], .08, rot=(b.r.uniform(-.5, .5), b.r.uniform(-.5, .5), b.r.random() * 6), cuts=0); rough(o, .12, b.r.random() * 9); b.add(o, 0 if z > .5 else 1)
    for x, y, rr in ((-2.6, 2.2, 1.7), (2.4, -1.6, 1.4), (2.6, 2.6, 1.6)): o = lathe('hp', [(rr, -.1), (rr * .7, .22), (rr * .35, .42), (.02, .5)], (x, y, 0), M['mud'], 16); rough(o, .2, x); b.add(o)
    b.add(tube('bm', [(-3.2, 3.6, 2.1), (.4, .2, .25)], .11, M['beam'], 9)); b.add(tube('bm', [(3.9, 1.2, 1.7), (.9, -.9, .2)], .1, M['beam'], 9)); b.add(tube('bm', [(-1.5, -1.8, .12), (1.9, -2.6, .16)], .1, M['beam'], 9), 1)
    return b, {M['mud']: mud('mud8', 'a97f57', '6f4f37', 'c49c70', 3, b.seed, 1.7, base=.8)}


def level(o):
    a = o.data.attributes.get('detail'); return a.data[0].value if a else 0


def najd(c):
    """c: masses [(cx, cy, w, d, h, parapet)], the first one carries the door. Front = -Y."""
    b = B(c['seed']); najd_mats(b, c); M = b.M; M['mud'] = flat('mudtmp', 'b98a5e'); shells = []; cuts = []
    F = {}
    for i, (cx, cy, w, d, h, pp) in enumerate(c['mass']):
        shells.append(shell('sh%d' % i, M['mud'], cx, cy, w, d, h, parapet=pp, topmat=M['roof']))
        for s in 'SENW': F[i, s] = Face(cx, cy, w, d, s)
    c['dress'](b, F, cuts)
    sh = shells[0] if len(shells) == 1 else boolean(shells[0], shells[1:], 'UNION')
    lows = [shell('lo%d' % i, M['mud'], cx, cy, w, d, h, parapet=pp, cell=1.5) for i, (cx, cy, w, d, h, pp) in enumerate(c['mass'])]
    lo = lows[0] if len(lows) == 1 else boolean(lows[0], lows[1:], 'UNION'); rough(lo, c.get('amp', .1), b.seed); 
    mid = [shell('mi%d' % i, M['mud'], cx, cy, w, d, h, parapet=pp, cell=.9) for i, (cx, cy, w, d, h, pp) in enumerate(c['mass'])]
    mi = mid[0] if len(mid) == 1 else boolean(mid[0], mid[1:], 'UNION'); boolean(mi, [dup(o) for o in cuts if o.name.startswith('cut') or o.data.vertices[0].co.y < -2]); rough(mi, c.get('amp', .1), b.seed)
    b.mid = [mi] + [dup(o) for o in b.P if level(o) < 2]; b.low = [lo] + [dup(o) for o in b.P if o.name.split('.')[0] in ('mer', 'fin', 'mas', 'zir')]
    boolean(sh, cuts); shade(sh, True, 50); rough(sh, c.get('amp', .1), b.seed); b.add(sh)
    return b, mud('mud', c['mud'], c.get('dark', '7d573a'), c.get('light', 'cda87c'), c['mass'][0][4], b.seed, c.get('crumble', .5), b.spots)


def dress_NM1(b, F, cuts):
    """Two-room house with an upper guest room on the left, wall pierced with vents."""
    S, E, W, N = F[0, 'S'], F[0, 'E'], F[0, 'W'], F[0, 'N']
    najd_door(b, S, 0.0, cuts=cuts)
    for v, n in ((2.98, 4), (3.3, 3)):
        for k in range(n): cuts.append(S.vent(-.0 + (k - (n - 1) / 2) * .46, v, .27, .27))
    najd_window(b, S, -2.75, 1.25, cuts=cuts, kind=0); najd_window(b, S, 2.35, 1.3, cuts=cuts, kind=1); 
    for k in range(6): cuts.append(S.vent(2.2 + (k - 2.5) * .5, 3.05, .24, .26))
    for k in range(5): cuts.append(S.vent(-3.0 + (k - 2) * .5, 3.05, .24, .26))
    for f, L in ((E, 3), (W, 3)):
        najd_window(b, f, -1.6, 1.35, cuts=cuts, kind=2); najd_window(b, f, 1.7, 1.35, cuts=cuts, kind=1)
        for k in range(8): cuts.append(f.vent((k - 3.5) * .7, 3.05, .24, .26))
    for u in (-2.6, .4, 2.9): najd_window(b, N, u, 1.5, .5, .6, cuts=cuts, kind=0)
    beams(b, S, 3.62, [u * .62 - 4.34 for u in range(15) if abs(u * .62 - 4.34) > .1]); beams(b, N, 3.62, [u * .62 - 4.34 for u in range(15)])
    spout(b, S, -1.62, 3.98); spout(b, S, 4.2, 3.98); spout(b, E, 1.0, 3.98); spout(b, W, -1.0, 3.98)
    U = F[1, 'S']
    for f in (U, F[1, 'W'], F[1, 'N'], F[1, 'E']):
        for u in (-.85, .85): najd_window(b, f, u, 4.75, .5, .75, cuts=cuts, kind=1 if f is U else 2)
        for k in range(5): cuts.append(f.vent((k - 2) * .52, 5.95, .25, .27))
        beams(b, f, 6.42, [u * .6 - 1.5 for u in range(6)]); crown(b, f, 7.02, 3.0, .8)
    for sx in (-1, 1):
        for sy in (-1, 1): finial(b, F[1, 'S'].c.x + sx * 1.27, F[1, 'S'].c.y + sy * 1.07, 6.95, .8)
    crown(b, S, 4.52, 8.6, .92); crown(b, E, 4.52, 7.0, .95); crown(b, W, 4.52, 7.0, .95, [(-4, -.2)]); crown(b, N, 4.52, 8.6, .95, [(1.2, 4.5)])
    for x, y in ((4.33, -3.63), (-4.33, -3.63), (4.33, 3.63)): finial(b, x, y, 4.46)
    bench(b, S, -2.75, 2.3); zir(b, 1.35, -4.62); zir(b, 1.98, -4.56, .86); lantern(b, S, .98, 2.25)
    roof_things(b, 1.8, 0, 3.97, 5.5, 6.5); wire(b, (.2, 1.3, 6.2), (-3.0, 2.0, 7.9), .1)


def awning(b, F, u, v, w=2.4, d=1.15):
    """Mat and palm sticks over the door, on two braces."""
    M, r = b.M, b.r
    for s in (-1, 1): b.add(F.put(tube('aw', [(s * w * .42, .1, 0), (s * w * .42, -d, -.12)], .045, M['beam'], 7), u, v), 0); b.add(F.put(tube('aw', [(s * w * .42, .05, -.75), (s * w * .42, -d * .8, -.12)], .03, M['beam'], 6), u, v), 1)
    for k in range(6): b.add(F.put(tube('aw', [(-w / 2 - r.random() * .1, -.05 - k * d / 5, .06 - k * .022), (w / 2 + r.random() * .1, -.05 - k * d / 5, .06 - k * .022)], .022, M['old'], 5), u, v), 1)
    o = soft_box('mat', (w * .97, d + .1, .05), (0, -d / 2, .03), M['straw'], .01, rot=(R(6), 0, 0), cuts=4); rough(o, .06, b.seed + 2); b.add(F.put(o, u, v), 0)


def vents(cuts, F, u, v, n, step=.5, w=.25): [cuts.append(F.vent(u + (k - (n - 1) / 2) * step, v, w, w + .02)) for k in range(n)]
def row(a, z, step): n = max(1, round((z - a) / step)); return [a + (z - a) * i / n for i in range(n + 1)]
def corners(b, x, y, z, k=1.0, cx=0, cy=0, skip=()): [finial(b, cx + sx * x, cy + sy * y, z, k) for sx in (-1, 1) for sy in (-1, 1) if (sx, sy) not in skip]


def dress_NS1(b, F, cuts):
    S, E, W, N = (F[0, k] for k in 'SEWN'); najd_door(b, S, 0, 1.05, 2.0, cuts=cuts); vents(cuts, S, 0, 2.72, 3, .4); vents(cuts, S, 2.1, 2.55, 3, .42, .22); vents(cuts, S, -2.1, 2.55, 3, .42, .22)
    najd_window(b, S, 2.0, 1.2, cuts=cuts, kind=0); najd_window(b, W, 0, 1.25, cuts=cuts, kind=2); najd_window(b, E, .5, 1.25, cuts=cuts, kind=1); vents(cuts, E, -1.2, 2.5, 3); vents(cuts, N, 0, 2.5, 6)
    beams(b, S, 3.1, row(-2.5, 2.5, .6)); beams(b, N, 3.1, row(-2.5, 2.5, .6)); spout(b, S, 1.3, 3.36); spout(b, E, -.8, 3.36)
    for f, L in ((S, 4.9), (N, 4.9), (E, 3.9), (W, 3.9)): crown(b, f, 3.82, L, .85)
    corners(b, 2.62, 2.12, 3.78, .8); bench(b, S, -2.05, 1.6); zir(b, 1.15, -2.98, .9); lantern(b, S, -.95, 2.2); roof_things(b, 0, 0, 3.32, 4.4, 3.4, tank=False)


def dress_NM2(b, F, cuts):
    """Reddish house, two-leaf blue door under a mat awning, tower room at the right front."""
    S, E, W, N = (F[0, k] for k in 'SEWN'); najd_door(b, S, 0.0, 1.35, 2.15, cuts=cuts); awning(b, S, 0, 2.98, 2.7); najd_window(b, S, -3.5, 1.3, cuts=cuts, kind=2); najd_window(b, S, -2.1, 1.3, cuts=cuts, kind=1)
    vents(cuts, S, -2.8, 2.55, 5, .48); T = F[1, 'S']; najd_window(b, T, 0, 1.3, cuts=cuts, kind=0); vents(cuts, T, 0, 2.75, 5); vents(cuts, T, 0, 3.15, 4)
    for f in (T, F[1, 'E'], F[1, 'W'], F[1, 'N']):
        v = 4.4; najd_window(b, f, 0, v, .6, .8, cuts=cuts, kind=2 if f is not T else 1); vents(cuts, f, 0, 5.72, 5); beams(b, f, 6.18, row(-1.35, 1.35, .55)); crown(b, f, 6.72, 2.6, .82)
    corners(b, 1.33, 1.33, 6.68, .8, *F[1, 'S'].c[:2])
    for f in (E, W): najd_window(b, f, 2.2, 1.35, cuts=cuts, kind=1)
    najd_window(b, W, -1.6, 1.35, cuts=cuts, kind=0); vents(cuts, W, 0, 2.6, 9, .7); vents(cuts, N, 0, 2.6, 10, .7)
    for u in (-2.6, .2, 2.9): najd_window(b, N, u, 1.4, .5, .6, cuts=cuts, kind=0)
    beams(b, S, 3.16, row(-4.3, 1.0, .6)); beams(b, N, 3.16, row(-4.3, 4.3, .62)); beams(b, W, 3.16, row(-3.5, 3.5, .7)); spout(b, S, -1.35, 3.42); spout(b, W, 1.0, 3.42)
    crown(b, S, 3.92, 8.4, .9, [(1.1, 5)]); crown(b, E, 3.92, 6.8, .9, [(-5, -.4)]); crown(b, W, 3.92, 6.8, .9); crown(b, N, 3.92, 8.4, .9); corners(b, 4.25, 3.55, 3.88, .9, skip=((1, -1),))
    zir(b, -1.18, -4.42); bench(b, S, -2.95, 1.9); lantern(b, S, .98, 2.35); roof_things(b, -1.4, .6, 3.37, 5.5, 5)


def dress_NL1(b, F, cuts):
    """Tall two-floor town house."""
    S, E, W, N = (F[0, k] for k in 'SEWN'); najd_door(b, S, 0, 1.2, 2.15, cuts=cuts); vents(cuts, S, 0, 2.98, 4, .46)
    for u, k in ((-3.0, 0), (3.0, 1)): najd_window(b, S, u, 1.3, cuts=cuts, kind=k); vents(cuts, S, u, 2.55, 4, .46)
    for u in (-3.2, -1.1, 1.1, 3.2): najd_window(b, S, u, 4.35, .62, .95, cuts=cuts, kind=2 if abs(u) < 2 else 1)
    vents(cuts, S, 0, 5.75, 15, .55); vents(cuts, S, 0, 6.15, 14, .55)
    for f in (E, W):
        for u in (-2.1, 2.1): najd_window(b, f, u, 4.4, .56, .8, cuts=cuts, kind=2)
        najd_window(b, f, .6, 1.4, cuts=cuts, kind=0); vents(cuts, f, 0, 5.8, 11, .6); vents(cuts, f, 0, 2.7, 9, .7)
    for u in (-2.8, 0, 2.8): najd_window(b, N, u, 4.4, .5, .7, cuts=cuts, kind=0); najd_window(b, N, u * .7, 1.5, .5, .6, cuts=cuts, kind=0)
    for f, L in ((S, 8.4), (N, 8.4)): beams(b, f, 3.52, row(-L / 2, L / 2, .62)); beams(b, f, 6.62, row(-L / 2, L / 2, .62))
    for f, L in ((S, 8.3), (N, 8.3), (E, 6.7), (W, 6.7)): crown(b, f, 7.5, L, .9)
    for o in [soft_box('gb', (9.0, .06, .13), (0, 0, 0), b.M['gyp'], .015, cuts=5)]: rough(o, .02, 1); b.add(S.put(o, 0, 3.92))
    corners(b, 4.12, 3.42, 7.44, 1.0); spout(b, S, -2.1, 6.95); spout(b, S, 2.1, 6.95); spout(b, E, 1, 6.95); bench(b, S, -2.9, 2.2); bench(b, S, 2.95, 1.8); zir(b, 1.42, -4.5, .95); lantern(b, S, -1.0, 2.3); lantern(b, S, 1.0, 2.3); roof_things(b, 0, 0, 6.97, 7, 5.5)


def dress_NL2(b, F, cuts):
    """Two floors on the left, one on the right with its own little terrace; older, more of the skin gone."""
    A, S = F[0, 'S'], F[1, 'S']; cx = F[0, 'S'].c.x; najd_door(b, A, -cx, 1.15, 2.1, cuts=cuts); najd_window(b, A, -1.55, 1.3, cuts=cuts, kind=1); vents(cuts, A, -.2, 2.95, 9, .5)
    for u in (-1.5, 0, 1.5): najd_window(b, A, u, 4.3, .58, .85, cuts=cuts, kind=(1, 2, 0)[int(u / 1.5) + 1])
    vents(cuts, A, 0, 5.65, 9, .5); vents(cuts, A, 0, 6.02, 8, .5)
    for f in (F[0, 'W'], F[0, 'E']): najd_window(b, f, -1.6, 4.35, cuts=cuts, kind=2); najd_window(b, f, 1.6, 4.35, cuts=cuts, kind=1); vents(cuts, f, 0, 5.7, 10, .6)
    najd_window(b, F[0, 'W'], 0, 1.4, cuts=cuts, kind=0); vents(cuts, F[0, 'W'], 0, 2.7, 9, .7); najd_window(b, F[0, 'N'], 0, 4.3, cuts=cuts, kind=0); najd_window(b, F[0, 'N'], .5, 1.5, .5, .6, cuts=cuts, kind=0)
    najd_window(b, S, .75, 1.3, cuts=cuts, kind=0); vents(cuts, S, .7, 2.5, 5); najd_window(b, F[1, 'E'], -1.2, 1.35, cuts=cuts, kind=1); najd_window(b, F[1, 'E'], 1.4, 1.35, cuts=cuts, kind=2); vents(cuts, F[1, 'E'], 0, 2.5, 8, .7); najd_window(b, F[1, 'N'], .4, 1.4, cuts=cuts, kind=0)
    w = F[0, 'S'].len
    beams(b, A, 3.45, row(-w / 2 + .5, w / 2 - .5, .62)); beams(b, A, 6.42, row(-w / 2 + .5, w / 2 - .5, .62)); beams(b, F[0, 'N'], 6.42, row(-w / 2 + .5, w / 2 - .5, .62)); beams(b, S, 3.02, row(-1.1, 1.7, .6)); beams(b, F[1, 'E'], 3.02, row(-3, 3, .65))
    for f, L in ((A, w - 1.2), (F[0, 'N'], w - 1.2), (F[0, 'W'], 6.9), (F[0, 'E'], 6.9)): crown(b, f, 7.25, L, .9)
    for f, L, k in ((S, 3.6, [(-9, -1.2)]), (F[1, 'E'], 6.2, ()), (F[1, 'N'], 3.6, [(1.2, 9)])): crown(b, f, 3.82, L, .9, k)
    corners(b, w / 2 - .7, 3.52, 7.2, .95, F[0, 'S'].c.x); x1 = F[1, 'S'].c.x + F[1, 'S'].len / 2 - .58; finial(b, x1, F[1, 'S'].c.y - 3.3, 3.78, .85); finial(b, x1, F[1, 'S'].c.y + 3.3, 3.78, .85)
    spout(b, A, 1.9, 6.7); spout(b, S, 1.35, 3.28); bench(b, S, .9, 1.9); zir(b, 1.35, -4.5); lantern(b, A, -cx + .95, 2.25); roof_things(b, cx, 0, 6.72, 4.2, 5, tank=True)


def dress_DM1(b, F, cuts):
    """Delta mud house: whitewash round the door, blue wood, straw and sticks on the roof."""
    S, E, W, N = (F[0, k] for k in 'SEWN'); M = b.M; M['pdoor'] = wood('pdoor', '74604b', .9, paint='3b6f9a', worn=.6); M['pwood'] = wood('pwood', '74604b', .9, paint='3b6f9a', worn=.65); M['pdoor']['uv_scale'] = 1.3; M['trim'] = gypsum('trim8', 'd9dbd2', 'a5855f')
    M['conc'] = M['trim']; M['lace'] = cloth('lace', ['d8cdb4', 'b9683e', 'd8cdb4'], .05); M['tin'] = stuff('tin', 'rough_concrete', 1.3, '8c8a84', .55, .004, .3, dirt=.8, dark='7a4a2c'); M['leaf'] = flat('leaf', '46662c', .6, .5, scale=3.0); M['flower'] = flat('flower', 'c2452a', .6, .35)
    delta_door(b, S, .15 * 7, 1.0, 1.78, cuts); delta_window(b, S, -1.95, 1.2, .75, .85, cuts, shut=(14, 50), sill=False); delta_window(b, E, .8, 1.25, .6, .65, cuts, shut=(9, 12), sill=False); delta_window(b, W, -.8, 1.25, .6, .65, cuts, shut=None, sill=False, grille=True); delta_window(b, N, 1, 1.4, .5, .5, cuts, shut=None, sill=False)
    vents(cuts, S, -1.95, 2.45, 3, .36, .18); vents(cuts, N, -1, 2.3, 4, .36, .18)
    for f in (S, N): beams(b, f, 2.92, row(-3.1, 3.1, .62))
    for k in range(13): o = soft_box('hay', (1.2, .8, .42), (b.r.uniform(-2.6, 2.6), b.r.uniform(-2.3, 2.3), 3.1), M['straw'], .12, rot=(0, 0, b.r.random() * 3), cuts=2); rough(o, .2, b.r.random() * 9); b.add(o, 0 if k % 2 else 1)
    for k in range(22): x = -3.3 + k * .31; b.add(tube('stk', [(x, -3.45 - b.r.random() * .3, 3.3), (x + b.r.uniform(-.2, .2), 3.4, 3.42)], .02, M['old'], 4), 2)
    loft(b, -1.6, 1.2, 3.25, 12); bench(b, S, -1.95, 1.9); pot(b, 2.1, -3.5, .9); pot(b, 2.55, -3.45, .7); zir(b, .15 * 7 - 1.05, -3.52, .85)
    b.add(tube('lad', [(2.9, -3.5, 0), (2.75, -3.1, 3.6)], .035, M['old'], 6), 1); b.add(tube('lad', [(3.3, -3.5, 0), (3.15, -3.1, 3.6)], .035, M['old'], 6), 1)
    for k in range(9): t = (k + 1) / 10; b.add(tube('rung', [(2.88 - .15 * t, -3.5 + .4 * t, 3.6 * t), (3.32 - .15 * t, -3.5 + .4 * t, 3.6 * t)], .02, M['old'], 5), 2)


# =============================================================================================================== DELTA
def delta_mats(b, c):
    M = b.M
    M['conc'] = stuff('conc', 'rough_concrete', 1.8, '9c958a', .92, .012, .4, dirt=.5); M['old'] = wood('old', '6f5842', 1.2); M['pwood'] = wood('pwood', '74604b', .9, paint=c['shut'], worn=c.get('pw', .5)); M['pdoor'] = wood('pdoor', '74604b', .9, paint=c['door'], worn=.45); M['pwood']['uv_scale'] = M['pdoor']['uv_scale'] = 1.25
    M['roof'] = stuff('roof', 'rough_concrete', 2.6, '9a8c78', .95, .02, .4, dirt=.6, dark='6a5540'); M['iron'] = iron(); M['room'] = room(warm='5a5048'); M['clay'] = stuff('clay', 'clay_plaster', .8, '9a5f40', .85, .012, .5, dirt=.6, dark='c9ab88')
    M['lace'] = cloth('lace', ['e2dccd', 'd6cfbd'], .04); M['straw'] = stuff('straw', 'reed_roof_03', 1.2, 'b89a5c', bump=.03, keep=.7); M['tin'] = stuff('tin', 'rough_concrete', 1.3, '8c8a84', .55, .004, .3, dirt=.8, dark='7a4a2c'); M['plastic'] = flat('plastic', 'c9ccc8', .45, .12); M['tank'] = flat('tank', c.get('tank', '2c4f74'), .4, .2)
    M['leaf'] = flat('leaf', '46662c', .6, .5, scale=3.0); M['flower'] = flat('flower', 'b02a6a', .6, .35, scale=4.0); M['stem'] = stuff('stem', 'bark_brown_02', .5, '6b5540'); M['stone'] = stuff('stone', 'rough_concrete', 1.1, 'a39a8b', .9, .015, .5, dirt=.6)
    for k, v in enumerate((['b8322a', 'b8322a'], ['e8e4da', '3c6ea0', 'e8e4da'], ['d9a13a', 'd9a13a'], ['2f7f78', 'dfd8c6', '2f7f78'], ['eae6dc', 'eae6dc'], ['6a4a8a', 'c9b6d6'])): M['cl%d' % k] = cloth('cl%d' % k, v, .06)
    M['glow'] = flat('glow', 'f0dca8', .3, .1)


def louvre(b, F, u, v, w, h, side, ang, out=.03):
    """One wooden shutter leaf hinged at the side of the opening."""
    M = b.M; P = [soft_box('ls', (.055, .035, h), (x, 0, 0), M['pwood'], .005) for x in (.028, w - .028)] + [soft_box('lr', (w, .035, .075), (w / 2, 0, z), M['pwood'], .005) for z in (0, h * .46, h - .075)] + [box('lb', (w - .08, .006, h - .1), (w / 2, .012, .05), M['pwood'])]
    n = int((h - .2) / .075)
    Q = [box('sl', (w - .1, .008, .07), (w / 2, -.004, .085 + k * (h - .2) / n), M['pwood'], rot=(R(32), 0, 0)) for k in range(n)]
    for o, l in [(p, 0 if i == 5 else 1) for i, p in enumerate(P)] + [(q, 2) for q in Q]:
        if side < 0: o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0))); o.data.flip_normals()
        o.data.transform(Matrix.Rotation(R(-ang * side), 4, 'Z')); b.add(F.put(o, u, v, out), l)


def delta_window(b, F, u, v, w=1.0, h=1.25, cuts=None, shut=(6, 9), curt=True, sill=True, grille=False, tall=False):
    M, r = b.M, b.r; cuts.append(F.pocket(u, v, w, h, .24, .012))
    b.add(F.put(box('pane', (w, .01, h), (0, .17, 0), M['room']), u, v))
    if curt:
        for s in ((-1, 1) if r.random() > .4 else (r.choice((-1, 1)),)): k = w * r.uniform(.26, .44); b.add(F.put(two('cur', *curtain(k, h * .93, r), M['lace'], (s * (w / 2 - k / 2 - .05), .145, .03)), u, v), 1)
    for x in (-w / 2 + .03, -.03, .03, w / 2 - .03): b.add(F.put(soft_box('fr', (.055, .05, h), (x, .11, 0), M['pwood'], .006), u, v), 1)
    for z in (0, h * (.72 if not tall else .8), h - .055): b.add(F.put(soft_box('fr', (w, .05, .055), (0, .11, z), M['pwood'], .006), u, v), 1)
    if sill: o = soft_box('sill', (w + .22, .24, .07), (0, .0, -.075), M['conc'], .012); b.add(F.put(o, u, v), 1)
    b.add(F.put(soft_box('lin', (w + .3, .05, .16), (0, .012, h + .02), M['conc'], .01), u, v), 1)
    if grille:
        for k in range(1, 7): b.add(F.put(cyl('g', .007, h, (-w / 2 + w * k / 7, .02, 0), M['iron'], 4), u, v), 2)
        for k in range(1, 4): b.add(F.put(box('g', (w, .008, .02), (0, .02, h * k / 4), M['iron']), u, v), 2)
    if shut:
        for s, a in zip((-1, 1), shut): louvre(b, F, u + s * w / 2, v, w / 2, h, s, a)
    q = F.at(u, v)
    for s in (-.5, .5): b.spots.append((('x' if F.side in 'SN' else 'y'), (q.x if F.side in 'SN' else q.y) + s * w, v - .05))


def delta_door(b, F, u, w=1.1, h=2.15, cuts=None, lamp=True):
    M, r = b.M, b.r; cuts.append(F.pocket(u, .18, w, h + .42, .26, .012))
    b.add(F.put(box('tp', (w, .01, .4), (0, .2, h + .2), M['room']), u, 0))
    for s in (-1, 1):                                                                   # two leaves with raised panels, one not quite shut
        P = [soft_box('dl', (w / 2 - .01, .045, h - .02), (w / 4, 0, 0), M['pdoor'], .006)]
        for z, k in ((.1, .5), (.72, .32), (1.16, .82)): P.append(soft_box('dp', (w / 2 - .17, .03, k), (w / 4, -.022, z), M['pdoor'], .014)); P.append(soft_box('dq', (w / 2 - .29, .03, k - .12), (w / 4, -.036, z + .06), M['pdoor'], .012))
        for i, o in enumerate(P):
            if s > 0: o.data.transform(Matrix.Translation((w / 2, 0, 0)) @ Matrix.Rotation(R(180), 4, 'Z') @ Matrix.Scale(-1, 4, (0, 1, 0)) ); o.data.flip_normals()
            else: o.data.transform(Matrix.Translation((-w / 2, 0, 0)) @ Matrix.Rotation(R(9), 4, 'Z'))
            b.add(F.put(o, u, .2, -.15), 0 if i == 0 else 1)
    b.add(F.put(box('dark', (w, .01, h), (0, .215, .19), M['room']), u, 0), 1)
    for s in (-1, 1): b.add(F.put(soft_box('fr', (.09, .1, h + .42), (s * (w / 2 - .02), .1, .18), M['pdoor'], .01), u, 0), 1)
    for z in (h + .18, h + .54): b.add(F.put(soft_box('fr', (w, .1, .08), (0, .1, z), M['pdoor'], .01), u, 0), 1)
    for k in range(7): b.add(F.put(cyl('g', .008, .3, (-w / 2 + w * (k + 1) / 8, .1, h + .25), M['iron'], 4), u, 0), 2)
    b.add(F.put(cyl('kn', .03, .05, (.06, .1, 1.15), M['iron'], 7, rot=(R(90), 0, 0)), u, 0), 2)
    for s in (-1, 1): b.add(F.put(soft_box('su', (.14, .05, h + .62), (s * (w / 2 + .09), 0, .0), M['trim'], .01), u, 0), 1)
    b.add(F.put(soft_box('su', (w + .46, .1, .14), (0, -.01, h + .6), M['trim'], .015), u, 0), 1)
    for k, (d, z) in enumerate(((.95, .02), (.58, .1))): o = soft_box('step', (w + .9 - k * .35, d, .11 if k else .12), (0, -d / 2 + .05, z), M['stone'], .018, cuts=2); rough(o, .018, b.seed); b.add(F.put(o, u, 0))
    if lamp: b.add(F.put(tube('arm', [(0, .04, 0), (0, -.2, .05), (0, -.24, 0)], .01, M['iron'], 5), u - w * .0, h + .95), 2); b.add(F.put(lathe('sh', [(.13, 0), (.05, .07), (.02, .09)], (0, -.24, -.06), M['tin'], 9), u, h + .95), 1); b.add(F.put(lathe('bulb', [(.0, -.07), (.035, -.03), (.02, .03)], (0, -.24, -.03), M['glow'], 7), u, h + .95), 1)


def sheet8(b, F, u, v, w, h, mat, out):
    n, m = 7, 3; V = [(-w / 2 + w * i / n + .01 * math.sin(j * 2 + i), .035 * math.sin(i * 1.5 + b.r.random()) * (j / m + .2), -h * j / m - (.02 if 0 < i < n else 0)) for j in range(m + 1) for i in range(n + 1)]
    f = [(j * (n + 1) + i, (j + 1) * (n + 1) + i, (j + 1) * (n + 1) + i + 1, j * (n + 1) + i + 1) for j in range(m) for i in range(n)]
    b.add(F.put(two('sh', V, f, b.M[mat]), u, v, out), 1)


def balcony(b, F, u, v, w=2.5, d=1.05, cuts=None):
    M, r = b.M, b.r; delta_window(b, F, u, v + .06, .95, 2.05, cuts, shut=(12, 20), sill=False, tall=True)
    b.add(F.put(soft_box('slab', (w, d + .1, .15), (0, -d / 2 + .05, -.12), M['conc'], .02), u, v)); b.add(F.put(soft_box('edge', (w + .08, .05, .1), (0, -d - .01, -.06), M['trim'], .012), u, v), 1)
    for s in (-1, 1): b.add(F.put(prism('br', [(0, 0), (.62, .45), (0, .45)], .14, (0, 0, 0), M['conc'], rot=(0, 0, R(-90)), bevel=.01), u + s * w * .36, v - .57), 1)
    rail = [(-w / 2 + .04, 0), (-w / 2 + .04, -d + .05), (w / 2 - .04, -d + .05), (w / 2 - .04, 0)]
    for z, t in ((.12, .014), (.98, .024)): b.add(F.put(tube('rl', [(x, y, z) for x, y in rail], t, M['iron'], 5), u, v), 1 if z > .5 else 2)
    for (x0, y0), (x1, y1) in zip(rail, rail[1:]):
        n = max(2, round(math.hypot(x1 - x0, y1 - y0) / .13))
        for k in range(n):
            x, y = x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n; b.add(F.put(tube('bl', [(x, y, .03), (x, y, .42), (x, y, .55), (x, y, .68), (x, y, .98)], [.008, .008, .026, .008, .008], M['iron'], 4, caps=False), u, v), 2 if k % 2 else 1)
    sheet8(b, F, u - .5, v + 1.0, .95, .78, 'cl%d' % r.randrange(6), d + .0); sheet8(b, F, u + .55, v + 1.0, .7, .95, 'cl%d' % r.randrange(6), d + .0)


def pot(b, x, y, k=1.0, flower=True, z=0.0):
    M, r = b.M, b.r; b.add(lathe('pot', [(.1 * k, 0), (.16 * k, .24 * k), (.18 * k, .25 * k), (.18 * k, .3 * k), (.15 * k, .3 * k), (.14 * k, .26 * k), (.01, .26 * k)], (x, y, z), M['clay'], 11), 1)
    c = [((x + r.gauss(0, .1) * k, y + r.gauss(0, .1) * k, z + (.36 + r.random() * .34) * k), .07 * k) for _ in range(9)]
    b.add(leaves('lv', M['leaf'], c, .1 * k, r.random(), 5), 1)
    if flower: b.add(leaves('fl', M['flower'], [((p[0], p[1], p[2] + .1 * k), .05 * k) for p, _ in c[:6]], .055 * k, r.random(), 4), 2)


def vine(b, F, u, v, w, flower=True, n=52):
    """Bougainvillea: a twisted stem up the wall and a heavy head over the door."""
    M, r = b.M, b.r; b.add(F.put(tube('st', [(.04 * math.sin(i * 1.7), -.06 - .02 * math.cos(i), v * i / 7) for i in range(8)], [.05 - .004 * i for i in range(8)], M['stem'], 6), u, 0), 1)
    pts = []
    for i in range(n):
        t = r.random(); x = (t - .25) * w; z = v + .28 * math.sin(t * 3.1) + r.gauss(0, .14) - (r.random() ** 3) * .7; q = F.at(u + x, z, .1 + r.random() * .22); pts.append((tuple(q), .12))
    b.add(leaves('vl', M['leaf'], pts, .13, 3, 9), 0); b.add(leaves('vf', M['flower'], [((p[0], p[1], p[2] + .04), .12) for p, _ in pts[::2]], .085, 5, 11) if flower else [], 1)


def loft(b, x, y, z, rot=0.0):
    """Pigeon loft of old boards on legs, tin roof, rows of holes with perches."""
    M = b.M; P = []
    for s in (-1, 1):
        for t in (-1, 1): P.append((soft_box('lg', (.08, .08, 1.0), (s * .72, t * .42, 0), M['old'], .008), 1))
    P.append((soft_box('bx', (1.7, 1.05, 1.15), (0, 0, .95), M['old'], .012), 0))
    for i in range(3):
        P.append((soft_box('ps', (1.74, .2, .03), (0, -.6, 1.0 + i * .36), M['pwood'], .006), 1))
        for k in range(4): P.append((cyl('ho', .085, .02, (-.6 + k * .4, -.52, 1.17 + i * .36), M['room'], 9, rot=(R(90), 0, 0)), 1))
    P.append((soft_box('rf', (2.0, 1.5, .03), (0, 0, 2.16), M['tin'], .004, rot=(R(-9), 0, 0)), 0))
    for k in range(9): P.append((cyl('rb', .022, 1.5, (-.92 + k * .23, -.74, 2.06), M['tin'], 5, rot=(R(-99), 0, 0)), 2))
    for o, l in P: o.data.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(R(rot), 4, 'Z')); b.add(o, l)


def delta_roof(b, w, d, h, c):
    M, r = b.M, b.r; kinds = c.get('roof', 'loft tank line hay dish')
    if 'loft' in kinds: loft(b, -w * .22, d * .18, h, r.uniform(-8, 8))
    if 'tank' in kinds:
        x, y = w * .28, d * .24
        for s in (-1, 1): b.add(soft_box('bk', (.25, 1.0, .5), (x + s * .35, y, h), M['stone'], .01), 1)
        b.add(lathe('tk', [(.46, 0), (.5, .05), (.49, .3), (.51, .33), (.49, .36), (.49, .7), (.51, .73), (.49, .76), (.47, 1.0), (.3, 1.13), (.16, 1.15), (.16, 1.22), (.02, 1.23)], (x, y, h + .5), M['tank'], 18))
    if 'line' in kinds:
        y = -d * .22
        for s in (-1, 1): b.add(soft_box('pl', (.07, .07, 2.0), (s * w * .36, y, h), M['old'], .008), 1)
        b.add(tube('ln', [(-w * .36, y, h + 1.9), (0, y, h + 1.82), (w * .36, y, h + 1.9)], .006, M['iron'], 4), 2); F = Face(0, 0, 0, 0, 'S', 0)
        for k in range(5): sheet8(b, F, -w * .27 + k * w * .135, h + 1.83, r.uniform(.5, .85), r.uniform(.6, 1.0), 'cl%d' % ((k + int(b.seed)) % 6), -y)
    if 'hay' in kinds:
        for k in range(7): o = soft_box('hay', (.8, .5, 1.5), (w * .05 + k * .33, d * .36, h), M['straw'], .12, rot=(R(r.uniform(-14, -4)), R(r.uniform(-9, 9)), r.random()), cuts=2); rough(o, .18, r.random() * 9); b.add(o, 1)
    if 'dish' in kinds:
        x, y = w * .05, -d * .33; b.add(cyl('dm', .025, .9, (x, y, h), M['iron'], 6), 1); o = lathe('dish', [(.02, .0), (.25, .03), (.42, .09), (.5, .14), (.42, .1), (.02, .01)], (0, 0, 0), M['plastic'], 16); o.data.transform(Matrix.Translation((x, y, h + .95)) @ Matrix.Rotation(R(55), 4, 'X')); b.add(o, 1)


def delta(c):
    b = B(c['seed']); b.c = c; delta_mats(b, c); M = b.M; M['trim'] = plaster('trim', c.get('trim', 'dcd5c4'), c.get('trim', 'dcd5c4'), c.get('trim', 'dcd5c4'), 9, 0.0, 3.3, .3)
    w, d, fl = c['size']; h = fl * 3.2; M['wall'] = flat('w1', 'aaaaaa'); M['side'] = flat('w2', 'aa5544')
    sh = shell('sh', M['wall'], 0, 0, w, d, h, batter=0.004, r=.03, parapet=.75, thick=.2, cell=.5, foot=.015, topmat=M['roof'], soft=.02); sh.data.materials.append(M['side'])
    F = {s: Face(0, 0, w, d, s, .004) for s in 'SENW'}; cuts = []; c['dress'](b, F, cuts, w, d, h)
    if c.get('bare', 'ENW'):
        for p in sh.data.polygons:
            s = 'E' if p.normal.x > .7 else 'W' if p.normal.x < -.7 else 'N' if p.normal.y > .7 else 'S' if p.normal.y < -.7 else ''
            if s and s in c.get('bare', 'ENW') and p.material_index == 0: p.material_index = 2
    boolean(sh, cuts); shade(sh, True, 40); rough(sh, .022, b.seed); b.add(sh)
    # concrete frame: columns stand a finger proud on the bare sides, floor bands all round, steel waiting for the next floor
    for s in c.get('bare', 'ENW'):
        L = F[s].len
        for u in (-L / 2 + .16, 0.35, L / 2 - .16): b.add(F[s].put(soft_box('col', (.3, .06, h - .02), (0, .01, 0), M['conc'], .012, cuts=3), u, 0))
        for f in range(1, fl + 1): b.add(F[s].put(soft_box('bnd', (L + .03, .07, .3), (0, .008, f * 3.2 - .3), M['conc'], .012, cuts=3), 0, 0))
    for f in range(1, fl + 1): b.add(F['S'].put(soft_box('cor', (w + .1, .1, .12), (0, .0, f * 3.2 - .14), M['trim'], .02, cuts=3), 0, 0))
    for s in 'SENW': b.add(F[s].put(soft_box('cap', (F[s].len + .06, .3, .07), (0, .1, h + .72), M['conc'] if s in c.get('bare', 'ENW') else M['trim'], .015, cuts=3), 0, 0), 0)
    if c.get('rebar', True):
        for sx in (-1, 1):
            for sy in (-1, 1):
                for k in range(4): a = b.r.uniform(-.12, .12); b.add(tube('rb', [(sx * (w / 2 - .17) + (k % 2 - .5) * .14, sy * (d / 2 - .17) + (k // 2 - .5) * .14, h + .5), (sx * (w / 2 - .17) + (k % 2 - .5) * .14 + a * .3, sy * (d / 2 - .17) + (k // 2 - .5) * .14, h + 1.15), (sx * (w / 2 - .17) + (k % 2 - .5) * .14 + a, sy * (d / 2 - .17) + (k // 2 - .5) * .14 + a * .5, h + 1.35 + b.r.random() * .3)], .011, M['iron'], 4), 2)
    delta_roof(b, w, d, h, c)
    main = plaster('wall8', c['col'], c['dado'], c['line'], h, c.get('dz', 1.15), b.seed, c.get('worn', .5), b.spots, floors=())
    side = brick('side8', c.get('brick', '85583f'), 1.5, b.seed, c.get('mortar', 0.0), spots=b.spots)
    return b, {M['wall']: main, M['side']: side}


def meter(b, F, u, v, top):
    M = b.M; b.add(F.put(soft_box('mt', (.32, .16, .45), (0, 0, 0), M['tin'], .015), u, v), 1); b.add(F.put(tube('cb', [(.05, -.03, .45), (.06, -.02, top - v - .3), (.3, -.03, top - v - .1), (1.2, -.06, top - v - .05)], .013, M['iron'], 5), u, v), 2); b.add(F.put(tube('cb', [(-.06, -.03, .45), (-.05, -.02, top - v)], .011, M['iron'], 4), u, v), 2)


def dress_DT1(b, F, cuts, w, d, h):
    S = F['S']; delta_door(b, S, w * .24, cuts=cuts); delta_window(b, S, -w * .24, 1.1, 1.05, 1.25, cuts, grille=True); balcony(b, S, -w * .22, 3.24, cuts=cuts); delta_window(b, S, w * .26, 4.3, 1.0, 1.25, cuts, shut=(8, 55))
    for s in 'EW':
        for f in (0, 1): delta_window(b, F[s], -1.7, 1.15 + f * 3.2, .9, 1.15, cuts, shut=(10, 8) if f else None, grille=not f)
        delta_window(b, F[s], 2.0, 4.9, .55, .5, cuts, shut=None, curt=False)
    for u in (-2.0, 2.0): delta_window(b, F['N'], u, 4.35, .9, 1.1, cuts, shut=(7, 7)); delta_window(b, F['N'], u, 1.5, .8, .7, cuts, shut=None, grille=True)
    meter(b, S, .55, 1.5, 3.0); vine(b, S, w * .24 + 1.15, 3.0, 2.4)
    for x, k in ((-3.3, 1.1), (-2.75, .8), (.35, .95)): pot(b, x, -d / 2 - .36, k)
    b.add(lathe('zir', [(.05, 0), (.17, .1), (.28, .3), (.3, .48), (.2, .74), (.15, .8), (.18, .86), (.14, .87)], (-.55, -d / 2 - .42, 0), b.M['clay'], 18)); wire(b, (w / 2 - .2, -d / 2 + .2, h + 1.4), (-w / 2 + .2, -d / 2 + .2, h + 1.4), .12)
    # bench of brick and plaster
    o = soft_box('mas', (1.9, .5, .44), (0, -.2, -.02), b.M['trim'], .03, cuts=3); rough(o, .03, b.seed); b.add(S.put(o, -w * .24, 0))


def dress_DT2(b, F, cuts, w, d, h):
    """Never painted: red brick in a concrete frame, green wood, a grape arbour over the door."""
    S = F['S']; delta_door(b, S, w * .24, cuts=cuts); delta_window(b, S, -w * .24, 1.1, 1.3, 1.2, cuts, grille=True, shut=(6, 40)); balcony(b, S, w * .23, 3.24, 2.9, 1.15, cuts); delta_window(b, S, -w * .25, 4.3, 1.1, 1.3, cuts, shut=(10, 10))
    for s in 'EW':
        for u in (-1.8, 1.8): delta_window(b, F[s], u, 4.35, .9, 1.15, cuts, shut=(8, 12))
        delta_window(b, F[s], 0.9, 1.4, .8, .8, cuts, shut=None, grille=True)
    for u in (-2.0, 2.0): delta_window(b, F['N'], u, 4.35, .9, 1.1, cuts, shut=(7, 30)); delta_window(b, F['N'], u, 1.5, .8, .7, cuts, shut=None, grille=True)
    meter(b, S, -.3, 1.5, 3.0); vine(b, S, -.15, 2.85, 3.4, False, 70); pot(b, 3.5, -d / 2 - .4, 1.1); pot(b, .7, -d / 2 - .4, .8, False)
    o = soft_box('mas', (2.0, .5, .44), (0, -.2, -.02), b.M['conc'], .03, cuts=3); rough(o, .03, b.seed); b.add(S.put(o, -w * .25, 0))
    b.add(F['E'].put(soft_box('ac', (.85, .32, .6), (0, -.22, 0), b.M['plastic'], .02), 0, 3.6)); b.add(F['E'].put(cyl('fan', .22, .02, (-.14, -.385, .3), b.M['iron'], 14, rot=(R(90), 0, 0)), 0, 3.6), 1)


def dress_DT3(b, F, cuts, w, d, h):
    """Rose house with a long balcony and laundry."""
    S = F['S']; delta_door(b, S, w * .24, cuts=cuts); delta_window(b, S, -w * .12, 1.1, .9, 1.25, cuts, grille=True); delta_window(b, S, -w * .36, 1.1, .9, 1.25, cuts, shut=(8, 8), grille=True)
    balcony(b, S, -w * .24, 3.24, 3.6, 1.1, cuts); delta_window(b, S, w * .25, 4.3, 1.1, 1.3, cuts, shut=(30, 8))
    for s in 'EW':
        for f in (0, 1): delta_window(b, F[s], 1.9, 1.15 + f * 3.2, .9, 1.15, cuts, shut=(10, 8), grille=not f); delta_window(b, F[s], -1.9, 1.15 + f * 3.2, .9, 1.15, cuts, shut=(7, 22) if f else None, grille=not f)
    for u in (-2.0, 2.0): delta_window(b, F['N'], u, 4.35, .9, 1.1, cuts, shut=(7, 7)); delta_window(b, F['N'], u, 1.5, .8, .7, cuts, shut=None, grille=True)
    meter(b, S, .62, 1.5, 3.0); pot(b, 1.0, -d / 2 - .36, 1.0); pot(b, 3.3, -d / 2 - .4, 1.2); pot(b, 3.75, -d / 2 - .3, .8); pot(b, -.3, -d / 2 - .33, .9); pot(b, -3.7, -d / 2 - .33, 1.1)
    for k in range(3): pot(b, -3.2 + k * .7, -d / 2 - .85, .55, True, 3.3)


def dress_DS(b, F, cuts, w, d, h):
    S = F['S']; c = b.c; delta_door(b, S, w * .24, cuts=cuts); delta_window(b, S, -w * .1, 1.1, .95, 1.25, cuts, grille=True, shut=c.get('sh', (7, 9))); delta_window(b, S, -w * .34, 1.1, .95, 1.25, cuts, grille=c['seed'] > 5, shut=(9, 48))
    for s in 'EW': delta_window(b, F[s], -1.7, 1.15, .9, 1.15, cuts, shut=(10, 8)); delta_window(b, F[s], 1.9, 1.6, .55, .5, cuts, shut=None, curt=False)
    for u in (-2.0, 2.0): delta_window(b, F['N'], u, 1.3, .85, .95, cuts, shut=(8, 14))
    meter(b, S, .75, 1.45, 2.9); pot(b, .7, -d / 2 - .36, .9); pot(b, 3.35, -d / 2 - .36, 1.1)
    if c.get('vine'): vine(b, S, w * .24 - .95, 2.85, 2.8, True, 60)
    else: b.add(lathe('zir', [(.05, 0), (.17, .1), (.28, .3), (.3, .48), (.2, .74), (.15, .8), (.18, .86), (.14, .87)], (.05, -d / 2 - .42, 0), b.M['clay'], 18))
    o = soft_box('mas', (2.1, .5, .44), (0, -.2, -.02), b.M['trim'], .03, cuts=3); rough(o, .03, b.seed); b.add(S.put(o, -w * .28, 0))


# =============================================================================================================== TOWN FRONTS
# One storey of a street front, 9 m wide: y = 0 is the face, the back reaches 0.9 m into the building. Stacked per floor by WorldTown.
def goods(b, F, u, v, w, n, mix):
    """A shelf full of things: tins, boxes, sacks, jars, bolts of cloth."""
    M, r = b.M, b.r; x = -w / 2 + .08; b.add(F.put(soft_box('shelf', (w, .3, .03), (0, .5, 0), M['old'], .006), u, v), 1)
    while x < w / 2 - .1:
        k = r.choice(mix); m = M['g%d' % r.randrange(6)]; q = r.uniform(.07, .11)
        if k == 'tin': o = cyl('gd', q * .5, q * 1.3, (x + q / 2, .46, .03), m, 8)
        elif k == 'box': q *= 1.5; o = box('gd', (q, .18, q * r.uniform(.8, 1.7)), (x + q / 2, .48, .03), m)
        elif k == 'jar': o = lathe('gd', [(q * .45, 0), (q * .5, q * 1.2), (q * .32, q * 1.5), (q * .36, q * 1.7), (.01, q * 1.72)], (x + q / 2, .46, .03), M['room2'], 8)
        elif k == 'roll': o = cyl('gd', q * .6, .34, (x + q * .6, .62, .03 + q * .6), M['cl%d' % r.randrange(6)], 8, rot=(R(90), 0, 0)); q *= 1.2
        else: q = .34; o = lathe('gd', [(.13, 0), (.17, .1), (.16, .26), (.06, .34), (.09, .4)], (x + q / 2, .45, .03), M['sack'], 10)
        b.add(F.put(o, u, v), 1); x += q + r.uniform(.01, .05)


def front(c):
    b = B(c['seed']); b.c = c; delta_mats(b, c); M = b.M; h = c['h']; W = 9.0; najd_ = c.get('najd'); M['trim'] = gypsum('trim8', 'e0d6c0', 'b08358') if najd_ else plaster('trim', 'dcd5c4', 'dcd5c4', 'dcd5c4', 9, 0.0, 3.3, .3)
    if najd_:
        M['gyp'] = M['trim']; M['beam'] = stuff('beam', 'bark_brown_02', 0.7, '77583d', bump=.02, rot=(0, R(90), 0)); M['end'] = stuff('end', 'weathered_planks', 0.5, 'a5835a', rot=(R(90), 0, 0)); M['gwood'] = M['pwood']; M['cur'] = M['lace']
        M['shut'] = painted('shut', patterns.najdi_shutter('h8s' + c['name'], w=512, h=512, seed=int(c['seed']), accent=c.get('sacc', patterns.BLU)))
    for k, v in enumerate(('8f4034', 'b8923f', '506b7a', '5f7350', 'cfc6b0', '6e5547')): M['g%d' % k] = flat('g%d' % k, v, .45, .35, scale=9)
    M['room2'] = flat('jar', '7a4a22', .15, .4); M['sack'] = stuff('sack', 'reed_roof_03', .6, 'bda27a', bump=.006, keep=.4); M['wall'] = flat('w1', 'aaaaaa'); M['in'] = flat('inn', c.get('inside', '8a7f68'), .9, .3, scale=1.2); M['lampm'] = flat('lampm', 'f2e4bd', .3, .05)
    sh = soft_box('sh', (W, .9, h), (0, .45, 0), M['wall'], 0, cuts=12); F = Face(0, 0, W, 0, 'S', 0.0); cuts = []; c['dress'](b, F, cuts, h); boolean(sh, cuts); shade(sh, True, 40)
    for v in sh.data.vertices:                                   # edges stay where the next storey and the neighbours meet them
        k = min(1, max(0, 4.5 - abs(v.co.x)) * 4) * min(1, max(0, min(v.co.z, h - v.co.z)) * 4); v.co += lump(v.co, .05 if najd_ else .02, b.seed) * k
    b.add(sh); return b, {M['wall']: mud('wall8', c['mud'], top=c.get('top', 8), seed=b.seed, crumble=.3, spots=b.spots, base=.45 if c.get('foot') else .02) if najd_ else plaster('wall8', c['col'], c['dado'], c['line'], c.get('top', 8), 1.1 if c.get('foot') else -.5, b.seed, c.get('worn', .45), b.spots)}


def shopfront(b, F, cuts, h, w=6.6):
    """Open shop: counter of glass, shelves behind, rolled-up shutter, goods in front, price boards (no words)."""
    M, r = b.M, b.r; H = 2.62; cuts.append(F.pocket(0, .16, w, H - .16, .84, .012))
    V = [(-w / 2, .1, .17), (w / 2, .1, .17), (w / 2, .1, H), (-w / 2, .1, H), (-w / 2, .82, .17), (w / 2, .82, .17), (w / 2, .82, H), (-w / 2, .82, H)]
    b.add(raw('in', V, [(4, 5, 6, 7)], M['in'], smooth=False))
    for x in (-w / 2, -w / 6, w / 6, w / 2): b.add(F.put(soft_box('post', (.1, .12, H - .16), (0, .05, .16), M['pdoor'], .012), x, 0), 0)
    b.add(F.put(soft_box('post', (w + .1, .12, .12), (0, .05, H - .12), M['pdoor'], .012), 0, 0), 0)
    b.add(F.put(cyl('roll', .15, w + .1, (-(w + .1) / 2, .17, H - .05), M['tin'], 12, rot=(0, R(90), 0)), 0, 0), 0)
    for k in range(3): b.add(F.put(box('slat', (w, .02, .1), (0, .06 + .01 * (k % 2), H - .33 + k * .1), M['tin']), 0, 0), 1)
    mix = b.c.get('goods', ['tin', 'box', 'jar'])
    for sx in (-1, 1):       # window bays left and right of the way in
        u = sx * w / 3; b.add(F.put(soft_box('base', (w / 3 - .1, .12, .55), (0, .05, .16), M['pdoor'], .012), u, 0), 0)
        for k, z in enumerate((.72, 1.13, 1.54, 1.95)): goods(b, F, u, z, w / 3 - .16, 9, mix)
        b.add(F.put(box('gl', (w / 3 - .1, .012, .05), (0, .03, 1.5), M['pdoor']), u, 0), 1)
        sheet = [(-.14, .1), (.14, .1)]
        for k in range(3): b.add(F.put(soft_box('card', (.3, .015, .22), (-.6 + k * .55 + r.uniform(-.08, .08), -.005, 2.2), M['g%d' % ((k * 2 + 1) % 6)], .003, rot=(0, R(r.uniform(-5, 5)), 0)), u, 0), 2)
    for z in (1.13, 1.54, 1.95): goods(b, F, 0, z, w / 3 - .16, 9, mix)
    b.add(F.put(soft_box('cnt', (w / 3 - .5, .35, .95), (.1, .45, .16), M['old'], .02), 0, 0), 0); b.add(F.put(soft_box('mat', (1.7, .5, .03), (0, -.28, .02), M['cl3'], .006), 0, 0), 1)
    for x in (-1.9, 0, 1.9): b.add(F.put(cyl('lmp', .05, .5, (-.25, .32, H - .28), M['lampm'], 8, rot=(0, R(90), 0)), x, 0), 1)
    o = soft_box('step', (w + .2, .5, .16), (0, -.02, 0), M['stone'], .02, cuts=4); rough(o, .012, b.seed); b.add(F.put(o, 0, 0))
    # baskets and sacks out on the step, under the windows
    for sx in (-1, 1):
        for k in range(3):
            x = sx * (1.55 + k * .68); kind = (k + (sx > 0)) % 3
            if kind == 0: b.add(F.put(lathe('sk', [(.2, 0), (.25, .12), (.24, .36), (.2, .44), (.23, .5), (.19, .46), (.01, .47)], (0, -.3, 0), M['sack'], 12), x, .02), 0)
            else: b.add(F.put(lathe('bk', [(.2, 0), (.27, .28), (.28, .3), (.25, .29), (.01, .25)], (0, -.3, 0), M['straw'], 12), x, .02), 0); b.add(leaves('fr_', M['g%d' % (1 if kind == 1 else 3)], [(tuple(F.at(x, .34, .3)), .09)], .11, k + 3, 26), 1)


def dress_FDS(b, F, cuts, h):
    shopfront(b, F, cuts, h); meter(b, F, 3.9, 1.5, h)
    b.add(F.put(soft_box('cor', (9, .1, .12), (0, 0, h - .14), b.M['trim'], .02, cuts=3), 0, 0), 0)


def dress_FNS(b, F, cuts, h):
    shopfront(b, F, cuts, h, 6.2); beams(b, F, h - .28, row(-4.2, 4.2, .6))
    for s in (-1, 1):
        o = soft_box('fr', (.17, .05, 2.75), (0, -.01, 0), b.M['trim'], .018, cuts=3); rough(o, .018, b.seed); b.add(F.put(o, s * 3.25, 0)); vents(cuts, F, s * 3.9, 2.3, 2, .4, .22)


def dress_FDG(b, F, cuts, h):
    delta_door(b, F, .25, cuts=cuts)
    for u in (-3.2, -1.55, 2.0, 3.5): delta_window(b, F, u, 1.15, .9, 1.25, cuts, grille=True, shut=(8, 9) if u in (-3.2, 3.5) else None)
    meter(b, F, 1.25, 1.5, h); pot(b, -1.0, -.34, 1.0); pot(b, 2.7, -.34, .8); b.add(F.put(soft_box('cor', (9, .1, .12), (0, 0, h - .14), b.M['trim'], .02, cuts=3), 0, 0), 0)


def dress_FDU(b, F, cuts, h):
    v2 = b.c['seed'] > 23
    if v2: balcony(b, F, -2.9, .12, 2.4, .95, cuts); balcony(b, F, 2.9, .12, 2.4, .95, cuts); delta_window(b, F, 0, .95, 1.3, 1.4, cuts, shut=(8, 30))
    else:
        for u, a in ((-3.3, (8, 8)), (0, (20, 8)), (3.3, (8, 60))): delta_window(b, F, u, .95, 1.1, 1.4, cuts, shut=a)
        b.add(F.put(soft_box('ac', (.85, .32, .6), (0, -.22, 0), b.M['plastic'], .02), 1.65, .35)); b.add(F.put(cyl('fan', .22, .02, (-.14, -.385, .3), b.M['iron'], 14, rot=(R(90), 0, 0)), 1.65, .35), 1)
        b.add(F.put(tube('ln', [(-2.2, -.5, .75), (-1.1, -.5, .7)], .006, b.M['iron'], 4), 0, 0), 2); sheet8(b, F, -1.65, .72, .9, .62, 'cl2', .5)
        for u in (-2.2, -1.1): b.add(F.put(box('arm', (.03, .5, .03), (0, -.25, 0), b.M['iron']), u, .72), 2)
    b.add(F.put(soft_box('cor', (9, .1, .12), (0, 0, h - .14), b.M['trim'], .02, cuts=3), 0, 0), 0)


def dress_FNU(b, F, cuts, h):
    for u, k in ((-3.5, 1), (-1.75, 2), (1.75, 2), (3.5, 0)): najd_window(b, F, u, .95, .66, 1.05, cuts=cuts, kind=k)
    vents(cuts, F, 0, 2.35, 14, .58); beams(b, F, h - .3, row(-4.2, 4.2, .6))
    # a hanging lattice bay in the middle
    M = b.M; P = [soft_box('bay', (1.7, .62, .14), (0, -.3, .3), M['old'], .015), soft_box('bay', (1.8, .7, .12), (0, -.3, 2.2), M['old'], .015), soft_box('bay', (1.6, .55, .62), (0, -.28, .42), M['pwood'], .01), box('bay', (1.5, .44, 1.2), (0, -.24, 1.02), M['room'])]
    for x in (-.8, -.27, .27, .8): P.append(soft_box('bp', (.06, .06, 1.2), (x, -.54, 1.03), M['old'], .006))
    for o in P: b.add(F.put(o, 0, 0), 0)
    for x in range(13):
        if x % 4: b.add(F.put(tube('lat', [(-.8 + x * 1.6 / 12, -.53, 1.03 + i * 1.17 / 10) for i in range(11)], [.01 if i % 2 else .022 for i in range(11)], M['pwood'], 4, caps=False), 0, 0), 2)
    for z in range(1, 7): b.add(F.put(tube('lat', [(-.8, -.53, 1.03 + z * .17), (.8, -.53, 1.03 + z * .17)], .011, M['pwood'], 4, caps=False), 0, 0), 2)
    for s in (-1, 1): b.add(F.put(prism('br', [(0, 0), (.5, .4), (0, .4)], .1, (0, 0, 0), M['old'], rot=(0, 0, R(-90)), bevel=.01), s * .6, -.08), 1)


# =============================================================================================================== PLACES: mosques, station, bank, cafe, sheds
def base(c):
    b = B(c['seed']); b.c = c; delta_mats(b, c); M = b.M; M['trim'] = gypsum('trim8', c.get('trim', 'dfd6c2'), c.get('under', 'b9a382')); M['gyp'] = M['trim']
    M['beam'] = stuff('beam', 'bark_brown_02', 0.7, '77583d', bump=.02, rot=(0, R(90), 0)); M['end'] = stuff('end', 'weathered_planks', 0.5, 'a5835a', rot=(R(90), 0, 0)); M['gwood'] = M['pwood']; M['cur'] = M['lace']; M['mud'] = M['wall'] = flat('w1', 'aaaaaa'); M['gold'] = M['brass'] = flat('gold', 'b08d3c', .35, .25); M['green'] = flat('green', '2f5f4c', .5, .25)
    M['dome'] = gypsum('dome8', c.get('dome', 'd9d2bf'), c.get('under', 'b9a382')); M['rug2'] = cloth('rug2', ['6d1f1d', '6d1f1d', 'c7a96b', '23433c', '6d1f1d'], .08); return b


def crescent(b, x, y, z, k=1.0):
    """Plain brass finial: two balls and a crescent opening upwards."""
    M = b.M; b.add(cyl('fin', .03 * k, 1.1 * k, (x, y, z), M['gold'], 6), 1); b.add(lathe('fin', [(.01, -.14 * k), (.13 * k, 0), (.01, .14 * k)], (x, y, z + .25 * k), M['gold'], 10), 1); b.add(lathe('fin', [(.01, -.09 * k), (.085 * k, 0), (.01, .09 * k)], (x, y, z + .55 * k), M['gold'], 10), 1)
    V = []
    for i in range(13):
        a = R(-235 + 290 * i / 12); w = .055 * k * math.sin(math.pi * i / 12) + .004
        for q in (-w, w): V += [(x + (.2 * k + q) * math.cos(a), y - .015, z + 1.28 * k + (.2 * k + q) * math.sin(a)), (x + (.2 * k + q) * math.cos(a), y + .015, z + 1.28 * k + (.2 * k + q) * math.sin(a))]
    F = []
    for i in range(12): o = i * 4; F += [(o, o + 2, o + 6, o + 4), (o + 1, o + 5, o + 7, o + 3), (o, o + 4, o + 5, o + 1), (o + 2, o + 3, o + 7, o + 6)]
    b.add(raw('fin', V, F, M['gold']), 1)


def dome(b, x, y, z, r, ribs=0, drum=1.0, lit=8):
    M = b.M; b.add(lathe('drum', [(r * 1.06, -.05), (r * 1.06, .12), (r, .16), (r, drum - .14), (r * 1.07, drum - .1), (r * 1.07, drum), (r * .9, drum)], (x, y, z), M['dome'], 32))
    for k in range(lit):
        a = 360 / lit * k + 11; F = Face(x, y, 2 * r, 2 * r, 'S', 0); o = prism('dw', [(-.16, 0), (.16, 0), (.16, drum * .36), (.09, drum * .5), (0, drum * .56), (-.09, drum * .5), (-.16, drum * .36)], .06, (0, -r - .005, z + drum * .22), M['room']); o.data.transform(Matrix.Translation((x, y, 0)) @ Matrix.Rotation(R(a), 4, 'Z')); b.add(o, 1)
    pr = [(r * v, r * h) for v, h in ((1.0, 0), (1.015, .18), (.985, .4), (.9, .62), (.75, .82), (.54, .98), (.3, 1.1), (.1, 1.18), (.0, 1.21))]; o = lathe('dome', pr, (x, y, z + drum), M['dome'], 48 if ribs else 32, cap_bottom=False)
    if ribs:
        for v in o.data.vertices:
            a = math.atan2(v.co.y - y, v.co.x - x); d = math.hypot(v.co.x - x, v.co.y - y); k = 1 + .022 * math.cos(a * ribs) * min(1, d / r * 1.4); v.co.x = x + (v.co.x - x) * k; v.co.y = y + (v.co.y - y) * k
    rough(o, .03, b.seed); b.add(o); crescent(b, x, y, z + drum + r * 1.19, max(.7, r * .32))


def mosque_door(b, F, u, w=1.7, h=2.5, cuts=None, z=.3, kind='round'):
    M = b.M; cuts.append(F.arch(u, z, w, h + .7, .42, kind))
    for s in (-1, 1):
        o = soft_box('dl', (w / 2 - .02, .07, h - .05), (s * w / 4, .28, 0), M['pdoor'], .008); b.add(F.put(o, u, z))
        for k in range(4):
            for j in range(2): b.add(F.put(soft_box('dp', (w / 4 - .1, .03, h / 4 - .14), (s * (w / 8 + j * w / 4) + 0, .235, .08 + k * h / 4), M['pdoor'], .014), u, z), 1); b.add(F.put(prism('star', [(.11 * math.cos(R(45 * i + 22 * (i % 2))) * (1 if i % 2 == 0 else .6), .11 * math.sin(R(45 * i + 22 * (i % 2))) * (1 if i % 2 == 0 else .6)) for i in range(8)], .02, (s * (w / 8 + j * w / 4), .215, .08 + k * h / 4 + h / 8 - .07), M['gold']), u, z), 2)
    b.add(F.put(soft_box('dh', (w, .1, .1), (0, .28, h - .02), M['pdoor'], .01), u, z), 1); b.add(F.put(box('dt', (w, .02, .75), (0, .36, h), M['room']), u, z))
    for k in range(5): b.add(F.put(tube('dg', [(-w / 2 + w * (k + 1) / 6, .3, h + .05), (-w / 2 + w * (k + 1) / 6, .3, h + .6 - abs(k - 2) * .13)], .014, M['pdoor'], 4), u, z), 2)
    b.add(F.put(tube('ring', [(.05 * math.cos(a * .7854), 0, .05 * math.sin(a * .7854)) for a in range(9)], .009, M['gold'], 5), u + .12, z + 1.1, -.2), 2)


def mosque_window(b, F, u, v, w=.8, h=1.7, cuts=None, kind='round', frame=True):
    """Arched window with a turned or cut-plaster screen; warm light behind."""
    M = b.M; cuts.append(F.arch(u, v, w, h, .3, kind)); b.add(F.put(box('pane', (w, .01, h), (0, .26, 0), M['glowpane']), u, v))
    n = max(4, round(w / .15)); m = round(h / .15)
    for i in range(1, n): b.add(F.put(box('scr', (.028, .04, h), (-w / 2 + w * i / n, .16, 0), M['trim']), u, v), 1 if i % 2 else 2)
    for j in range(1, m): b.add(F.put(box('scr', (w, .036, .028), (0, .16, h * j / m), M['trim']), u, v), 1 if j % 2 else 2)
    if frame:
        for s in (-1, 1): b.add(F.put(soft_box('fr', (.1, .05, h - w * .5), (s * (w / 2 + .1), 0, 0), M['trim'], .012), u, v), 1)
        b.add(F.put(soft_box('sill', (w + .36, .16, .09), (0, -.02, -.1), M['trim'], .015), u, v), 1)
        if kind == 'round':
            r0 = w / 2 + .05; P = [(r0 * math.cos(math.pi * i / 12), r0 * math.sin(math.pi * i / 12)) for i in range(13)]; r1 = r0 + .1; P += [(r1 * math.cos(math.pi * i / 12), r1 * math.sin(math.pi * i / 12)) for i in range(12, -1, -1)]; b.add(F.put(ringface('fr', P, .05, M['trim'], h - w / 2), u, v), 1)


def ringface(name, P, d, mat, z):
    n = len(P) // 2; V = [(x, -d / 2, q + z) for x, q in P] + [(x, d / 2, q + z) for x, q in P]; m = 2 * n; F = []
    for i in range(n - 1): j = m - 1 - i; F += [(i, i + 1, j - 1, j), (m + i, m + j, m + j - 1, m + i + 1), (i, m + i, m + i + 1, i + 1), (j, j - 1, m + j - 1, m + j)]
    return raw(name, V, F, mat, smooth=False)


def arcade(b, x0, x1, y, d, h, n, kind='round', z=.3, mat='wall', thick=.45, cuts_of=None):
    """Front gallery: a wall on columns with arches right through, roof behind."""
    M = b.M; w = x1 - x0; o = soft_box('gal', (w, thick, h - z), ((x0 + x1) / 2, y, z), M[mat], .03, cuts=4); F = Face((x0 + x1) / 2, y, w, thick, 'S', 0); s = w / n; C = []
    for i in range(n): C.append(F.arch(-w / 2 + s * (i + .5), z - .2, s - .55, (h - z) * .8 + .2, thick + .3, kind, .05))
    boolean(o, C); shade(o, True, 40); rough(o, .05 if kind == 'tri' else .02, b.seed); b.add(o)
    r = soft_box('gr', (w, d, .24), ((x0 + x1) / 2, y + d / 2, h - .3), M[mat], .02, cuts=3); b.add(r)
    for i in range(n + 1): b.add(lathe('col', [(.34, 0), (.34, .1), (.27, .14), (.24, .2), (.22, (h - z) * .42), (.27, (h - z) * .44), (.34, (h - z) * .47)], (x0 + .02 + (w - .04) * i / n if 0 < i < n else x0 + (.28 if i == 0 else w - .28), y, z), M['trim'], 14))
    return F


def place_najd_mosque(c):
    """Najdi village mosque: low hall of plastered mud, a gallery of leaning-slab arches on round columns, roof skylights. No dome."""
    b = base(c); M = b.M; M['glowpane'] = room('gp', 'a87c42'); w, d, h = 15.0, 11.0, 5.0; cuts = []; M['straw'] = M['straw']
    sh = shell('sh', M['wall'], 0, 1.1, w, d - 2.2, h, .03, parapet=.6, topmat=M['roof'], foot=.12); F = {s: Face(0, 1.1, w, d - 2.2, s, .03) for s in 'SENW'}
    mosque_door(b, F['S'], 0, 1.6, 2.35, cuts, .3, 'tri')
    for u in (-5.6, -2.9, 2.9, 5.6): mosque_window(b, F['S'], u, 1.2, .62, 1.5, cuts, 'tri', False)
    for s in 'EW':
        for u in (-2.6, 0, 2.6): mosque_window(b, F[s], u, 1.5, .6, 1.5, cuts, 'tri', False)
        vents(cuts, F[s], 0, 4.05, 9, .8)
    for u in (-5, -2.5, 2.5, 5): mosque_window(b, F['N'], u, 1.5, .6, 1.5, cuts, 'tri', False)
    vents(cuts, F['N'], 0, 4.05, 15, .85); beams(b, F['N'], 4.7, row(-6.9, 6.9, .7)); vents(cuts, F['S'], 0, 4.55, 15, .9, .22)
    o = soft_box('mih', (2.2, 1.0, 3.6), (0, d / 2 - .1, 0), M['wall'], .25, cuts=3); rough(o, .05, b.seed); b.add(o)      # the prayer niche shows outside
    arcade(b, -w / 2 + .1, w / 2 - .1, -d / 2 + .3, 2.0, 3.9, 6, 'tri', .3); A = Face(0, -d / 2 + .3, w, .45, 'S', 0); crown(b, A, 4.02, 14.4, .95); beams(b, A, 3.55, row(-6.9, 6.9, .7))
    for s, L in (('S', 14.0), ('N', 14.0), ('E', 7.6), ('W', 7.6)): crown(b, F[s], h + .58, L, 1.0)
    corners(b, 7.05, 3.95, h + .54, .95, 0, 1.1)
    o = soft_box('ter', (w + .5, 2.6, .3), (0, -d / 2 + .9, 0), M['stone'], .04, cuts=4); rough(o, .02, b.seed); b.add(o); b.add(soft_box('ter', (4, .5, .15), (0, -d / 2 - .6, 0), M['stone'], .03), 0)
    for x in (-4.4, 4.4): b.add(soft_box('mat', (3.6, 1.1, .03), (x, -d / 2 + 1.35, .3), M['rug2'], .006), 1)
    b.add(soft_box('rack', (1.6, .3, .9), (-1.9, -d / 2 + 2.05, .3), M['old'], .012), 1)
    for k in (.25, .55): b.add(soft_box('rk', (1.5, .32, .03), (-1.9, -d / 2 + 2.0, .3 + k), M['old'], .004), 2)
    spout(b, F['E'], 1, 5.1); spout(b, F['W'], -1, 5.1); lantern(b, A, 0, 3.1); sh = boolean(sh, cuts); shade(sh, True, 50); rough(sh, .09, b.seed); b.add(sh)
    zir(b, 6.2, -d / 2 - .75); return b, {M['wall']: mud('wall8', c['mud'], top=5.5, seed=b.seed, crumble=.15, spots=b.spots)}


def place_najd_minaret(c):
    """Square tapering mud tower with an open lantern, 13 m, rows of triangle openings."""
    b = base(c); M = b.M; M['glowpane'] = room('gp', 'a87c42'); s, h = 3.2, 13.0; cuts = []; bt = .036; sh = shell('sh', M['wall'], 0, 0, s, s, h, bt, .22, .35, .3, .5, .14, M['roof']); F = {k: Face(0, 0, s, s, k, bt) for k in 'SENW'}
    for k in 'SENW':
        for v in (3.6, 6.4, 9.2): vents(cuts, F[k], 0, v, 3, .5, .28); vents(cuts, F[k], 0, v + .42, 2, .5, .26)
        crown(b, F[k], h + .33, 1.9, .9)
        for v in (3.1, 5.9, 8.7, 11.6): o = soft_box('bd', (s - 2 * bt * v + .05, .07, .14), (0, 0, 0), M['gyp'], .015, cuts=2); rough(o, .03, b.seed); b.add(F[k].put(o, 0, v), 0)
    najd_door(b, F['S'], 0, .9, 1.9, 'pdoor', cuts)
    for x in (-.62, .62):
        for y in (-.62, .62): o = soft_box('pil', (.34, .34, 1.9), (x, y, h), M['wall'], .05, cuts=2); rough(o, .03, b.seed); b.add(o)
    o = soft_box('cap', (1.9, 1.9, .28), (0, 0, h + 1.85), M['wall'], .08, cuts=2); rough(o, .04, b.seed); b.add(o); o = lathe('con', [(.85, 0), (.8, .35), (.5, .95), (.16, 1.4), (.02, 1.5)], (0, 0, h + 2.1), M['gyp'], 16); rough(o, .04, b.seed); b.add(o); crescent(b, 0, 0, h + 3.5, .8)
    for a in range(4): o = lathe('spk', [(.1, 0), (.15, .1), (.24, .28), (.235, .28), (.0, .12)], (0, 0, 0), M['plastic'], 10, rot=(R(90), 0, 0)); o.data.transform(Matrix.Rotation(R(90 * a), 4, 'Z') @ Matrix.Translation((0, -.75, h + .9))); b.add(o, 1)
    sh = boolean(sh, cuts); shade(sh, True, 50); rough(sh, .1, b.seed); b.add(sh); return b, {M['wall']: mud('wall8', c['mud'], top=14, seed=b.seed, crumble=.15, spots=b.spots)}


def place_delta_mosque(c):
    """Whitewashed village mosque of the Delta: round arches, green wood, ribbed dome."""
    b = base(c); M = b.M; M['glowpane'] = room('gp', 'a87c42'); w, d, h = 11.0, 9.0, 5.0; cuts = []; y0 = .95; D = d - 1.9
    sh = shell('sh', M['wall'], 0, y0, w, D, h, 0.004, .04, .7, .25, .5, .02, M['roof'], .02); F = {s: Face(0, y0, w, D, s, .004) for s in 'SENW'}; mosque_door(b, F['S'], 0, 1.7, 2.3, cuts)
    for u in (-3.9, -2.2, 2.2, 3.9): mosque_window(b, F['S'], u, 1.25, .72, 1.8, cuts)
    for s, us in (('E', (-2.2, 0, 2.2)), ('W', (-2.2, 0, 2.2)), ('N', (-3.8, -2.0, 2.0, 3.8))):
        for u in us: mosque_window(b, F[s], u, 1.5, .9, 2.2, cuts)
    for s in 'SENW':
        L = F[s].len; b.add(F[s].put(soft_box('cor', (L + .12, .14, .16), (0, 0, 0), M['trim'], .03, cuts=3), 0, h - .1)); n = round(L / .62)
        for i in range(n):        # trefoil-like cresting
            b.add(F[s].put(prism('mer', [(-.24, 0), (.24, 0), (.24, .2), (.13, .3), (.17, .42), (0, .66), (-.17, .42), (-.13, .3), (-.24, .2)], .16, (0, .12, 0), M['trim'], bevel=.015), -L / 2 + L * (i + .5) / n, h + .68))
    o = lathe('mih', [(.95, 0), (.95, 3.3), (.6, 3.75), (.05, 3.9)], (0, d / 2 - .1, 0), M['wall'], 20); b.add(o)
    arcade(b, -w / 2, w / 2, -d / 2 + .25, 1.75, 4.1, 5, 'round', .3); dome(b, 0, y0, h + .1, 2.3, 16, .9); b.add(soft_box('ter', (w + .6, 2.6, .3), (0, -d / 2 + .8, 0), M['stone'], .03, cuts=3)); b.add(soft_box('ter', (3.4, .5, .15), (0, -d / 2 - .7, 0), M['stone'], .02))
    for x in (-3.2, 3.2): b.add(soft_box('mat', (3.0, .95, .03), (x, -d / 2 + 1.2, .3), M['rug2'], .006), 1)
    A = Face(0, -d / 2 + .25, w, .45, 'S', 0); lantern(b, A, 0, 3.5); b.add(soft_box('rack', (1.3, .3, .9), (-1.65, -d / 2 + 1.7, .3), M['pdoor'], .012), 1); pot(b, 5.0, -d / 2 - .8, 1.1, False); pot(b, -5.0, -d / 2 - .8, 1.1, False)
    sh = boolean(sh, cuts); shade(sh, True, 40); rough(sh, .02, b.seed); b.add(sh); return b, {M['wall']: plaster('wall8', c['col'], c['dado'], c['line'], 5.5, 1.1, b.seed, .2, b.spots, brick='a58a68')}


def place_delta_minaret(c):
    """Mamluk outline in village plaster: square foot, octagon with a gallery, round top, bulb. 14 m to the gallery and on to 21."""
    b = base(c); M = b.M; M['glowpane'] = room('gp', 'a87c42'); k = c['k']; hs = c['hs']; cuts = []; s = 2.6 * k
    sh = shell('sh', M['wall'], 0, 0, s, s, hs[0], .004, .04, .12, .3, .5, .02, M['roof'], .02); F = {q: Face(0, 0, s, s, q, .004) for q in 'SENW'}
    for q in 'SENW':
        b.add(F[q].put(soft_box('cor', (s + .14, .12, .2), (0, 0, 0), M['trim'], .03, cuts=2), 0, hs[0] - .1)); b.add(F[q].put(soft_box('cor', (s + .05, .07, .12), (0, 0, 0), M['trim'], .02), 0, hs[0] * .45))
        if q != 'S' or hs[0] > 5: mosque_window(b, F[q], 0, hs[0] * .58, .5 * k, hs[0] * .28, cuts)
    delta_like = mosque_door(b, F['S'], 0, .95, 1.75, cuts, .1)
    r = s * .43; z = hs[0]; P = [(r * 1.12, -.02), (r * 1.12, .25), (r, .4), (r, hs[1] - .7), (r * 1.12, hs[1] - .5), (r * 1.3, hs[1] - .22), (r * 1.62, hs[1] - .05), (r * 1.62, hs[1] + .12), (r * .6, hs[1] + .12)]
    o = lathe('oct', P, (0, 0, z), M['wall'], 8, sharp=20); o.data.transform(Matrix.Rotation(R(22.5), 4, 'Z')); ap = r * math.cos(R(22.5)); sh = boolean(sh, cuts); shade(sh, True, 40); rough(sh, .02, b.seed); b.add(sh); oc = []
    for a in range(8):
        T = Matrix.Rotation(R(45 * a), 4, 'Z'); G = Face(0, 0, 2 * ap, 2 * ap, 'S', 0); q = []
        cu = G.arch(0, z + hs[1] * .3, r * .36, hs[1] * .36, .2, 'point'); cu.data.transform(T); oc.append(cu); q.append(G.put(box('pane', (r * .36, .01, hs[1] * .36), (0, .17, 0), M['glowpane']), 0, z + hs[1] * .3))
        q.append(G.put(soft_box('sc', (.03, .03, hs[1] * .36), (0, .1, 0), M['trim'], 0), 0, z + hs[1] * .3))
        for o2 in q: o2.data.transform(T); b.add(o2, 1)
        for lv, (zz, n) in enumerate(((hs[1] - .48, 3), (hs[1] - .26, 4))):        # hanging stalactites under the gallery
            for i in range(n): u = (i - (n - 1) / 2) * r * .8 / n * (1 + lv * .25); o2 = prism('mu', [(-.09 * k, .2), (.09 * k, .2), (.06 * k, .05), (0, -.06), (-.06 * k, .05)], .16, (u, -ap * (1.08 + lv * .2), z + zz), M['trim']); o2.data.transform(T); b.add(o2, 1)
        g = r * 1.52 * math.cos(R(22.5)); L = 2 * r * 1.52 * math.sin(R(22.5)); zg = z + hs[1] + .12
        for o2, l in ((soft_box('bal', (L, .07, .1), (0, -g, zg + .8), M['trim'], .015), 0), (soft_box('bal', (L * .9, .04, .62), (0, -g, zg + .12), M['trim'], .01), 0), (soft_box('bp', (.12, .12, 1.05), (L / 2, -g, zg), M['trim'], .015), 1)): o2.data.transform(T); b.add(o2, l)
    boolean(o, oc); shade(o, True, 20); b.add(o); z2 = z + hs[1] + .12; r2 = r * .68
    b.add(lathe('cy', [(r2 * 1.1, 0), (r2 * 1.1, .15), (r2, .22), (r2, hs[2] - .3), (r2 * 1.25, hs[2] - .1), (r2 * 1.25, hs[2])], (0, 0, z2), M['wall'], 20))
    for a in range(4): o2 = prism('pane', [(-.24, 0), (.24, 0), (.24, 1.2), (0, 1.65), (-.24, 1.2)], .05, (0, -r2 * 1.0, z2 + .5), M['room']); o2.data.transform(Matrix.Rotation(R(90 * a), 4, 'Z')); b.add(o2, 1); o3 = lathe('spk', [(.1, 0), (.15, .1), (.24, .28), (.235, .28), (.0, .12)], (0, 0, 0), M['plastic'], 10, rot=(R(90), 0, 0)); o3.data.transform(Matrix.Rotation(R(90 * a + 45), 4, 'Z') @ Matrix.Translation((0, -r2 * 1.15, z2 + hs[2] + .2))); b.add(o3, 1)
    z3 = z2 + hs[2]; b.add(lathe('blb', [(r2 * .95, 0), (r2 * .7, .25), (r2 * .62, .5), (r2 * .95, 1.0), (r2 * 1.05, 1.5), (r2 * .88, 2.1), (r2 * .45, 2.7), (r2 * .14, 3.05), (.02, 3.2)], (0, 0, z3), M['dome'], 24)); crescent(b, 0, 0, z3 + 3.15, .9 * k)
    return b, {M['wall']: ablaq('wall8', *c['stone'], seed=b.seed) if c.get('stone') else plaster('wall8', c['col'], c['dado'], c['line'], 15, 1.1, b.seed, .2, b.spots, brick='a58a68')}


def place_town_mosque(c):
    """Town mosque hall, 24 x 9 m: dressed stone in two colours, tall arched windows in recessed panels, big dome on a lit drum."""
    b = base(c); M = b.M; M['glowpane'] = room('gp', 'a87c42'); w, d, h = 24.0, 9.0, 7.5; cuts = []; sh = shell('sh', M['wall'], 0, 0, w, d, h, .002, .03, .8, .3, .6, .01, M['roof'], .02); F = {s: Face(0, 0, w, d, s, .002) for s in 'SENW'}
    o = soft_box('por', (4.6, .7, h + 1.5), (0, -d / 2 - .1, 0), M['wall'], .03, cuts=5); P = Face(0, -d / 2 - .1, 4.6, .7, 'S', 0); pc = []; pc.append(P.arch(0, .15, 2.9, 6.4, .45, 'point', .04)); boolean(o, pc); shade(o, True, 30); b.add(o); Q = Face(0, -d / 2 - .36, w, .0, 'S', 0); Q.half = 0.0
    M['pdoor']['uv_scale'] = 1.6; q = []; mosque_door(b, Q, 0, 2.0, 3.1, q, .15); [bpy.data.objects.remove(x, do_unlink=True) for x in q]; mosque_window(b, Q, 0, 4.5, 1.3, 1.5, q, 'round', False); [bpy.data.objects.remove(x, do_unlink=True) for x in q[1:]]
    for s, us in (('S', (-10, -7, -4, 4, 7, 10)), ('N', (-10, -7, -4, 4, 7, 10)), ('E', (-2.4, 2.4)), ('W', (-2.4, 2.4))):
        for u in us:
            mosque_window(b, F[s], u, 1.9, 1.15, 3.3, cuts, 'round'); mosque_window(b, F[s], u, 5.75, .7, .9, cuts, 'round', False)
            for e in (-1, 1): b.add(F[s].put(soft_box('pan', (.16, .12, 5.6), (e * 1.18, -.01, 1.35), M['trim'], .02), u, 0), 0)
            b.add(F[s].put(soft_box('pan', (2.5, .12, .16), (0, -.01, 6.9), M['trim'], .02), u, 0), 0)
        L = F[s].len; b.add(F[s].put(soft_box('cor', (L + .2, .2, .22), (0, 0, 0), M['trim'], .03, cuts=4), 0, h - .05)); b.add(F[s].put(soft_box('pl', (L + .1, .1, .7), (0, 0, 0), M['stone'], .03, cuts=4), 0, 0)); n = round(L / .85)
        for i in range(n): b.add(F[s].put(prism('mer', [(-.32, 0), (.32, 0), (.32, .16), (.2, .16), (.2, .36), (.1, .36), (.1, .56), (0, .78), (-.1, .56), (-.1, .36), (-.2, .36), (-.2, .16), (-.32, .16)], .2, (0, .14, 0), M['trim'], bevel=0), -L / 2 + L * (i + .5) / n, h + .78))
    o = lathe('mih', [(1.25, 0), (1.25, 4.6), (.8, 5.3), (.05, 5.6)], (0, d / 2 - .05, 0), M['wall'], 24); b.add(o); dome(b, 0, 0, h + .1, 3.5, 24, 1.5, 12); dome(b, -8.4, 0, h + .1, 1.7, 16, 1.5, 6); dome(b, 8.4, 0, h + .1, 1.7, 16, 1.5, 6)
    b.add(soft_box('ter', (6.4, 1.5, .15), (0, -d / 2 - .9, 0), M['stone'], .02)); 
    for s in (-1, 1): lantern(b, P, s * 1.85, 3.2)
    sh = boolean(sh, cuts); shade(sh, True, 30); b.add(sh); return b, {M['wall']: ablaq('wall8', *c['stone'], seed=b.seed)}


def place_station(c):
    """Country railway house of the 1900s, 12.4 x 6 m: brick quoins, ochre plaster, deep tiled roof on brackets, clock in the gable. Platform side = back."""
    b = base(c); M = b.M; w, d, h = 12.4, 6.0, 5.0; cuts = []; M['tile'] = stuff('tile', 'large_red_bricks', 1.1, '8a4a35', .85, .03, .7, dirt=.6, rot=(R(90), 0, 0)); M['quo'] = brick('quo', '8f5238', 1.5, 3.0); M['white'] = flat('white', 'e9e4d6', .5, .08); M['black'] = flat('black', '17171a', .5, .1)
    sh = shell('sh', M['wall'], 0, 0, w, d, h - .02, .002, .03, .05, .2, .5, .01, M['roof'], .02); F = {s: Face(0, 0, w, d, s, .002) for s in 'SENW'}
    for s in 'SN': delta_door(b, F[s], 0, 1.4, 2.3, cuts, False); [delta_window(b, F[s], u, 1.15, 1.0, 1.75, cuts, shut=(10, 9), grille=(s == 'S' and abs(u) > 3)) for u in (-4.5, -2.5, 2.5, 4.5)]
    for s in 'EW': delta_window(b, F[s], 0, 1.3, 1.0, 1.6, cuts, shut=(8, 30))
    for s in 'SENW':
        L = F[s].len
        for e in (-1, 1):
            for k in range(12): b.add(F[s].put(soft_box('qu', (.5 if k % 2 else .32, .06, .36), (0, 0, 0), M['quo'], .012), e * (L / 2 - (.25 if k % 2 else .16) + .02), .32 + k * .385), 0 if k % 2 else 1)
        b.add(F[s].put(soft_box('pl', (L + .1, .08, .7), (0, 0, 0), M['quo'], .02, cuts=3), 0, -.3 + .0)); b.add(F[s].put(soft_box('bd', (L + .06, .06, .2), (0, 0, 0), M['quo'], .015, cuts=3), 0, 3.6))
    hp = 1.9; X, Y = w / 2 + .75, d / 2 + .75; V = [(-X, -Y, h), (X, -Y, h), (X, Y, h), (-X, Y, h), (-X + 2.4, 0, h + hp), (X - 2.4, 0, h + hp)]; rf = fix(raw('roof', V + [(x, y, z - .14) for x, y, z in V[:4]], [(0, 1, 5, 4), (2, 3, 4, 5), (1, 2, 5), (3, 0, 4), (0, 6, 7, 1), (1, 7, 8, 2), (2, 8, 9, 3), (3, 9, 6, 0), (9, 8, 7, 6)], M['tile'], smooth=False)); b.add(rf)
    for s in (-1, 1):                                    # clock gables to the square and to the platform
        b.add(prism('gab', [(-1.5, 0), (1.5, 0), (1.5, 1.35), (.0, 2.5), (-1.5, 1.35)], .5, (0, s * (d / 2 + .0), h - .3), M['wall'])); b.add(prism('gc', [(-1.68, 1.25), (-1.5, 1.2), (0, 2.38), (1.5, 1.2), (1.68, 1.25), (0, 2.66)], .66, (0, s * (d / 2), h - .3), M['trim'])); G = Face(0, 0, w, d + .5, 'S' if s < 0 else 'N', 0)
        b.add(G.put(cyl('clk', .58, .09, (0, 0, 0), M['quo'], 24, rot=(R(90), 0, 0)), 0, h + .85)); b.add(G.put(cyl('clk', .47, .03, (0, -.09, 0), M['white'], 24, rot=(R(90), 0, 0)), 0, h + .85))
        for k in range(12): o = box('tk', (.022, .01, .08 if k % 3 else .12), (0, -.125, .3), M['black']); o.data.transform(Matrix.Rotation(R(30 * k), 4, 'Y')); b.add(G.put(o, 0, h + .85), 1)
        for a, L in ((48, .24), (-62, .36)): o = box('hd', (.035, .01, L), (0, -.13, 0), M['black']); o.data.transform(Matrix.Rotation(R(a), 4, 'Y')); b.add(G.put(o, 0, h + .85), 0)
        r2 = raw('gr', [(-1.7, s * (d / 2 + .3), h + 1.0), (0, s * (d / 2 + .3), h + 2.28), (1.7, s * (d / 2 + .3), h + 1.0), (-1.7, 0, h + 1.0), (0, 0, h + 2.28), (1.7, 0, h + 1.0)], [(0, 1, 4, 3), (1, 2, 5, 4)], M['tile'], smooth=False); b.add(two('gr', [v.co.copy() for v in r2.data.vertices], [tuple(p.vertices) for p in r2.data.polygons], M['tile'], gap=.05, smooth=False)); bpy.data.objects.remove(r2, do_unlink=True)
    for s, L in (('S', w), ('N', w), ('E', d), ('W', d)):
        for u in row(-L / 2 + .4, L / 2 - .4, 1.45): b.add(F[s].put(prism('brk', [(0, 0), (.6, .62), (0, .62)], .09, (0, 0, 0), M['pdoor'], rot=(0, 0, R(-90))), u, h - .78), 1)
    for x in (-4.2, 4.2): b.add(soft_box('chm', (.7, .6, 1.5), (x, .6, h + 1.0), M['quo'], .02)); b.add(soft_box('chm', (.86, .76, .16), (x, .6, h + 2.45), M['conc'], .02)); b.add(cyl('pt', .12, .4, (x, .6, h + 2.6), M['clay'], 9), 1)
    for s in 'SN': b.add(F[s].put(soft_box('bn', (1.8, .45, .07), (0, -.3, .45), M['old'], .01), -3.5, 0), 1); b.add(F[s].put(soft_box('bn', (1.8, .06, .4), (0, -.08, .55), M['old'], .01), -3.5, 0), 1); [b.add(F[s].put(soft_box('bn', (.07, .4, .45), (e * .75, -.3, 0), M['iron'], .005), -3.5, 0), 1) for e in (-1, 1)]; b.add(F[s].put(soft_box('brd', (1.2, .05, .8), (0, 0, 1.4), M['old'], .01), 1.3, 0), 1)
    pot(b, 5.6, -d / 2 - .4, 1.2); pot(b, -5.6, -d / 2 - .4, 1.2); b.add(F['S'].put(cyl('bell', .14, .2, (0, -.35, 0), M['gold'], 12, r_top=.07), 1.1, 3.1), 1); b.add(F['S'].put(tube('bell', [(0, .03, .25), (0, -.35, .25), (0, -.35, .2)], .02, M['iron'], 5), 1.1, 3.1), 1)
    sh = boolean(sh, cuts); shade(sh, True, 40); rough(sh, .015, b.seed); b.add(sh); return b, {M['wall']: plaster('wall8', c['col'], c['dado'], c['line'], 5, .95, b.seed, .45, b.spots)}


def dress_FBG(b, F, cuts, h):
    """Bank ground floor: four half columns, bronze door, barred windows, cash machine."""
    M = b.M; M['bronze'] = flat('bronze', '5b4630', .35, .3); M['pdoor'] = M['bronze']; M['gp'] = room('gp', '8a7f68'); cuts.append(F.pocket(0, .1, 2.2, 2.6, .5, .012))
    for s in (-1, 1): b.add(F.put(soft_box('dl', (1.06, .07, 2.5), (s * .54, .3, 0), M['bronze'], .01), 0, .1)); [b.add(F.put(soft_box('dp', (.8, .03, .66), (s * .54, .25, .12 + k * .8), M['bronze'], .02), 0, .1), 1) for k in range(3)]; b.add(F.put(tube('hdl', [(s * .09, .2, .8), (s * .09, .15, .85), (s * .09, .15, 1.5), (s * .09, .2, 1.55)], .022, M['gold'] if 'gold' in M else M['iron'], 6), 0, .1), 1)
    for u in (-3.1, 3.1) if False else (-3.0,): cuts.append(F.pocket(u, .95, 1.5, 1.7, .3, .012)); b.add(F.put(box('pane', (1.5, .01, 1.7), (0, .24, 0), M['gp']), u, .95)); [b.add(F.put(cyl('g', .014, 1.7, (-.75 + 1.5 * k / 9, .1, 0), M['iron'], 5), u, .95), 1 if k % 2 else 2) for k in range(1, 9)]; [b.add(F.put(soft_box('fr', (.16, .1, 1.95), (e * .84, 0, -.1), M['trim'], .015), u, .95), 1) for e in (-1, 1)]; b.add(F.put(soft_box('fr', (1.9, .16, .16), (0, 0, 1.78), M['trim'], .02), u, .95), 1); b.add(F.put(soft_box('fr', (1.9, .2, .1), (0, 0, -.16), M['trim'], .02), u, .95), 1)
    cuts.append(F.pocket(3.0, .9, 1.0, 1.35, .35, .01)); b.add(F.put(soft_box('atm', (.96, .1, 1.3), (0, .24, .02), M['plastic'], .01), 3.0, .9)); b.add(F.put(box('scr', (.42, .02, .3), (0, .18, .82), M['gp']), 3.0, .9), 1); b.add(F.put(soft_box('key', (.44, .14, .08), (0, .15, .62), M['iron'], .01), 3.0, .9), 1); b.add(F.put(soft_box('slot', (.3, .03, .05), (0, .18, .42), M['iron'], .005), 3.0, .9), 2); b.add(F.put(soft_box('hood', (1.3, .45, .08), (0, -.1, 1.45), M['bronze'], .01), 3.0, .9), 0)
    for u in (-4.15, -1.65, 1.65, 4.15): b.add(F.put(soft_box('ped', (.66, .3, .55), (0, -.02, 0), M['stone'], .02), u, 0)); b.add(F.put(lathe('hc', [(.3, 0), (.3, .07), (.25, .12), (.235, .2), (.21, h - 1.15), (.25, h - 1.1), (.3, h - .98)], (0, -.02, .55), M['trim'], 16), u, 0)); b.add(F.put(soft_box('cp', (.7, .34, .16), (0, -.02, h - .44), M['trim'], .02), u, 0))
    b.add(F.put(soft_box('ent', (9, .34, .28), (0, 0, h - .28), M['trim'], .03, cuts=3), 0, 0)); b.add(F.put(soft_box('st', (2.9, .55, .1), (0, -.2, 0), M['stone'], .02), 0, 0))


def dress_FBU(b, F, cuts, h):
    M = b.M; M['gp'] = room('gp', '8a7f68')
    for u in (-2.9, 0, 2.9):
        cuts.append(F.pocket(u, .7, 1.2, 1.75, .28, .012)); b.add(F.put(box('pane', (1.2, .01, 1.75), (0, .22, 0), M['gp']), u, .7)); k = two('cur', *curtain(.5, 1.65, b.r), M['lace'], (-.32, .19, .04)); b.add(F.put(k, u, .7), 1)
        for x in (-.57, 0, .57): b.add(F.put(box('fr', (.06, .05, 1.75), (x, .13, 0), M['pwood']), u, .7), 1)
        for z in (0, 1.2, 1.69): b.add(F.put(box('fr', (1.2, .05, .06), (0, .13, z), M['pwood']), u, .7), 1)
        for e in (-1, 1): b.add(F.put(soft_box('fr', (.18, .1, 1.95), (e * .7, 0, -.1), M['trim'], .015), u, .7), 0)
        b.add(F.put(soft_box('fr', (1.8, .22, .14), (0, 0, -.16), M['trim'], .02), u, .7), 0); b.add(F.put(prism('ped', [(-.95, 0), (.95, 0), (.95, .1), (0, .45), (-.95, .1)], .24, (0, 0, 1.85), M['trim'], bevel=.01), u, .7), 0)
    for u in (-4.15, -1.45, 1.45, 4.15): b.add(F.put(soft_box('pil', (.44, .16, h - .2), (0, 0, 0), M['trim'], .02), u, 0), 0)
    b.add(F.put(soft_box('ent', (9, .3, .24), (0, 0, h - .24), M['trim'], .03, cuts=3), 0, 0), 0)


def dress_FCG(b, F, cuts, h):
    """Old coffee house: three wide arches with folding wooden doors, patterned tiles below, mirrors and brass inside."""
    M = b.M; M['tl'] = cloth('tl', ['2f6f78', 'dcd5c0', '2f6f78', 'dcd5c0', 'a8553c', 'dcd5c0'], .048, 2); M['back'] = flat('inn', '7d6244', .9, .3, scale=1.2); M['lampm'] = flat('lampm', 'f6dca0', .3, .05); M['mir'] = room('mir', 'c9c0a8')
    for u in (-3.0, 0, 3.0):
        cuts.append(F.arch(u, .1, 2.3, 2.75, .84, 'round')); b.add(raw('in', [(u - 1.25, .82, .1), (u + 1.25, .82, .1), (u + 1.25, .82, 2.95), (u - 1.25, .82, 2.95)], [(0, 1, 2, 3)], M['back'], smooth=False))
        for s in (-1, 1):
            for k, a in ((0, 78), (1, 60)): o = soft_box('fd', (.5, .045, 1.9), (-s * .25, 0, 0), M['pdoor'], .006); o.data.transform(Matrix.Translation((s * (1.12 - k * .1), .1 + k * .42, 0)) @ Matrix.Rotation(R(s * a), 4, 'Z')); b.add(F.put(o, u, .12), 0 if k == 0 else 1)
        b.add(F.put(soft_box('mir', (1.3, .05, .95), (0, .78, 1.25), M['old'], .015), u, .1), 1); b.add(F.put(box('mir', (1.14, .02, .8), (0, .74, 1.32), M['mir']), u, .1), 1); b.add(F.put(soft_box('bn', (1.9, .36, .46), (0, .6, 0), M['old'], .015), u, .1), 0); b.add(F.put(soft_box('cu', (1.85, .34, .07), (0, .6, .46), M['cl0'], .02), u, .1), 1)
        b.add(F.put(tube('lc', [(0, .45, 2.7), (0, .45, 2.25)], .008, M['iron'], 4), u, 0), 2); b.add(F.put(lathe('lm', [(.02, .2), (.12, .12), (.15, 0), (.1, -.1), (.02, -.14)], (0, .45, 2.12), M['lampm'], 10), u, 0), 1)
    for u in (-4.32, -1.5, 1.5, 4.32): b.add(F.put(soft_box('tl', (.36 if abs(u) > 4 else .66, .04, 1.15), (0, 0, .1), M['tl'], .006), u, 0), 0)
    b.add(F.put(soft_box('cor', (9, .12, .14), (0, 0, h - .16), M['trim'], .02, cuts=3), 0, 0), 0)
    for u in (-1.5, 1.5): lantern(b, F, u, 2.55)


def bay(c):
    """One 5 x 5 m bay of a shed wall, standing 5 cm proud: sheets with a girt, or industrial brick with a tall arched window."""
    b = base(c); M = b.M; W = 5.0; h = 5.0; M['steel'] = iron('steel', '4a5250', '7c4526'); cuts = []; F = Face(0, 0, W, 0, 'S', 0.0); o = soft_box('sh', (W, .3, h), (0, .15, 0), M['wall'], 0, cuts=6)
    if c['metal']:
        b.add(soft_box('pl', (W, .36, .85), (0, .14, 0), M['conc'], .02, cuts=3)); cuts.append(F.pocket(0, 2.9, 2.2, 1.0, .2, .004)); b.add(F.put(box('pane', (2.2, .01, 1.0), (0, .14, 0), M['room']), 0, 2.9))
        for k in range(5): b.add(F.put(box('fr', (.05, .05, 1.0), (-1.08 + k * .54, .08, 0), M['steel']), 0, 2.9), 1)
        for z in (-.02, .48, .96): b.add(F.put(box('fr', (2.24, .05, .05), (0, .08, z), M['steel']), 0, 2.9), 1)
        b.add(F.put(soft_box('sill', (2.5, .14, .05), (0, -.03, -.06), M['tin'], .004), 0, 2.9), 1)
        for s in (-1, 1): b.add(soft_box('post', (.2, .12, h), (s * W / 2, -.02, 0), M['steel'], .008)); b.add(soft_box('bp', (.34, .2, .1), (s * W / 2, -.04, .85), M['steel'], .005), 1)
        for z in (2.1, 4.3): b.add(soft_box('grt', (W, .05, .1), (0, -.01, z), M['steel'], .004), 1)
        for k in range(18): b.add(cyl('scw', .016, .02, (-2.35 + k * .277, -.02, 1.0), M['steel'], 5, rot=(R(90), 0, 0)), 2)
        main = sheet_metal('wall8', c['col'], c.get('rust', .5), seed=b.seed)
    else:
        cuts.append(F.arch(0, 1.5, 1.7, 2.6, .22, 'round', .01)); b.add(F.put(box('pane', (1.7, .01, 2.6), (0, .17, 0), M['room']), 0, 1.5))
        for k in range(5): b.add(F.put(box('fr', (.04, .05, 2.6), (-.85 + k * .425, .1, 0), M['steel']), 0, 1.5), 1)
        for z in range(6): b.add(F.put(box('fr', (1.7, .05, .04), (0, .1, z * .45), M['steel']), 0, 1.5), 1)
        b.add(F.put(soft_box('sill', (2.0, .2, .12), (0, -.03, -.13), M['conc'], .015), 0, 1.5), 1); r0, r1 = .87, 1.14; P = [(r0 * math.cos(math.pi * i / 12), r0 * math.sin(math.pi * i / 12)) for i in range(13)] + [(r1 * math.cos(math.pi * i / 12), r1 * math.sin(math.pi * i / 12)) for i in range(12, -1, -1)]; b.add(F.put(ringface('ar', P, .07, M['conc'], 1.75), 0, 1.5), 1)
        for s in (-1, 1): b.add(soft_box('pier', (.55, .16, h - .5), (s * (W / 2 - .27), -.02, 0), M['wall'], .012, cuts=3))
        b.add(soft_box('cor', (W, .2, .16), (0, -.02, h - .5), M['wall'], .012, cuts=3)); b.add(soft_box('cor', (W, .3, .14), (0, -.03, h - .3), M['wall'], .012, cuts=3)); [b.add(soft_box('dn', (.14, .2, .14), (-2.3 + k * .33, -.02, h - .62), M['wall'], 0), 1) for k in range(15)]; b.add(soft_box('pl', (W, .2, .6), (0, 0, 0), M['conc'], .02, cuts=3))
        main = brick('wall8', c['col'], 1.5, b.seed, .02)
    boolean(o, cuts); shade(o, True, 40); b.add(o); return b, {M['wall']: main}


# ---------------------------------------------------------------------------------------------------------------- scene
def studio(img, cam, look, sun=(52, 138), ground='c9a77a', res=(960, 540), spp=40, lens=24):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = spp; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
    for o in [o for o in sc.objects if o.type in ('CAMERA', 'LIGHT') or o.name.startswith('__')]: bpy.data.objects.remove(o, do_unlink=True)
    g = box('__g', (90, 90, .2), (0, 0, -.19), stuff('__gm', 'coral_mud_01', 2.5, ground, .95, .02, .5, dirt=.2), 0)
    w = sc.world or bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes.clear(); o = nt.nodes.new('ShaderNodeOutputWorld'); bg = nt.nodes.new('ShaderNodeBackground'); sk = nt.nodes.new('ShaderNodeTexSky')
    try: sk.sky_type = 'MULTIPLE_SCATTERING'
    except Exception: pass
    sk.sun_disc = False; sk.sun_elevation = R(sun[0]); sk.sun_rotation = R(sun[1]); bg.inputs[1].default_value = .11 if sun[0] > 20 else .3; nt.links.new(sk.outputs[0], bg.inputs[0]); nt.links.new(bg.outputs[0], o.inputs[0])
    l = bpy.data.lights.new('sun', 'SUN'); l.energy = 4.2 if sun[0] > 20 else 3.0; l.angle = .01; l.color = (1, .93, .82) if sun[0] > 20 else (1, .62, .35); lo = bpy.data.objects.new('sun', l); sc.collection.objects.link(lo); lo.rotation_euler = (R(90 - sun[0]), 0, R(sun[1] - 180 + 90 + 90))
    cd = bpy.data.cameras.new('c'); cd.lens = lens; co = bpy.data.objects.new('c', cd); sc.collection.objects.link(co); co.location = cam; co.rotation_euler = (Vector(look) - Vector(cam)).to_track_quat('-Z', 'Y').to_euler(); sc.camera = co
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = img; sc.render.image_settings.file_format = 'JPEG'
    for o in sc.objects: o.hide_render = o.location.z < -40 or (sys.argv[-1] == 'draft' and '_LOD' in o.name)
    bpy.ops.render.render(write_still=True)


G = dict(shut='2f5f4c', door='2f5f4c')
SPEC = {
    'QN1': dict(kind='qn', seed=51.0, mud='b98d61', trim='e6dcc6', shut='5f4531', door='5f4531'),
    'MN1': dict(kind='mn', seed=52.0, mud='b98d61', trim='e6dcc6', shut='5f4531', door='5f4531'),
    'QD1': dict(kind='qd', seed=53.0, col='dfdccd', dado='8fa898', line='5f7d6a', **G),
    'MD1': dict(kind='md', seed=54.0, k=1.0, hs=(5.2, 6.4, 2.6), col='dfdccd', dado='8fa898', line='5f7d6a', **G),
    'QT1': dict(kind='qt', seed=55.0, stone=('d6cab0', 'bf9f7e'), **{**G, 'door': '5b3a27'}),
    'MT1': dict(kind='md', seed=56.0, k=1.23, hs=(7.3, 12.6, 3.0), stone=('d6cab0', 'bf9f7e'), **{**G, 'door': '5b3a27'}),
    'ST1': dict(kind='st', seed=57.0, col='cfae72', dado='7d4a38', line='e3d8c2', shut='3f6b5a', door='3f6b5a'),
    'FBG': dict(kind='front', h=3.05, seed=58.0, col='cdbf9f', dado='a3977f', line='cdbf9f', shut='4a3a2a', door='4a3a2a', foot=True, dress=dress_FBG, worn=-.6, trim='d8ccb0'),
    'FBU': dict(kind='front', h=3.05, seed=59.0, col='cdbf9f', dado='cdbf9f', line='cdbf9f', shut='4a3a2a', door='4a3a2a', dress=dress_FBU, worn=-.6),
    'FCG': dict(kind='front', h=3.05, seed=60.0, col='b9a070', dado='6f4f37', line='e3d8c2', shut='4a5f3a', door='5b3a27', foot=True, dress=dress_FCG, worn=.3),
    'BS1': dict(kind='bay', metal=True, seed=61.0, col='a3a8a5', shut='4a5250', door='4a5250'),
    'BB1': dict(kind='bay', metal=False, seed=62.0, col='714637', shut='4a5250', door='4a5250'),
    'NM1': dict(kind='najd', mud='bd8e61', mass=[(0, 0, 9.8, 8.4, 3.95, .55), (-3.05, 2.35, 3.7, 3.3, 6.5, .5)], seed=1.0, dress=dress_NM1, doors=[(1, patterns.RED)]),
    'DT1': dict(kind='delta', size=(8.4, 7.8, 2), seed=2.0, col='c9a869', dado='5b8f8c', line='8a4a33', shut='2f6f7c', door='2f6f7c', dress=dress_DT1),
    'FDS': dict(kind='front', h=3.05, seed=21.0, col='c9b48a', dado='7a5a45', line='e3d8c2', shut='3d6a5c', door='3d6a5c', foot=True, dress=dress_FDS),
    'FDG': dict(kind='front', h=3.05, seed=22.0, col='c9b48a', dado='6c7f86', line='e3d8c2', shut='4b6f86', door='5b3a27', foot=True, dress=dress_FDG),
    'FDU': dict(kind='front', h=3.05, seed=23.0, col='c9b48a', dado='c9b48a', line='c9b48a', shut='3d6a5c', door='3d6a5c', dress=dress_FDU, worn=.55),
    'FDV': dict(kind='front', h=3.05, seed=24.0, col='c9b48a', dado='c9b48a', line='c9b48a', shut='6b4a30', door='6b4a30', dress=dress_FDU, worn=.55),
    'FNS': dict(kind='front', najd=True, h=3.3, seed=25.0, mud='b98a5e', shut='2f6f68', door='5f4531', foot=True, dress=dress_FNS, goods=['jar', 'roll', 'box', 'sack']),
    'FNU': dict(kind='front', najd=True, h=3.3, seed=26.0, mud='b98a5e', shut='5f4531', door='5f4531', dress=dress_FNU),
    'WN1': dict(kind='wallpiece', najd=True, seed=41.0),
    'WD1': dict(kind='wallpiece', najd=False, seed=42.5),
    'NR1': dict(kind='ruin', size=(9.0, 7.6), seed=31.0),
    'NS1': dict(kind='najd', mud='b88b60', mass=[(0, 0, 6.2, 5.2, 3.3, .55)], seed=3.0, dress=dress_NS1, doors=[(5, patterns.BLU)], dseed=3),
    'NM2': dict(kind='najd', mud='b07a50', light='c69a6c', dark='744b33', trim='dccfb4', mass=[(0, 0, 9.6, 8.2, 3.35, .6), (2.95, -2.25, 3.7, 3.7, 6.3, .48)], seed=4.0, dress=dress_NM2, doors=[(7, patterns.BLU)], leaves=2, dseed=6, crumble=.8, curtain=['27423f', 'c9b78a', '27423f', '8c2f26']),
    'NL1': dict(kind='najd', mud='c29a6c', light='d6b488', mass=[(0, 0, 9.6, 8.2, 6.95, .6)], seed=5.0, dress=dress_NL1, doors=[(9, patterns.GRN)], dseed=9, crumble=.35, sacc=patterns.GRN, leaves=2),
    'NL2': dict(kind='najd', mud='b3875c', dark='6f4f37', mass=[(-2.0, 0, 5.8, 8.2, 6.7, .58), (2.55, .25, 4.5, 7.7, 3.25, .6)], seed=6.0, dress=dress_NL2, doors=[(11, patterns.RED)], dseed=12, crumble=1.0),
    'DM1': dict(kind='najd', mud='937353', dark='5f4733', light='ad8d68', mass=[(0, 0, 7.0, 6.6, 3.05, .16)], seed=7.0, dress=dress_DM1, doors=[(1, patterns.BLU)], crumble=.9, amp=.09),
    'DT2': dict(kind='delta', size=(8.6, 7.8, 2), seed=8.0, col='c9c0aa', dado='8f8a7c', line='8f8a7c', shut='3f6b45', door='5b3a27', bare='SENW', dress=dress_DT2, mortar=-.03, roof='loft tank dish hay', tank='d8d4c6'),
    'DT3': dict(kind='delta', size=(8.4, 7.6, 2), seed=9.0, col='c98b78', dado='8a4f46', line='e3d8c2', shut='e0dccb', door='6a8f6a', dress=dress_DT3, bare='N', rebar=False, worn=.35, roof='tank line dish'),
    'DS1': dict(kind='delta', size=(8.0, 7.6, 1), seed=10.0, col='d8d6c6', dado='4f86a8', line='2f5f86', shut='2f6a96', door='2f6a96', dress=dress_DS, bare='N', vine=True, worn=.6, roof='loft line hay', rebar=False),
    'DS2': dict(kind='delta', size=(8.0, 7.6, 1), seed=3.5, col='93b59a', dado='5d7f68', line='c9a05a', shut='7a4b2c', door='7a4b2c', dress=dress_DS, bare='ENW', worn=.75, roof='tank hay dish line', sh=(60, 8)),
}


KINDS = {'najd': najd, 'delta': delta, 'front': front, 'ruin': ruin, 'qn': place_najd_mosque, 'mn': place_najd_minaret, 'qd': place_delta_mosque, 'md': place_delta_minaret, 'qt': place_town_mosque, 'st': place_station, 'bay': bay, 'wallpiece': wallpiece}
LOW = [None, None]


def make(name):
    reset(); c = dict(SPEC[name]); c['name'] = name; b, main = KINDS[c['kind']](c)
    if c['kind'] == 'najd': main = {b.M['mud']: main}
    LOW[:] = [None, None]
    if getattr(b, 'low', None):
        for i, (ps, goal) in enumerate(((b.mid, 8300), (b.low, 1400))):
            lo = ps[0]; rest = join(ps[1:], 'rest'); m = rest.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, max(400, goal - tris(lo)) / tris(rest)); sel([rest]); bpy.ops.object.modifier_apply(modifier='d')
            print('far shell', tris(lo), 'parts', tris(rest)); LOW[i] = join([lo, rest], name + '_LOD%d' % (i + 1)); LOW[i].hide_render = True
    n = {}
    for o in b.P:
        n[o.name.split('.')[0]] = n.get(o.name.split('.')[0], 0) + tris(o)
        for i, m in enumerate(o.data.materials):
            if m in main: o.data.materials[i] = main[m]
    for k, v in (('conc', .7), ('straw', .5), ('old', .7), ('beam', .7), ('end', .7), ('leaf', .6), ('tank', .5), ('tin', .7), ('side8', .9)):
        for m in list(b.M.values()) + list(main.values()):
            if m.name.split('.')[0] == k: m['uv_scale'] = v
    ob = join(b.P, name); bad = [i for i, m in enumerate(ob.data.materials) if m is None]
    if bad:
        print('faces without a material', sum(p.material_index in bad for p in ob.data.polygons))
        for i in bad: ob.data.materials[i] = ob.data.materials[0]
    ar = {}
    for o in ob.data.polygons: k = ob.data.materials[o.material_index].name; ar[k] = ar.get(k, 0) + o.area
    print({k: round(v) for k, v in sorted(ar.items(), key=lambda t: -t[1])[:12]}); print(name, 'tris', tris(ob), sorted(n.items(), key=lambda t: -t[1])[:14], flush=True); return ob


GROUP = 'House'; SIZE = int(os.environ.get('SIZE', 4096))


def android(meta, size):
    t = open(meta).read(); t = t.replace('streamingMipmaps: 0', 'streamingMipmaps: 1'); i = t.find('buildTarget: Android')
    if i < 0:
        j = t.index('  platformSettings:\n') + len('  platformSettings:\n')
        t = t[:j] + '  - serializedVersion: 4\n    buildTarget: Android\n    maxTextureSize: %d\n    resizeAlgorithm: 0\n    textureFormat: -1\n    textureCompression: 1\n    compressionQuality: 50\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: 1\n    ignorePlatformSupport: 0\n    androidETC2FallbackOverride: 0\n    forceMaximumCompressionQuality_BC6H_BC7: 0\n' % size + t[j:]
    open(meta, 'w').write(t)


def final(name):
    """Bake, write textures, material, three LODs, and pictures of what the game gets."""
    ob = make(name); k = unwrap8(ob); again = os.environ.get('GEO')
    if not again: col, nrm, mask = bake8(ob, SIZE)
    d = os.path.join(OUT, GROUP)
    if again: paths = [os.path.join(d, 'Textures', name + e) for e in ('_d.jpg', '_n.jpg', '_m.png')]; guids = [guid(os.path.relpath(p, ROOT)) for p in paths]     # same sheet, new LODs
    else: guids, paths = save_textures(os.path.join(d, 'Textures'), name, col, nrm, mask)
    for p, z in zip(paths, (1024, 512, 256)): android(p + '.meta', z)
    dp = os.path.join(d, 'Textures', 'House_detail.png')
    if not os.path.exists(dp): detail_map(os.path.dirname(dp))
    dg = tex_meta(dp, False, False, 1024, wrap=0); android(dp + '.meta', 256)
    mp = os.path.join(d, 'Materials', name + '.mat'); mg = mat_file(mp, name, *guids); t = open(mp).read(); folder_meta(os.path.dirname(mp))
    t = t.replace('  - _MASKMAP\n', '  - _DETAIL_MAP\n  - _MASKMAP\n'); i = t.index('    m_TexEnvs:\n') + len('    m_TexEnvs:\n'); q = k / .55
    t = t[:i] + '    - _DetailMap:\n        m_Texture: {fileID: 2800000, guid: %s, type: 3}\n        m_Scale: {x: %.3f, y: %.3f}\n        m_Offset: {x: 0, y: 0}\n' % (dg, q, q) + t[i:]
    i = t.index('    m_Floats:\n') + len('    m_Floats:\n'); t = t[:i] + '    - _DetailAlbedoScale: 1\n    - _DetailNormalScale: 0.8\n    - _DetailSmoothnessScale: 0.5\n    - _LinkDetailsWithBase: 0\n' + t[i:]; open(mp, 'w').write(t)
    fm = final_material(name, paths); to_final(ob, fm); ob.name = name + '_LOD0'
    fx = os.path.join(d, name + '.fbx'); mats = {name: mg}
    if LOW[0]:
        l1, l2 = LOW
        for l, z, cage, fn in ((l1, SIZE // 2, .06, name + '_mid'), (l2, SIZE // 4, .35, name + '_far')):
            g2, p2 = save_textures(os.path.join(d, 'Textures'), fn, *low_bake(l, ob, z, cage))
            for p in p2: android(p + '.meta', z // 4)
            m2 = os.path.join(d, 'Materials', fn + '.mat'); mats[fn] = mat_file(m2, fn, *g2); l.data.materials.clear(); l.data.materials.append(final_material(fn, p2))
    else: l1, l2 = fewer(ob, name + '_LOD1', 2, 6500), fewer(ob, name + '_LOD2', 1, 1300)
    export_fbx([ob, l1, l2], fx); fbx_meta(fx, mats, (.2, .06, .006)); print(name, 'LODs', tris(ob), tris(l1), tris(l2), 'KB', os.path.getsize(fx) // 1024, [os.path.getsize(p) // 1024 for p in paths], flush=True)
    for o, v in ((l1, 'l1'), (l2, 'l2'), (ob, 'f')):
        for x in (ob, l1, l2): x.location.z = 0 if x == o else -50
        if os.environ.get('NOPIC', '') == v[0] or os.environ.get('NOPIC') == 'all': continue
        if v == 'f': studio('/tmp/h8/%s_f3.jpg' % name, (1.6, -8.2, 1.7), (-.6, -4, 1.9), res=(1120, 630), spp=24); studio('/tmp/h8/%s_f15.jpg' % name, (9, -17, 1.7), (0, 0, 2.6), res=(1120, 630), spp=24); studio('/tmp/h8/%s_back.jpg' % name, (-9, 14, 6.5), (0, 0, 3), res=(700, 440), spp=16)
        else: studio('/tmp/h8/%s_%s.jpg' % (name, v), (9, -17, 1.7), (0, 0, 2.6), res=(700, 440), spp=12)


if __name__ == '__main__':
    names = list(SPEC) if sys.argv[1] == 'all' else sys.argv[1].split(','); mode = sys.argv[2] if len(sys.argv) > 2 else 'draft'
    for n in names:
        q = float(os.environ.get('Q', 1))
        if mode == 'final': final(n); continue
        ob = make(n)
        if mode == 'draft':
            for tagn, cam, look in (('3m', (1.6, -8.2, 1.7), (-.6, -4, 1.9)), ('15m', (9, -17, 1.7), (0, 0, 2.6))):
                if n[0] == 'Q' or n[0] == 'M': cam, look = ((3, -14, 1.7), (0, 0, 3.4)) if tagn == '3m' else ((16, -24, 1.7), (0, 0, 6 if n[0] == 'Q' else 9))
                if n[0] in 'FB': cam, look = ((1.2, -4.6, 1.7), (-.4, 0, 1.6)) if tagn == '3m' else ((4, -8, 1.7), (0, 0, 1.6))
                if os.environ.get('V', tagn) == tagn: studio('/tmp/h8/%s_%s.jpg' % (n, tagn), cam, look, res=(int(1120 * q), int(630 * q)), spp=int(24))
