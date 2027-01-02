"""LOOK 8 houses. python3 build_houses8.py <name|all> [draft|final]   draft: pictures of the unbaked model only."""
import sys, os, random, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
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
    if kind != 2: b.add(F.put(raw('cur', *curtain(w * .62, h * .9, r), M['cur'], (-w * .19, .27, .02)), u, v), 1)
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
        b.add(F.put(cyl('be', .05 * k, .012, (0, 0, 0), b.M['end'], 8, rot=(R(90), 0, 0)), u, v, .343), 2)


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
    mi = mid[0] if len(mid) == 1 else boolean(mid[0], mid[1:], 'UNION'); boolean(mi, [dup(o) for o in cuts if o.name.startswith('cut')]); rough(mi, c.get('amp', .1), b.seed)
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
        for s in ((-1, 1) if r.random() > .4 else (r.choice((-1, 1)),)): k = w * r.uniform(.26, .44); b.add(F.put(raw('cur', *curtain(k, h * .93, r), M['lace'], (s * (w / 2 - k / 2 - .05), .145, .03)), u, v), 1)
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
    b.add(F.put(raw('sh', V, f + [x[::-1] for x in f], b.M[mat]), u, v, out), 1)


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
    b = B(c['seed']); delta_mats(b, c); M = b.M; M['trim'] = plaster('trim', c.get('trim', 'dcd5c4'), c.get('trim', 'dcd5c4'), c.get('trim', 'dcd5c4'), 9, 0.0, 3.3, .3)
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
    side = brick('side8', c.get('brick', '7f4a37'), 1.5, b.seed, c.get('mortar', 0.0), spots=b.spots)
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
    for o in sc.objects: o.hide_render = False
    bpy.ops.render.render(write_still=True)


SPEC = {
    'NM1': dict(kind='najd', mud='bd8e61', mass=[(0, 0, 9.8, 8.4, 3.95, .55), (-3.05, 2.35, 3.7, 3.3, 6.5, .5)], seed=1.0, dress=dress_NM1, doors=[(1, patterns.RED)]),
    'DT1': dict(kind='delta', size=(8.4, 7.8, 2), seed=2.0, col='c9a869', dado='5b8f8c', line='8a4a33', shut='2f6f7c', door='2f6f7c', dress=dress_DT1),
}


LOW = [None, None]


def make(name):
    reset(); c = dict(SPEC[name]); c['name'] = name; b, main = najd(c) if c['kind'] == 'najd' else delta(c)
    if c['kind'] == 'najd': main = {b.M['mud']: main}
    LOW[:] = [None, None]
    if getattr(b, 'low', None):
        for i, (ps, goal) in enumerate(((b.mid, 6900), (b.low, 1400))):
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
    for p, z in zip(paths, (2048, 1024, 512)): android(p + '.meta', z)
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
            for p in p2: android(p + '.meta', z // 2 if p == p2[0] else z // 4)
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
                if os.environ.get('V', tagn) == tagn: studio('/tmp/h8/%s_%s.jpg' % (n, tagn), cam, look, res=(int(1120 * q), int(630 * q)), spp=int(24))
