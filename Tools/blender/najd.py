"""Najdi mud-brick building blocks (original designs in the Najd vernacular): battered mud walls with a sunken roof,
triangular vents, stepped corner finials, white gypsum trim, painted plank doors, beam ends, spouts."""
import math
from mzlib import *
import patterns

MUD, MUD2 = 'c9945f', 'a8733f'


def mats(height=6.0):
    M = {}
    M['mud'] = m_plaster("mud", hexc(MUD), hexc(MUD2), patch=0.45, grain=16, finger=0.55, straw=0.55, bump=0.5, bevel=0.06,
                         ground=(hexc('7d5638'), 0.8), top=(hexc('e2bd8e'), height * 0.55, height * 1.05), streak=(height, 0.55))
    M['mud']["edge_r"] = 0.10
    M['white'] = m_plaster("juss", hexc('f2e8d2'), hexc('d8c7a2'), patch=1.4, grain=20, finger=0.25, bump=0.25, bevel=0.025)
    M['woodX'] = m_wood("woodX", hexc('7a5232'), axis='X', bevel=0.015)
    M['woodY'] = m_wood("woodY", hexc('7a5232'), axis='Y', bevel=0.015)
    M['woodZ'] = m_wood("woodZ", hexc('7a5232'), axis='Z', bevel=0.015)
    M['trunk'] = m_wood("trunk", hexc('8a6a48'), hexc('5c4127'), axis='Z', planks=0.0, bump=0.9, bevel=0.02)
    M['void'] = m_flat("void", hexc('2b1e17'), vary=0.0, bevel=0.0, bump=0.0)
    M['thatch'] = m_wood("thatch", hexc('d0a659'), hexc('8f6a2c'), axis='Y', planks=0.07, bump=1.0, rough=0.95)
    M['door1'] = m_image("door1", patterns.najdi_door("door1", seed=1, accent=patterns.RED)); M['door1']["uv_scale"] = 3.0
    M['door2'] = m_image("door2", patterns.najdi_door("door2", seed=4, accent=patterns.BLU, leaves=2)); M['door2']["uv_scale"] = 2.6
    M['shut'] = m_image("shut", patterns.najdi_shutter("shut", accent=patterns.BLU)); M['shut']["uv_scale"] = 2.5
    M['shut2'] = m_image("shut2", patterns.najdi_shutter("shut2", seed=9, accent=patterns.GRN)); M['shut2']["uv_scale"] = 2.5
    M['lamp'] = m_flat("lamp", hexc('f6c860'), rough=0.5, vary=0.05)
    M['iron'] = m_flat("iron", hexc('3a3432'), rough=0.6, metal=0.0, vary=0.1)
    return M


