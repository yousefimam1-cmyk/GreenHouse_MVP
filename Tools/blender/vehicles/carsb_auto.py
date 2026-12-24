"""carsb_auto: common build of our three-box and two-box cars (sedans, SUV): lower band + deck, greenhouse + roof, doors, glass, cabin, underside.
Each car gives its own curves, openings, face and tail."""
from carsb_parts import *

class A: pass
def auto(c, P):
    """P: dict of curves. Returns surfaces and helpers; the caller adds face, tail, bumpers and trims, then calls shell()."""
    a = A(); a.P = P; FY, RY, R, ra = P['FY'], P['RY'], P['R'], P['arch']
    sec, plan, yf, yr, top = P['sec'], P['plan'], P['yf'], P['yr'], P['top']
    def disp(x, y, z):
        o = 0 * z
        for cy in (FY, RY): d = np.hypot(y - cy, z - R); o = o + P.get('flare', .012) * np.exp(-((d - ra) / P.get('flarew', .05)) ** 2) * (np.abs(x) > .55)
        if 'crease' in P:
            for z0, wd, h, y0, y1 in P['crease']: zc = z0(y) if callable(z0) else z0; o = o + h * sstep(zc - wd, zc, z) * (1 - sstep(zc, zc + wd * .35, z)) * sstep(y0, y0 + .35, y) * (1 - sstep(y1 - .35, y1, y))
        return o
    B = a.B = pt_front(Band(lambda y, z: sec(z) - plan(y), lambda x, z: yf(z) - P['bowF'] * x**2 - P.get('bowF4', 0) * x**4, lambda x, z: yr(z) + P['bowR'] * x**2 + P.get('bowR4', 0) * x**4,
             lambda z: yf(z) - P['cF'], lambda z: yr(z) + P['cR'], P['xA'], P['xR'], lambda x, y: top(y), r=P['rT'], zref=P.get('zref', .6), end=P.get('end', 72), disp=disp, kF=P.get('kF', 1), kR=P.get('kR', 1)))
    rows = [q for q in P.get('rows', ())]; B.feature(rows, [(FY, R, ra), (RY, R, ra)] if P.get('flare', .012) else [], dq=.13, tops=(-.012, .3 * P['rT'], .75 * P['rT']))
    a.D = Cap(B, P.get('deck', ()), follow=0)
    gf, grr, gw = P['gf'], P['gr'], P['gw']
    G = a.G = pt_front(Band(gw, lambda x, z: gf(z) - P['gbF'] * x**2, lambda x, z: grr(z) + P['gbR'] * x**2, lambda z: gf(z) - P['gcF'], lambda z: grr(z) + P['gcR'], P['gxA'], P['gxR'], lambda x, y: P['gtop'](y), r=P['grT'], zref=P['gz'], end=78))
    a.T = Cap(G, P['roof'], follow=0); a.S, a.GS = B.side, G.side; a.cutB, a.cutG, a.z0 = [], [], P['z0']; a.base = P['gz0']
    a.arch = lambda r: unary_union([circ(FY, R, r, 36), circ(RY, R, r, 36)])
    a.ws = G.frontv(P['ws']); a.bl = G.rearv(P['bl']) if P.get('bl') is not None else None
    g = P.get('trim', 'black'); a.trim = g
    # glass
    c.panel(G, a.ws, 'glass', 'Glass', name='ws', off=-.004, gap=.002, edge=False, lod=2); seal(c, G, a.ws, .022, lod=1); a.cutG.append(a.ws)
    if a.bl is not None: c.panel(G, a.bl, 'glass', 'Glass', name='bl', off=-.004, gap=.002, edge=False, lod=2); seal(c, G, a.bl, .022, lod=1); a.cutG.append(a.bl)
    # doors: lower skin in the body band, frame and glass in the greenhouse band
    dl = []
    for d in P['doors']:
        o = f"Door_{d['n']}?"; lo = a.S(d['lo'].difference(circ(RY, R, ra + .035, 36)).difference(circ(FY, R, ra + .035, 36))); up = a.GS(d['up']); wn = a.GS(d['win']); y1 = d['lo'].bounds[2]; w0 = float(gw(np.array([y1]), np.array([.9]))[0])
        c.pivots[f"Door_{d['n']}R"] = (w0 + .03, y1, .6); c.pivots[f"Door_{d['n']}L"] = (-w0 - .03, y1, .6)
        c.panel(B, lo, 'paint', o, name='door' + d['n'], thick=.03); c.panel(G, up.difference(wn), P.get('frame', 'paint'), o, name='dfr' + d['n'], thick=.03, lod=2, den=.8)
        c.panel(G, wn, 'glass', o + '_Glass', name='dg' + d['n'], off=-.008, gap=.002, edge=False, lod=2); seal(c, G, wn, .012, obj=o, look=g, off=.001, out=.002)
        c.panel(B, lo.buffer(-.02), 'inner', o, name='dcard' + d['n'], off=-.055, gap=0, edge=False, flip=True, lod=0, den=.4, share=True, tol=3)
        c.panel(B, lo.buffer(-.02), 'black', o, name='dback' + d['n'], off=-.026, gap=0, edge=False, lod=0, den=.05, share=True, tol=3)
        for q in d.get('posts', ()): c.panel(G, a.GS(q), 'black', o, name='post' + d['n'], off=-.002, gap=0, thick=.012, lod=0, share=True)
        a.cutB.append(lo); a.cutG.append(up); dl.append((lo, up))
        y, z = d['handle']; handle(c, B, y, z, obj=o, look=P.get('handle', 'chrome'))
    for i, q in enumerate(P.get('fixed', ())):
        q = a.GS(q); c.panel(G, q, 'glass', 'Glass', name=f'fx{i}', off=-.005, gap=.002, edge=False, lod=2); seal(c, G, q, .016, look='black'); a.cutG.append(q)
    a.doors = dl
    def shell():
        full = B.all(a.z0); arch = a.S(a.arch(ra)); cut = unary_union(a.cutB + [arch]); c.panel(B, full.difference(cut), 'paint', name='shell', thick=.02)
        gz = G.strip(0, G.k[5], a.base); c.panel(G, gz.difference(unary_union(a.cutG)), P.get('pillar', 'paint'), name='green', thick=.02)
        c.panel(a.T, a.T.foot, P.get('rooflook', 'paint'), name='roof', gap=.005, thick=.012)
        # deck: bonnet, boot lid, the rest
        q = np.linspace(0, G.Q, 60); f = G.P(q, np.full(60, P['gz']))[:, :2]; foot = Polygon(np.r_[f, (f * [-1, 1])[::-1]]).buffer(-.05); used = [foot]
        for nm, key in (('bonnet', 'bonnet'), ('boot', 'boot')):
            if P.get(key) is not None:
                h = P[key].intersection(a.D.foot); c.panel(a.D, h, 'paint', name=nm, thick=.02); used.append(h)
        c.panel(a.D, a.D.foot.difference(unary_union(used)), 'paint', name='deck', gap=.004, thick=.012); c.panel(a.D, a.D.foot.difference(foot), 'black', name='decku', off=-.02, gap=0, edge=False, den=.05, lod=1, tol=2, share=True)
        # dark layer behind the gaps and cabin trim
        dn = unary_union([x.buffer(-.03) for x, _ in dl]); un = unary_union([x.buffer(-.03) for _, x in dl]); hole = unary_union([x for x in getattr(a, 'holes', [])] + [arch])
        liner(c, B, full.difference(hole).difference(dn), off=-.024, inn=False); cab = P['cab']; liner(c, B, a.S(sbox(cab[0], .30, cab[1], 2)).difference(dn).difference(arch), out=False, ioff=-.05)
        liner(c, G, gz.difference(unary_union([a.ws] + ([a.bl] if a.bl is not None else []) + [a.GS(q) for q in P.get('fixed', ())])).difference(un), off=-.022)
        c.panel(a.T, a.T.foot, 'inner', name='head', off=-.03, gap=0, edge=False, flip=True, lod=0, den=.2, tol=4)
        if P.get('lip', 1): c.panel(B, a.S(a.arch(ra + P.get('lipw', .022)).difference(a.arch(ra - .002)).intersection(sbox(-9, a.z0, 9, 9))), P.get('liplook', 'paint'), name='lip', off=P.get('lipo', .007), gap=0, thick=.03, bevel=.004, lod=0 if P.get('liplook', 'paint') == 'paint' else 1, tol=2)
        for y in (FY, RY): well(c, y, R, ra + .003, P['TR'] - .26, P['TR'] + .06)
    a.shell = shell
    return a

