"""Madarik Cars D-1: classic single-cab farm pickup, Najd white. Original design (see VEHICLES.md).
Remade in detail (vhd.py). Size, pivot, wheel nodes and radius, steering wheel, doors, lamps, anchors and colliders as before."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from vkit import *
import vfin, vhd
from vhd import tube
from pickup import Pickup

def mirror(pk, D, sx, fa, belt): vhd.mirror_pod(D, sx, pk.w(fa), fa, belt)

def tailgate(pk, T, f, tw, fl, top):
    H = top - fl
    for i in range(3):
        box(T, (0, f - 0.004, fl + H * (0.24 + 0.26 * i)), (2 * tw - 0.20, 0.014, H * 0.13), 'paint', 0.006, seg=1)
    box(T, (0, f - 0.006, top - 0.045), (0.16, 0.016, 0.03), 'chrome', 0.006)
    for sx in (1, -1):
        box(T, (sx * (tw - 0.05), f - 0.003, fl + 0.02), (0.07, 0.012, 0.05), 'steel', 0.003)
        cyl(T, (sx * (tw - 0.14), f + 0.004, fl + 0.004), (sx * (tw - 0.02), f + 0.004, fl + 0.004), 0.016, 'steel', 6)
        box(T, (sx * (tw - 0.06), f - 0.002, top - 0.05), (0.075, 0.012, 0.035), 'under', 0.004)
        cyl(T, (sx * (tw - 0.085), f - 0.008, top - 0.05), (sx * (tw - 0.025), f - 0.008, top - 0.05), 0.008, 'steel', 5)
    tube(T, [(-tw + 0.015, f - 0.004, top - 0.008), (tw - 0.015, f - 0.004, top - 0.008)], 0.012, 'paint', 5)
    for i in range(-3, 4): box(T, (i * tw * 0.27, f + 0.056, fl + H * 0.5), (0.05, 0.012, H * 0.72), 'paint', 0.005, seg=1)   # inner ribs

def front(pk):
    p = pk.p; kit = pk.kit; B = pk.B; fn = pk.fn; go, z0, z1 = p['grille_hw'], p['grille_z0'], p['grille_z1']
    zc = (z0 + z1) / 2; H = z1 - z0; ff = fn + p['bow']
    ring_rr(B, (0, ff, zc), go + 0.032, H / 2 + 0.032, 0.075, 0.04, 0.035, 'chrome', 1, 5, 0.012)
    ring_rr(B, (0, ff - 0.008, zc), go - 0.004, H / 2 - 0.004, 0.06, 0.014, 0.02, 'under', 1, 6, 0.004)
    for i in range(4):
        z = z0 + H * (i + 0.5) / 4
        for sx in (1, -1):
            box(B, (sx * 0.22, fn - 0.028, z), (0.36, 0.032, 0.026), 'galv', 0.009, seg=1)
            tube(B, [(sx * 0.045, fn - 0.009, z), (sx * 0.395, fn - 0.009, z)], 0.0055, 'chrome', 5)
    for i in range(1, 12):                                                           # the mesh behind the bars
        for sx in (1, -1): box(B, (sx * (0.035 + i * 0.031), fn - 0.062, zc), (0.006, 0.008, H), 'chassis')
    box(B, (0, fn - 0.012, zc), (0.075, 0.04, H), 'paint', 0.012, seg=1)
    revolve(B, [(0.040, ff + 0.004), (0.040, ff + 0.014), (0.030, ff + 0.014), (0.030, ff + 0.004)], 24, (0, 0, zc), 'chrome', 'f')
    box(B, (0, ff + 0.009, zc), (0.012, 0.01, 0.07), 'chrome', rot=(0, 40, 0))
    for sx, sd in ((1, 'L'), (-1, 'R')):
        vhd.headlamp(kit, 'Lamp_Head_' + sd, (sx * 0.515, fn + 0.002, zc), 0.086, sx)
        box(B, (sx * 0.515, fn - 0.065, zc), (0.24, 0.05, H), 'galv', 0.01)
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (sx * 0.60, p['nose'] - 0.002, 0.485), 0.13, 0.05, 'lamp_amber', 1, 0.03)
        ring_rr(B, (sx * 0.60, p['nose'] + 0.008, 0.485), 0.080, 0.040, 0.018, 0.012, 0.014, 'chrome', 1, 4, 0.006)
        for i in (-1, 0, 1): box(kit.part('Lamp_Ind_F' + sd), (sx * 0.60 + i * 0.036, p['nose'] + 0.012, 0.485), (0.006, 0.006, 0.044), 'lamp_amber', 0.002)
        box(B, (sx * 0.34, p['nose'] - 0.10, 0.37), (0.035, 0.10, 0.07), 'chassis', 0.01)
        tube(B, [(sx * 0.34, p['nose'] - 0.08, 0.36), (sx * 0.34, p['nose'] - 0.035, 0.34), (sx * 0.34, p['nose'] - 0.04, 0.40)], 0.012, 'chassis', 4)
        box(B, (sx * 0.40, fn - 0.06, 0.49), (0.06, 0.16, 0.08), 'chassis')
    wn = pk.w(fn); z = 0.485
    path = [(-(wn + 0.035), p['nose'] - 0.27, z), (-(wn + 0.012), p['nose'] - 0.13, z), (-(wn - 0.035), p['nose'] - 0.065, z), (-(wn - 0.16), p['nose'] - 0.035, z),
            (wn - 0.16, p['nose'] - 0.035, z), (wn - 0.035, p['nose'] - 0.065, z), (wn + 0.012, p['nose'] - 0.13, z), (wn + 0.035, p['nose'] - 0.27, z)]
    sweep(B, path, 0.07, 0.15, 'chrome', 0.026)
    for dz in (0.045, -0.045): tube(B, [(a, b + 0.036, z + dz) for a, b, _ in path[2:6]], 0.008, 'chrome', 4)
    for sx in (1, -1):
        for x in (0.25, 0.46): cyl(B, (sx * x, p['nose'] - 0.002, z), (sx * x, p['nose'] + 0.008, z), 0.012, 'steel', 5)
    plate(kit, 'Plate_Front', (0, p['nose'] + 0.004, z), 1)
    tube(B, [(wn - 0.10, 1.75, pk.hood_z(1.75)), (wn - 0.115, 1.735, pk.hood_z(1.75) + 0.31), (wn - 0.13, 1.72, pk.hood_z(1.75) + 0.62)], 0.004, 'chrome', 4)
    cyl(B, (wn - 0.10, 1.75, pk.hood_z(1.75) - 0.005), (wn - 0.10, 1.75, pk.hood_z(1.75) + 0.035), 0.012, 'plastic', 6)

def rear(pk):
    p = pk.p; kit = pk.kit; B = pk.B; xi = pk.bed_xi; top = p['bed_top']; f1 = p['tail'] + p['post']; fl = p['bed_floor']
    for sx, sd in ((1, 'L'), (-1, 'R')):
        x = sx * (xi + 0.042); f = f1 - 0.027
        for nm, k, dz in (('Lamp_Tail_', 'lamp_tail', 0.10), ('Lamp_Ind_R', 'lamp_amber', 0.195), ('Lamp_Reverse_', 'lamp_white', 0.29)):
            rect_lamp(kit, nm + sd, (x, f, top - dz), 0.062, 0.075, k, -1, 0.02, 'chrome', 0.008)
            for i in (-1, 0, 1): box(kit.part(nm + sd), (x, f - 0.015, top - dz + i * 0.019), (0.05, 0.006, 0.006), k, 0.002)
        ring_rr(B, (x, f, top - 0.195), 0.047, 0.150, 0.018, 0.010, 0.016, 'chrome', -1, 4, 0.006)
        box(B, (sx * 0.40, p['tail'] + 0.12, 0.50), (0.06, 0.22, 0.07), 'chassis')
        rx = xi - 0.05; rf = p['bed_f0'] - 0.07; rz = pk.roof_z + 0.03
        cyl(B, (sx * rx, rf, fl), (sx * rx, rf, rz), 0.021, 'chassis', 8)
        cyl(B, (sx * rx, rf, top + 0.02), (sx * rx, rf - 0.42, top + 0.0), 0.017, 'chassis', 6)
        box(B, (sx * rx, rf, fl + 0.012), (0.09, 0.09, 0.016), 'chassis', 0.004)
    rx = xi - 0.05; rf = p['bed_f0'] - 0.07; rz = pk.roof_z + 0.03
    for z in (rz, rz - 0.20, rz - 0.40): cyl(B, (-rx, rf, z), (rx, rf, z), 0.019 if z == rz else 0.014, 'chassis', 6)
    for x in (-0.25, 0.25): cyl(B, (x, rf, rz - 0.40), (x, rf, rz), 0.012, 'chassis', 5)
    bz = 0.50; bf = p['tail'] + 0.035
    box(B, (0, bf, bz), (1.66, 0.15, 0.12), 'paint2', 0.03, seg=1)
    box(B, (0, bf, bz + 0.062), (0.55, 0.13, 0.008), 'rubber', 0.002, seg=1)
    for i in range(-2, 3): box(B, (0, bf + i * 0.024, bz + 0.069), (0.53, 0.009, 0.006), 'rubber', 0.002)
    plate(kit, 'Plate_Rear', (-0.02, bf - 0.079, bz), -1)
    cyl(B, (0.30, bf - 0.03, bz + 0.06), (0.30, bf - 0.03, bz + 0.10), 0.014, 'steel', 6)
    revolve(B, [(0.0, bz + 0.15), (0.018, bz + 0.145), (0.026, bz + 0.125), (0.018, bz + 0.105), (0.0, bz + 0.10)], 16, (0.30, bf - 0.03, 0), 'chrome', 'z')
    kit.anchor('Anchor_Hitch', (0.0, bf - 0.03, bz + 0.125))
    ff = p['bed_f0'] - 0.30
    cyl(B, (pk.w(ff) - 0.004, ff, 0.80), (pk.w(ff) + 0.01, ff, 0.80), 0.055, 'paint', 20)
    tube(B, [(pk.w(ff) + 0.01, ff + 0.055 * math.cos(a), 0.80 + 0.055 * math.sin(a)) for a in (i * math.pi / 6 for i in range(12))], 0.006, 'paint', 4, closed=True)
    box(B, (pk.w(ff) + 0.016, ff, 0.80), (0.012, 0.06, 0.016), 'steel', 0.003)

class HD(Pickup):
    def wheels(self):
        p = self.p
        for nm, f in (('Front', self.fF), ('Back', self.fR)):
            for sx, sd in ((1, 'L'), (-1, 'R')):
                vhd.hd_wheel(self.kit, f'Wheel_{nm}_{sd}', sx * p['track'], f, p['R'], p['tw'], sx)

    def lower(self):
        super().lower(); p = self.p; B = self.B; R = p['R']; Ra = p['Ra']
        for sx in (1, -1):
            for fc in (self.fF, self.fR):                                            # rolled lip round the arches
                a0 = math.asin((p['sill'] - R) / Ra); pts = []
                for i in range(16):
                    a = a0 + (math.pi - 2 * a0) * i / 15; f = fc + Ra * math.cos(a); z = R + Ra * math.sin(a)
                    pts.append((sx * (self.w(f) + self.flare(f, z) - 0.008), f, z))
                tube(B, pts, 0.012, 'paint', 5)
            fa, fb = self.fF - Ra - 0.01, self.fR + Ra + 0.01                        # rounded sill with a step edge
            tube(B, [(sx * (self.w(f) - 0.018), f, p['sill'] + 0.012) for f in (fb, -0.5, 0.0, 0.4, fa)], 0.026, 'paint', 6)
        for sx in (1, -1):                                                           # rubbing strip along each side
            for part, a, b in ((B, p['door_f0'] + 0.02, self.fF + 0.40), (self.kit.part('Door_F' + ('L' if sx > 0 else 'R')), p['door_f1'][0] + 0.03, p['door_f0'] - 0.03),
                               (B, p['tail'] + 0.12, p['bed_f0'] - 0.02)):
                z = 0.862; pts = [(sx * (self.w(f) + self.flare(f, z) + 0.001), f, z) for f in (lerp(a, b, i / 6) for i in range(7))]
                tube(part, pts, 0.014, 'rubber', 5)
        # hood: two pressed creases and the latch
        hf0 = p['cowl_f'] + p['cowl_len'] + 0.05; hf1 = self.fn - 0.17
        for a in (1, -1):
            pts = []
            for i in range(9):
                f = lerp(hf0, hf1, i / 8); hwd = self.w(f) - 0.125; u = 0.40
                z = self.hood_z(f) + 0.008 + p['hood_crown'] * (1 - u * u) + p['hood_bulge'] * smooth((p['bulge_w'] - u) / 0.14)
                pts.append((a * u * hwd, f + p['bow'] * (1 - u * u) * (i / 8) ** 6, z - 0.002))
            tube(B, pts, 0.007, 'paint', 4)
        A = [-1, -0.94, -0.75, -0.5, -0.25, 0, 0.25, 0.5, 0.75, 0.94, 1]             # the lip under the front edge of the hood (no open slot)
        g = p['gap']; e = self.fn - 0.117 - g; hwd = self.w(e) - 0.117 - g; lo = []; hi = []
        for a in A:
            z = self.hood_z(e) + 0.006 + p['hood_crown'] * (1 - a * a) + p['hood_bulge'] * smooth((p['bulge_w'] - abs(a)) / 0.14) - 0.006
            lo.append(V(a * hwd, self.nose_f(a * hwd) - 0.125, p['hood_z0'] - 0.02)); hi.append(V(a * hwd, e + p['bow'] * (1 - a * a) - 0.004, z - 0.006))
        grid(B, [lo, hi], 'paint', c=(0, 1.5, 0.5))
        box(B, (0, hf1 + 0.02, p['hood_z0'] + 0.036), (0.07, 0.03, 0.012), 'chrome', 0.004, seg=1)
        cf = p['cowl_f'] + p['cowl_len'] / 2
        for sx in (1, -1):
            for i in range(9): box(B, (sx * (0.12 + i * 0.05), cf, p['hood_z1'] + 0.015), (0.022, p['cowl_len'] * 0.8, 0.008), 'under', 0.002)

    def door(self, sx, f0, f1, tag, k):
        super().door(sx, f0, f1, tag, k)
        p = self.p; D = self.kit.part('Door_' + tag); belt = p['belt']; s = p['step']; g = p['gap']
        fa, fb = f0 - g / 2, f1 + g / 2; zt = p['zr'] - 0.06 - g / 2
        def at(f, z, out=0.0): return (sx * (self.wu(z) + out), f, z)
        top = zt - 0.05; front = lambda z: fa - self.fA_top(k) * (z - belt) / (p['zr'] - belt) - 0.052
        frame = [at(front(belt + 0.012), belt + 0.012), at(front(belt + 0.2), belt + 0.2), at(front(top) + 0.005, top - 0.02), at(front(top) - 0.03, top),
                 at(fb + 0.09, top), at(fb + 0.052, top - 0.03), at(fb + 0.052, belt + 0.012)]
        tube(D, frame, 0.013, 'rubber', 5, closed=True)                              # window seal
        tube(D, [(sx * (self.w(f) - 0.006), f, belt - 0.004) for f in (fa - 0.01, lerp(fa, fb, 0.5), fb + 0.01)], 0.009, 'chrome', 5)
        tube(D, [at(fb + 0.33, belt + 0.01, -0.006), at(fb + 0.33, top, -0.006)], 0.007, 'rubber', 4)   # vent divider
        for z in (p['sill'] + 0.14, belt - 0.12):                                     # hinges
            cyl(D, (sx * (self.w(fa) - 0.012), fa + 0.004, z - 0.04), (sx * (self.w(fa) - 0.012), fa + 0.004, z + 0.04), 0.012, 'paint', 6)
        # inside: armrest, window crank, pull, speaker
        xi = lambda f: sx * (self.w(f) - 0.095)
        fm = lerp(fa, fb, 0.55)
        box(D, (xi(fm), fm, belt - 0.24), (0.07, 0.42, 0.045), 'seat', 0.018, seg=1)
        c = (xi(fm + 0.2), fm + 0.2, belt - 0.40)
        cyl(D, c, (c[0] - sx * 0.022, c[1], c[2]), 0.018, 'chrome', 8)
        tube(D, [(c[0] - sx * 0.024, c[1], c[2]), (c[0] - sx * 0.026, c[1] - 0.08, c[2] - 0.03)], 0.007, 'chrome', 4)
        cyl(D, (c[0] - sx * 0.026, c[1] - 0.08, c[2] - 0.03), (c[0] - sx * 0.06, c[1] - 0.08, c[2] - 0.03), 0.012, 'plastic', 5)
        tube(D, [(xi(fa - 0.17), fa - 0.17, belt - 0.12), (xi(fa - 0.22) - sx * 0.02, fa - 0.22, belt - 0.12), (xi(fa - 0.27), fa - 0.27, belt - 0.12)], 0.008, 'chrome', 4)
        for i in range(6): box(D, (xi(fa - 0.2) + sx * 0.012, fa - 0.2, p['sill'] + 0.13 + i * 0.028), (0.012, 0.2, 0.012), 'under', 0.003)

    def cab(self):
        super().cab(); p = self.p; B = self.B; belt = p['belt']; zr = p['zr']; bow = p['ws_bow']; rf = p['ring_rf']
        def ws(x, z, out=0.004):
            t = (z - belt) / (zr - belt); wu = self.wu(z)
            return (x, lerp(p['cowl_f'], p['ws_top_f'], t) + bow * (1 - (x / (wu - rf)) ** 2) + out, z)
        xg = lambda z: self.wu(z) - rf - p['ws_frame']
        z0, z1 = belt + 0.04, zr - 0.06 + 0.0
        outline = [ws(xg(z0) * u, z0) for u in (-1, -0.6, -0.2, 0.2, 0.6, 1)] + [ws(xg(z) , z) for z in (z0 + 0.15, z1 - 0.1)] + \
                  [ws(xg(z1) * u, z1) for u in (1, 0.6, 0.2, -0.2, -0.6, -1)] + [ws(-xg(z), z) for z in (z1 - 0.1, z0 + 0.15)]
        tube(B, outline, 0.017, 'rubber', 5, closed=True)
        for x0, x1 in ((0.50, -0.02), (-0.14, -0.66)):
            vhd.wiper(B, lambda x, z: ws(x, z, 0.022), x0, x1, z0, z0 + 0.13)
        xr = p['rear_glass_hw']; bf = p['cab_back'] - 0.002
        za, zb = belt + p['rear_glass_z0'], zr - 0.06
        tube(B, [(-xr, bf, za), (0, bf, za), (xr, bf, za), (xr, bf + 0.005, zb), (0, bf + 0.005, zb), (-xr, bf + 0.005, zb)], 0.014, 'rubber', 5, closed=True)
        # roof: pressed ribs and drip edge
        ff, fb = self.roof_f
        for x in (-0.36, -0.12, 0.12, 0.36):
            tube(B, [(x, lerp(fb, ff - 0.04, b), zr + 0.040 + p['roof_crown'] * (1 - (x / (self.wu(zr) - 0.12)) ** 2) * (1 - (2 * b - 1) ** 4)) for b in (0.1, 0.25, 0.5, 0.75, 0.9)], 0.009, 'paint', 4)

    def bed(self):
        super().bed(); p = self.p; B = self.B; xi = self.bed_xi; fl = p['bed_floor']; f0, f1 = p['bed_f0'], p['tail'] + p['post']; top = p['bed_top']
        L = f0 - f1
        for sx in (1, -1):
            for i in range(7):                                                       # side ribs
                f = lerp(f1 + 0.12, f0 - 0.12, i / 6)
                box(B, (sx * (xi - 0.008), f, (fl + top) / 2 - 0.02), (0.018, 0.07, top - fl - 0.10), 'paint', 0.007, seg=1)
            for f in (f1 + 0.10, lerp(f1, f0, 0.5), f0 - 0.10):                      # stake pockets on the rail
                box(B, (sx * (self.w(f) - p['step'] - 0.035), f, top + 0.003), (0.055, 0.075, 0.006), 'under', 0.002)
            tube(B, [(sx * (self.w(f) - p['step'] + 0.002), f, top) for f in (f1, lerp(f1, f0, 0.5), f0)], 0.011, 'paint', 5)
            tube(B, [(sx * (self.w(f) - 0.004), f, p['crease'] - 0.14) for f in (f1 + 0.08, self.fR - p['Ra'] - 0.05)], 0.008, 'paint', 4)
            pts = [(sx * (xi - 0.022), f1 + 0.02 + 0.16 * t, top - 0.04 - 0.19 * t - 0.05 * math.sin(math.pi * t)) for t in (i / 9 for i in range(10))]
            for i in range(9): tube(B, pts[i:i + 2], 0.006 if i % 2 else 0.010, 'steel', 4)   # tailgate chain
        for i in range(-8, 9):                                                       # pressed floor beads between the ribs
            if i % 2: tube(B, [(i * xi * 0.105, f1 + 0.06, fl + 0.002), (i * xi * 0.105, f0 - 0.08, fl + 0.002)], 0.007, 'bedfloor', 4)
        for x in (-0.55, -0.18, 0.18, 0.55): box(B, (x, f0 - 0.048, (fl + top) / 2), (0.07, 0.014, top - fl - 0.09), 'paint', 0.006, seg=1)
        tube(B, [(-xi, f0 - 0.022, top + 0.004), (xi, f0 - 0.022, top + 0.004)], 0.016, 'paint', 5)

    def interior(self):
        super().interior(); p = self.p; B = self.B; belt = p['belt']; fl = p['sill'] + 0.07
        w = p['hw'] - 0.13; cf = p['cowl_f']; dz = belt - 0.09; dx = p['driver_x']
        for sx in (1, -1):                                                           # kick panels: no slot beside the feet
            box(B, (sx * (self.w(p['door_f0']) - 0.085), p['door_f0'] - 0.01, (fl + belt) / 2 - 0.02), (0.11, 0.08, belt - fl), 'dash')
        for sf, bench, tag in p['seats']: vhd.seat_bench(B, w, sf, fl + p['seat_h'])
        tube(B, [(-w, cf - 0.352, dz + 0.078), (0, cf - 0.364, dz + 0.080), (w, cf - 0.352, dz + 0.078)], 0.022, 'plastic', 6)   # padded lip
        for x in (-w + 0.07, -0.16, 0.16, w - 0.07):                                 # air vents
            ring_rr(B, (x, cf - 0.366, dz + 0.035), 0.055, 0.028, 0.012, 0.009, 0.006, 'chrome', -1, 3, 0.004)
            for i in (-1, 0, 1): box(B, (x, cf - 0.366, dz + 0.035 + i * 0.014), (0.09, 0.008, 0.005), 'plastic')
        for i in (-1, 1):
            for j in range(7):
                a = math.radians(-135 + 45 * j)
                box(B, (dx + i * 0.085 + 0.043 * math.sin(a), cf - 0.388, dz + 0.085 + 0.043 * math.cos(a)), (0.004, 0.003, 0.011), 'under', rot=(0, math.degrees(a), 0))
            tube(B, [(dx + i * 0.085 + 0.060 * math.cos(a), cf - 0.386, dz + 0.085 + 0.060 * math.sin(a)) for a in (j * math.pi / 6 for j in range(12))], 0.006, 'chrome', 4, closed=True)
        ring_rr(B, (-dx, cf - 0.374, dz - 0.02), 0.175, 0.068, 0.02, 0.008, 0.006, 'chrome', -1, 3, 0.003)   # glove box
        cyl(B, (-dx, cf - 0.376, dz + 0.02), (-dx, cf - 0.392, dz + 0.02), 0.014, 'chrome', 6)
        for i in range(2):
            x = -0.06 + i * 0.12
            cyl(B, (x, cf - 0.37, dz + 0.012), (x, cf - 0.395, dz + 0.012), 0.018, 'plastic', 8)
        box(B, (-0.02, cf - 0.376, dz - 0.035), (0.18, 0.006, 0.014), 'chrome', 0.002)
        for x, wd in ((dx + 0.14, 0.07), (dx + 0.0, 0.09), (dx - 0.16, 0.055)):       # pedals
            box(B, (x, cf - 0.14, fl + 0.085), (wd, 0.022, 0.09), 'rubber', 0.008, rot=(-30, 0, 0), seg=1)
            tube(B, [(x, cf - 0.14, fl + 0.085), (x, cf - 0.05, fl + 0.18)], 0.009, 'chassis', 4)
        for i in range(-3, 4): box(B, (dx + i * 0.056, cf - 0.45, fl + 0.008), (0.012, 0.42, 0.008), 'rubber', 0.003)
        revolve(B, [(0.075, fl + 0.005), (0.06, fl + 0.02), (0.035, fl + 0.06), (0.022, fl + 0.10), (0.016, fl + 0.11)], 14, (0.012, cf - 0.54, 0), 'rubber', 'z')
        tube(B, [(-0.14, cf - 0.72, fl + 0.02), (-0.14, cf - 0.60, fl + 0.14), (-0.14, cf - 0.57, fl + 0.19)], 0.012, 'chrome', 4)   # handbrake
        cyl(B, (-0.14, cf - 0.60, fl + 0.14), (-0.14, cf - 0.555, fl + 0.215), 0.019, 'plastic', 6)
        for sx in (1, -1):
            tube(B, [(sx * 0.03, p['ws_top_f'] - 0.075, p['zr'] - 0.012), (sx * (dx + 0.18), p['ws_top_f'] - 0.075, p['zr'] - 0.012)], 0.006, 'chrome', 4)

P = dict(wb=3.05, R=0.38, Ra=0.455, tw=0.20, track=0.725, hw=0.865, nose=2.375, tail=-2.725, bumper_out=0.10, rc=0.13, taper_f=1.25, taper=0.05,
         sill=0.37, belt=1.10, crease=0.935, step=0.012, zmid=0.885, gap=0.008, door_f0=0.88, door_f0s=[0.88], door_f1=[-0.30], cab_back=-0.50,
         bed_f0=-0.56, post=0.05, bed_top=1.08, bed_floor=0.62, cowl_f=1.02, cowl_len=0.07, hood_z1=1.10, hood_z0=1.035, hood_crown=0.02, hood_bulge=0.012,
         bulge_w=0.5, bow=0.012, nose_z0=0.58, grille_hw=0.61, grille_z0=0.645, grille_z1=0.90, zr=1.66, tumble=0.095, ws_top_f=0.56, a_slant=0.45,
         ring_rf=0.09, ring_rr=0.07, ws_bow=0.035, ws_frame=0.035, rear_glass_hw=0.52, rear_glass_z0=0.13, roof_crown=0.03, flare=0.022, flare_w=0.05,
         frame_z=0.47, driver_x=0.38, seats=[(-0.10, True, 'bench')], seat_h=0.30, mirror=mirror, tailgate=tailgate, front=front, rear=rear, lugs=22, hd=True)

def build():
    kit = Kit('PickupClassic')
    HD(kit, P).build()
    kit.meta.update(maker_en='Madarik Cars', maker_ar='مدارك للسيارات', model_en='D-1', model_ar='د-١', cls='single-cab farm pickup', seats=3, mass_empty=1450, mass_full=2450,
                    paint_default=[0.86, 0.85, 0.80])
    return kit

def decor(d, base, sm, metal):
    """fine scratches in the paint: lighter, duller lines"""
    from vkit import KINDS
    import numpy as np
    paint = np.isin(d['k'], [KINDS[n]['id'] for n in ('paint', 'paint2')])
    s = vhd.scratches(d['P'][paint]) * 0.3
    base[paint] = base[paint] * (1 - s[:, None]) + np.array((0.42, 0.39, 0.34), np.float32) * s[:, None]
    sm[paint] = sm[paint] * (1 - 0.5 * s)
    return base, sm, metal

if __name__ == '__main__':
    mode = sys.argv[1] if len(sys.argv) > 1 else 'preview'
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    if mode == 'preview': vfin.preview(kit, '/tmp/veh', sys.argv[2] if len(sys.argv) > 2 else 'p', 5.1, 1.75, which=tuple(sys.argv[3].split(',')) if len(sys.argv) > 3 else ('front', 'rear', 'side'))
    else:
        style = dict(dust=0.55, rust=0.3, bleach=0.55, dust_rgb=(0.69, 0.60, 0.46), rgb=dict(dash=(0.27, 0.23, 0.18), seat=(0.40, 0.31, 0.21)))
        vfin.finish(kit, repo, style, decor, 5.1, 1.75, lod1=12000, lod2=3000, wt1=800, l1_drop=('dial',), normal=vhd.normal_map,
                    tag=sys.argv[2] if len(sys.argv) > 2 else 'final')