class Wall:
    """One battered block. Faces: 'S' (-Y, front), 'N', 'E' (+X), 'W'."""
    def __init__(self, M, x, y, w, d, h, parapet=0.5, batter=0.03, z=0.0, roof=True):
        self.M, self.x, self.y, self.w, self.d, self.h, self.z = M, x, y, w, d, h, z
        self.H = h + parapet
        self.b = batter * self.H                       # inward lean at the top, per side
        self.parts = []
        tx, ty = (w - 2 * self.b) / w, (d - 2 * self.b) / d
        body = box("body", (w, d, self.H), (x, y, z), M['mud'], taper=tx, taper_y=ty)
        if roof and parapet > 0:
            c = box("c", (w - 2 * self.b - 0.6, d - 2 * self.b - 0.6, parapet + 0.2), (x, y, z + h), M.get('roof', M['mud']))
            cut(body, c)
        self.body = body
        self.parapet = parapet

    def inset(self, zz):
        return self.b * (zz - self.z) / self.H

    def frame(self, side):
        """origin on the wall face at ground, unit vectors along the wall (u) and outwards (n), wall length."""
        x, y, w, d = self.x, self.y, self.w, self.d
        return {'S': ((x, y - d / 2), (1, 0), (0, -1), w), 'N': ((x, y + d / 2), (-1, 0), (0, 1), w),
                'E': ((x + w / 2, y), (0, 1), (1, 0), d), 'W': ((x - w / 2, y), (0, -1), (-1, 0), d)}[side]

    def at(self, side, u, zz, out=0.0):
        """World point on a face: u metres along from the face centre, zz above the block base, out metres proud."""
        (ox, oy), (ux, uy), (nx, ny), L = self.frame(side)
        k = out - self.inset(zz + self.z)
        return (ox + ux * u + nx * k, oy + uy * u + ny * k, self.z + zz)

    def rz(self, side):
        return {'S': 0.0, 'N': math.pi, 'E': math.pi / 2, 'W': -math.pi / 2}[side]

    def _add(self, o, detail=0):
        if detail: tag(o, detail)
        self.parts.append(o); return o

    def pocket(self, side, u, zz, w, h, depth=0.22, mat=None):
        p = self.at(side, u, zz, 0.3)
        c = box("c", (w, depth + 0.3 + self.b, h), (0, 0, 0), mat or self.M['void'])
        # push in so the back sits `depth` behind the face
        (ox, oy), (ux, uy), (nx, ny), L = self.frame(side)
        c = move(c, (p[0] - nx * (depth + 0.3 + self.b) / 2, p[1] - ny * (depth + 0.3 + self.b) / 2, p[2]), (0, 0, self.rz(side)))
        cut(self.body, c)

    def vent(self, side, u, zz, s=0.2, depth=0.16):
        p = self.at(side, u, zz, 0.0)
        (ox, oy), (ux, uy), (nx, ny), L = self.frame(side)
        c = prism("c", [(-s / 2, 0), (s / 2, 0), (0, s * 0.95)], depth * 2 + 0.3, mat=self.M['void'])
        c = move(c, (p[0], p[1], p[2]), (0, 0, self.rz(side)))
        cut(self.body, c)

    def vents(self, side, u, zz, rows=3, s=0.2, gap=0.3):
        """Triangle of triangles (rows 3-2-1 from the bottom) or a single row when rows == 1 with count u = list."""
        for r in range(rows):
            n = rows - r
            for i in range(n):
                self.vent(side, u + (i - (n - 1) / 2) * gap, zz + r * gap * 0.85, s)

    def vent_row(self, side, zz, n, s=0.2, span=None):
        L = self.frame(side)[3]
        span = span or (L - 1.2)
        for i in range(n):
            self.vent(side, (i - (n - 1) / 2) * span / max(n - 1, 1), zz, s)

    def slab(self, side, u, zz, w, h, mat, out=-0.14, thick=0.06, rot90=False):
        """Door / shutter leaf with its painted image."""
        o = box("leaf", (w, thick, h), (0, 0, 0), mat, bevel=0.0)
        uv_planar(o, 'Y')
        p = self.at(side, u, zz, out)
        self._add(move(o, p, (0, 0, self.rz(side))))

    def strip(self, side, u, zz, w, h, mat=None, out=0.03, thick=0.08, bevel=0.0, detail=0):
        o = box("strip", (w, thick, h), (0, 0, 0), mat or self.M['white'], bevel=bevel)
        p = self.at(side, u, zz, out - thick / 2)
        self._add(move(o, p, (0, 0, self.rz(side))), detail)

    def door(self, side, u=0.0, w=1.05, h=2.05, mat='door1', frame=True, step=True):
        self.pocket(side, u, 0.0, w, h, 0.18)
        self.slab(side, u, 0.02, w - 0.04, h - 0.04, self.M[mat], out=-0.12)
        if frame:
            self.strip(side, u - w / 2 - 0.11, 0, 0.2, h + 0.1)
            self.strip(side, u + w / 2 + 0.11, 0, 0.2, h + 0.1)
            self.strip(side, u, h + 0.02, w + 0.62, 0.22)
            self.strip(side, u, h + 0.24, w + 0.2, 0.16)
            self.strip(side, u, h + 0.40, 0.3, 0.14, detail=1)
        if step:
            o = box("step", (w + 0.5, 0.45, 0.14), (0, 0, 0), self.M['mud'], bevel=0.03)
            p = self.at(side, u, 0.0, 0.2)
            self._add(move(o, (p[0], p[1], self.z), (0, 0, self.rz(side))), 2)

    def window(self, side, u, zz=1.2, w=0.6, h=0.8, mat='shut', frame=True, open_=False):
        self.pocket(side, u, zz, w, h, 0.2)
        self.slab(side, u, zz + 0.02, w - 0.04, h - 0.04, self.M[mat], out=-0.13, thick=0.05)
        if frame:
            self.strip(side, u, zz - 0.12, w + 0.3, 0.12, detail=1)
            self.strip(side, u, zz + h, w + 0.3, 0.12, detail=1)
            self.strip(side, u - w / 2 - 0.08, zz, 0.14, h, detail=1)
            self.strip(side, u + w / 2 + 0.08, zz, 0.14, h, detail=1)

    def band(self, zz, h=0.22, sides='SNEW'):
        for s in sides:
            L = self.frame(s)[3]
            self.strip(s, 0, zz, L - 2 * self.inset(zz + self.z) + 0.06, h)

    def beams(self, side, zz=None, step=0.62, r=0.065, out=0.2):
        zz = self.h - 0.28 if zz is None else zz
        L = self.frame(side)[3] - 1.0
        n = max(2, int(L / step))
        for i in range(n + 1):
            u = (i - n / 2) * L / n
            p = self.at(side, u, zz, -0.1)
            (ox, oy), (ux, uy), (nx, ny), _ = self.frame(side)
            a = math.atan2(ny, nx)
            o = cyl("beam", r, out + 0.1, (0, 0, 0), self.M['woodZ'], segs=5)
            self._add(move(o, p, (0, math.pi / 2, a)), 2)

    def spout(self, side, u, length=0.75):
        p = self.at(side, u, self.h + 0.02, -0.2)
        (ox, oy), (ux, uy), (nx, ny), _ = self.frame(side)
        a = math.atan2(ny, nx)
        o = box("spout", (length + 0.2, 0.13, 0.09), (0, 0, 0), self.M['woodX'])
        o = move(o, ((length + 0.2) / 2, 0, 0))
        self._add(move(o, p, (0, math.radians(8), a)), 2)

    def merlons(self, sides='SNEW', step=0.62, w=0.34, h=0.36, corners=True):
        top = self.H
        t = 0.3
        for s in sides:
            L = self.frame(s)[3] - 2 * self.b
            n = max(1, int((L - 1.1) / step))
            for i in range(n + 1):
                u = (i - n / 2) * (L - 1.1) / max(n, 1)
                p = self.at(s, u, top, -t / 2 - 0.0)
                k = 0.85 + 0.3 * ((i * 7 + len(self.parts) * 3) % 5) / 4.0
                o = prism("merlon", [(-w / 2 * k, 0), (w / 2 * k, 0), (0.02 * (k - 1), h * k)], t, mat=self.M['mud'])
                self._add(move(o, (p[0], p[1], self.z + top - 0.02), (0, 0, self.rz(s))), 1)
        if corners:
            for sx in (-1, 1):
                for sy in (-1, 1):
                    cx = self.x + sx * (self.w / 2 - self.b - 0.2); cy = self.y + sy * (self.d / 2 - self.b - 0.2)
                    self._add(finial(self.M, (cx, cy, self.z + top - 0.02)), 1)

    def bench(self, side, u, w=1.6):
        o = box("bench", (w, 0.5, 0.42), (0, 0, 0), self.M['mud'], bevel=0.05)
        p = self.at(side, u, 0.0, 0.22)
        self._add(move(o, (p[0], p[1], self.z), (0, 0, self.rz(side))), 1)

    def all(self):
        return [self.body] + self.parts