def cabin(c, a, floor=.26, dash_y=.62, dash_z=.80, seat_z=.46, fseat=-.10, rseat=-.86, w=.70, back=.58, steer=(-.36, .40, .80), third=None, tilt=26):
    P = a.P; y0, y1 = P['cab']
    c.box((0, (y0 + y1) / 2, floor), (1.42, y1 - y0, .04), 'carpet', name='floor', lod=1, den=.3); c.box((0, (y0 + y1) / 2, floor + .10), (.22, y1 - y0 - .4, .18), 'carpet', r=.05, name='tunnel', den=.3)
    def dsh(V): V = V.copy(); V[:, 1] -= .10 * (V[:, 0] / .7) ** 2; V[:, 2] -= .05 * (V[:, 1] < 0); return V
    c.box((0, dash_y, dash_z), (1.42, .40, .24), 'dash', r=.06, fn=dsh, name='dash', lod=1, den=.4); c.box((0, dash_y + .05, dash_z - .28), (1.38, .30, .40), 'black', name='dash2', den=.15)
    c.box((steer[0], dash_y - .12, dash_z + .11), (.38, .20, .09), 'dash', r=.035, name='binn', den=.4); c.box((.02, dash_y - .24, dash_z - .06), (.28, .06, .20), 'black', r=.012, name='stack', den=.4)
    c.tube([(0, fseat + .28, floor + .1), (0, fseat + .24, floor + .34)], .010, 'steel', n=5, name='gear'); c.tube([(0, fseat + .242, floor + .32), (0, fseat + .236, floor + .37)], .022, 'black', n=7, name='gknob')
    steering(c, steer, tilt, .185)
    for x in (-.36, .36): seat(c, (x, fseat, seat_z), .50, 'seat', back)
    seat(c, (0, rseat, seat_z + .02), 1.24, 'seat', back - .02, 16, .48, head=False)
    if third: seat(c, (0, third, seat_z + .06), 1.10, 'seat', back - .08, 14, .42, head=False)
    c.box((0, P['ws'].bounds[1] * 0 + dash_y - .24, P['gtop'](np.array([0.]))[0] - .13), (.22, .03, .06), 'black', r=.012, name='rvm', den=.4)

