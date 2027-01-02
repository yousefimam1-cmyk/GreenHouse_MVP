"""Parametric pickup body (single or double cab) for the Madarik Cars pickups. Original design: the shapes come from the
numbers in the parameter dict and the face / tail functions of each vehicle, not from any real model."""
import math
from vkit import *

class Pickup:
    def __init__(self, kit, p):
        self.kit = kit; self.p = p
        self.B = kit.part('Body'); self.G = kit.part('Glass')
        self.fF = p['wb'] / 2; self.fR = -p['wb'] / 2
        self.fn = p['nose'] - p['bumper_out']          # front face of the nose panel
        self.C = (0, 0, 0.9); self.CC = (0, (p['cowl_f'] + p['cab_back']) / 2, 1.2)

    # ------------------------------------------------ shape functions
    def w(self, f):
        p = self.p
        t = smooth((f - p['taper_f']) / (self.fn - p['taper_f']))
        t2 = smooth((p['bed_f0'] - f) / (p['bed_f0'] - p['tail']))
        return p['hw'] - p['taper'] * t * t - p.get('tail_taper', 0.0) * t2
    def hood_z(self, f):
        p = self.p; t = max(0.0, min(1.0, (f - p['cowl_f']) / (self.fn - p['cowl_f'])))
        return lerp(p['hood_z1'], p['hood_z0'], t ** p.get('hood_pow', 1.4))
    def zbot(self, f):
        p = self.p; n = p.get('arch_n', 2.0)
        for fc in (self.fF, self.fR):
            d = abs(f - fc)
            if d < p['Ra']: return max(p['sill'], p['R'] + p['Ra'] * (1 - (d / p['Ra']) ** n) ** (1 / n))
        return p['sill']
    def flare(self, f, z):
        p = self.p; m = 0.0; n = p.get('arch_n', 2.0)
        for fc in (self.fF, self.fR):
            if abs(f - fc) > p['Ra'] + 0.3: continue
            zz = z - p['R']
            d = abs((abs(f - fc) ** n + abs(zz) ** n) ** (1 / n) - p['Ra'])
            if zz > -0.08: m = max(m, math.exp(-(d / p['flare_w']) ** 2))
        return p['flare'] * m
    def fs(self, fa, fb, step=0.13):
        p = self.p; lo, hi = min(fa, fb), max(fa, fb); pts = [(lo, 2), (hi, 2)]
        n = max(1, int((hi - lo) / step))
        pts += [(lerp(lo, hi, i / n), 0) for i in range(1, n)]
        for fc in (self.fF, self.fR):
            for i in range(0, 15):
                f = fc + p['Ra'] * math.cos(math.pi * i / 14)
                if lo + 0.012 < f < hi - 0.012: pts.append((f, 1))
        pts.sort(); out = []
        for f, pr in pts:
            if out and f - out[-1][0] < 0.03:
                if pr > out[-1][1]: out[-1] = (f, pr)
                continue
            out.append((f, pr))
        return [f for f, _ in out]
    def rows(self, top, mode):
        p = self.p; s = p['step']; cr = p['crease']; belt = p['belt']
        r = [('L', 0.05, 0.0), ('L', 0.014, 0.2), ('L', 0.0, 0.6), ('L', 0.0, 1.0), ('A', 0.0, cr - 0.014), ('A', s, cr + 0.004)]
        if mode in ('door', 'cab'): r += [('A', s + 0.004, belt - 0.06), ('A', s + 0.008, belt)]
        elif mode == 'fender': r += [('A', s + 0.006, top - 0.07), ('A', s + 0.02, top - 0.022), ('A', s + 0.05, top), ('A', s + 0.105, top + 0.008)]
        elif mode == 'bed':
            r += [('A', s + 0.004, top - 0.075), ('A', s + 0.004, top - 0.05), ('A', s - 0.012, top - 0.044), ('A', s - 0.012, top - 0.008), ('A', s - 0.004, top), ('A', s + 0.075, top), ('A', s + 0.075, top - 0.04)]
        return r
    def skin(self, cols, mode, sx, top_fn=None):
        p = self.p; pts = []
        for (px, pf, nx, nf, zb, straight) in cols:
            row = []
            for (m, dx, zv) in self.rows(top_fn(pf) if top_fn else 0, mode):
                z = zb + (p['zmid'] - zb) * zv if m == 'L' else zv
                if straight and z < p['crease'] - 0.005: dx -= self.flare(pf, z)
                row.append(V(sx * (px + nx * dx), pf + nf * dx, z))
            pts.append(row)
        return pts
    def straight(self, fa, fb, step=0.13):
        return [(self.w(f), f, -1.0, 0.0, self.zbot(f), True) for f in self.fs(fa, fb, step)]

    # ------------------------------------------------ lower body
    def lower(self):
        p = self.p; B = self.B; g = p['gap']; fn = self.fn; rc = p['rc']; wn = self.w(fn)
        for sx in (1, -1):
            sd = 'L' if sx > 0 else 'R'
            # fender: door front edge -> front corner -> edge of the nose panel
            cols = self.straight(p['door_f0'] + g / 2, fn - rc)
            for i in range(1, 6):
                a = math.radians(90 * i / 5)
                cols.append((wn - rc + rc * math.cos(a), fn - rc + rc * math.sin(a), -math.cos(a), -math.sin(a), lerp(p['sill'], p['nose_z0'], smooth(i / 5)), False))
            panel(B, self.skin(cols, 'fender', sx, self.hood_z), 'paint', c=self.C)
            # cab lower rear quarter: door back edge -> rear corner -> centre of the back wall
            rr = 0.06; fb = p['cab_back']; wb_ = self.w(fb)
            cols = self.straight(p['door_f1'][-1] - g / 2, fb + rr)[::-1]
            for i in range(1, 5):
                a = math.radians(90 * i / 4)
                cols.append((wb_ - rr + rr * math.cos(a), fb + rr - rr * math.sin(a), -math.cos(a), math.sin(a), p['sill'], False))
            cols.append((0.0, fb, 0.0, 1.0, p['sill'], False))
            panel(B, self.skin(cols, 'cab', sx), 'paint', c=self.C)
            # doors
            for k, (f0, f1) in enumerate(zip(p['door_f0s'], p['door_f1'])):
                self.door(sx, f0, f1, ('F' if k == 0 else 'R') + sd, k)
            # bed side
            self.bed_side(sx)
            # wheel wells
            for fc, nm in ((self.fF, 'f'), (self.fR, 'r')):
                x_in = p['track'] - p['tw'] / 2 - 0.10
                prof = [(p['Ra'] - 0.012, sx * (self.w(fc) - 0.065)), (p['Ra'] - 0.012, sx * x_in)]
                zc_ = p['R']; n_ = p.get('arch_n', 2.0); a0_ = math.asin(max(-0.14, min(0.9, (p['sill'] - p['R'] - 0.03) / p['Ra']))); a1_ = math.pi - a0_
                se = lambda i, j: 1.0 / (abs(math.cos(a0_ + (a1_ - a0_) * i / 16)) ** n_ + abs(math.sin(a0_ + (a1_ - a0_) * i / 16)) ** n_) ** (1 / n_)
                for fl_ in (True, False):
                    revolve(B, prof, 16, (0, fc, zc_), 'under', 'x', se, a0=a0_, a1=a1_, flip=fl_)
                    revolve(B, [(p['Ra'] - 0.012, sx * x_in), (0.0, sx * x_in)], 16, (0, fc, zc_), 'under', 'x', se, a0=a0_, a1=a1_, flip=fl_)
        # nose panel with the grille opening
        go, z0o, z1o = p['grille_hw'], p['grille_z0'], p['grille_z1']
        gx = wn - rc - g / 2
        xs = [gx, go] + [go * t for t in (0.5, 0.0, -0.5)] + [-go, -gx]
        s = p['step']; cr = p['crease']
        pts = []
        for x in xs:
            f = fn + p['bow'] * (1 - (x / gx) ** 2); top = self.hood_z(fn)
            rws = [(0, p['nose_z0']), (0, z0o), (0, z1o), (0, cr - 0.014), (s, cr + 0.004), (s + 0.006, top - 0.07), (s + 0.02, top - 0.022), (s + 0.05, top), (s + 0.105, top + 0.008)]
            pts.append([V(x, f - dx, z) for dx, z in rws])
        self.nose_f = lambda x: fn + p['bow'] * (1 - (x / gx) ** 2)
        panel(B, pts, 'paint', c=self.C, cell=lambda i, j: None if (1 <= i <= 4 and j == 1) else 'paint')
        box(B, (0, fn - 0.09, (z0o + z1o) / 2), (2 * go + 0.1, 0.02, z1o - z0o + 0.1), 'under')
        # hood
        hf0 = p['cowl_f'] + p['cowl_len']; hf1 = fn - (s + 0.105) - g
        A = [-1, -0.94, -0.75, -0.5, -0.25, 0, 0.25, 0.5, 0.75, 0.94, 1]
        pts = []
        for i in range(9):
            f = lerp(hf0, hf1, i / 8); hwd = self.w(f) - (s + 0.105) - g
            row = []
            for a in A:
                z = self.hood_z(f) + 0.008 + p['hood_crown'] * (1 - a * a) + p['hood_bulge'] * smooth((p['bulge_w'] - abs(a)) / 0.14)
                if i == 8: z -= 0.006
                row.append(V(a * hwd, f + (p['bow'] * (1 - a * a) if i == 8 else 0), z))
            pts.append(row)
        panel(B, pts, 'paint', c=(0, 1.5, 0.3))
        # cowl with vents, wipers
        cf = p['cowl_f'] + p['cowl_len'] / 2
        box(B, (0, cf, p['hood_z1'] - 0.002), (2 * (self.w(cf) - 0.14), p['cowl_len'] + 0.02, 0.03), 'plastic', 0.006)
        for sx in (() if p.get('hd') else (1, -0.15)):
            sweep(B, [(sx * 0.62, cf, p['hood_z1'] + 0.02), (sx * 0.62 - 0.40, cf - 0.04, p['hood_z1'] + 0.035)], 0.014, 0.01, 'plastic')
        # sill backing and floor
        box(B, (0, (p['cowl_f'] + p['cab_back']) / 2, p['sill'] + 0.045), (2 * p['hw'] - 0.20, p['cowl_f'] - p['cab_back'] + 0.1, 0.05), 'under')

    def door(self, sx, f0, f1, tag, k):
        p = self.p; g = p['gap']; s = p['step']; belt = p['belt']; zt = p['zr'] - 0.06 - g / 2
        D = self.kit.part('Door_' + tag, (sx * self.w(f0), f0, p['sill'])); DG = self.kit.part('Door_' + tag + '_Glass', (sx * self.w(f0), f0, p['sill']))
        fa, fb = f0 - g / 2, f1 + g / 2
        fl = self.fs(fb, fa, 0.14)[::-1]                      # front -> back
        Ld = fa - fb; fr = 0.05
        us = sorted(set([round((fa - f) / Ld, 4) for f in fl] + [round(fr / Ld, 4), round(1 - fr / Ld, 4)]))
        us = [u for i, u in enumerate(us) if i == 0 or u == us[-1] or (u - us[i - 1] > 0.012 and us[-1] - u > 0.012)]
        lowr = self.rows(0, 'door'); nl = len(lowr)
        zup = [belt + 0.25 * (zt - belt), belt + 0.6 * (zt - belt), zt - fr, zt]
        slant = self.fA_top(k)
        def P(u, j, inset=0.0):
            if j < nl:
                f = lerp(fa, fb, u); m, dx, zv = lowr[j]; zb = self.zbot(f)
                z = zb + (p['zmid'] - zb) * zv if m == 'L' else zv
                if z < p['crease'] - 0.005: dx -= self.flare(f, z)
                return V(sx * (self.w(f) - dx - inset), f, z)
            z = zup[j - nl]; t = (z - belt) / (p['zr'] - belt)
            f = lerp(fa - slant * t, fb, u)
            return V(sx * (self.wu(z) - inset), f, z)
        nj = nl + len(zup)
        pts = [[P(u, j) for j in range(nj)] for u in us]
        ia = min(range(len(us)), key=lambda i: abs(us[i] - fr / Ld)); ib = min(range(len(us)), key=lambda i: abs(us[i] - (1 - fr / Ld)))
        win = lambda i, j: (ia <= i < ib) and (nl - 1 <= j < nj - 2)
        panel(D, pts, 'paint', c=self.C, cell=lambda i, j: None if win(i, j) else 'paint')
        gp = [[P(u, j, 0.012) for j in range(nj)] for u in us]
        grid(DG, gp, 'glass', c=self.C, cell=lambda i, j: 'glass' if win(i, j) else None)
        grid(DG, gp, 'glass', c=self.C, inside=True, cell=lambda i, j: 'glass' if win(i, j) else None)
        if p.get('hd'):   # no daylight through: the window reveal, and a seal behind the gap round the door
            from vhd import tube, close_holes
            ins = lambda j: 0.07 if j < nl else 0.03
            close_holes(D, pts, [[P(u, j, ins(j)) for j in range(nj)] for u in us], win, 'dash')
            ring = [(i, 0) for i in range(len(us))] + [(len(us) - 1, j) for j in range(1, nj)] + [(i, nj - 1) for i in range(len(us) - 2, -1, -1)] + [(0, j) for j in range(nj - 2, 0, -1)]
            tube(D, [(v.x, -v.y, v.z) for v in (P(us[i], j, 0.016) for i, j in ring)], 0.012, 'rubber', 3, closed=True)
        # inner card and frame liner (seen from the cab)
        ip = [[P(u, j, 0.07 if j < nl else 0.03) for j in range(nj)] for u in us]
        grid(D, ip, 'dash', c=self.C, inside=True, cell=lambda i, j: None if win(i, j) else ('liner' if j >= nl - 1 else 'dash'))
        fm = lerp(fa, fb, 0.5)
        box(D, (sx * (self.w(fm) - s - 0.11), fm - 0.05, belt - 0.22), (0.07, Ld * 0.55, 0.05), 'plastic', 0.012)
        cyl(D, (sx * (self.w(fm) - s - 0.08), fa - 0.25, belt - 0.33), (sx * (self.w(fm) - s - 0.115), fa - 0.25, belt - 0.33), 0.022, 'chrome', 8)
        # outside handle, mirror
        hf = fb + 0.13; hz = p['crease'] + 0.075
        if p.get('handle', 'pull') == 'pull':
            box(D, (sx * (self.w(hf) - s + 0.002), hf, hz), (0.012, 0.15, 0.05), 'under', 0.004)
            box(D, (sx * (self.w(hf) - s + 0.016), hf, hz + 0.008), (0.016, 0.13, 0.022), 'chrome', 0.006)
            cyl(D, (sx * (self.w(hf) - s + 0.004), hf - 0.045, hz - 0.045), (sx * (self.w(hf) - s + 0.012), hf - 0.045, hz - 0.045), 0.011, 'chrome', 8)
        else:
            box(D, (sx * (self.w(hf) - s + 0.0), hf, hz), (0.014, 0.21, 0.07), 'under', 0.02)
            box(D, (sx * (self.w(hf) - s + 0.012), hf, hz + 0.008), (0.022, 0.19, 0.03), p.get('handle_k', 'paint'), 0.009)
        if k == 0: p['mirror'](self, D, sx, fa, belt)
        # gap backing strips
        zs = [p['sill'], p['crease'], belt]
        for f in (fa, fb):
            sweep(self.B, [(sx * (self.w(f) - 0.05 - 0.02), f, zs[0] + 0.02), (sx * (self.w(f) - 0.03), f, zs[1]), (sx * (self.w(f) - s - 0.03), f, zs[2])], 0.04, 0.04, 'under')

    def fA_top(self, k): return self.p['a_slant'] if k == 0 else 0.0
    def wu(self, z):
        p = self.p; t = (z - p['belt']) / (p['zr'] - p['belt'])
        return p['hw'] - (p['step'] + 0.008) - p['tumble'] * t

    # ------------------------------------------------ cab upper ring, glass, roof
    def cab(self):
        p = self.p; B = self.B; G = self.G; g = p['gap']; belt = p['belt']; zr = p['zr']
        rf, rr = p['ring_rf'], p['ring_rr']; bow = p['ws_bow']
        f0s, f1s = p['door_f0s'], p['door_f1']
        def colsat(z, ins):
            t = (z - belt) / (zr - belt); wu = self.wu(z) - ins
            ff = lerp(p['cowl_f'], p['ws_top_f'], t) - ins; fb = p['cab_back'] + p.get('back_lean', 0.02) * t + ins
            r1 = max(0.01, rf - ins); r2 = max(0.01, rr - ins)
            xg = wu - r1 - p['ws_frame']
            c = []
            for x in (0, xg * 0.35, xg * 0.7, xg): c.append((x, ff + bow * (1 - (x / (wu - r1)) ** 2)))
            for i in range(0, 4):
                a = math.radians(90 - 30 * i); c.append((wu - r1 + r1 * math.cos(a), ff - r1 + r1 * math.sin(a)))
            for k in range(len(f0s)):
                sl = self.fA_top(k) * t
                c.append((wu, f0s[k] + g / 2 - sl)); c.append((wu, f1s[k] - g / 2))
            c.append((wu, fb + r2))
            for i in range(1, 4):
                a = math.radians(30 * i); c.append((wu - r2 + r2 * math.cos(a), fb + r2 - r2 * math.sin(a)))
            xr = p['rear_glass_hw']
            for x in (xr, xr * 0.5, 0): c.append((x, fb))
            return c
        zs = [belt, belt + 0.04, belt + p['rear_glass_z0'], zr - 0.06, zr]
        nd = len(f0s); i_door = [8 + 2 * k for k in range(nd)]; nc = 8 + 2 * nd + 1 + 3 + 3
        i_rear0 = nc - 3
        def cell(i, j):
            if j >= 4: return 'paint'
            if i < 3 and 1 <= j <= 3: return None          # windscreen
            if i in i_door and j <= 2: return None           # door openings
            if (i - 1) in i_door[:-1]: return None           # doors of a double cab meet: no body cell between them
            if i >= i_rear0 and j == 2: return None          # rear window
            return 'paint'
        for sx in (1, -1):
            def mk(ins, extra=True):
                rows_ = [[(sx * x, f, z) for (x, f) in colsat(z, ins)] for z in zs]
                if extra:
                    rows_.append([(sx * x, f, zr + 0.026) for (x, f) in colsat(zr, ins + 0.022)])
                    rows_.append([(sx * x, f, zr + 0.044) for (x, f) in colsat(zr, ins + 0.075)])
                return [[V(*rows_[j][i]) for j in range(len(rows_))] for i in range(nc)]
            panel(B, mk(0.0), 'paint', c=self.CC, cell=cell)
            gp = mk(0.008, False)
            gc = lambda i, j: 'glass' if ((i < 3 and 1 <= j <= 3) or (i >= i_rear0 and j == 2)) else None
            grid(G, gp, 'glass', c=self.CC, cell=gc); grid(G, gp, 'glass', c=self.CC, inside=True, cell=gc)
            grid(B, mk(0.035, False), 'liner', c=self.CC, inside=True, cell=lambda i, j: 'liner' if cell(i, j) else None)
            if p.get('hd'):   # jambs: the outer shell joined to the liner round every opening
                from vhd import close_holes
                q = mk(0.035, False); close_holes(B, mk(0.0, False), q, lambda i, j: cell(i, j) is None, 'liner')
                top_ = [V(sx * x, f, zr + 0.006) for (x, f) in colsat(zr, 0.11)]      # and the headliner joined to the walls
                grid(B, [[r[-1] for r in q], top_], 'liner'); grid(B, [[r[-1] for r in q], top_], 'liner', flip=True)
            # drip rail
            top = colsat(zr, -0.004)
            sweep(B, [(sx * top[7][0], top[7][1] + 0.02, zr + 0.012), (sx * top[7][0], top[-7][1], zr + 0.012)], 0.012, 0.014, 'paint')
            # window rubber
            for k in range(nd):
                pass
        # roof and headliner
        top = colsat(zr, 0.075); wr = top[8][0]; ff = top[0][1]; fb = top[-1][1]
        A = [-1, -0.8, -0.5, 0, 0.5, 0.8, 1]; Bv = [0, 0.12, 0.35, 0.65, 0.88, 1]
        pts = [[V(a * (wr + 0.004), lerp(ff - bow * a * a, fb, b), zr + 0.043 + p['roof_crown'] * (1 - a * a) * (1 - (2 * b - 1) ** 4)) for a in A] for b in Bv]
        grid(B, pts, 'paint', c=(0, self.CC[1], 1.0))
        grid(B, [[q - Vector((0, 0, 0.035)) for q in r] for r in pts], 'liner', c=(0, self.CC[1], 1.0), inside=True)
        self.roof_z = zr + 0.043 + p['roof_crown']; self.roof_f = (ff, fb)

    # ------------------------------------------------ bed
    def bed_side(self, sx):
        p = self.p; B = self.B; top = p['bed_top']; f0, f1 = p['bed_f0'], p['tail'] + p['post']
        cols = self.straight(f1, f0)
        panel(B, self.skin(cols, 'bed', sx, lambda f: top), 'paint', c=self.C)
        xi = self.w(self.fR) - p['step'] - 0.075
        fl = p['bed_floor']
        grid(B, [[V(sx * xi, f0, fl), V(sx * xi, f0, top - 0.04)], [V(sx * xi, f1, fl), V(sx * xi, f1, top - 0.04)]], 'paint', c=self.C, inside=True)
        # rear post with the lamps, wheel hump
        box(B, (sx * (xi + 0.042), f1 - 0.0, (fl - 0.12 + top) / 2), (0.085, 0.05, top - fl + 0.12), 'paint', 0.006)
        xin = p['track'] - p['tw'] / 2 - 0.13
        box(B, (sx * (xi + xin) / 2, self.fR, fl + 0.11), (xi - xin + 0.01, p['Ra'] * 2.0, 0.25), 'paint', 0.04, taper=(1.0, 0.82))
        for i in range(4):
            f = lerp(f1 + 0.25, f0 - 0.25, i / 3)
            sweep(B, [(sx * (self.w(f) + 0.004), f - 0.035, top - 0.085), (sx * (self.w(f) + 0.022), f - 0.02, top - 0.11), (sx * (self.w(f) + 0.022), f + 0.02, top - 0.11), (sx * (self.w(f) + 0.004), f + 0.035, top - 0.085)], 0.009, 0.009, 'steel')
        self.bed_xi = xi

    def bed(self):
        p = self.p; B = self.B; xi = self.bed_xi; fl = p['bed_floor']; f0, f1 = p['bed_f0'], p['tail'] + p['post']; top = p['bed_top']
        L = f0 - f1; fm = (f0 + f1) / 2
        xin = p['track'] - p['tw'] / 2 - 0.13; fa_, fb_ = self.fR + p['Ra'] + 0.02, self.fR - p['Ra'] - 0.02
        box(B, (0, fm, fl - 0.025), (2 * xin, L, 0.05), 'bedfloor')
        for sx in (1, -1):
            box(B, (sx * (xi + 0.05 + xin) / 2, (f0 + fa_) / 2, fl - 0.025), (xi + 0.05 - xin, f0 - fa_, 0.05), 'bedfloor')
            box(B, (sx * (xi + 0.05 + xin) / 2, (fb_ + f1) / 2, fl - 0.025), (xi + 0.05 - xin, fb_ - f1, 0.05), 'bedfloor')
        for i in range(-4, 5):
            box(B, (i * xi * 0.21, fm, fl + 0.005), (0.07, L - 0.04, 0.012), 'bedfloor', 0.004, seg=1)
        # headboard
        box(B, (0, f0 - 0.022, (fl + top) / 2 + 0.0), (2 * (xi + 0.07), 0.044, top - fl), 'paint', 0.008)
        # tailgate
        T = self.kit.part('Tailgate', (0, f1 - 0.02, fl)); tw = xi - 0.006
        box(T, (0, f1 - 0.0, (fl + top) / 2 - 0.012), (2 * tw, 0.05, top - fl + 0.02), 'paint', 0.008)
        p['tailgate'](self, T, f1 - 0.025, tw, fl, top)
        self.kit.anchor('Anchor_Bed', (0, fm, fl + 0.012))
        self.kit.meta['bed'] = dict(length=round(L - 0.05, 2), width=round(2 * xi, 2), height=round(top - fl, 2))

    # ------------------------------------------------ interior
    def interior(self):
        p = self.p; B = self.B; belt = p['belt']; fl = p['sill'] + 0.07
        w = p['hw'] - 0.13
        cf = p['cowl_f']
        # floor, firewall, dash with a binnacle and a shelf
        box(B, (0, (cf + p['cab_back']) / 2, fl - 0.01), (2 * w + 0.06, cf - p['cab_back'], 0.03), 'rubber')
        box(B, (0, cf - 0.04, (fl + belt) / 2), (2 * w + 0.06, 0.04, belt - fl), 'dash')
        dz = belt - 0.09
        box(B, (0, cf - 0.19, dz), (2 * w + 0.04, 0.34, 0.16), 'dash', 0.035, seg=2)
        box(B, (0, cf - 0.26, dz - 0.16), (2 * w, 0.10, 0.20), 'dash', 0.02, rot=(12, 0, 0))
        dx = p['driver_x']
        box(B, (dx, cf - 0.30, dz + 0.085), (0.36, 0.16, 0.11), 'dash', 0.03)
        for i in (-1, 1):
            cyl(B, (dx + i * 0.085, cf - 0.385, dz + 0.085), (dx + i * 0.085, cf - 0.375, dz + 0.087), 0.058, 'dial', 14)
        box(B, (-0.02, cf - 0.365, dz + 0.0), (0.22, 0.02, 0.10), 'plastic', 0.006)
        for i in range(3): cyl(B, (-0.09 + i * 0.07, cf - 0.385, dz - 0.07), (-0.09 + i * 0.07, cf - 0.365, dz - 0.07), 0.016, 'chrome', 8)
        box(B, (-dx, cf - 0.367, dz - 0.02), (0.34, 0.012, 0.13), 'plastic', 0.004)
        # gear lever
        cyl(B, (0.02, cf - 0.55, fl), (0.0, cf - 0.50, fl + 0.34), 0.011, 'chrome', 6); cyl(B, (0.0, cf - 0.50, fl + 0.33), (0.0, cf - 0.498, fl + 0.38), 0.026, 'plastic', 8)
        hip = []
        for (sf, bench, tag) in p['seats']:
            sz = fl + p['seat_h']
            if bench and not p.get('hd'):
                box(B, (0, sf, sz - 0.07), (2 * w - 0.06, 0.50, 0.16), 'seat', 0.05, seg=2)
                box(B, (0, sf - 0.27, sz + 0.25), (2 * w - 0.06, 0.13, 0.56), 'seat', 0.05, rot=(-14, 0, 0), seg=2)
            elif not bench:
                for sx in (1, -1):
                    box(B, (sx * dx, sf, sz - 0.07), (0.50, 0.50, 0.16), 'seat', 0.05, seg=2)
                    box(B, (sx * dx, sf - 0.27, sz + 0.25), (0.48, 0.12, 0.56), 'seat', 0.05, rot=(-14, 0, 0), seg=2)
                    box(B, (sx * dx, sf - 0.345, sz + 0.62), (0.24, 0.09, 0.17), 'seat', 0.035, rot=(-14, 0, 0), seg=2)
                box(B, (0, sf + 0.05, sz - 0.12), (0.22, 0.6, 0.22), 'dash', 0.03)
            if not hip: hip = (dx, sf - 0.05, sz + 0.06)
        box(B, (0, p['cab_back'] + 0.045, (fl + belt) / 2 + 0.1), (2 * w + 0.04, 0.03, belt - fl + 0.2), 'liner')
        steering_wheel(self.kit, (dx, hip[1] + p.get('sw_df', 0.42), hip[2] + p.get('sw_dz', 0.36)), p.get('sw_r', 0.20), p.get('sw_tilt', 28), **(dict(N=32, Mn=8) if p.get('hd') else {}))
        k = self.kit
        k.anchor('Anchor_Driver', hip); k.anchor('Anchor_CabCam', (hip[0], hip[1] - 0.05, hip[2] + 0.62))
        k.anchor('Anchor_Exit', (p['hw'] + 0.75, hip[1], 0.0))
        # inner mirror, sun visors
        box(B, (0, p['ws_top_f'] - 0.10, p['zr'] - 0.07), (0.22, 0.02, 0.06), 'plastic', 0.008)
        for sx in (1, -1): box(B, (sx * dx, p['ws_top_f'] - 0.13, p['zr'] - 0.005), (0.36, 0.15, 0.015), 'liner', 0.005, rot=(8, 0, 0))

    # ------------------------------------------------ chassis
    def chassis(self):
        p = self.p; B = self.B; R = p['R']; fF, fR = self.fF, self.fR; tr = p['track']
        fz = p['frame_z']
        for sx in (1, -1):
            box(B, (sx * 0.40, (self.fn + p['tail']) / 2 - 0.05, fz), (0.07, self.fn - p['tail'] - 0.35, 0.12), 'chassis')
            # leaf springs rear, shocks
            sweep(B, [(sx * 0.52, fR + 0.62, R + 0.07), (sx * 0.52, fR + 0.3, R - 0.02), (sx * 0.52, fR, R - 0.05), (sx * 0.52, fR - 0.3, R - 0.02), (sx * 0.52, fR - 0.62, R + 0.07)], 0.065, 0.03, 'chassis')
            cyl(B, (sx * 0.46, fR + 0.08, R - 0.03), (sx * 0.40, fR + 0.25, fz + 0.1), 0.028, 'steel', 8)
            # front: lower arm, strut
            sweep(B, [(sx * 0.36, fF + 0.14, R - 0.06), (sx * (tr - 0.12), fF, R - 0.10), (sx * 0.36, fF - 0.14, R - 0.06)], 0.05, 0.035, 'chassis')
            cyl(B, (sx * (tr - 0.2), fF, R - 0.06), (sx * (tr - 0.30), fF, R + 0.38), 0.04, 'steel', 8)
            # mud flaps behind the rear wheels
            box(B, (sx * tr, fR - p['Ra'] - 0.035, R + 0.02), (p['tw'] + 0.07, 0.012, 0.36), 'rubber', 0.003, rot=(-6, 0, 0))
            if p.get('front_flaps'): box(B, (sx * tr, fF - p['Ra'] - 0.03, R + 0.04), (p['tw'] + 0.05, 0.012, 0.26), 'rubber', 0.003, rot=(-6, 0, 0))
        for f in (fF + 0.45, 0.5, -0.4, fR + 0.75, fR - 0.7): box(B, (0, f, fz), (0.80, 0.06, 0.09), 'chassis')
        cyl(B, (-(tr - 0.06), fR, R), (tr - 0.06, fR, R), 0.045, 'chassis', 10)
        revolve(B, [(0.0, -0.17), (0.10, -0.14), (0.15, -0.05), (0.15, 0.05), (0.10, 0.14), (0.0, 0.17)], 12, (0.0, fR, R), 'chassis', 'x')
        cyl(B, (0, fR + 0.12, R), (0, 0.55, fz - 0.02), 0.035, 'steel', 8)                      # prop shaft
        box(B, (0, 0.85, fz - 0.03), (0.30, 0.55, 0.26), 'chassis', 0.05)                       # gearbox
        box(B, (0, fF + 0.05, fz + 0.02), (0.62, 0.72, 0.42), 'chassis', 0.06)                  # engine underside
        cyl(B, (-(tr - 0.08), fF, R - 0.02), (tr - 0.08, fF, R - 0.02), 0.03, 'chassis', 8)
        # exhaust (right side) and tank (left)
        ex = -0.56
        path = [(ex + 0.2, fF - 0.3, fz - 0.06), (ex, 0.3, fz - 0.09), (ex, -0.9, fz - 0.09), (ex, fR + 0.5, fz - 0.03), (ex, fR - 0.35, fz + 0.06), (ex - 0.02, p['tail'] + 0.12, fz - 0.05)]
        for a, b in zip(path[:-1], path[1:]): cyl(B, a, b, 0.026, 'steel', 8)
        cyl(B, (ex, -0.35, fz - 0.09), (ex, -0.95, fz - 0.09), 0.075, 'steel', 10)
        self.kit.anchor('Anchor_Exhaust', path[-1])
        box(B, (0.56, fR + 0.95, fz - 0.02), (0.30, 0.75, 0.22), 'chassis', 0.04)
        box(B, (0, self.fn - 0.16, p['nose_z0'] - 0.10), (1.30, 0.04, 0.34), 'under')            # radiator / valance backing
        box(B, (0, self.fn - 0.20, (p['sill'] + p['nose_z0']) / 2 + 0.02), (2 * self.w(self.fn) - 0.10, 0.05, p['nose_z0'] - p['sill']), 'under', 0.01)

    def wheels(self):
        p = self.p
        for nm, f in (('Front', self.fF), ('Back', self.fR)):
            for sx, sd in ((1, 'L'), (-1, 'R')):
                wheel(self.kit, f'Wheel_{nm}_{sd}', sx * p['track'], f, p['R'], p['tw'], sx, p.get('rim_r'), p.get('wheel_style', 'steel'), lugs=p.get('lugs', 22), nuts=p.get('nuts', 5), rimk=p.get('rimk', 'paint2'), vent=p.get('vent'))

    def build(self):
        p = self.p; k = self.kit
        self.lower(); self.cab(); self.bed(); self.interior(); self.chassis(); self.wheels()
        p['front'](self); p['rear'](self)
        L = p['nose'] - p['tail']
        k.col('Col_Body', (0, (p['nose'] + p['tail']) / 2, (p['sill'] + p['belt']) / 2), (2 * p['hw'], L, p['belt'] - p['sill']))
        k.col('Col_Cab', (0, (p['cowl_f'] + p['cab_back']) / 2 - 0.1, (p['belt'] + self.roof_z) / 2), (2 * p['hw'] - 0.2, p['cowl_f'] - p['cab_back'] - 0.3, self.roof_z - p['belt']))
        k.meta.update(length=round(L, 3), width=round(2 * p['hw'], 3), height=round(self.roof_z, 3), wheelbase=p['wb'], track=round(2 * p['track'], 3),
                      wheel_radius=p['R'], wheel_width=p['tw'], ride_height=p['sill'])