def finial(M, loc, s=1.0, mat='mud'):
    """Stepped corner finial: three shrinking blocks, white-capped."""
    a = box("f1", (0.46 * s, 0.46 * s, 0.26 * s), (0, 0, 0), M[mat])
    b = box("f2", (0.32 * s, 0.32 * s, 0.24 * s), (0, 0, 0.26 * s), M[mat])
    c = box("f3", (0.18 * s, 0.18 * s, 0.24 * s), (0, 0, 0.50 * s), M['white'], taper=0.5)
    return move(join([a, b, c], "finial"), loc)


def yard_wall(M, p0, p1, h=2.1, t=0.36, merlon_step=0.0, cap=True):
    """Straight mud wall between two ground points (top is rounded by a cap strip)."""
    x0, y0 = p0; x1, y1 = p1
    L = math.hypot(x1 - x0, y1 - y0); a = math.atan2(y1 - y0, x1 - x0)
    parts = [box("yw", (L + t, t, h), (0, 0, 0), M['mud'], taper=1.0, taper_y=0.72)]
    if cap:
        parts.append(box("ywc", (L + t, t * 0.8, 0.12), (0, 0, h - 0.02), M['mud'], bevel=0.04, taper_y=0.6))
    if merlon_step > 0:
        n = max(1, int(L / merlon_step))
        for i in range(n + 1):
            u = (i - n / 2) * (L - 0.6) / max(n, 1)
            parts.append(tag(prism("m", [(-0.17, 0), (0.17, 0), (0, 0.34)], t * 0.7, (u, 0, h + 0.08), M['mud']), 1))
    return move(join(parts, "yardwall"), ((x0 + x1) / 2, (y0 + y1) / 2, 0), (0, 0, a))


def gate(M, loc, rot_z=0.0, w=2.2, h=2.5, mat='door2', pier=0.7):
    """Gate with two mud piers, a lintel block with vents and a two-leaf painted door. Opening faces -Y before rotation."""
    parts = []
    for sx in (-1, 1):
        parts.append(box("pier", (pier, pier, h + 0.9), (sx * (w / 2 + pier / 2), 0, 0), M['mud'], taper=0.86))
        parts.append(finial(M, (sx * (w / 2 + pier / 2), 0, h + 0.88), 0.9))
    lint = box("lintel", (w + 0.2, 0.5, 0.75), (0, 0, h), M['mud'])
    for i in range(5):
        c = prism("c", [(-0.1, 0), (0.1, 0), (0, 0.19)], 0.3, (-0.6 + i * 0.3, -0.25, h + 0.3), M['void'])
        cut(lint, c)
    parts.append(lint)
    parts.append(box("gl", (w + 0.1, 0.1, 0.2), (0, -0.24, h - 0.02), M['white']))
    leaf = box("leaf", (w, 0.07, h), (0, 0, 0), M[mat]); uv_planar(leaf, 'Y')
    parts.append(move(leaf, (0, 0.05, 0)))
    return move(join(parts, "gate"), loc, (0, 0, rot_z))