def under(c, a, z=.24, pipe=.45, x=.62):
    P = a.P; FY, RY, R, TR = P['FY'], P['RY'], P['R'], P['TR']; yf, yr = float(P['yf'](.4)), float(P['yr'](.4))
    c.box((0, (FY + RY) / 2, z), (1.40, FY - RY - P['arch'] * 2 - .02, .06), 'chassis', name='pan', lod=2, den=.15); c.box((0, (yf - .22 + FY - P['arch']) / 2, z + .06), (.9, yf - .22 - FY + P['arch'], .10), 'chassis', name='panf', lod=1, den=.15); c.box((0, (yr + .2 + RY + P['arch']) / 2, z + .08), (.95, RY + P['arch'] - yr - .2, .12), 'chassis', name='panr', lod=1, den=.15)
    for y in (FY, RY): c.tube([(-TR + .05, y, R), (TR - .05, y, R)], .038, 'chassis', name='axle', lod=1, den=.2)
    c.box((0, FY, z + .10), (.40, .55, .24), 'iron', r=.04, name='sump', den=.2)
    c.tube([(.2, .3, z - .01), (.22, RY + .3, z - .01), (pipe, RY - .4, z + .02), (pipe, yr - .03, z + .03)], .021, 'iron', n=7, name='pipe', den=.3); c.box((pipe - .02, RY - .62, z + .02), (.17, .42, .11), 'iron', r=.045, name='muff', den=.3)
def wipers(c, a, z, span=.44, xs=(-.50, .06), dz=.16):
    for x in xs: wiper(c, a.G, x, z, x + span, z + dz)
