"""Madarik Machines "Sanabel" (ears of grain): self-propelled combine harvester, 3 m grain header. Original design:
what the crop does decides the shape: reel > knife > cross auger > feeder house > threshing body > tank > unloading pipe, straw out of the back."""
from mkit import *
import mfin
FF, FR, RF, RR, TF, TR = 1.55, -1.75, .78, .50, 1.12, .98
def build():
    kit = Kit('CombineHarvester'); B = kit.part('Body'); kit.meta.update(maker_en='Madarik Machines', maker_ar='مدارك للمعدات', model_en='Sanabel 300', model_ar='سنابل ٣٠٠', cls='combine harvester', tool='Harvester', tank_kg=2500)
    # chassis and axles
    for s in (1, -1):
        box(B, (s * .52, -.2, .82), (.12, 4.6, .20), 'frame', .015); box(B, (s * .82, FF, RF), (.30, .42, .46), 'frame', .04); cyl(B, (s * .9, FF, RF), (s * 1.02, FF, RF), .16, 'frame', 14)
        box(B, (s * .55, FR, .66), (.16, .20, .42), 'frame', .02)
    cyl(B, (-.9, FF, RF), (.9, FF, RF), .11, 'frame', 12); box(B, (0, FR, RR), (1.6, .16, .16), 'frame', .02)
    for sx, sd in ((1, 'L'), (-1, 'R')):
        wheel(kit, 'Wheel_Front_' + sd, sx * TF, FF, RF, .52, sx, .42, 'dish', lugs=14, nuts=8, tread='road'); wheel(kit, 'Wheel_Back_' + sd, sx * TR, FR, RR, .30, sx, .25, 'hub', lugs=12, nuts=6, tread='road'); farm_lugs(kit, 'Wheel_Front_' + sd, sx, 20); farm_lugs(kit, 'Wheel_Back_' + sd, sx, 16)
        kit.moves['Wheel_Front_' + sd] = 'spin X'; kit.moves['Wheel_Back_' + sd] = 'spin X, steer Y'
    # threshing body: inner dark core and outer sheet panels with real gaps
    core = [(1.05, .95), (1.55, 1.25), (1.55, 1.95), (.95, 2.1), (-2.35, 2.1), (-2.95, 1.55), (-2.95, 1.05), (-2.2, .92)]; prism(B, core, -.80, .80, 'frame', .02)
    for s in (1, -1):
        w = .86
        for i, (a, b) in enumerate(((1.42, .42), (.40, -.60), (-.62, -1.62))):    # three service doors a side
            zb = 1.66 if i == 0 else 1.02; q = [(a, zb), (a, 2.06), (b, 2.06), (b, zb)]; sheet(B, q[::-1], s * w, .05, 'cream', .014)
            with detail(2):
                box(B, (s * (w + .03), b + .14, zb + .12), (.02, .12, .035), 'plastic', .006); [cyl(B, (s * (w + .02), a - .03, z), (s * (w + .02), a - .03, z + .1), .014, 'frame', 6) for z in (zb + .1, 1.88)]
            if i: 
                box(B, (s * (w + .026), (a + b) / 2, 1.80), (.012, .82, .20), 'under')
                with detail(1): [box(B, (s * (w + .034), (a + b) / 2, 1.72 + .032 * j), (.022, .82, .012), 'cream', .003) for j in range(6)]
        sheet(B, [(-1.64, 1.02), (-1.64, 2.06), (-2.32, 2.06), (-2.88, 1.54), (-2.88, 1.02)][::-1], s * w, .05, 'cream', .014)
        box(B, (s * (w + .028), -.70, 1.47), (.012, 4.3, .13), 'teal', .004); box(B, (s * (w + .040), -2.35, 1.27), (.006, .24, .24), 'badge')
        # belt drive with guard (one side) and shields
        if s > 0:
            for (f, z, r) in ((-.15, 1.22, .20), (-.92, 1.18, .12), (.62, 1.86, .10)): cyl(B, (w + .03, f, z), (w + .10, f, z), r, 'steel', 20); cyl(B, (w + .10, f, z), (w + .12, f, z), r * .35, 'frame', 10)
            sweep(B, [(w + .066, -.15, 1.42), (w + .066, -.92, 1.30)], .05, .012, 'belt'); sweep(B, [(w + .066, -.15, 1.02), (w + .066, -.92, 1.06)], .05, .012, 'belt'); 
        else: cyl(B, (-w - .02, -.5, 1.22), (-w - .16, -.5, 1.22), .14, 'frame', 16); tube(B, [(-w - .08, 1.35, 1.12), (-w - .08, -.4, 1.12), (-w - .1, -1.4, .98)], .02, 'hose', 6)
        arc = [(FF + math.cos(math.radians(a)) * .88, RF + math.sin(math.radians(a)) * .88) for a in range(35, 171, 15)]
        plate = [[V(s * x, f, z) for f, z in arc] for x in (.88, 1.10, 1.40)]; panel(B, plate, 'teal', c=(s * 1.1, FF, RF), t=.012)
    # straw hood: closed top, open bottom, chopper and spreader
    panel(B, [[V(x, f, z) for f, z in ((-2.30, 2.14), (-2.90, 1.64), (-2.985, 1.55), (-3.0, 1.22))] for x in (-.83, 0, .83)], 'cream', c=(0, -2, 1.4), t=.014)
    box(B, (0, -2.72, .94), (1.56, .50, .26), 'frame', .03); kit.anchor('Anchor_Straw', (0, -3.02, .80))
    ch = kit.part('ChopperRotor', (0, -2.66, .84), 'Body', 'spin X'); cyl(ch, (-.74, -2.66, .84), (.74, -2.66, .84), .07, 'steel', 10)
    with detail(1): [box(ch, (-.7 + .1 * i, -2.66 + .11 * math.cos(i * 2.1), .84 + .11 * math.sin(i * 2.1)), (.008, .05, .20), 'soil', rot=(math.degrees(i * 2.1) - 90, 0, 0)) for i in range(15)]
    with detail(1): [plate3(B, [(-.70 + .2 * i, -2.98, .98), (-.70 + .2 * i + .07 * (i - 3.5) / 3.5, -3.26, .90), (-.70 + .2 * i + .07 * (i - 3.5) / 3.5, -3.26, .78), (-.70 + .2 * i, -2.98, .80)], .008, 'steel') for i in range(8)]
    plate3(B, [(-.80, -2.94, 1.02), (.80, -2.94, 1.02), (.92, -3.28, .93), (-.92, -3.28, .93)], .012, 'frame', .003)
    # grain tank (vertical walls so the fill plane can rise), flared lips
    T0, T1, TW, Z0, Z1 = 1.02, -.62, 1.06, 2.10, 3.02
    for s in (1, -1): box(B, (s * TW, (T0 + T1) / 2, (Z0 + Z1) / 2), (.03, T0 - T1, Z1 - Z0), 'cream', .006); plate3(B, [(s * TW, T0, Z1), (s * TW, T1, Z1), (s * (TW + .16), T1 - .10, Z1 + .22), (s * (TW + .16), T0 + .02, Z1 + .22)], .02, 'cream', .005)
    for f, d in ((T0, .02), (T1, -.10)): box(B, (0, f, (Z0 + Z1) / 2), (2 * TW, .03, Z1 - Z0), 'cream', .006); plate3(B, [(-TW, f, Z1), (TW, f, Z1), (TW + .16, f + d, Z1 + .22), (-TW - .16, f + d, Z1 + .22)], .02, 'cream', .005)
    box(B, (0, .2, Z0 + .01), (2 * TW, T0 - T1, .04), 'galv')
    for s in (1, -1):
        for f in (.85, .2, -.45): box(B, (s * (TW + .025), f, 2.56), (.03, .06, .86), 'cream', .008)
        box(B, (s * (TW + .022), .2, 2.98), (.05, 1.66, .06), 'teal', .01); box(B, (s * .95, .2, 2.12), (.24, 1.6, .06), 'frame', .01)
    F = kit.part('Fill', (0, .2, Z0 + .04), 'Body', 'scale Y 0..1 = tank level'); H = Z1 - Z0 - .02
    n, m = 13, 11; hz = lambda x, f: H * (1 + .18 * math.exp(-((x + .1) ** 2 + (f + .02) ** 2) / .28) - .10 * (abs(x) ** 3 + abs(f) ** 3)); 
    grid(F, [[V(x * (TW - .02), .2 + f * (T0 - T1 - .05) / 2, Z0 + .04 + hz(x, f) - .06) for f in frange(-1, 1, m)] for x in frange(-1, 1, n)], 'grain', c=(0, .2, Z0))
    # filling auger inside the tank
    cyl(B, (-.55, -.45, 2.2), (-.05, .15, 3.08), .085, 'galv', 12); box(B, (-.03, .18, 3.12), (.22, .22, .10), 'galv', .02)
    # engine deck
    box(B, (0, -1.35, 2.30), (1.66, 1.40, .38), 'cream', .03); box(B, (0, -1.35, 2.505), (1.30, 1.10, .04), 'teal', .012)
    with detail(1): [box(B, (.35, -.95 - .09 * i, 2.535), (.5, .035, .02), 'plastic', .004) for i in range(9)]
    cyl(B, (-.84, -1.38, 2.34), (-.94, -1.38, 2.34), .40, 'frame', 28); cyl(B, (-.94, -1.38, 2.34), (-.955, -1.38, 2.34), .37, 'net', 28)
    fan = kit.part('RadiatorScreen', (-.965, -1.38, 2.34), 'Body', 'spin X'); 
    for i in range(3): box(fan, (-.965, -1.38 + math.cos(i * 2.094) * .18, 2.34 + math.sin(i * 2.094) * .18), (.02, .36, .05), 'frame', .004, rot=(-math.degrees(i * 2.094), 0, 0))
    tube(B, [(.55, -1.1, 2.5), (.55, -1.1, 2.95), (.55, -1.22, 3.10)], .05, 'steel', 12); cyl(B, (.55, -1.1, 2.55), (.55, -1.1, 2.86), .085, 'galv', 14); kit.anchor('Anchor_Exhaust', (.55, -1.24, 3.12))
    cyl(B, (.15, -1.75, 2.5), (.15, -1.75, 2.82), .09, 'plastic', 14); cyl(B, (.15, -1.75, 2.80), (.15, -1.75, 2.90), .13, 'plastic', 16)
    for s in (1, -1): tube(B, [(s * .78, -.75, 2.5), (s * .78, -.75, 2.95), (s * .78, -1.98, 2.95), (s * .78, -1.98, 2.5)], .018, 'clay', 8)
    tube(B, [(.78, -1.98, 2.95), (-.78, -1.98, 2.95)], .018, 'clay', 8)
    with detail(1): [cyl(B, (-.18, -2.99 + .52 * max(0, (z - 1.5) / .6), z), (.18, -2.99 + .52 * max(0, (z - 1.5) / .6), z), .014, 'clay', 6) for z in (1.3, 1.6, 1.9)]; [tube(B, [(s * .18, -3.01, 1.2), (s * .18, -3.01, 1.5), (s * .18, -2.42, 2.12)], .016, 'clay', 6) for s in (1, -1)]
    # cab
    c0, c1, cw, z0, zg, zt = 1.14, 2.42, .78, 1.98, 2.20, 3.28; box(B, (0, 1.80, 1.90), (1.62, 1.36, .16), 'frame', .02); box(B, (0, 1.78, 2.07), (1.56, 1.28, .20), 'cream', .03)
    P = lambda s, f, z: (s * (cw - .05 * (z - zg)), f, z); G = kit.part('Glass')
    for s in (1, -1):
        for (fa, za), (fb, zb_) in (((2.40, zg), (2.28, zt)), ((1.17, zg), (1.20, zt)), ((1.62, zg), (1.62, zt))): sweep(B, [P(s, fa, za - .04), P(s, fb, zb_ + .02)], .05, .055, 'plastic', .01)
        sweep(B, [P(s, 2.40, zg), P(s, 1.17, zg)], .05, .05, 'plastic', .01)
        if s < 0: plate3(G, [P(s, 2.39, zg), P(s, 2.27, zt), P(s, 1.20, zt), P(s, 1.17, zg)], .008, 'glass')
        else: plate3(G, [P(s, 1.60, zg), P(s, 1.60, zt), P(s, 1.21, zt), P(s, 1.18, zg)], .008, 'glass')
    D = kit.part('Door_FL', (cw, 1.62, zg), 'Body', 'open: rotate Y'); plate3(D, [P(1.006, 2.37, zg + .01), P(1.006, 2.26, zt - .02), P(1.006, 1.65, zt - .02), P(1.006, 1.65, zg + .01)], .008, 'glass'); box(D, (cw + .022, 2.26, zg + .30), (.03, .03, .2), 'plastic', .006)
    plate3(G, [(-cw + .03, 2.42, zg), (cw - .03, 2.42, zg), (cw - .08, 2.29, zt), (-cw + .08, 2.29, zt)], .008, 'glass'); plate3(G, [(-cw + .03, 1.16, zg + .4), (cw - .03, 1.16, zg + .4), (cw - .08, 1.20, zt), (-cw + .08, 1.20, zt)], .008, 'glass'); box(B, (0, 1.15, zg + .19), (1.5, .04, .46), 'cream', .008)
    box(B, (0, 1.76, zt + .09), (1.66, 1.52, .17), 'cream', .055, taper=(.90, .92), seg=3); box(B, (0, 2.50, zt + .05), (1.34, .06, .11), 'plastic', .012); box(B, (0, 1.55, zt + .20), (.7, .6, .08), 'cream', .03, seg=2)
    for i, x in enumerate((-.52, -.24, .24, .52)): box(kit.part('Lamp_Head_' + 'RL'[x > 0], (0, 2.53, zt + .05), 'Body'), (x, 2.534, zt + .05), (.20, .02, .075), 'lamp_head', .006)
    bc = kit.part('Lamp_Beacon', (.62, 1.3, zt + .2), 'Body'); cyl(bc, (.62, 1.3, zt + .19), (.62, 1.3, zt + .31), .05, 'lamp_amber', 14); cyl(B, (.62, 1.3, zt + .14), (.62, 1.3, zt + .19), .06, 'plastic', 12)
    box(B, (0, 1.50, 2.36), (.48, .46, .14), 'seat', .04, seg=2); box(B, (0, 1.29, 2.70), (.46, .12, .62), 'seat', .04, seg=2, rot=(-8, 0, 0)); box(B, (-.42, 1.62, 2.50), (.16, .60, .10), 'plastic', .02); cyl(B, (-.42, 1.82, 2.55), (-.42, 1.86, 2.68), .022, 'red', 8); steering_wheel(kit, (0, 1.96, 2.64), .19, 55); kit.moves['SteeringWheel'] = 'spin local Z'; box(B, (0, 2.22, 2.26), (.3, .16, .14), 'plastic', .02)
    kit.anchor('Anchor_Driver', (0, 1.46, 2.46)); kit.anchor('Anchor_CabCam', (0, 1.42, 3.08))
    for s in (1, -1): tube(B, [(s * .76, 2.36, 3.10), (s * 1.10, 2.62, 3.12), (s * 1.12, 2.62, 2.96)], .014, 'plastic', 6); box(B, (s * 1.12, 2.62, 2.80), (.17, .04, .34), 'plastic', .02)
    # platform and ladder on the left
    box(B, (1.10, 1.84, 1.93), (.62, 1.04, .05), 'galv', .008); L_ = lambda t: (1.46 + .30 * t, 2.2, 1.90 - 1.42 * t)
    for f in (2.02, 2.42): sweep(B, [(1.42, f, 1.93), (1.66, f, .55)], .035, .05, 'clay', .008); tube(B, [(1.40, f, 1.95), (1.40, f, 2.72), (1.46, f, 2.78), (1.52, f, 2.70), (1.78, f, 1.50), (1.60, f, 1.10)], .016, 'clay', 8)
    for t in (0, .24, .48, .72, .96): box(B, (1.44 + .22 * t, 2.22, 1.80 - 1.24 * t), (.16, .38, .03), 'galv', .006)
    tube(B, [(1.39, 1.36, 1.95), (1.39, 1.36, 2.86), (1.39, 1.90, 2.86), (1.39, 1.90, 1.95)], .017, 'clay', 8); tube(B, [(.92, 1.33, 2.4), (1.39, 1.36, 2.4), (1.39, 1.90, 2.4)], .014, 'clay', 8); kit.anchor('Anchor_Exit', (2.1, 2.2, 0))
    # unloading pipe: stands on the left rear corner of the tank, folded back in transport, swings out 90 degrees
    ax, af, az = 1.10, -.92, 2.72; cyl(B, (ax, af, 1.95), (ax, af, az - .12), .135, 'cream', 18); box(B, (.95, -.80, 2.05), (.40, .36, .26), 'frame', .03); cyl(B, (ax, af, az - .16), (ax, af, az - .10), .18, 'frame', 18)
    A = kit.part('AugerPipe', (ax, af, az), 'Body', 'swing Y 0..90 (out to the left)'); cyl(A, (ax, af, az - .10), (ax, af, az + .06), .16, 'frame', 18); tube(A, [(ax, af, az), (ax, af - .02, az + .16), (ax, af - .16, az + .26), (ax, af - 3.0, az + .44)], .125, 'cream', 16)
    for d in (.5, 1.5, 2.5): cyl(A, (ax, af - .16 - d, az + .26 + d * .0634 - .001), (ax, af - .22 - d, az + .26 + d * .0634 + .003), .142, 'teal', 16)
    tube(A, [(ax, af - 2.98, az + .44), (ax, af - 3.14, az + .40), (ax, af - 3.22, az + .20)], .13, 'plastic', 14); cyl(A, (ax, af - 3.22, az + .21), (ax, af - 3.235, az - .12), .13, 'belt', 14, r1=.15); kit.anchor('Anchor_Unload', (ax, af - 3.235, az - .14)); kit.parents['Anchor_Unload'] = 'AugerPipe'; sweep(B, [(.80, -1.95, 2.40), (1.10, -1.95, 2.52), (1.10, -1.95, 2.86)], .06, .06, 'frame', .01); box(B, (1.10, -1.95, 2.88), (.30, .09, .03), 'belt', .005)
    # feeder house and header (rest pose = cutting)
    pv = (0, 1.42, 1.52); E = kit.part('Feeder', pv, 'Body', 'raise X'); fe = [(1.42, 1.22), (1.42, 1.82), (1.75, 1.74), (2.98, .92), (2.98, .28), (2.72, .30)]; prism(E, fe[::-1], -.50, .50, 'clay', .02)
    for s in (1, -1): sheet(E, [(1.5, 1.36), (1.5, 1.60), (2.86, .72), (2.86, .48)][::-1], s * .515, .03, 'frame', .006); 
    with detail(1): [box(E, (0, 1.95 + .34 * i, 1.626 - .2266 * i), (.98, .05, .035), 'clay', .008, rot=(-33.7, 0, 0)) for i in range(4)]
    for s, sd in ((1, 'L'), (-1, 'R')): ram(kit, 'Ram_Feeder_' + sd, (s * .60, 1.62, .72), (s * .60, 2.72, .52), .05, 'Body', 'Feeder'); sheet(B, [(1.5, .62), (1.5, .95), (1.72, .80), (1.72, .64)][::-1], s * .60, .05, 'frame', .006); cyl(E, (s * .5, 2.72, .52), (s * .64, 2.72, .52), .03, 'steel', 8)
    W = 3.0; h = kit.part('Header', (0, 3.0, .60), 'Feeder', 'follows Feeder, detachable'); fb = 3.04
    box(h, (0, fb - .02, .72), (W + .06, .04, .92), 'clay', .008); box(h, (0, fb - .06, 1.20), (W + .10, .12, .12), 'clay', .012); box(h, (0, fb - .06, .28), (W + .06, .12, .10), 'frame', .012); box(h, (0, fb - .045, .60), (1.1, .02, .56), 'under')
    for x in (-1.2, -.75, .75, 1.2): box(h, (x, fb - .07, .72), (.07, .09, .86), 'clay', .01)
    trough = [(fb, .42), (fb + .05, .28), (fb + .20, .17), (fb + .42, .14), (fb + .62, .18), (fb + .92, .145)]; panel(h, [[V(x, f, z) for f, z in trough] for x in frange(-W / 2, W / 2, 4)], 'steel', c=(0, 3.4, .9), inside=True, t=.02, bev=0); panel(h, [[V(x, f, z - .024) for f, z in trough] for x in frange(-W / 2, W / 2, 4)], 'clay', c=(0, 3.4, .9), t=0)
    au = kit.part('HeaderAuger', (0, fb + .34, .46), 'Header', 'spin X'); cyl(au, (-W / 2 + .03, fb + .34, .46), (W / 2 - .03, fb + .34, .46), .13, 'clay', 18)
    for s in (1, -1): helix(au, (0, fb + .34, .46), .12, .25, s * (W / 2 - .04), s * .42, 3.0, 'soil', s, 16)
    with detail(1):
        for i in range(10): a = i * 2.4; x = -.36 + .08 * i; cyl(au, (x, fb + .34 + math.cos(a) * .12, .46 + math.sin(a) * .12), (x, fb + .34 + math.cos(a) * .27, .46 + math.sin(a) * .27), .009, 'soil', 6)
    kf = fb + .94; box(h, (0, kf - .02, .14), (W, .07, .035), 'frame', .006); K = kit.part('Knife', (0, kf, .165), 'Header', 'slide X +-0.04 fast')
    box(K, (0, kf - .005, .166), (W - .06, .035, .01), 'steel'); 
    with detail(1):
        for i in range(39):
            x = -W / 2 + .06 + i * .0762
            plate3(K, [(x - .036, kf + .01, .172), (x + .036, kf + .01, .172), (x + .008, kf + .085, .172), (x - .008, kf + .085, .172)], .004, 'soil')
            if i % 2 == 0: cyl(h, (x, kf - .02, .148), (x, kf + .14, .150), .014, 'frame', 5, r1=.004)
    for s in (1, -1):
        e = [(fb - .04, .20), (fb - .04, 1.10), (fb + .25, 1.10), (fb + .70, .62), (kf + .06, .40), (kf + .75, .13), (kf + .70, .07), (kf, .10)]; prism(h, e[::-1], s * (W / 2 + .02) - .035, s * (W / 2 + .02) + .035, 'clay', .012); box(h, (s * (W / 2 + .065), fb + .28, .55), (.02, .34, .34), 'teal', .01)
        cyl(h, (s * (W / 2 + .02), kf + .55, .10), (s * (W / 2 + .02), kf + 1.05, .07), .035, 'clay', 8, r1=.008); box(h, (s * (W / 2 + .058), fb + .06, .95), (.006, .16, .16), 'hazard')
    sheet(h, [(fb + .1, .3), (fb + .1, .75), (fb + .5, .55), (fb + .5, .3)][::-1], W / 2 + .11, .07, 'frame', .012)
    R0 = kit.part('ReelArms', (0, fb - .04, 1.26), 'Header', 'raise X 0..-25'); rf, rz, rr = kf - .02, .92, .52
    for s in (1, -1): x = s * (W / 2 + .10); sweep(R0, [(x, fb - .04, 1.26), (x, fb + .45, 1.30), (x, rf + .05, rz)], .05, .08, 'clay', .01); cyl(R0, (x, rf, rz), (x - s * .1, rf, rz), .05, 'frame', 10)
    cyl(R0, (-W / 2 - .1, fb - .04, 1.26), (W / 2 + .1, fb - .04, 1.26), .035, 'frame', 10)
    for s, sd in ((1, 'L'), (-1, 'R')): ram(kit, 'Ram_Reel_' + sd, (s * (W / 2 + .10), fb + .06, .86), (s * (W / 2 + .10), fb + .44, 1.22), .028, 'Header', 'ReelArms')
    R = kit.part('Reel', (0, rf, rz), 'ReelArms', 'spin X (top forward)'); cyl(R, (-W / 2 + .02, rf, rz), (W / 2 - .02, rf, rz), .055, 'cream', 14)
    for x in (-W / 2 + .06, -.5, .5, W / 2 - .06):
        for i in range(6): a = i * math.pi / 3; b = a + math.pi / 3; sweep(R, [(x, rf, rz), (x, rf + math.cos(a) * rr, rz + math.sin(a) * rr)], .012, .05, 'cream'); sweep(R, [(x, rf + math.cos(a) * rr * .72, rz + math.sin(a) * rr * .72), (x, rf + math.cos(b) * rr * .72, rz + math.sin(b) * rr * .72)], .010, .03, 'cream')
    for i in range(6):
        a = i * math.pi / 3; f, z = rf + math.cos(a) * rr, rz + math.sin(a) * rr; cyl(R, (-W / 2 + .04, f, z), (W / 2 - .04, f, z), .022, 'teal', 8)
        with detail(1): [cyl(R, (-W / 2 + .1 + j * .186, f, z), (-W / 2 + .1 + j * .186, f - .05, z - .20), .0055, 'steel', 4) for j in range(16)]
    kit.anchor('Work_L', (W / 2, kf + .05, .15)); kit.anchor('Work_R', (-W / 2, kf + .05, .15)); kit.meta['working_width'] = W; kit.parents['Work_L'] = kit.parents['Work_R'] = 'Header'; kit.anchor('Anchor_Bale', (0, -3.2, 0)) if 0 else None
    for s, sd in ((1, 'L'), (-1, 'R')): box(B, (s * .72, -2.985, 1.36), (.20, .03, .14), 'plastic', .01); box(kit.part('Lamp_Tail_' + sd, (s * .72, -3.0, 1.36), 'Body'), (s * .77, -3.002, 1.36), (.07, .015, .10), 'lamp_tail', .004); box(kit.part('Lamp_Ind_R' + sd, (s * .72, -3.0, 1.36), 'Body'), (s * .67, -3.002, 1.36), (.07, .015, .10), 'lamp_amber', .004)
    kit.col('Col_Body', (0, -.7, 1.7), (2.2, 4.6, 1.8)); kit.col('Col_Cab', (0, 1.8, 2.6), (1.6, 1.4, 1.5)); kit.col('Col_Header', (0, 3.5, .65), (3.2, 1.3, 1.1))
    kit.poses = {'transport': {'Feeder': ('x', -20)}, 'unload': {'AugerPipe': ('z', -90), 'Feeder': ('x', -14)}}
    return kit
VIEWS = {'front': ('work', (6.8, 10.2, 2.3), (.2, .75, 1.45), 48), 'rear': ('transport', (5.6, -9.2, 2.9), (0, -.1, 1.5), 48), 'work': ('unload', (8.2, 7.4, 5.4), (1.0, .4, 1.6), 38)}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (3.0, .6, 0), 7000, 1800)
