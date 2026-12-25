"""Large Najd SUV, our own Madarik Cars D-Safar: two-box body, barred frame face with upright lamps, forward-leaning rear pillar, roof basket."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from carsb_auto import *
FY, RY, TR, R = 1.41, -1.41, .800, .400
WHEELS = {'Front_R': (TR, FY, R), 'Front_L': (-TR, FY, R), 'Back_R': (TR, RY, R), 'Back_L': (-TR, RY, R)}; LEN, ZC = 4.9, .92
KW = fpoly([(-1.30, 1.21, .04), (-1.17, 1.665, .05), (-2.03, 1.665, .07), (-2.10, 1.21, .06)])
PR = dict(FY=FY, RY=RY, TR=TR, R=R, arch=.475, z0=.40, liplook='plastic', lipw=.055, lipo=.022, flare=0,
  sec=pch([.35, .50, .72, .955, .980, 1.06, 1.2], [.890, .918, .938, .944, .925, .920, .905]), plan=lambda y: .055 * np.clip(np.abs(y + .1) / 2.35, 0, 1.2) ** 3.2,
  yf=pch([.35, .55, .85, 1.02, 1.2], [2.31, 2.35, 2.355, 2.31, 2.25]), yr=pch([.35, .55, .85, 1.1, 1.3], [-2.37, -2.41, -2.415, -2.39, -2.37]), top=pch([-2.5, -1.0, .9, 1.8, 2.4], [1.150, 1.150, 1.135, 1.105, 1.060]),
  bowF=.12, bowR=.05, bowF4=.03, cF=.20, cR=.15, xA=.72, xR=.76, rT=.065, end=74, rows=(.94, .957, .980, 1.0), deck=[(0, 1.75, .030, 1), (.42, 1.75, .032, 1), (0, 1.25, .026, 1), (.42, 1.25, .030, 1)],
  gf=pch([1.05, 1.15, 1.72, 1.95], [1.17, 1.06, .53, .32]), gr=pch([1.05, 1.15, 1.72, 1.95], [-2.355, -2.340, -2.235, -2.18]), gw=lambda y, z: .858 - .20 * np.clip(z - 1.12, 0, 1) - .035 * np.clip(np.abs(y + .7) / 1.7, 0, 1.2) ** 3,
  gbF=.15, gbR=.05, gcF=.15, gcR=.13, gxA=lambda z: .685 - .17 * (z - 1.12), gxR=lambda z: .70 - .17 * (z - 1.12), gtop=lambda y: 1.765 - .014 * ((np.asarray(y) + .8) / 1.4) ** 2, grT=.065, gz=1.2, gz0=1.09,
  roof=[(0, -.8, .035, 1), (0, .1, .030, 1), (0, -1.7, .030, 1), (.42, -.8, .026, 1), (.42, -1.7, .022, 1)],
  ws=fpoly([(0, 1.185), (.745, 1.185, .04), (.665, 1.700, .06), (0, 1.700)]), bonnet=fpoly([(-.72, 1.20, .04), (.72, 1.20, .04), (.70, 3), (-.70, 3)]), cab=(-2.25, 1.10), frame='black', trim='black', handle='paint',
  doors=[dict(n='F', lo=fpoly([(-.06, .46, .04), (.955, .46, .04), (.955, 2), (-.06, 2)]), up=fpoly([(-.06, 1.11), (.975, 1.11), (.455, 1.705, .05), (-.06, 1.705, .01)]), win=fpoly([(-.025, 1.185, .02), (.86, 1.185, .03), (.445, 1.668, .04), (-.025, 1.668, .02)]),
              posts=[sbox(.60, 1.18, .625, 1.44)], handle=(.055, 1.045)),
         dict(n='R', lo=fpoly([(-1.13, .46, .04), (-.075, .46, .04), (-.075, 2), (-1.13, 2)]), up=fpoly([(-.075, 1.11), (-.075, 1.705, .01), (-1.085, 1.705, .02), (-1.22, 1.24, .03), (-1.215, 1.11)]), win=fpoly([(-.11, 1.185, .02), (-.11, 1.668, .02), (-1.05, 1.668, .03), (-1.175, 1.24, .05), (-1.165, 1.185, .02)]),
              handle=(-.955, 1.045))], fixed=[KW])
def body(c):
    c.look('paint', (.80, .78, .71)); c.look('seat', (.36, .31, .25)); c.look('wheelpaint', (.56, .56, .55), .7, .55)
    a = auto(c, PR); B, G = a.B, a.G; F, Rv = B.frontv, B.rearv; Q = B.k
    # face: one rounded frame holds four thick bars and the upright lamps
    fr = F(rrect(0, .855, 1.66, .270, .075)); lampo = F(rrect(.690, .855, .215, .215, .045)); gr = F(rrect(0, .855, 1.10, .205, .04)); a.cutB += [fr]; a.holes = [fr]
    c.panel(B, fr, 'black', name='maskb', off=-.07, gap=0, edge=False, lod=1, den=.3)
    c.panel(B, fr.difference(gr).difference(lampo), 'plastic', name='frame0', off=.012, gap=.003, thick=.07, bevel=.010, lod=1); seal(c, B, fr, .014, look='chrome', off=.016)
    for z in (.782, .831, .880, .929): c.panel(B, F(rrect(0, z, 1.11, .030, .008)), 'paint', name='bar', off=.006, gap=0, thick=.035, bevel=.007, lod=1)
    for x in (.18, .54): c.panel(B, F(sbox(x - .009, .755, x + .009, .955)), 'black', name='barv', off=-.008, gap=0, thick=.03, lod=0)
    c.panel(B, F(circ(0, .855, .058, 20)), 'black', name='ringk', off=.017, gap=0, thick=.03, lod=0, tol=2)
    c.panel(B, F(circ(0, .855, .052, 20).difference(circ(0, .855, .040, 20))), 'chrome', name='ring', off=.020, gap=0, thick=.012, lod=0, tol=2); c.box((0, 2.371, .855), (.082, .010, .015), 'chrome', rot=roty(-38), name='ringbar', lod=0)
    for z, r in ((.905, .042), (.810, .042)): q = B._pt(.678, z); p, n = B.P(*q)[0], B.N(*q)[0]; bowl(c, p - n * .020, [n[0] * .3, 1, 0], r)
    lens(c, B, inset(B, lampo.intersection(F(sbox(0, 0, .752, 2))), .004), 'head', 'Lamp_Head_?', off=.002); lens(c, B, inset(B, lampo.intersection(F(sbox(.756, 0, 2, 2))), .004), 'amber', 'Lamp_Ind_F?', off=.002)
    # tail: upright stacks on the corners, one-piece tailgate
    tl = Rv(rrect(.835, .905, .115, .420, .03)); tg = Rv(fpoly([(0, .665), (.735, .665, .05), (.735, 3), (0, 3)])); a.cutB += [tl, tg]; a.holes += [tl, tg.buffer(-.03)]
    c.panel(B, tl, 'black', name='tlb', off=-.03, gap=0, edge=False, lod=1, den=.3); frame(c, B, tl, .009, 'black', off=.006, depth=.05); ti = inset(B, tl, .009)
    for z0, z1, k, o in ((.925, 1.3, 'tail', 'Lamp_Tail_?'), (.80, .921, 'amber', 'Lamp_Ind_R?'), (.4, .796, 'white', 'Lamp_Reverse')): lens(c, B, ti.intersection(Rv(sbox(.5, z0, 1, z1))), k, o, off=.010, thick=.03)
    up = G.rearv(fpoly([(0, 1.09), (.725, 1.09), (.665, 1.715, .05), (0, 1.715)])); bl = G.rearv(fpoly([(0, 1.225), (.665, 1.225, .05), (.605, 1.660, .06), (0, 1.660)])); T = 'Tailgate'; a.cutG.append(up)
    c.pivots[T] = (0, -2.235, 1.70); c.panel(B, tg, 'paint', T, name='tg', thick=.03); c.panel(G, up.difference(bl), 'paint', T, name='tgu', thick=.03); c.panel(G, bl, 'glass', T + '_Glass', name='bl', off=-.004, gap=.002, edge=False, lod=2); seal(c, G, bl, .02, obj=T)
    c.panel(B, tg.buffer(-.02), 'inner', T, name='tgc', off=-.05, gap=0, edge=False, flip=True, lod=0, den=.3, share=True, tol=3); c.panel(B, tg.buffer(-.02), 'black', T, name='tgb', off=-.026, gap=0, edge=False, lod=0, den=.05, share=True, tol=3)
    c.panel(B, Rv(rrect(0, 1.03, .62, .05, .015)), 'plastic', T, name='tgh', off=.022, gap=0, thick=.024, lod=1); plate(c, (0, float(PR['yr'](.86)) - .004, .87), (0, -1, 0), 'Plate_Rear'); g = G.rearv(rrect(0, 1.69, .26, .022, .008)); lens(c, G, g, 'tail', 'Lamp_Brake', off=.008)
    a.shell()
    # bumpers, skid plate, steps, hooks
    A_ = a.S(a.arch(.505)); f0 = lambda z0, z1: B.strip(0, (Q[1] + Q[2]) / 2, z0, z1).union(a.S(sbox(FY + .1, z0, 3, z1))).difference(A_); r0 = lambda z0, z1: B.strip((Q[3] + Q[4]) / 2, Q[5], z0, z1).union(a.S(sbox(-3, z0, RY - .1, z1))).difference(A_)
    for f, nm in ((f0, 'bf'), (r0, 'br')):
        c.panel(B, f(.515, .665), 'paint', name=nm, off=.050, gap=0, thick=.09, bevel=.018, lod=2); c.panel(B, f(.395, .508), 'plastic', name=nm + 'l', off=.032, gap=0, thick=.07, bevel=.015, lod=2)
    c.panel(B, F(rrect(0, .455, .92, .075, .02)), 'black', name='intake', off=.034, gap=0, thick=.004, lod=0); c.panel(B, F(rrect(.60, .585, .17, .070, .02)), 'black', name='fogb', off=.052, gap=0, thick=.004, lod=0)
    g = F(circ(.60, .585, .026, 14)); lens(c, B, g, 'white', 'Body', name='fog', off=.056, lod=0); c.box((0, 2.24, .40), (.70, .20, .03), 'steel', r=.01, rot=rotx(18), name='skid', lod=1)
    for x in (-.42, .42): c.tube([(x, 2.33, .455), (x, 2.43, .455), (x, 2.43, .425), (x, 2.36, .425)], .009, 'cloth', n=5, name='hook', lod=0)
    plate(c, (0, 2.408, .590), (0, 1, 0), 'Plate_Front', .36, .13); c.panel(B, Rv(rrect(.62, .59, .12, .035, .01)), 'tail', name='refl', off=.053, gap=0, thick=.006, lod=0)
    c.box((.925, 0, .435), (.16, 1.74, .045), 'plastic', r=.015, name='step', mirror=True, lod=1); 
    for y in (-.6, .6): c.box((.85, y, .42), (.12, .05, .04), 'black', name='stepb', mirror=True, lod=0)
    c.panel(B, a.S(sbox(-.90, .655, .93, .715)).difference(unary_union([a.S(sbox(-.072, .6, -.063, .8))])), 'plastic', name='strip', off=.014, gap=0, thick=.016, bevel=.005, lod=1, tol=2)
    for y in (FY - .52, RY - .49): c.box((TR + .02, y, .34), (.24, .012, .22), 'rubber', name='flap', mirror=True, lod=0)
    # roof rails, basket with sleeping rolls, snorkel, mirrors, wipers
    for x in (.62,):
        c.tube([(x, .20, 1.745), (x, .12, 1.80), (x, -1.95, 1.80), (x, -2.03, 1.735)], .014, 'black', n=6, mirror=True, name='rail', lod=1)
    zr = 1.835
    for y in np.linspace(.0, -1.35, 6): c.tube([(-.62, y, zr), (.62, y, zr)], .011, 'black', n=4, name='rk', lod=0)
    c.tube([(-.62, 0, zr + .09), (.62, 0, zr + .09), (.62, -1.35, zr + .09), (-.62, -1.35, zr + .09)], .013, 'black', n=6, closed=True, name='rk2', lod=1)
    for x in (-.62, .62):
        for y in (0, -.45, -.9, -1.35): c.tube([(x, y, 1.80), (x, y, zr + .09)], .010, 'black', n=4, name='rk3', lod=0)
    for y, k in ((-.30, 'cloth2'), (-.56, 'cloth')): c.tube([(-.52, y, zr + .11), (-.48, y, zr + .11), (.48, y, zr + .11), (.52, y, zr + .11)], [.09, .115, .115, .09], k, n=12, name='roll', lod=1); [c.tube([(x + .0, y + .118 * math.cos(q), zr + .11 + .118 * math.sin(q)) for q in np.linspace(0, 2 * math.pi, 9)[:-1]], .007, 'wood', n=3, closed=True, name='rope', lod=0) for x in (-.3, .3)]
    c.box((.18, -1.02, zr + .10), (.70, .40, .19), 'plastic', r=.03, name='chest', lod=1)
    c.tube([(.905, 1.32, .98), (.915, 1.18, 1.08), (.875, .98, 1.22), (.800, .52, 1.72), (.795, .49, 1.84)], .032, 'black', n=8, name='snork', lod=1); c.box((.795, .50, 1.88), (.09, .13, .09), 'black', r=.02, name='snorkh', lod=1)
    c.panel(a.D, rrect(0, 1.135, 1.20, .05, .01), 'black', name='cowl', off=.002, gap=0, edge=False, lod=0); mirror(c, (.855, .80, 1.19), (.20, .08, .17), .06, 'plastic', 'Door_F?', r=.035); wipers(c, a, 1.195, .50, (-.60, .02), .18)
    cabin(c, a, floor=.50, dash_y=.76, dash_z=1.05, seat_z=.76, fseat=.02, rseat=-.84, back=.62, steer=(-.40, .48, 1.05), third=-1.72); under(c, a, .36, pipe=.55)
    wheel(c, R, .245, .235, 'spoke6', dish=.040, hubr=.055, nut=6, cap='plastic', n=30)
def art(d):
    """sand lower body, and a woven-stripe band of our own on the rear wing"""
    P = d['pos']; y, z = P[..., 1], P[..., 2]; m = d['look']('paint') & (np.abs(d['nrm'][..., 0]) > .35); a = d['alb']
    from carsb_out import lin
    low = d['look']('paint') & (z < .66); a[low] = lin((.58, .50, .37)); b = m & (z > .80) & (z < .90) & (y < -.98) & (y > -2.2); u = np.mod((y + 9) / .055, 1); v = (z - .80) / .10
    k = np.abs(u - .5) * 2; a[b & (k < 1 - np.abs(v - .5) * 2)] = lin((.50, .16, .11)); a[b & ((v < .08) | (v > .92))] = lin((.12, .11, .10))
def main(mode, views=(), **k):
    from carsb_out import build
    build('SuvLarge', body, wheels=WHEELS, quick=mode == 'quick', art=art, **k, wear=dict(region='najd', dust=.6, mud=.12, rust=.12, bleach=.4, wheels=[(FY, R), (RY, R)]),
          variants=[('', art, {}, {}), ('Night', art, {'paint': (.13, .15, .16)}, {})], info=dict(maker='Madarik Cars', makerAr='مدارك للسيارات', model='D-Safar', modelAr='سفر', seats=7, massEmptyKg=2250, massFullKg=3000),
          anchors=dict(Driver=(-.40, -.05, .84), CabCam=(-.40, -.10, 1.46), Exit=(-1.6, .3, 0), Exhaust=(.55, -2.45, .39), Hitch=(0, -2.47, .46)), cols=[('Body', (0, 0, .80), (1.88, 4.80, .78)), ('Cab', (0, -.85, 1.50), (1.60, 2.9, .62))])
    return dict(id='SuvLarge', L=LEN, W=1.92, zc=ZC)
if __name__ == '__main__': from carsb_out import run; run(main)
