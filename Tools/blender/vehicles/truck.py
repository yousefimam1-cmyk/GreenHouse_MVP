"""Cab-over truck base (half-ton truck, water tanker) for the Madarik Cars trucks. Original design."""
import math
from vkit import *
from pickup import Pickup

class CabOver(Pickup):
    def __init__(self, kit, p):
        super().__init__(kit, p); self.C = (0, (self.fn + p['cab_back']) / 2, 1.0)
    def rows(self, top, mode):
        p = self.p; s = p['step']; cr = p['crease']; belt = p['belt']
        return [('L', 0.05, 0.0), ('L', 0.014, 0.2), ('L', 0.0, 0.6), ('L', 0.0, 1.0), ('A', 0.0, cr - 0.014), ('A', s, cr + 0.004), ('A', s + 0.004, belt - 0.06), ('A', s + 0.008, belt)]

    def lower(self):
        p = self.p; B = self.B; g = p['gap']; fn = self.fn; rc = p['rc']; wn = self.w(fn)
        nl = 4
        for sx in (1, -1):
            sd = 'L' if sx > 0 else 'R'
            # front quarter: door front edge -> corner -> centre of the face (lamp opening cut in the face)
            cols = self.straight(p['door_f0'] + g / 2, fn - rc) if p['door_f0'] + g / 2 < fn - rc - 0.02 else [(self.w(p['door_f0']), p['door_f0'] + g / 2, -1.0, 0.0, p['sill'], True)]
            n0 = len(cols)
            for i in range(1, 6):
                a = math.radians(90 * i / 5)
                cols.append((wn - rc + rc * math.cos(a), fn - rc + rc * math.sin(a), -math.cos(a), -math.sin(a), lerp(p['sill'], p['nose_z0'], smooth(i / 5)), False))
            xs = [p['lamp_x1'], p['lamp_x0'], p['lamp_x0'] * 0.5, 0.0]
            for x in xs: cols.append((x, fn + p['bow'] * (1 - (x / (wn - rc)) ** 2), 0.0, -1.0, p['nose_z0'], False))
            # face rows: lamp band between z0 and z1
            def frows(top):
                s = p['step']; cr = p['crease']; belt = p['belt']
                return [('A', 0.03, p['nose_z0']), ('A', 0.0, p['nose_z0'] + 0.05), ('A', 0.0, p['lamp_z0']), ('A', 0.0, p['lamp_z1']), ('A', 0.0, cr - 0.014), ('A', s, cr + 0.004), ('A', s + 0.004, belt - 0.06), ('A', s + 0.008, belt)]
            pts = []
            for ci, (px, pf, nx, nf, zb, straight) in enumerate(cols):
                t = 0.0 if ci < n0 else min(1.0, (ci - n0 + 1) / 5)
                ra = self.rows(0, 'cab'); rb = frows(0); row = []
                for (m, dx, zv), (_, dx2, z2) in zip(ra, rb):
                    z = zb + (p['zmid'] - zb) * zv if m == 'L' else zv
                    if straight and z < p['crease'] - 0.005: dx -= self.flare(pf, z)
                    z = lerp(z, z2, t); dx = lerp(dx, dx2, t)
                    row.append(V(sx * (px + nx * dx), pf + nf * dx, z))
                pts.append(row)
            i_l = n0 + 5
            panel(B, pts, 'paint', c=self.C, cell=lambda i, j: None if (i == i_l and j == 2) else 'paint')
            # rear quarter and back wall
            rr = 0.05; fb = p['cab_back']; wb_ = self.w(fb)
            cols = self.straight(p['door_f1'][-1] - g / 2, fb + rr)[::-1]
            for i in range(1, 5):
                a = math.radians(90 * i / 4)
                cols.append((wb_ - rr + rr * math.cos(a), fb + rr - rr * math.sin(a), -math.cos(a), math.sin(a), p['sill'], False))
            cols.append((0.0, fb, 0.0, 1.0, p['sill'], False))
            panel(B, self.skin(cols, 'cab', sx), 'paint', c=self.C)
            for k, (f0, f1) in enumerate(zip(p['door_f0s'], p['door_f1'])): self.door(sx, f0, f1, ('F' if k == 0 else 'R') + sd, k)
            # front wheel well
            fc = self.fF; x_in = p['track'] - p['tw'] / 2 - 0.10; a0_ = math.asin(max(-0.14, min(0.9, (p['sill'] - p['R'] - 0.03) / p['Ra']))); a1_ = math.pi - a0_
            for fl_ in (True, False):
                revolve(B, [(p['Ra'] - 0.012, sx * (self.w(fc) - 0.065)), (p['Ra'] - 0.012, sx * x_in)], 16, (0, fc, p['R']), 'under', 'x', a0=a0_, a1=a1_, flip=fl_)
                revolve(B, [(p['Ra'] - 0.012, sx * x_in), (0.0, sx * x_in)], 16, (0, fc, p['R']), 'under', 'x', a0=a0_, a1=a1_, flip=fl_)
            # step under the door
            sf = (p['door_f0'] + self.fF + p['Ra']) / 2
            box(B, (sx * (p['hw'] - 0.10), sf, p['sill'] - 0.12), (0.17, p['door_f0'] - self.fF - p['Ra'] - 0.04, 0.03), 'chassis', 0.008)
            for df in (-0.1, 0.1): box(B, (sx * (p['hw'] - 0.16), sf + df, p['sill'] - 0.05), (0.03, 0.03, 0.14), 'chassis')
        self.nose_f = lambda x: fn + p['bow'] * (1 - (x / (wn - rc)) ** 2)
        zc = (p['lamp_z0'] + p['lamp_z1']) / 2
        box(B, (0, fn - 0.07, zc), (2 * p['lamp_x1'] + 0.06, 0.02, p['lamp_z1'] - p['lamp_z0'] + 0.08), 'under')
        box(B, (0, (fn + p['cab_back']) / 2, p['sill'] + 0.045), (2 * p['hw'] - 0.20, fn - p['cab_back'] - 0.05, 0.05), 'under')
        # wipers on the screen base, engine hump is in the interior
        for sx in (1, -0.2):
            sweep(B, [(sx * 0.55, p['cowl_f'] + 0.012, p['belt'] + 0.03), (sx * 0.55 - 0.36, p['cowl_f'] - 0.06, p['belt'] + 0.30)], 0.014, 0.01, 'plastic')

    def frame(self, tail, twin=False):
        """ladder frame, axles, springs, tank, exhaust, spare"""
        p = self.p; B = self.B; R = p['R']; fF, fR = self.fF, self.fR; tr = p['track']; fz = p['frame_z']; fx = p.get('frame_x', 0.38)
        Rr = p.get('R_rear', R)
        for sx in (1, -1):
            box(B, (sx * fx, (self.fn + tail) / 2 - 0.1, fz), (0.07, self.fn - tail - 0.4, 0.16), 'chassis')
            for fc, rad in ((fF, R), (fR, Rr)):
                sweep(B, [(sx * (fx + 0.09), fc + 0.60, rad + 0.10), (sx * (fx + 0.09), fc + 0.3, rad + 0.0), (sx * (fx + 0.09), fc, rad - 0.03), (sx * (fx + 0.09), fc - 0.3, rad + 0.0), (sx * (fx + 0.09), fc - 0.60, rad + 0.10)], 0.07, 0.04, 'chassis')
                cyl(B, (sx * (fx + 0.02), fc + 0.10, rad), (sx * (fx - 0.02), fc + 0.22, fz + 0.12), 0.03, 'steel', 8)
            rw = p.get('tw_rear', p['tw']) * (2.25 if twin else 1.0)
            box(B, (sx * p.get('track_rear', tr), fR - Rr - 0.10, Rr + 0.05), (rw + 0.06, 0.012, 0.42), 'rubber', 0.003, rot=(-6, 0, 0))
            box(B, (sx * tr, fF - p['Ra'] - 0.03, R + 0.05), (p['tw'] + 0.06, 0.012, 0.28), 'rubber', 0.003, rot=(-6, 0, 0))
        n = int((self.fn - tail) / 0.85)
        for i in range(n): box(B, (0, lerp(self.fn - 0.5, tail + 0.2, i / (n - 1)), fz), (2 * fx, 0.06, 0.10), 'chassis')
        cyl(B, (-(tr - 0.06), fF, R), (tr - 0.06, fF, R), 0.04, 'chassis', 10)
        trr = p.get('track_rear', tr)
        cyl(B, (-(trr - 0.06), fR, Rr), (trr - 0.06, fR, Rr), 0.055, 'chassis', 10)
        revolve(B, [(0.0, -0.20), (0.12, -0.16), (0.18, -0.06), (0.18, 0.06), (0.12, 0.16), (0.0, 0.20)], 12, (0.0, fR, Rr), 'chassis', 'x')
        cyl(B, (0, fR + 0.14, Rr), (0, fF - 0.5, fz - 0.05), 0.04, 'steel', 8)
        box(B, (0, fF - 0.15, fz - 0.02), (0.55, 0.95, 0.42), 'chassis', 0.06)                  # engine under the cab
        box(B, (0, fF - 0.85, fz - 0.05), (0.30, 0.5, 0.26), 'chassis', 0.05)
        # fuel tank left, battery box and air tank right, exhaust
        cyl(B, (fx + 0.30, fF - 1.05, fz - 0.05), (fx + 0.30, fF - 1.75, fz - 0.05), 0.20, 'galv', 14)
        for f in (fF - 1.2, fF - 1.6): sweep(B, [(fx + 0.09, f, fz + 0.12), (fx + 0.52, f, fz + 0.12), (fx + 0.52, f, fz - 0.24)], 0.04, 0.006, 'chassis')
        box(B, (-(fx + 0.26), fF - 1.25, fz - 0.06), (0.34, 0.42, 0.30), 'chassis', 0.02)
        ex = -(fx + 0.12)
        path = [(ex + 0.25, fF - 0.4, fz - 0.10), (ex, fF - 1.6, fz - 0.14), (ex, fR + 0.9, fz - 0.14), (ex - 0.25, fR + 0.75, fz - 0.16)]
        for a, b in zip(path[:-1], path[1:]): cyl(B, a, b, 0.032, 'steel', 8)
        cyl(B, (ex, fF - 1.75, fz - 0.14), (ex, fF - 2.35, fz - 0.14), 0.09, 'steel', 10)
        self.kit.anchor('Anchor_Exhaust', path[-1])

    def truck_wheels(self, twin=False):
        p = self.p
        for sx, sd in ((1, 'L'), (-1, 'R')):
            wheel(self.kit, f'Wheel_Front_{sd}', sx * p['track'], self.fF, p['R'], p['tw'], sx, p.get('rim_r'), p.get('front_style', 'hub'), lugs=p.get('lugs', 20), nuts=p.get('nuts', 6), rimk=p.get('rimk', 'paint2'))
            wheel(self.kit, f'Wheel_Back_{sd}', sx * p.get('track_rear', p['track']), self.fR, p.get('R_rear', p['R']), p.get('tw_rear', p['tw']), sx, p.get('rim_r'), 'dish', twin=twin, lugs=p.get('lugs', 20), nuts=p.get('nuts', 6), rimk=p.get('rimk', 'paint2'))

    def bed(self): pass
