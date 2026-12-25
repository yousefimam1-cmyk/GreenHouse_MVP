"""Microbus: 14-seat village microbus, our own Madarik Cars design (one box, short sloping nose, step line under the glass)."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from carsb_parts import *
FY, RY, TR, R = 1.30, -1.45, .775, .345
yf = pch([.2, .45, .70, .92, 1.03, 1.13, 1.17, 1.30, 1.95, 2.2], [2.36, 2.40, 2.41, 2.37, 2.27, 2.08, 2.03, 1.96, 1.52, 1.36])
yr = pch([.2, .5, .9, 1.15, 2.0, 2.2], [-2.42, -2.46, -2.46, -2.45, -2.36, -2.33])
sec = pch([.2, .34, .55, .85, 1.09, 1.115, 1.135, 1.5, 1.95, 2.2], [.815, .850, .880, .888, .880, .876, .860, .838, .782, .745])
def w(y, z): return sec(z) - .035 * np.clip(np.abs(y + .1) / 2.4, 0, 1.2) ** 3
def disp(x, y, z):
    o = 0
    for cy in (FY, RY): d = np.hypot(y - cy, z - R); o = o + .016 * np.exp(-((d - .43) / .05) ** 2) * (np.abs(x) > .6)
    return o
def body(c):
    B = pt_front(Band(w, lambda x, z: yf(z) - .20 * x**2 - .10 * x**4, lambda x, z: yr(z) + .10 * x**2, lambda z: yf(z) - .42, lambda z: yr(z) + .30,
             lambda z: .62 - .05 * sstep(1.1, 2, z), .58, lambda x, y: 2.055 - .018 * (y / 2.2)**2, r=.13, zref=1.2, end=80, disp=disp))
    B.feature((1.09, 1.108, 1.122, 1.14, .30), [(FY, R, .41), (RY, R, .41)])
    roof = Cap(B, [(0, 0, 2.125), (0, 1.0, 2.118), (0, -1.6, 2.112), (.4, 0, 2.112), (.4, -1.6, 2.10)])
    arch = lambda r: unary_union([circ(FY, R, r, 40), circ(RY, R, r, 40)]); A = arch(.415)
    # openings in side view
    fdoor = fpoly([(.70, .43, .04), (1.745, .43, .03), (1.745, 1.12, .05), (1.30, 1.935, .07), (.70, 1.935, .05)]).difference(arch(.455))
    fwin = fpoly([(.785, 1.185, .035), (1.585, 1.185, .05), (1.225, 1.865, .07), (.785, 1.865, .04)])
    sdoor = fpoly([(-.44, .43, .04), (.675, .43, .04), (.675, 1.935, .05), (-.44, 1.935, .05)])
    wins = [fpoly([(-.36, 1.185, .06), (.60, 1.185, .06), (.60, 1.865, .06), (-.36, 1.865, .06)]), fpoly([(-1.36, 1.185, .06), (-.52, 1.185, .06), (-.52, 1.865, .06), (-1.36, 1.865, .06)]),
            fpoly([(-2.20, 1.185, .10), (-1.44, 1.185, .06), (-1.44, 1.865, .06), (-2.13, 1.865, .12)])]
    ws = B.frontv(fpoly([(0, 1.185), (.72, 1.185, .06), (.655, 1.925, .08), (0, 1.925)])); hatch = B.rearv(fpoly([(0, .66), (.72, .66, .05), (.71, 1.95, .09), (0, 1.95)]))
    rw = B.rearv(fpoly([(0, 1.22), (.60, 1.22, .06), (.565, 1.80, .07), (0, 1.80)])); bon = B.frontv(fpoly([(0, .935), (.655, .935, .05), (.60, 1.135, .05), (0, 1.135)]))
    lampo = B.frontv(rrect(.60, .755, .225, .225, .055)); gr = B.frontv(sbox(0, .665, .455, .845)); ind = B.frontv(rrect(.775, .755, .075, .225, .03))
    tl = B.rearv(rrect(.775, .93, .10, .40, .03)); S = B.side; Q = B.k
    fbf = unary_union([B.strip(0, (Q[2] + Q[1]) / 2, .30, .615), S(sbox(FY + .1, .30, 2.6, .615))]).difference(S(arch(.44)))
    fbr = unary_union([B.strip((Q[3] + Q[4]) / 2, Q[5], .34, .60), S(sbox(-2.7, .34, RY - .1, .60))]).difference(S(arch(.44)))
    AA = S(A); allb = B.all(.36); W = [S(q) for q in wins]
    shell = allb.difference(unary_union([ws, hatch, bon, lampo, gr, ind, tl, fbf, fbr, AA, S(fdoor)]))
    for sd, cut in (('+', [S(sdoor)] + W[1:]), ('-', W)): c.panel(B, shell.difference(unary_union(cut)), 'paint', name='shell', sides=sd, thick=.02)
    c.panel(roof, roof.foot, 'paint', name='roof', gap=.006, thick=.01)
    # press ribs on the roof
    for x in (.12, .36): c.panel(roof, sbox(x - .024, -2.0, x + .024, 1.05), 'paint', name='rib', off=.007, gap=0, thick=.010, bevel=.006, lod=0, tol=3)
    # doors
    for o, d, win, sides in (('Door_F?', fdoor, fwin, None), ('Door_RR', sdoor, wins[0], '+')):
        g, wg = S(d), S(win); c.panel(B, g.difference(wg), 'paint', o, name='door' + o[5], sides=sides, thick=.03)
        c.panel(B, g.buffer(-.02).difference(wg.buffer(.004)), 'inner', o, name='dcard' + o[5], off=-.05, gap=0, edge=False, flip=True, lod=0, den=.4, sides=sides, share=True, tol=3)
        c.panel(B, wg, 'glass', o + '_Glass', name='g' + o[5], off=-.006, gap=.002, edge=False, sides=sides, lod=2); seal(c, B, wg, obj=o, sides=sides)
    c.panel(B, S(rrect(1.33, 1.52, .028, .72, .0).intersection(fwin.buffer(-.01))), 'black', 'Door_F?', name='qpost', off=-.002, gap=0, thick=.01, lod=0)
    c.pivots.update(Door_FL=(-.86, 1.74, 1.0), Door_FR=(.86, 1.74, 1.0), Door_RR=(.87, .67, 1.0))
    handle(c, B, .80, 1.03, obj='Door_F?', look='black'); handle(c, B, .575, 1.03, obj='Door_RR', look='black', sides='+')
    c.panel(B, S(sbox(-2.12, 1.035, -.42, 1.065)), 'black', name='track', off=.004, gap=0, thick=.01, sides='+', lod=1); c.panel(B, S(sbox(-2.12, 1.045, -.42, 1.055)), 'steel', name='track2', off=.006, gap=0, thick=.004, sides='+', lod=0)
    # fixed glass
    for i, q in enumerate(W): sd = '-' if i == 0 else None; c.panel(B, q, 'glass', 'Glass', off=-.006, gap=.002, edge=False, sides=sd, lod=2); seal(c, B, q, .02, sides=sd)
    for i, q in enumerate(wins): # sliding pane bar
        x0, _, x1, _ = q.bounds; c.panel(B, S(rrect((x0 + x1) / 2, 1.525, .022, .66)), 'black', 'Body', name='pane', off=-.002, gap=0, thick=.008, lod=0, sides='-' if i == 0 else None, share=True)
    c.panel(B, ws, 'glass', 'Glass', name='ws', off=-.004, gap=.002, edge=False, lod=2); seal(c, B, ws, .026, lod=1)
    c.panel(B, B.frontv(fpoly([(0, 1.83), (.8, 1.83), (.8, 2.0), (0, 2.0)])).intersection(ws.buffer(-.02)), 'black', name='band', off=-.002, gap=0, thick=.003, lod=0)
    for x in (-.52, .10): wiper(c, B, x, 1.18, x + .44, 1.40)
    # tailgate
    c.panel(B, hatch.difference(rw), 'paint', 'Tailgate', name='hatch', thick=.03); c.panel(B, rw, 'glass', 'Tailgate_Glass', off=-.006, gap=.002, edge=False, lod=2); seal(c, B, rw, .022, obj='Tailgate')
    c.panel(B, hatch.buffer(-.02).difference(rw.buffer(.004)), 'inner', 'Tailgate', name='hcard', off=-.05, gap=0, edge=False, flip=True, lod=0, den=.3, share=True, tol=3)
    c.pivots['Tailgate'] = (0, yr(np.array([1.95]))[0], 1.95); c.panel(B, B.rearv(rrect(0, 1.06, .50, .045, .015)), 'black', 'Tailgate', name='hgrip', off=.02, gap=0, thick=.02, lod=1)
    c.panel(B, bon, 'paint', name='bonnet', thick=.02)
    c.panel(B, B.frontv(unary_union([rrect(x, 1.075, .11, .018, .008) for x in (.18, .32, .46)])), 'black', name='cowl', off=.0015, gap=0, thick=.003, lod=0)
    # face: pressed slots between square lamps that carry two round units
    c.panel(B, gr, 'black', name='grback', off=-.045, gap=0, edge=False, lod=1, den=.4)
    bars = unary_union([sbox(x - .017, .665, x + .017, .845) for x in np.arange(0, .44, .058)]); fr = sbox(-1, .665, .455, .845).difference(rrect(0, .755, .84, .135, .05))
    c.panel(B, B.frontv(unary_union([bars, fr]).intersection(sbox(0, .665, .455, .845))), 'paint', name='grille', off=.004, gap=.002, thick=.03, bevel=.005, lod=1)
    badge(c, B, 0, .895, .085)
    for g, wd in ((lampo, .012), (ind, .008)): c.panel(B, g.buffer(-.004), 'steel', name='bucket', off=-.075, gap=0, edge=False, lod=1, den=.3); frame(c, B, g, wd, 'plastic')
    for x, z, r in ((.60, .80, .062), (.60, .695, .036)):
        q = B._pt(x, z); P, N = B.P(*q)[0], B.N(*q)[0]; n = np.array([N[0] * .3, 1, 0]); bowl(c, P - n * .016, n, r)
    lens(c, B, lampo.buffer(-.012), 'head', 'Lamp_Head_?', off=-.003); lens(c, B, ind.buffer(-.008), 'amber', 'Lamp_Ind_F?', off=-.003)
    for z0, z1, lk, ob in ((.74, .86, 'white', 'Lamp_Reverse'), (.865, .985, 'amber', 'Lamp_Ind_R?'), (.99, 1.12, 'tail', 'Lamp_Tail_?')):
        g = tl.intersection(B.rearv(sbox(.6, z0, .95, z1))); lens(c, B, g, lk, ob, off=.010, thick=.03)
    lens(c, B, B.rearv(rrect(.52, 1.905, .10, .022, .008)), 'tail', 'Lamp_Brake_?', off=.008); c.panel(B, tl, 'black', name='tlb', off=-.01, gap=0, edge=False, lod=1, den=.3)
    # bumpers
    up, lo = B.strip(0, Q[5], .445, .60), B.strip(0, Q[5], .325, .438)
    for g, nm in ((fbf, 'bumpf'), (fbr, 'bumpr')):
        c.panel(B, g.intersection(up), 'plastic', name=nm, off=.048, gap=0, thick=.075, bevel=.016, lod=2)
        c.panel(B, g.intersection(lo), 'paint', name=nm + 'l', off=.016, gap=0, thick=.05, bevel=.012, lod=2)
        c.panel(B, g.intersection(B.strip(0, Q[5], .505, .535)), 'black', name=nm + 's', off=.052, gap=0, thick=.01, bevel=.003, lod=0)
    c.panel(B, B.frontv(rrect(0, .382, .84, .062, .02)), 'black', name='intake', off=.018, gap=0, thick=.004, lod=0)
    for x in (.14, .28): c.panel(B, B.frontv(rrect(x, .382, .02, .062)), 'paint', name='intb', off=.022, gap=0, thick=.006, lod=0)
    plate(c, (0, yf(np.array([.52]))[0] + .053, .522), (0, 1, 0), 'Plate_Front'); plate(c, (0, yr(np.array([.80]))[0] - .004, .82), (0, -1, 0), 'Plate_Rear')
    # sill step strip, mud flaps, wells
    c.panel(B, S(sbox(RY + .46, .36, FY - .46, .425)), 'plastic', name='sill', off=.012, gap=0, thick=.03, lod=1)
    c.panel(B, S(arch(.435).difference(arch(.405))).intersection(allb), 'plastic', name='lip', off=.012, gap=0, thick=.03, lod=0, tol=2)
    for y in (FY, RY): well(c, y, R, .418, .50, .85); c.box((TR, y - .44, .27), (.22, .012, .24), 'rubber', name='flap', mirror=True, lod=0)
    # inside
    openings = unary_union([ws, rw, AA, S(fwin), W[1], W[2]]); full = B.all(.42, 1.93)
    for sd, dr in (('+', [S(fdoor).buffer(-.03), S(sdoor).buffer(-.03)]), ('-', [S(fdoor).buffer(-.03), W[0]])): liner(c, B, full.difference(unary_union([openings] + dr)), sides=sd)
    c.panel(roof, roof.foot, 'inner', name='head', off=-.03, gap=0, edge=False, flip=True, lod=0, den=.25, tol=4)
    c.box((0, -.06, .47), (1.60, 4.55, .05), 'carpet', name='floor', lod=1, den=.3); c.box((0, 0, .40), (1.62, 1.86, .10), 'chassis', name='pan', lod=2, den=.2)
    for x in (-.42, .42): c.box((x, -.05, .33), (.08, 4.2, .10), 'chassis', name='rail', lod=1, den=.2)
    for y in (FY, RY): c.tube([(-.70, y, R), (.70, y, R)], .045, 'chassis', name='axle', lod=1, den=.2)
    c.box((0, RY, R), (.26, .28, .24), 'chassis', r=.06, name='diff', den=.2); c.box((.0, .75, .34), (.45, .7, .22), 'iron', r=.05, name='sump', den=.2); c.box((-.36, -.55, .32), (.40, .7, .16), 'black', r=.04, name='tank', den=.2)
    c.tube([(.30, .4, .30), (.30, -1.0, .30), (.52, -1.9, .33), (.55, -2.50, .33)], .024, 'iron', n=7, name='pipe', den=.3); c.box((.32, -.8, .29), (.18, .5, .12), 'iron', r=.05, name='muffler', den=.3)
    def dsh(V): V = V.copy(); V[:, 1] -= .10 * (V[:, 0] / .8) ** 2; return V
    c.box((0, 1.70, 1.03), (1.58, .42, .26), 'dash', r=.06, fn=dsh, name='dash', den=.4); c.box((-.36, 1.52, 1.17), (.44, .18, .10), 'dash', r=.04, name='binnacle', den=.4); c.box((0, 1.72, .72), (1.5, .30, .5), 'dash', name='dash2', den=.2)
    c.box((.05, 1.49, 1.02), (.26, .02, .14), 'black', r=.008, name='radio', den=.5); steering(c, (-.37, 1.34, 1.13), 48, .20)
    seat(c, (-.37, .92, .82), .50, 'seat2', .62); seat(c, (.36, .92, .82), .86, 'seat2', .60, head=False)
    for y, x, wd in ((.02, -.24, 1.12), (-.72, -.24, 1.12), (-1.36, -.24, 1.12), (-2.02, 0, 1.46)): seat(c, (x, y, .80 if y > -2 else .84), wd, 'seat', .60, 12, .42, head=False)
    for y in (-.02, -.76, -1.40): seat(c, (.60, y, .80), .30, 'seat', .55, 12, .36, head=False)
    # mirrors, roof rack with tied bundles, ladder
    mirror(c, (.80, 1.63, 1.27), (.15, .07, .23), .09, 'black', 'Door_F?')
    zr = 2.225
    for x in (-.62, .62): c.tube([(x, .85, zr), (x, -2.0, zr)], .014, 'steel', n=6, name='rk1', lod=1, den=.4)
    for y in np.linspace(.85, -2.0, 7):
        c.tube([(-.62, y, zr), (.62, y, zr)], .012, 'steel', n=5, name='rk2', lod=0, den=.4)
        for x in (-.62, .62): c.tube([(x, y, zr + .10), (x, y, zr), (x * 1.07, y, 2.075)], .011, 'steel', n=5, name='rk3', lod=0, den=.4)
    c.tube([(-.62, .85, zr + .10), (.62, .85, zr + .10), (.62, -2.0, zr + .10), (-.62, -2.0, zr + .10)], .013, 'steel', n=6, closed=True, name='rk4', lod=1, den=.4)
    def sag(V): V = V.copy(); V[:, 2] -= .05 * (np.abs(V[:, 0]) / .3) ** 2 * (V[:, 2] > 0); return V
    c.box((-.22, -.25, zr + .16), (.62, .85, .30), 'cloth3', r=.09, fn=sag, name='bundle', lod=1, den=.5); c.box((.28, -1.0, zr + .13), (.46, .55, .24), 'cloth2', r=.05, name='bund2', lod=1, den=.5)
    for y in (-.45, -.05): c.tube([(-.60, y, zr), (-.52, y, zr + .22), (-.22, y, zr + .325), (.08, y, zr + .22), (.16, y, zr)], .008, 'wood', n=4, name='rope', lod=0, den=.4)
    wheel(c, R, .195, .215, 'ovals', dish=.055)
from carsb_out import build, noise, lin
def art(d):
    """hand-painted waist band in our own clover pattern"""
    P = d['pos']; z, y = P[..., 2], P[..., 1]; m = d['part']('shell', 'doorF', 'doorR') & d['look']('paint')
    b = m & (z > .90) & (z < 1.0) & (y < 1.95) & (y > -2.32); d['alb'][b] = lin(BAND); d['tint'][b] = 0
    b = m & (((z > .872) & (z < .884)) | ((z > 1.016) & (z < 1.028))) & (y < 1.95) & (y > -2.32); d['alb'][b] = lin(BAND2); d['tint'][b] = 0
BAND, BAND2 = (.10, .36, .42), (.78, .50, .14)
WHEELS = {'Front_R': (TR, FY, R), 'Front_L': (-TR, FY, R), 'Back_R': (TR, RY, R), 'Back_L': (-TR, RY, R)}; LEN, ZC = 4.9, 1.0
def main(mode, views=('front', 'rear', 'side'), **k):
    q = mode == 'quick'
    build('Microbus', body, wheels=WHEELS, quick=q, art=art, **k, wear=dict(region='delta', dust=.75, mud=.7, rust=.45, bleach=.35, wheels=[(FY, R), (RY, R)]),
          info=dict(maker='Madarik Cars', makerAr='مدارك للسيارات', model='B-14', modelAr='ب-14', seats=14, massEmptyKg=1750, massFullKg=2850),
          anchors=dict(Driver=(-.37, .86, .90), CabCam=(-.37, .81, 1.52), Exit=(-1.55, 1.2, 0), Exhaust=(.55, -2.52, .33), Hitch=(0, -2.5, .42)),
          cols=[('Body', (0, -.03, .80), (1.76, 4.86, .80)), ('Cab', (0, -.35, 1.66), (1.62, 4.0, .92))])
    return dict(id='Microbus', L=LEN, W=1.78, zc=ZC)
if __name__ == '__main__': from carsb_out import run; run(main)
