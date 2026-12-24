"""Boxy older sedan, our own Barseem S-4: upright cabin, slotted centre mask between square lamps, one crease under the handles. Plain and two taxi liveries of our own."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from carsb_auto import *
FY, RY, TR, R = 1.30, -1.27, .705, .310
WHEELS = {'Front_R': (TR, FY, R), 'Front_L': (-TR, FY, R), 'Back_R': (TR, RY, R), 'Back_L': (-TR, RY, R)}; LEN, ZC = 4.4, .70
PR = dict(FY=FY, RY=RY, TR=TR, R=R, arch=.365, z0=.235, z1=0,
  sec=pch([.2, .30, .50, .715, .735, .80, .92, 1.0], [.790, .815, .838, .846, .832, .830, .818, .80]), plan=lambda y: .045 * np.clip(np.abs(y + .1) / 2.1, 0, 1.2) ** 3.0,
  yf=pch([.2, .40, .60, .80, .95], [2.10, 2.15, 2.165, 2.13, 2.09]), yr=pch([.2, .40, .62, .90, 1.0], [-2.10, -2.15, -2.165, -2.13, -2.11]), top=pch([-2.2, -1.5, -.4, .9, 1.7, 2.2], [.915, .935, .930, .915, .885, .850]),
  bowF=.09, bowR=.08, cF=.13, cR=.14, xA=.68, xR=.67, rT=.045, end=70, rows=(.70, .717, .735, .755), flare=.010, deck=[(0, 1.5, .925), (0, .95, .950), (0, 2.0, .888), (.45, 1.5, .918), (0, -1.8, .958), (0, -2.05, .945)],
  gf=pch([.85, .93, 1.36, 1.5], [1.04, .95, .435, .30]), gr=pch([.85, .93, 1.36, 1.5], [-1.50, -1.45, -1.09, -.99]), gw=lambda y, z: .770 - .30 * np.clip(z - .92, 0, 1) - .035 * np.clip(np.abs(y + .3) / 1.2, 0, 1.3) ** 3,
  gbF=.16, gbR=.14, gcF=.13, gcR=.12, gxA=lambda z: .625 - .25 * (z - .92), gxR=lambda z: .62 - .25 * (z - .92), gtop=lambda y: 1.392 - .012 * ((np.asarray(y) + .3) / .9) ** 2, grT=.050, gz=1.0, gz0=.88,
  roof=[(0, -.3, 1.435), (0, .25, 1.425), (0, -.9, 1.420), (.32, -.3, 1.428)],
  ws=fpoly([(0, .955), (.668, .955, .03), (.590, 1.335, .05), (0, 1.335)]), bl=fpoly([(0, .975), (.640, .975, .04), (.575, 1.325, .05), (0, 1.325)]),
  bonnet=fpoly([(-.66, 1.035, .03), (.66, 1.035, .03), (.655, 3), (-.655, 3)]), boot=fpoly([(-.64, -1.56, .04), (.64, -1.56, .04), (.63, -3), (-.63, -3)]), cab=(-1.40, .95), frame='paint', trim='chrome',
  doors=[dict(n='F', lo=fpoly([(-.115, .285, .03), (.845, .285, .03), (.845, 2), (-.115, 2)]), up=fpoly([(-.115, .90), (.86, .90), (.355, 1.350, .03), (-.115, 1.350, .01)]), win=fpoly([(-.085, .955, .015), (.745, .955, .02), (.345, 1.322, .03), (-.085, 1.322, .015)]),
              posts=[fpoly([(.452, .955), (.472, .955), (.472, 1.3), (.452, 1.3)]).intersection(sbox(0, .95, 2, 1.20))], handle=(-.02, .815)),
         dict(n='R', lo=fpoly([(-1.02, .285, .03), (-.13, .285, .03), (-.13, 2), (-1.02, 2)]), up=fpoly([(-.13, .90), (-.13, 1.350, .01), (-.86, 1.350, .05), (-1.05, 1.06, .1), (-1.05, .90)]), win=fpoly([(-.16, .955, .015), (-.16, 1.322, .015), (-.835, 1.322, .05), (-1.005, 1.05, .08), (-1.005, .955, .02)]),
              posts=[sbox(-.80, .955, -.78, 1.322)], handle=(-.92, .815))])
def body(c, extra=True):
    c.look('paint', (.70, .69, .63)); c.look('seat', (.27, .235, .20)); a = auto(c, PR); B = a.B; F, Rv = B.frontv, B.rearv
    # face: a recessed mask, two square lamps close to a tall slotted centre, amber on the corners
    face = F(fpoly([(0, .555), (.70, .555, .02), (.70, .765, .02), (0, .765)])); lampo = F(rrect(.425, .660, .285, .165, .035)); amb = F(rrect(.752, .660, .10, .165, .02)); cen = F(sbox(0, .5, .245, .80))
    a.cutB += [face, amb]; a.holes = [face]
    c.panel(B, face, 'black', name='maskb', off=-.06, gap=0, edge=False, lod=1, den=.3)
    c.panel(B, face.difference(lampo).difference(cen), 'plastic', name='mask', off=-.012, gap=.002, thick=.05, bevel=.005, lod=1)
    c.panel(B, cen.intersection(face).difference(F(unary_union([rrect(x, .660, .022, .150, .008) for x in np.arange(.022, .22, .0425)]))), 'paint', name='centre', off=.010, gap=.004, thick=.05, bevel=.006, lod=1)
    frame(c, B, lampo, .010, 'chrome', off=-.004, depth=.05); lens(c, B, lampo.buffer(-.010), 'head', 'Lamp_Head_?', off=-.008)
    for x in (.362, .488): q = B._pt(x, .660); p, n = B.P(*q)[0], B.N(*q)[0]; bowl(c, p - n * .022, [n[0] * .2, 1, 0], .058)
    lens(c, B, amb, 'amber', 'Lamp_Ind_F?', off=.002, thick=.03); badge(c, B, 0, .805, .055, off=.002)
    # tail: two-row lamps, plate recess on the boot
    tl = Rv(rrect(.585, .675, .245, .165, .02)); rec = Rv(rrect(0, .665, .56, .20, .03)); a.cutB += [tl, rec]; a.holes += [tl, rec]
    c.panel(B, tl, 'black', name='tlb', off=-.03, gap=0, edge=False, lod=1, den=.3); frame(c, B, tl, .010, 'chrome', off=.004, depth=.05)
    ti = tl.buffer(-.010)
    for x0, x1, z0, z1, k, o in ((0, 9, .682, .9, 'tail', 'Lamp_Tail_?'), (.60, 9, .3, .678, 'amber', 'Lamp_Ind_R?'), (0, .596, .3, .678, 'white', 'Lamp_Reverse')): lens(c, B, ti.intersection(Rv(sbox(x0, z0, min(x1, 1), z1))), k, o, off=.004, thick=.02)
    g = Rv(rrect(.36, .79, .10, .02, .006)); lens(c, B, g, 'tail', 'Lamp_Brake_?', off=.006)
    c.panel(B, rec, 'paint', name='recess', off=-.022, gap=0, edge=False, lod=1); seal(c, B, rec, .006, look='paint', off=-.001)
    plate(c, (0, float(PR['yr'](.665)) + .014, .665), (0, -1, 0), 'Plate_Rear'); c.box((0, float(PR['yr'](.79)) - .006, .782), (.50, .02, .016), 'chrome', r=.006, name='bootbar', lod=0)
    a.cutB.append(Rv(sbox(0, .585, .640, .589))) # boot shut line
    a.shell()
    # slim metal bumpers with rubber strip and corners
    for v, nm, yy in ((lambda z0, z1: B.strip(0, (B.k[2] + B.k[1]) / 2, z0, z1).union(a.S(sbox(FY + .405, z0, 3, z1))), 'bf', 1), (lambda z0, z1: B.strip((B.k[3] + B.k[4]) / 2, B.k[5], z0, z1).union(a.S(sbox(-3, z0, RY - .405, z1))), 'br', -1)):
        c.panel(B, v(.425, .525), 'chrome', name=nm, off=.060, gap=0, thick=.045, bevel=.014, lod=2); c.panel(B, v(.460, .492), 'black', name=nm + 'r', off=.070, gap=0, thick=.014, bevel=.005, lod=1)
        for x in (.38,): yq = float(PR['yf' if yy > 0 else 'yr'](.47)); c.box((x, yq + yy * .02, .47), (.05, .09, .07), 'chassis', name=nm + 'b', mirror=True, lod=0); c.box((x, yq + yy * .055, .485), (.055, .05, .15), 'black', r=.018, name=nm + 'o', mirror=True, lod=0)
    plate(c, (0, float(PR['yf'](.33)) + .012, .345), (0, 1, 0), 'Plate_Front', .36, .14)
    c.panel(B, F(unary_union([rrect(x, .335, .13, .03, .01) for x in (.32, .48)])), 'black', name='vent', off=.0015, gap=0, edge=False, lod=0)
    # side strip, arch lips, drip rail, cowl grille, mirrors, wipers, aerial
    ar = a.arch(.40); c.panel(B, a.S(sbox(-1.95, .595, 1.95, .628).difference(ar)).difference(unary_union([a.S(sbox(y - .005, .5, y + .005, .7)) for y in (.845, -.1225, -1.02)])), 'black', name='strip', off=.010, gap=0, thick=.012, bevel=.003, lod=0, tol=2)
    c.panel(a.G, a.G.strip(a.G.k[1], a.G.k[4], 1.356, 1.370), 'chrome', name='rail', off=.012, gap=0, thick=.014, bevel=.003, lod=0, tol=2)
    c.panel(a.D, rrect(0, .995, 1.10, .035, .01), 'black', name='cowl', off=.002, gap=0, edge=False, lod=0)
    mirror(c, (.765, .70, .955), (.15, .05, .095), .05, 'black', 'Door_F?', r=.02); wipers(c, a, .965, .42)
    c.tube([(.70, 1.12, .90), (.71, 1.08, 1.30), (.715, 1.06, 1.52)], .0035, 'steel', n=3, name='aer', lod=0)
    cabin(c, a, floor=.27, dash_y=.70, dash_z=.80, seat_z=.47, fseat=-.02, rseat=-.86, steer=(-.35, .44, .79)); under(c, a, .235)
    wheel(c, R, .175, .180, 'slots', dish=.030, hubr=.048, nut=4, cap='chrome')
def art_plain(d): pass
def _checks(d, m, z0, n, s, rgb):
    P = d['pos']; k = (np.floor((P[..., 1] + 9) / s) + np.floor((P[..., 2] - z0) / s)) % 2 < 1; d['alb'][m & (P[..., 2] > z0) & (P[..., 2] < z0 + n * s) & k] = lin_(rgb)
def lin_(c): from carsb_out import lin; return lin(c)
SIDE = ('shell', 'door'); WHITE, INK = (.90, .89, .84), (.07, .10, .12)
def art_delta(d):
    """Delta village taxi: deep green body, cream wings and roof line, a band of clover diamonds"""
    P = d['pos']; y, z = P[..., 1], P[..., 2]; pt = d['look']('paint'); m = d['part'](*SIDE) & pt; a = d['alb']; cr = lin_((.88, .82, .66))
    a[pt] = lin_((.07, .27, .20)); a[pt & (d['part']('roof', 'green', 'dfr'))] = cr; a[m & (y > 1.0 - (z - .3) * .25) & d['part']('shell')] = cr; a[pt & d['part']('bonnet', 'deck') & (y > 0)] = cr; a[m & (y < -1.42 + (z - .3) * .25) & d['part']('shell')] = cr; a[pt & d['part']('boot', 'deck') & (y < -1)] = cr
    u = (y + 5) / .11; fu = np.abs(u - np.round(u)); v = (z - .775) / .11; b = m & (np.abs(v) < .34) & (y < .95) & (y > -1.10) & (np.abs(d['nrm'][..., 0]) > .5); a[b] = cr; a[b & (fu + np.abs(v) < .30)] = lin_((.72, .36, .10))
    side_text(d, m & d['part']('doorF'), 'أجرة', .37, .47, .15, (.90, .84, .68)); d['tint'][m] = 0
def art_najd(d):
    """Najd town taxi: pearl body with a teal wave and amber checks low on the doors"""
    P = d['pos']; y, z = P[..., 1], P[..., 2]; pt = d['look']('paint'); m = d['part'](*SIDE) & pt; a = d['alb']; a[pt] = lin_((.87, .86, .82))
    h = .40 + .10 * np.sin((y + .3) * 1.5); a[m & (z < h) & (np.abs(d['nrm'][..., 0]) > .4)] = lin_((.05, .36, .38)); a[m & (np.abs(z - h - .018) < .009) & (np.abs(d['nrm'][..., 0]) > .4)] = lin_((.82, .52, .12))
    s = .045; k = (np.floor((y + 9) / s) + np.floor((z - .752) / s)) % 2 < 1; b = m & (z > .752) & (z < .752 + 2 * s) & (np.abs(d['nrm'][..., 0]) > .5) & (y < .95) & (y > -1.10); a[b & k] = lin_((.05, .36, .38))
    side_text(d, m & d['part']('doorR'), 'تاكسي', -.55, .665, .13, (.05, .36, .38)); d['tint'][m] = 0
def taxi(c):
    """same car plus the roof sign (own node, own texture area)"""
    body(c)
def main(mode, views=(), **k):
    from carsb_out import build
    build('SedanBoxy', body, wheels=WHEELS, quick=mode == 'quick', **k, wear=dict(region='najd', dust=.60, mud=.12, rust=.55, bleach=.55, wheels=[(FY, R), (RY, R)]),
          variants=[('', art_plain, {}, {}), ('TaxiDelta', art_delta, {}, dict(region='delta', mud=.4, rust=.5, bleach=.3)), ('TaxiNajd', art_najd, {}, dict(rust=.2, bleach=.3, dust=.45))],
          info=dict(maker='Barseem', makerAr='برسيم', model='S-4', modelAr='س-4', seats=5, massEmptyKg=1020, massFullKg=1480, extraNodes=dict(TaxiSign='roof sign, show it only with the taxi liveries')),
          anchors=dict(Driver=(-.36, -.08, .54), CabCam=(-.36, -.13, 1.14), Exit=(-1.45, .2, 0), Exhaust=(.45, -2.20, .265), Hitch=(0, -2.2, .38)), cols=[('Body', (0, 0, .58), (1.68, 4.34, .68)), ('Cab', (0, -.32, 1.16), (1.36, 1.9, .52))])
    return dict(id='SedanBoxy', L=LEN, W=1.70, zc=ZC)
if __name__ == '__main__': from carsb_out import run; run(main)
