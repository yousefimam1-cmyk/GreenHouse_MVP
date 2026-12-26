"""Small village motorbike with a crate on the rear rack, our own Madarik Cars M-125: slab tank with a knee cut, round lamp in a shallow cowl."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from carsb_parts import *
FY, RY, R = .650, -.640, .300
WHEELS = {'Front': (0, FY, R), 'Back': (0, RY, R)}; LEN, ZC = 2.2, .60
def body(c):
    c.look('paint', (.50, .075, .055)); c.look('seat', (.055, .052, .05)); c.look('wheelpaint', (.70, .70, .69), .95, .7, 'steel'); c.look('crate', (.13, .33, .20), 0, .25, 'plastic'); c.look('fin', (.50, .49, .47), .8, .4, 'steel'); c.look('fruit', (.80, .36, .06), 0, .3, 'cloth')
    T = lambda pts, r, l='black', o='Body', n=8, **k: c.tube(pts, r, l, o, n=n, **k)
    # frame
    T([(0, .33, .80), (0, .10, .745), (0, -.30, .70), (0, -.62, .74)], .020, name='spine', lod=1); T([(0, .345, .76), (0, .24, .45), (0, .16, .27), (0, -.16, .25)], .019, name='down', lod=1)
    for x in (-.085, .085): T([(x * .3, -.02, .72), (x, -.18, .50), (x, -.20, .28)], .014, name='sub'); T([(x, -.20, .42), (x * 1.2, -.58, .72)], .012, name='sub2'); T([(x * .95, -.17, .30), (x * 1.05, RY, R)], .018, 'black', name='swing', lod=1)
    for x in (-.125, .125): T([(x, RY + .02, R + .03), (x * .95, -.50, .66)], .013, 'chrome', name='shock', lod=0); T([(x, RY + .028, R + .08), (x * .96, -.515, .60)], .027, 'steel', n=10, name='spring', lod=1)
    T([(0, .325, .80), (0, .355, .70)], .034, name='head', lod=0)
    # engine: finned barrel leaning forward, round cases
    A = rotx(-22); P0 = np.array([0, .045, .40])
    for i in range(7): c.box(P0 + A @ np.array([0, 0, .020 * i]), (.150 - .004 * (i % 2), .150, .009), 'fin', r=.0, rot=A, name='fin', lod=1 if i in (0, 3, 6) else 0, den=.4)
    c.box(P0 + A @ np.array([0, 0, .06]), (.10, .10, .14), 'iron', rot=A, name='barrel', lod=1); c.box(P0 + A @ np.array([0, 0, .165]), (.135, .14, .055), 'steel', r=.018, rot=A, name='headc', lod=1)
    c.box((0, -.03, .325), (.17, .30, .15), 'steel', r=.045, name='case', lod=2)
    for x, y, r in ((.095, .025, .072), (.10, -.10, .055), (-.095, .02, .078), (-.098, -.11, .05)): s = 1 if x > 0 else -1; pr = [(.0005, .024), (r * .72, .022), (r * .92, .010), (r, -.03)][::-1]; V, N, F, U = c.geo_lathe([(a, b) for a, b in pr], 18, 40); m = np.array([s, 1, 1]); c.put('Body', 'steel', (V * m, N * m * -1 if (N[:, 0].mean() < 0) else N * m, F, U), at=(x, y, .325), name='cover', lod=1)
    c.box((-.02, -.11, .455), (.075, .10, .08), 'iron', r=.018, name='carb'); c.box((0, -.24, .50), (.15, .12, .14), 'black', r=.03, name='airbox', lod=1)
    T([(.05, .12, .50), (.07, .215, .46), (.09, .20, .30), (.115, .06, .215), (.135, -.20, .225), (.15, -.36, .265)], .019, 'chrome', n=10, name='pipe', lod=1); c.put('Body', 'chrome', c.geo_tube([(.15, -.34, .262), (.152, -.40, .272), (.158, -.80, .345), (.160, -.86, .355)], [.022, .038, .041, .030], 12), name='muff', lod=1); c.box((.196, -.56, .312), (.006, .26, .045), 'steel', r=.002, rot=rotx(-10), name='heat')
    # tank with a knee cut, side covers, long seat
    def tk(V):
        V = V.copy(); y = V[:, 1] / .23; k = 1 - .30 * sstep(0, 1, -y) - .10 * sstep(.4, 1, y); V[:, 0] *= k * (1 - .22 * np.clip(V[:, 2] / .10, -1, 1) ** 2 * (V[:, 2] > 0)); V[:, 2] += .012 * np.cos(np.clip(y, -1, 1) * 1.5) - .040 * sstep(-.1, 1, -y) * (V[:, 2] > 0); return V
    V, N, F, U = c.geo_box(.255, .46, .20, .075, tk, 3 if c.lod == 0 else 1); c.put('Body', 'paint', (V, N, F, U), at=(0, .115, .845), rot=rotx(4), name='tank', lod=2, den=1, share=False)
    for sx in (1, -1): c.box((sx * .118, .15, .845), (.010, .24, .055), 'paint2', r=.004, rot=rotz(-sx * 3) @ rotx(4), name='tankp', lod=0, den=1.2, share=False)
    c.put('Body', 'chrome', c.geo_lathe([(.034, 0), (.034, .014), (.026, .020), (.0005, .021)][::-1], 16, 40), at=(0, .16, .948), rot=roty(-90), name='cap')
    def st(V): V = V.copy(); y = V[:, 1] / .34; V[:, 0] *= 1 - .28 * sstep(0, 1, y); V[:, 2] += .035 * sstep(.0, .5, -y) - .012 * np.cos(np.clip(V[:, 0] / .12, -1, 1) * 1.5) * 0; return V
    V, N, F, U = c.geo_box(.245, .68, .095, .038, st, 2 if c.lod == 0 else 1); c.put('Body', 'seat', (V, N, F, U), at=(0, -.40, .800), name='seat', lod=2, den=.6); T([(-.118, -.71, .81), (-.124, -.42, .775), (-.095, -.12, .775)], .006, 'chrome', n=5, name='pipin', mirror=True)
    for sx in (1, -1): c.box((sx * .108, -.27, .605), (.028, .25, .17), 'paint', r=.012, rot=rotx(-16), name='side', lod=1, den=1, share=False); badge(c, _pl(sx, -.27, .61), 0, 0, .06) if c.lod == 0 else None
    # mudguards, lamps, plate, rack, crate with fruit
    guard(c, RY, R, .345, .125, 48, 205, 'paint', name='rguard', lod=1, lip=0, crown=.24); T([(-.075, -.985, .60), (0, -1.0, .60), (.075, -.985, .60)], .010, 'black', name='tailb'); c.box((0, -.935, .665), (.13, .07, .075), 'black', r=.018, name='tlb', lod=1); c.box((0, -.978, .667), (.110, .022, .058), 'tail', 'Lamp_Tail', r=.008, name='tl', lod=1)
    for x in (-.135, .135): T([(x * .4, -.93, .66), (x, -.945, .66)], .007, 'black', name='inds'); c.box((x * 1.1, -.955, .66), (.055, .045, .04), 'amber', 'Lamp_Ind_R' + ('R' if x > 0 else 'L'), r=.015, name='ind', lod=0)
    for x in (-.045, .045): T([(x, -.80, .60), (x, -.90, .640), (x, -.935, .665)], .011, 'black', name='tlarm', lod=1); T([(x, -.90, .635), (x, -.985, .60)], .008, 'black', name='plarm')
    plate(c, (0, -1.012, .565), (0, -1, -.15), 'Plate_Rear', .20, .13); c.box((0, -.985, .565), (.05, .05, .02), 'black', name='platec')
    for x in (-.13, .13): T([(x, -.40, .74), (x, -.62, .855), (x, -1.03, .855)], .010, 'black', name='rk', lod=1); T([(x, -.95, .855), (x * .95, -.66, .56)], .008, 'black', name='rks')
    for y in (-.66, -.78, -.90, -1.02): T([(-.13, y, .855), (.13, y, .855)], .008, 'black', n=5, name='rkc')
    X, Y, Z, w, l, h = 0, -.86, .87, .40, .34, .23
    for z in (.02, .085, .15, .215): c.tube([(X + a * w / 2, Y + b * l / 2, Z + z) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], .012, 'crate', n=4, closed=True, name='cr', lod=1)
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (0, 1), (-1, 0), (1, 0), (-.5, -1), (.5, -1), (-.5, 1), (.5, 1)): c.box((X + a * w / 2, Y + b * l / 2, Z + h / 2), (.030, .030, h), 'crate', name='crp', lod=1 if abs(a) == abs(b) else 0)
    c.box((X, Y, Z + .008), (w, l, .012), 'crate', name='crb', lod=2)
    rg = np.random.default_rng(4)
    if c.lod == 0:
        for i in range(5):
            for j in range(4): r = .038 + .004 * rg.random(); c.put('Body', 'fruit', c.geo_lathe([(r * math.sin(a), -r * math.cos(a)) for a in np.linspace(.02, math.pi - .02, 6)], 8, 90), at=(X - .155 + i * .0775 + .012 * rg.random(), Y - .118 + j * .078 + .012 * rg.random(), Z + .175 + .03 * rg.random()), rot=rotz(90 * rg.random()), name='orange', den=.5)
    else: c.box((X, Y, Z + .15), (w - .03, l - .03, .06), 'fruit', r=.02, name='orangeb', lod=2)
    T([(-.21, Y + .02, .85), (-.205, Y + .02, 1.10), (0, Y + .02, 1.118), (.205, Y + .02, 1.10), (.21, Y + .02, .85)], .008, 'black', n=5, name='strap')
    # pegs, stand, chain case
    for x in (-1, 1): T([(x * .09, .0, .265), (x * .235, .0, .265)], .016, 'rubber', n=8, name='peg', lod=0); T([(x * .10, -.34, .33), (x * .21, -.36, .33)], .013, 'rubber', name='peg2')
    T([(-.10, .02, .25), (-.14, .20, .245), (-.17, .23, .25)], .007, 'steel', n=5, name='shift'); T([(.11, -.02, .25), (.15, .15, .235), (.18, .17, .24)], .007, 'steel', n=5, name='brk'); T([(-.10, -.10, .24), (-.22, -.24, .02), (-.25, -.24, .012)], .010, 'black', n=6, name='stand', lod=1)
    c.box((-.115, -.385, .335), (.024, .50, .075), 'black', r=.012, rot=rotx(1), name='chain', lod=1); c.put('WheelB', 'iron', c.geo_lathe([(.075, -.105), (.075, -.125)], 18), name='w_b_spro')
    # fork group: turns with the bars
    K = 'Fork_Front'; c.pivots[K] = (0, .34, .75); ax = np.array([0, FY, R]); up = np.array([0, .30, .90]); d = (up - ax) / np.linalg.norm(up - ax)
    for x in (-.085, .085): o = np.array([x, 0, 0]); c.tube([ax + o, ax + d * .30 + o], .023, 'steel', K, n=10, name='leg1', lod=1); c.tube([ax + d * .28 + o, up + o], .0165, 'chrome', K, n=10, name='leg2', lod=1); c.tube([ax + d * .29 + o, ax + d * .33 + o], .027, 'black', K, n=10, name='boot', lod=0)
    for t in (.44, .62): c.box(ax + d * t, (.225, .055, .028), 'black', K, r=.010, rot=rotx(-20), name='yoke', lod=0)
    guard(c, FY, R, .335, .105, -5, 128, 'paint', K, 'fguard', lod=1, lip=0, crown=.24); c.tube([(-.10, FY, R), (.10, FY, R)], .009, 'steel', K, n=6, name='axf')
    hp = np.array([0, .475, .845]); V, N, F, U = c.geo_lathe([(.0005, -.085), (.045, -.075), (.078, -.035), (.088, .010), (.088, .030)], 22, 40); c.put(K, 'paint', (V, N, F, U), at=hp, rot=rotz(90), name='bowlh', lod=2, den=1)
    c.put(K, 'chrome', c.geo_lathe([(.088, .026), (.094, .030), (.094, .042), (.084, .046)], 22, 40), at=hp, rot=rotz(90), name='rim', lod=1); c.put(K, 'reflector', c.geo_lathe([(.0005, -.045), (.04, -.035), (.07, -.005), (.084, .034)][::-1], 18, 60), at=hp, rot=rotz(90), name='refl')
    for x in (-.088, .088): c.tube([(x, .345, .83), (x * 1.02, .41, .845), (x * .99, .47, .845)], .010, 'black', K, n=6, name='hbr', lod=1)
    c.put('Lamp_Head', 'head', c.geo_lathe([(.086, .040), (.060, .054), (.0005, .060)][::-1], 18, 60), at=hp, rot=rotz(90), name='lens', lod=1)
    for x in (-1, 1): c.tube([(x * .08, .43, .845), (x * .165, .445, .845)], .007, 'black', K, n=5, name='indf'); c.box((x * .185, .455, .845), (.045, .055, .042), 'amber', 'Lamp_Ind_F' + ('R' if x > 0 else 'L'), r=.015, name='ind', lod=0)
    H = 'SteeringWheel'; c.pivots[H] = (0, .315, .93); c.tube([(-.36, .13, .985), (-.24, .20, 1.0), (-.12, .275, .955), (.12, .275, .955), (.24, .20, 1.0), (.36, .13, .985)], .011, 'chrome', H, n=8, name='bar', lod=1)
    for x in (-1, 1): c.tube([(x * .365, .127, .985), (x * .25, .194, .999)], .018, 'rubber', H, n=8, name='grip', lod=0); c.tube([(x * .22, .225, 1.0), (x * .35, .175, .975)], .005, 'steel', H, n=4, name='lever'); c.tube([(x * .215, .215, 1.0), (x * .26, .21, 1.09), (x * .275, .20, 1.13)], .005, 'chrome', H, n=5, name='mst'); c.box((x * .285, .20, 1.15), (.115, .018, .068), 'black', H, r=.008, name='mir', lod=1); c.box((x * .285, .189, 1.15), (.10, .002, .055), 'chrome', H, name='mirg')
    c.put(H, 'black', c.geo_lathe([(.045, -.03), (.046, .012), (.040, .016), (.0005, .012)], 16, 40), at=(0, .345, .965), rot=rotz(-90) @ roty(38), name='gauge', lod=0)
    smallwheel(c, R, .078, .225, 'WheelF', 'w_f', wire=28, n=32); smallwheel(c, R, .092, .220, 'WheelB', 'w_b', wire=28, n=32, hub=.055)
def _pl(sx, y, z): return type('S', (Plane,), {'frontv': lambda s, g: g})((sx * .1235, y, z), (0, sx, 0), (0, 0, 1))
def art(d):
    from carsb_out import lin
    P = d['pos']; t = d['part']('tank') & d['look']('paint'); z = P[..., 2] - .845 - .07 * (P[..., 1] - .115); a = d['alb']; b = t & (np.abs(P[..., 0]) > .06); a[b & (np.abs(z + .052 - .10 * (P[..., 1] - .1)) < .008)] = lin((.88, .78, .52))
    m = d['part']('tankp'); a[m] = lin((.88, .78, .52)); side_text(d, m, 'برسيم', .15, .847, .058, (.50, .075, .055))
def main(mode, views=(), **k):
    from carsb_out import build
    build('Motorbike', body, wheels=WHEELS, size=1024 if mode == 'test' else 2048, quick=mode == 'quick', art=art, **k, wear=dict(region='delta', dust=.55, mud=.45, rust=.25, bleach=.2, wheels=[(FY, R), (RY, R)]),
          variants=[('', art, {}, {}), ('Blue', art, {'paint': (.05, .16, .30)}, {})], info=dict(maker='Madarik Cars', makerAr='مدارك للسيارات', model='M-125', modelAr='م-125', seats=2, massEmptyKg=112, massFullKg=270, extraNodes=dict(Fork_Front='front fork, mudguard and lamp bowl: turn with the bars (lamps Lamp_Head, Lamp_Ind_F* too)')),
          anchors=dict(Driver=(0, -.22, .86), CabCam=(0, -.20, 1.50), Exit=(-.8, -.1, 0), Exhaust=(.16, -.88, .36), Hitch=(0, -1.0, .45), Bed=(0, -.86, .88)), cols=[('Body', (0, -.05, .60), (.40, 1.9, .75))])
    return dict(id='Motorbike', L=LEN, W=.75, zc=ZC, scale=.80)
if __name__ == '__main__': from carsb_out import run; run(main)