def porch(M, x, y, w, d, h=2.5, cols=3, thatch=True):
    """Shade porch: palm-trunk posts, beams and a palm-frond roof. Centre of its floor at (x, y)."""
    parts = []
    for i in range(cols):
        px = x - w / 2 + 0.15 + i * (w - 0.3) / (cols - 1)
        parts.append(cyl("post", 0.11, h, (px, y - d / 2 + 0.15, 0), M['trunk'], segs=7, r_top=0.09))
        parts.append(tag(box("cap", (0.3, 0.3, 0.08), (px, y - d / 2 + 0.15, h - 0.02), M['woodX']), 2))
    parts.append(box("pb", (w + 0.3, 0.14, 0.14), (x, y - d / 2 + 0.15, h + 0.05), M['woodX']))
    n = max(3, int(w / 0.7))
    for i in range(n + 1):
        px = x - w / 2 + i * w / n
        parts.append(tag(box("raft", (0.09, d + 0.35, 0.09), (px, y - 0.1, h + 0.19), M['woodY'], rot=(math.radians(-3), 0, 0)), 2))
    if thatch:
        parts.append(box("thatch", (w + 0.5, d + 0.55, 0.12), (x, y - 0.12, h + 0.27), M['thatch'], rot=(math.radians(-3), 0, 0), bevel=0.03))
    return parts


def stairs(M, x, y, width, rise, run, rot_z=0.0, steps=None):
    """Solid mud stair: starts at (x, y), climbs along +X before rotation; side parapet on the outer (-Y) side."""
    steps = steps or max(3, int(round(rise / 0.2)))
    sh, sd = rise / steps, run / steps
    pts = [(0, 0)]
    for i in range(steps):
        pts += [(i * sd, (i + 1) * sh), ((i + 1) * sd, (i + 1) * sh)]
    pts += [(run, 0)]
    st = prism("stairs", pts, width, mat=M['mud'])
    rail = prism("rail", [(0, 0), (0, 0.75), (run, rise + 0.75), (run, 0)], 0.24, (0, -width / 2 - 0.1, 0), M['mud'])
    return move(join([st, rail], "stairs"), (x, y, 0), (0, 0, rot_z))


def tower(M, x, y, r=1.9, h=8.2, segs=12):
    """Round tapering watch tower with a white crown band, vents and merlons."""
    rt = r * 0.74
    prof = [(r * 1.04, 0), (r, 0.5), (rt, h), (rt, h + 0.55), (rt - 0.3, h + 0.55), (rt - 0.3, h + 0.1), (0.01, h + 0.1)]
    body = lathe("tower", prof, (x, y, 0), M['mud'], segs=segs, sharp=35)
    parts = []
    for k in range(segs):
        a = 2 * math.pi * (k + 0.5) / segs
        rr = rt - 0.15
        parts.append(tag(prism("tm", [(-0.2, 0), (0.2, 0), (0, 0.4)], 0.3, (x + rr * math.cos(a), y + rr * math.sin(a), h + 0.53), M['mud'], rot=(0, 0, a + math.pi / 2)), 1))
    for zz, n in ((h * 0.55, 4), (h * 0.8, 6)):
        for k in range(n):
            a = 2 * math.pi * (k + 0.25) / n
            rr = r + (rt - r) * (zz - 0.5) / (h - 0.5)
            c = prism("c", [(-0.11, 0), (0.11, 0), (0, 0.42)], 0.7, (x + rr * math.cos(a), y + rr * math.sin(a), zz), M['void'], rot=(0, 0, a + math.pi / 2))
            cut(body, c)
    band = lathe("tband", [(rt + 0.045 + (r - rt) * 0.06, h - 0.5), (rt + 0.045, h - 0.2)], (x, y, 0), M['white'], segs=segs, cap_bottom=False)
    return [body, band] + parts


def lantern(M, loc):
    a = box("l1", (0.05, 0.3, 0.05), (0, -0.15, 0.3), M['iron'])
    b = box("l2", (0.16, 0.16, 0.24), (0, -0.3, 0.02), M['lamp'], taper=0.7)
    c = box("l3", (0.2, 0.2, 0.04), (0, -0.3, 0.26), M['iron'])
    return tag(move(join([a, b, c], "lantern"), loc), 2)
