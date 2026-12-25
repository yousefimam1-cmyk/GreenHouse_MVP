"""Three-wheel tuk-tuk of the Delta villages: our own body (twin low lamps under a slotted mask), canvas roof, tassels, painted boards."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from carsb_parts import *
FY, RY, TR, R = 1.0, -1.0, .54, .21
WHEELS = {'Front': (0, FY, R), 'Back_R': (TR, RY, R), 'Back_L': (-TR, RY, R)}; LEN, ZC = 2.7, .85
nf = pch([.30, .45, .62, .80, .95, 1.06], [1.00, 1.10, 1.135, 1.10, 1.00, .88])
nw = pch([.40, .60, .85, 1.0, 1.2], [.605, .575, .50, .43, .33])
tw = pch([.30, .42, .62, .66, .70, 1.0], [.57, .605, .64, .642, .628, .605])
def body(c):
    c.look('paint', (.055, .30, .31)); c.look('paint2', (.84, .74, .50)); c.look('cloth', (.50, .11, .09)); c.look('seat', (.36, .10, .08)); c.look('wheelpaint', (.72, .66, .50)); c.look('cloth2', (.86, .66, .20)); c.look('cloth3', (.08, .34, .36))
    # nose cowl
    N = pt_front(Band(lambda y, z: nw(y) * (.93 + .07 * sstep(.3, .6, z)), lambda x, z: nf(z) - .55 * x**2 - 1.2 * x**4, lambda x, z: 0 * z - .5, lambda z: nf(z) - .26, -.2, lambda z: .24 + 0 * z, .3, lambda x, y: 1.075 + 0 * x, r=.05, zref=.7, end=80))
    ns = N.strip(0, N.k[3], .345).difference(N.side(sbox(-3, 0, .47, 2))).difference(N.side(fpoly([(1.4, .2), (1.4, .43), (1.16, .46, .1), (.78, .46, .12), (.44, .385), (.44, .2)])))
    ns = ns.difference(N.frontv(rrect(0, .3, .40, .42, .16)))
    lo = N.frontv(ell(.135, .640, .088, .080, 20)); mask = N.frontv(rrect(0, .845, .40, .165, .06)); pod = N.frontv(rrect(0, .640, .50, .205, .10))
    c.panel(N, ns.difference(pod).difference(mask), 'paint', name='nose', thick=.016)
    c.panel(N, pod.difference(lo), 'paint2', name='pod', off=.012, gap=.002, thick=.03, bevel=.006)
    c.panel(N, mask, 'black', name='maskb', off=-.02, gap=0, edge=False, den=.4, lod=1)
    slots = unary_union([rrect(x, .845, .016, .115, .006) for x in np.arange(.02, .19, .037)]); c.panel(N, mask.difference(N.frontv(slots)), 'paint', name='mask', off=.003, thick=.02, bevel=.004, lod=1)
    badge(c, N, 0, .965, .06)
    c.panel(N, lo, 'plastic', name='bucket', off=-.05, gap=0, edge=False, den=.3, lod=0); q = N._pt(.135, .64); P, n = N.P(*q)[0], N.N(*q)[0]; bowl(c, P - n * .010, [n[0] * .3, 1, 0], .072)
    lens(c, N, lo, 'head', 'Lamp_Head_?', off=.004, bulge=.004); seal(c, N, lo.buffer(.004), .010, look='chrome', off=.014, lod=1)
    g = N.frontv(ell(.335, .70, .034, .034, 14)); lens(c, N, g, 'amber', 'Lamp_Ind_F?', off=.02, thick=.03)
    c.panel(N, ns, 'inner', name='nosei', off=-.02, gap=0, edge=False, flip=True, den=.2, lod=1, share=True, tol=2)
    c.panel(N, N.side(rrect(.66, .72, .30, .26, .05)), 'paint2', name='npanel', off=.004, gap=0, thick=.004, lod=0)
    # front bumper hoop and mudguard on the fork
    c.tube([(-.36, .98, .50), (-.33, 1.14, .47), (-.16, 1.235, .455), (.16, 1.235, .455), (.33, 1.14, .47), (.36, .98, .50)], .016, 'chrome', n=8, name='hoop', lod=1)
    c.tube([(-.30, 1.17, .56), (0, 1.245, .55), (.30, 1.17, .56)], .010, 'chrome', n=6, name='hoop2', lod=0)
    # rear tub
    T = Band(lambda y, z: tw(z) - .03 * np.clip((-y - .9) / .6, 0, 1) ** 2, lambda x, z: 0 * z + .3, lambda x, z: -1.375 - .02 * np.sin(np.clip((z - .3) / .7, 0, 1) * math.pi) + .10 * x**2, .15, -1.25, .3, .50, lambda x, y: .985 + 0 * x, r=.035, zref=.7, end=80)
    T.feature((.655, .672, .69)); S = T.side; arch = circ(RY, R, .268, 28)
    tub = S(fpoly([(-.42, .345, .03), (-.50, .99, .10), (-1.7, .99), (-1.7, .345)])).union(T.strip((T.k[3] + T.k[4]) / 2, T.k[5], .345)).difference(S(arch))
    eng = T.rearv(fpoly([(0, .40), (.36, .40, .03), (.36, .64, .03), (0, .64)])); tl = T.rearv(rrect(.475, .56, .085, .30, .025)); brd = S(fpoly([(-.56, .705, .02), (-.60, .945, .03), (-1.20, .945, .03), (-1.20, .705, .02)]))
    c.panel(T, tub.difference(unary_union([eng, tl])), 'paint', name='tub', thick=.018)
    c.panel(T, brd, 'paint2', name='board', off=.008, gap=0, thick=.008, bevel=.003, lod=1)
    c.panel(T, eng, 'black', name='engb', off=-.03, gap=0, edge=False, den=.3, lod=1)
    c.panel(T, eng.difference(T.rearv(unary_union([rrect(0, z, .60, .018, .008) for z in np.arange(.44, .62, .037)]))), 'paint', name='engine', off=.002, thick=.02, lod=1)
    for z0, z1, k, o in ((.40, .485, 'white', 'Lamp_Reverse'), (.49, .59, 'amber', 'Lamp_Ind_R?'), (.595, .72, 'tail', 'Lamp_Tail_?')): lens(c, T, tl.intersection(T.rearv(sbox(.3, z0, .7, z1))), k, o, off=.012, thick=.03)
    c.panel(T, tl, 'black', name='tlb', off=-.005, gap=0, edge=False, den=.3, lod=1); g = T.rearv(rrect(0, .955, .16, .022, .008)); lens(c, T, g, 'tail', 'Lamp_Brake', off=.006)
    c.panel(T, tub, 'inner', name='tubi', off=-.022, gap=0, edge=False, flip=True, den=.25, lod=1, share=True, tol=2)
    c.panel(T, S(circ(RY, R, .285, 28).difference(circ(RY, R, .258, 28)).intersection(sbox(-3, .345, 3, 3))), 'black', name='lip', off=.014, gap=0, thick=.03, lod=0, tol=2)
    well(c, RY, R, .272, .42, .60); c.box((TR, RY - .30, .26), (.15, .008, .20), 'rubber', name='flap', mirror=True, lod=0)
    c.tube([(-.55, -1.30, .30), (-.5, -1.45, .30), (.5, -1.45, .30), (.55, -1.30, .30)], .018, 'black', n=7, name='rbump', lod=1)
    plate(c, (0, -1.402, .80), (0, -1, 0), 'Plate_Rear', .30, .15); plate(c, (0, 1.262, .43), (0, 1, 0), 'Plate_Front', .30, .12)
    # floor, seats, engine and axle
    c.box((0, -.42, .355), (1.14, 1.80, .035), 'steel', name='floor', lod=2, den=.4); c.box((0, .56, .365), (.80, .26, .03), 'steel', name='floor2', lod=1, den=.4)
    for x in (-.565, .565): c.box((x, .03, .37), (.03, .90, .055), 'black', r=.01, name='step', lod=1, den=.5)
    c.box((0, -.05, .30), (.12, 2.0, .09), 'chassis', name='spine', lod=1, den=.2); c.box((0, -1.12, .33), (.44, .36, .24), 'iron', r=.04, name='eng2', den=.3); c.tube([(-TR, RY, R), (TR, RY, R)], .028, 'iron', name='axle', lod=1, den=.3)
    for x in (-.30, .30): c.tube([(x, -.45, .33), (x, RY, .22)], .025, 'chassis', name='arm', den=.3)
    c.tube([(.2, -1.1, .27), (.26, -1.3, .27), (.30, -1.52, .27)], .02, 'iron', n=7, name='pipe', den=.3)
    c.box((0, .03, .52), (.62, .34, .32), 'paint', r=.02, name='dbox', lod=1, den=.5); seat(c, (0, .02, .735), .66, 'seat', .28, 8, .38, head=False, base=False, th=.10, lod=1)
    c.box((0, -.86, .50), (1.10, .42, .27), 'plastic', name='pbox', lod=1, den=.3); seat(c, (0, -.84, .70), 1.10, 'seat', .56, 12, .48, head=False, base=False, th=.13, lod=1)
    for x in (-.28, .0, .28): c.box((x, -.66, .705), (.012, .16, .135), 'cloth2', name='pipe1', lod=0, den=.3)
    # canvas roof on a tube frame, windscreen
    K = pt_front(Band(lambda y, z: .585 - .05 * sstep(1.0, 1.7, z) + 0 * y, lambda x, z: .845 - .36 * (z - 1.03) - .30 * x**2, lambda x, z: -1.335 + .12 * (z - 1.0) + .12 * x**2, lambda z: .845 - .36 * (z - 1.03) - .22, lambda z: -1.34 + .12 * (z - 1.0) + .16, .40, .42, lambda x, y: 1.665 + .02 * np.cos(np.clip((y + .3) / 1.1, -1, 1) * 1.5), r=.06, zref=1.3, end=80))
    ws = K.frontv(fpoly([(0, 1.10), (.485, 1.10, .04), (.455, 1.545, .05), (0, 1.545)])); fr = K.strip(0, K.k[2], 1.06, 1.575)
    c.panel(K, fr.difference(ws), 'black', name='wsf', gap=0, thick=.03, bevel=.006, lod=2); c.panel(K, ws, 'glass', 'Glass', off=-.01, gap=0, edge=False, lod=2)
    for x in (-.20, .08): wiper(c, K, x, 1.115, x + .20, 1.34)
    top = Cap(K, [(0, -.3, 1.745), (.30, -.3, 1.725), (0, .3, 1.725), (0, -1.0, 1.725)]); K.feat = None
    c.panel(top, top.foot, 'cloth', name='canvast', gap=0, edge=False, lod=2); c.panel(top, top.foot, 'inner', name='canvasi', off=-.012, gap=0, edge=False, flip=True, den=.2, lod=1, share=True)
    rw = K.rearv(rrect(0, 1.36, .66, .24, .06)); K_s = K.side
    sk = K.all(1.565).union(K_s(fpoly([(-.52, 1.60), (-.66, 1.30, .3), (-.80, .978), (-1.6, .978), (-1.6, 1.60)]))).union(K.strip((K.k[3] + K.k[4]) / 2, K.k[5], .978))
    c.panel(K, sk.difference(rw), 'cloth', name='canvas', gap=0, thick=.006, bevel=.002, lod=2); c.panel(K, sk.difference(rw), 'inner', name='canvass', off=-.01, gap=0, edge=False, flip=True, den=.2, lod=1, share=True)
    c.panel(K, rw, 'glass', 'Glass', name='rwin', off=-.002, gap=0, edge=False, lod=2); seal(c, K, rw, .02, off=.004, look='cloth2')
    c.panel(K, K.strip(0, K.k[5], 1.560, 1.590), 'cloth2', name='trim', off=.005, gap=0, thick=.006, lod=1)
    for y0, y1, x0, x1, z0 in ((-.40, -.42, .572, .520, .42),): c.tube([(x0, y0, z0), (x1, y1, 1.62)], .014, 'black', n=6, mirror=True, name='post', lod=1, den=.4)
    c.tube([(.575, -.40, .80), (.585, -.46, .98), (.56, -.62, 1.02), (.55, -1.05, 1.02)], .015, 'chrome', n=6, mirror=True, name='arm2', lod=0, den=.4)
    tl_ = [K.P(np.array([q]), np.array([1.562]))[0] + K.N(np.array([q]), np.array([1.562]))[0] * .012 for q in np.arange(.03, K.k[5], .062 if c.lod == 0 else 9)]
    tassels(c, tl_); tassels(c, [p * [-1, 1, 1] for p in tl_])
    # controls: handlebar, dash pod, fork
    c.pivots['SteeringWheel'] = (0, .66, 1.0); H = 'SteeringWheel'
    c.tube([(-.33, .47, 1.0), (-.24, .56, 1.03), (-.08, .64, 1.0), (.08, .64, 1.0), (.24, .56, 1.03), (.33, .47, 1.0)], .012, 'steel', H, n=6, name='hb', lod=0)
    for x in (-1, 1): c.tube([(x*.33, .47, 1.0), (x*.24, .558, 1.028)], .019, 'black', H, n=8, name='grip', lod=0); c.tube([(x*.21, .60, 1.04), (x*.34, .55, 1.03)], .006, 'steel', H, n=4, name='lever', lod=0)
    c.box((0, .71, 1.0), (.62, .16, .10), 'dash', r=.03, name='dash', lod=1); c.box((0, .635, 1.035), (.16, .05, .11), 'black', r=.02, rot=rotx(-20), name='gauge', lod=0)
    F = 'Fork_Front'; c.pivots[F] = (0, .90, .55); c.tube([(0, .80, .92), (0, .92, .52)], .03, 'black', F, n=8, name='stem', lod=1)
    c.tube([(0, .92, .52), (.085, .95, .47), (.085, FY, R)], .018, 'iron', F, n=7, mirror=True, name='leg', lod=1); c.box((0, .925, .50), (.20, .07, .05), 'iron', F, r=.01, name='yoke', lod=0)
    c.tube([(.085, .985, .27), (.085, .955, .44)], .027, 'steel', F, n=8, mirror=True, name='spring', lod=0); guard(c, FY, R, .245, .165, -8, 150, 'paint', F, 'fguard', lod=1)
    c.tube([(-.10, FY, R), (.10, FY, R)], .010, 'steel', F, n=6, name='axf', lod=0)
    # mirrors with ribbons, roof side lights
    for x in (1, -1):
        c.tube([(x*.50, .60, 1.10), (x*.62, .66, 1.18), (x*.66, .66, 1.28)], .008, 'chrome', n=5, name='mst', lod=0); c.put('Body', 'chrome', c.geo_lathe([(.0005, -.02), (.05, -.012), (.062, .0), (.058, .012), (.0005, .012)], 16, 40), at=(x*.66, .66, 1.32), rot=rotz(-90), name='mir', lod=1)
        for k, l in enumerate(('cloth', 'cloth2', 'cloth3')): c.box((x*(.655 + .008*k), .655 + .012*k, 1.20), (.004, .014, .15), l, name='rib', rot=rotx(6*k - 6), lod=0)
    smallwheel(c, R, .115, .118, 'WheelF', 'w_f'); smallwheel(c, R, .125, .118, 'WheelB', 'w_b')
def art(d):
    """painted boards: rows of diamonds and clover, our own pattern; a friendly line of text"""
    from carsb_out import lin
    P = d['pos']; y, z = P[..., 1], P[..., 2]; b = d['part']('board'); a = d['alb']; u = (y + .90) / .10; v = (z - .825) / .10
    fu = np.abs(u - np.round(u)); k = fu + np.abs(v); a[b & (k < .46)] = lin((.60, .13, .10)); a[b & (k < .28)] = lin((.92, .80, .45)); a[b & (k < .13)] = lin((.06, .32, .36))
    e = b & (np.abs(np.abs(v) - .82) < .10); a[e] = lin((.06, .32, .36)); e = b & (np.abs(np.abs(v) - .62) < .05); a[e] = lin((.60, .13, .10))
    n = d['part']('npanel'); k = np.hypot((y - .66), (z - .72)); th = np.arctan2(z - .72, y - .66); a[n & (k < .085 * (.55 + .45 * np.abs(np.cos(1.5 * (th - math.pi / 2)))))] = lin((.06, .32, .36)); a[n & (np.abs(k - .105) < .006)] = lin((.60, .13, .10))
    c = d['part']('canvas'); s = c & d['look']('cloth') & (np.mod(np.abs(P[..., 0]) * 1.0 + .06, .24) < .035) & (z > 1.60); a[s] = lin((.80, .66, .40))
    rear_text(d, d['part']('canvas'), 'على مهلك', 1.13, .13, (.93, .84, .58))
def main(mode, views=(), **k):
    from carsb_out import build
    red = {'paint': (.52, .09, .07), 'cloth': (.09, .22, .30), 'seat': (.10, .10, .11), 'cloth3': (.62, .14, .10)}
    build('TukTuk', body, wheels=WHEELS, quick=mode == 'quick', art=art, **k, wear=dict(region='delta', dust=.55, mud=.55, rust=.35, bleach=.25, wheels=[(FY, R), (RY, R)]),
          variants=[('', art, {}, {}), ('Red', art, red, {})],
          info=dict(maker='Madarik Cars', makerAr='مدارك للسيارات', model='T-3', modelAr='ت-3', seats=4, massEmptyKg=380, massFullKg=760, extraNodes=dict(Fork_Front='front fork and mudguard, turn about its local up axis with the steering; SteeringWheel is a handlebar')),
          anchors=dict(Driver=(0, .0, .80), CabCam=(0, -.05, 1.42), Exit=(-1.2, .2, 0), Exhaust=(.30, -1.53, .27), Hitch=(0, -1.45, .30)), cols=[('Body', (0, -.12, .62), (1.26, 2.5, .60)), ('Cab', (0, -.32, 1.36), (1.16, 2.0, .74))])
    return dict(id='TukTuk', L=LEN, W=1.35, zc=ZC, scale=1.18)
if __name__ == '__main__': from carsb_out import run; run(main)
