"""Mazraa machine kit: geometry helpers shared in origin with Tools/blender/vehicles/vkit.py (bpy 5.x). Original designs only: see /plan VEHICLES.md.
Space used by the build scripts: x = to the car's left (driver side), f = forward, z = up, metres,
origin on the ground midway between the axles. V(x, f, z) maps to Blender (front = -Y)."""
import bpy, bmesh, math, json, os, uuid
import numpy as np
from mathutils import Vector, Matrix

def V(x, f, z): return Vector((x, -f, z))
def lerp(a, b, t): return a + (b - a) * t
def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
def frange(a, b, n): return [a + (b - a) * i / n for i in range(n + 1)]

# kind: (unity material, base colour, metallic, smoothness, tint, wear class)
KINDS = {}
KIND_IDS = []
def kind(name, mat, rgb, metal=0.0, smooth_=0.3, tint=0.0, wear='plain'):
    KINDS[name] = dict(id=len(KIND_IDS), mat=mat, rgb=rgb, metal=metal, smooth=smooth_, tint=tint, wear=wear)
    KIND_IDS.append(name)
# atlas kinds (cell or palette slot in matlas.py) and the few extra materials
for _n, _c in dict(clay=(.50,.13,.055), teal=(.045,.21,.23), cream=(.70,.64,.50), frame=(.085,.085,.09), steel=(.42,.42,.41), soil=(.62,.61,.59),
                   galv=(.55,.56,.56), rubber=(.04,.04,.042), poly=(.72,.73,.68), grain=(.66,.45,.18), straw=(.66,.52,.27), plastic=(.05,.05,.055),
                   under=(.03,.03,.032), seat=(.30,.24,.17), hose=(.05,.05,.05), wood=(.40,.28,.17), chrome=(.8,.8,.8), hazard=(.7,.3,.05), badge=(.7,.64,.5),
                   dial=(.7,.69,.63), red=(.5,.05,.03), belt=(.16,.14,.12), net=(.5,.6,.55), rope=(.5,.42,.28), green=(.12,.34,.10)).items(): kind(_n, 'MAtlas', _c)
KINDS['paint2'] = KINDS['cream']; KINDS['chassis'] = KINDS['frame']
kind('glass', 'VGlass', (.10,.14,.16), 0, .95)
kind('lamp_head', 'VLampHead', (.92,.92,.86), 0, .9)
kind('lamp_tail', 'VLampTail', (.55,.04,.04), 0, .85)
kind('lamp_amber', 'VLampAmber', (.8,.42,.05), 0, .85)
DETAIL = [0]   # detail of the faces being added: 0 = all LODs, 1 = LOD0 and LOD1, 2 = LOD0 only
class detail:
    def __init__(self, d): self.d = d
    def __enter__(self): self.o = DETAIL[0]; DETAIL[0] = self.d
    def __exit__(self, *a): DETAIL[0] = self.o

class Part:
    def __init__(self, name, pivot=(0, 0, 0)):
        self.name = name; self.pivot = V(*pivot); self.bm = bmesh.new()
        self.kl = self.bm.faces.layers.int.new('kind'); self.dl = self.bm.faces.layers.int.new('det')
        self.uv = None
    def face(self, vs, k, flip=False):
        if flip: vs = vs[::-1]
        try: f = self.bm.faces.new(vs)
        except ValueError: return None
        f[self.kl] = KINDS[k]['id']; f[self.dl] = DETAIL[0]; f.smooth = True
        return f
    def merge(self, bm2, k=None, mat=None):
        """append a temp bmesh (with its own 'kind' layer or a fixed kind)"""
        kl2 = bm2.faces.layers.int.get('kind')
        vm = {}
        for v in bm2.verts:
            co = v.co if mat is None else mat @ v.co
            vm[v] = self.bm.verts.new(co)
        for f in bm2.faces:
            try: nf = self.bm.faces.new([vm[v] for v in f.verts])
            except ValueError: continue
            nf[self.kl] = KINDS[k]['id'] if k else f[kl2]; nf[self.dl] = DETAIL[0]; nf.smooth = True
        bm2.free()

class Kit:
    def __init__(self, vid):
        self.id = vid; self.parts = {}; self.anchors = {}; self.cols = []; self.meta = {}; self.parents = {}; self.poses = {}; self.moves = {}
    def part(self, name, pivot=(0, 0, 0), parent=None, move=None):
        if name not in self.parts: self.parts[name] = Part(name, pivot)
        if parent: self.parents[name] = parent
        if move: self.moves[name] = move
        return self.parts[name]
    def anchor(self, name, pos, fwd=None): self.anchors[name] = pos
    def col(self, name, c, size): self.cols.append((name, c, size))

def tmp():
    bm = bmesh.new(); bm.faces.layers.int.new('kind'); return bm

def _setk(bm, faces, k):
    kl = bm.faces.layers.int.get('kind')
    for f in faces: f[kl] = KINDS[k]['id']

# ---------------------------------------------------------------- grids and panels
def need_flip(pts, c, inside=False):
    """True when the grid's natural normal points towards c (or away, for inside surfaces). Area-weighted vote of all cells."""
    cv = V(*c); vote = 0.0
    for i in range(len(pts) - 1):
        for j in range(len(pts[0]) - 1):
            a, b, d, e = pts[i][j], pts[i + 1][j], pts[i][j + 1], pts[i + 1][j + 1]
            n = (e - a).cross(d - b); m = (a + e) / 2 - cv
            if m.length > 1e-6: vote += n.dot(m.normalized())
    return (vote < 0) != inside

def grid(part, pts, k, flip=False, cell=None, c=None, inside=False):
    """pts[i][j] Vectors; k kind or cell(i,j)->kind/None. c: a point inside the body (sets the facing)."""
    bm = part.bm
    if c is not None: flip = need_flip(pts, c, inside)
    vs = [[bm.verts.new(p) for p in row] for row in pts]
    out = []
    for i in range(len(pts) - 1):
        for j in range(len(pts[0]) - 1):
            kk = cell(i, j) if cell else k
            if kk is None: continue
            q = [vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1]]
            f = part.face(q, kk, flip)
            if f: out.append(f)
    return out

def panel(part, pts, k, flip=False, cell=None, t=0.014, bev=0.004, rimk=None, seg=2, c=None, inside=False):
    """A sheet-metal panel: grid + inward rim + bevelled edge. cell may return None (hole: gets a rim too)."""
    if c is not None: flip = need_flip(pts, c, inside)
    bm = tmp(); kl = bm.faces.layers.int.get('kind')
    vs = [[bm.verts.new(p) for p in row] for row in pts]
    for i in range(len(pts) - 1):
        for j in range(len(pts[0]) - 1):
            kk = cell(i, j) if cell else k
            if kk is None: continue
            q = [vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1]]
            if flip: q = q[::-1]
            try: f = bm.faces.new(q)
            except ValueError: continue
            f[kl] = KINDS[kk]['id']
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    be = [e for e in bm.edges if e.is_boundary]
    if be and t > 0:
        nrm = {v: v.normal.copy() for e in be for v in e.verts}
        r = bmesh.ops.extrude_edge_only(bm, edges=be)
        nv = [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]
        # each new vert is linked by an edge to its source
        for v in nv:
            src = [e.other_vert(v) for e in v.link_edges if e.other_vert(v) in nrm]
            if src: v.co = src[0].co - nrm[src[0]] * t
        if rimk:
            for g in r['geom']:
                if isinstance(g, bmesh.types.BMFace): g[kl] = KINDS[rimk]['id']
        if bev > 0:
            be2 = [e for e in be if e.is_valid]
            bmesh.ops.bevel(bm, geom=be2, offset=bev, segments=seg, affect='EDGES', profile=0.5, clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces) if False else None
    part.merge(bm)

def box(part, c, size, k, bev=0.0, rot=None, taper=None, seg=1, mat=None):
    """c centre (x,f,z), size (sx, sf, sz). taper=(tx, tf) scales the top face."""
    bm = tmp()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        s = (1, 1)
        if taper and v.co.z > 0: s = taper
        v.co = Vector((v.co.x * size[0] * s[0], v.co.y * size[1] * s[1], v.co.z * size[2]))
    if bev > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=seg, affect='EDGES', profile=0.5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    M = Matrix.Translation(V(*c))
    if rot: M = M @ Matrix.Rotation(math.radians(rot[0]), 4, 'X') @ Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z')
    if mat: M = mat @ M
    part.merge(bm, k, M)

def revolve(part, prof, segs, c, k, axis='x', rmod=None, kf=None, a0=0.0, a1=2 * math.pi, flip=False):
    """prof: list of (r, a) with a along the axis. axis 'x' (wheels), 'f' or 'z'. rmod(i_seg, j_prof)->radius factor.
    kf(j)->kind per profile segment."""
    bm = part.bm; full = abs(a1 - a0 - 2 * math.pi) < 1e-6
    n = segs if full else segs + 1
    c = V(*c)
    rings = []
    for i in range(n):
        an = a0 + (a1 - a0) * i / segs
        row = []
        for j, (r, a) in enumerate(prof):
            rr = r * (rmod(i, j) if rmod else 1.0)
            u, w = math.cos(an) * rr, math.sin(an) * rr
            if axis == 'x': p = Vector((a, -u, w))
            elif axis == 'f': p = Vector((u, -a, w))
            else: p = Vector((u, -w, a))
            row.append(bm.verts.new(c + p))
        rings.append(row)
    for i in range(segs if not full else n):
        i2 = (i + 1) % n
        for j in range(len(prof) - 1):
            kk = kf(j) if kf else k
            if kk is None: continue
            if prof[j][0] < 1e-6 and prof[j + 1][0] < 1e-6: continue
            q = [rings[i][j], rings[i2][j], rings[i2][j + 1], rings[i][j + 1]]
            part.face(q, kk, flip)
    return rings

def weld(part, dist=1e-4): bmesh.ops.remove_doubles(part.bm, verts=part.bm.verts, dist=dist)

def cyl(part, p0, p1, r, k, segs=10, caps=True, r1=None):
    """cylinder between two points (x,f,z)"""
    a, b = V(*p0), V(*p1); d = b - a; L = d.length
    bm = tmp()
    bmesh.ops.create_cone(bm, cap_ends=caps, segments=segs, radius1=r, radius2=r if r1 is None else r1, depth=L)
    M = Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    part.merge(bm, k, M)

def sweep(part, path, w, h, k, bev=0.0, closed=False):
    """rectangular bar (w across, h) along a polyline of (x,f,z)"""
    pts = [V(*p) for p in path]
    for i in range(len(pts) - (0 if closed else 1)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        d = b - a
        bm = tmp(); bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts: v.co = Vector((v.co.x * w, v.co.y * h, v.co.z * (d.length + min(w, h) * 0.5)))
        if bev > 0:
            bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=1, affect='EDGES'); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        M = Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        part.merge(bm, k, M)

def prism(part, outline, x0, x1, k, bev=0.0, flipx=False):
    """outline [(f,z)] counter-clockwise seen from +x, extruded from x0 to x1"""
    bm = tmp()
    a = [bm.verts.new(V(x0, f, z)) for f, z in outline]
    b = [bm.verts.new(V(x1, f, z)) for f, z in outline]
    n = len(a)
    bm.faces.new(a); bm.faces.new(b[::-1])
    for i in range(n): bm.faces.new([a[i], b[i], b[(i + 1) % n], a[(i + 1) % n]][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bev > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=2, affect='EDGES', profile=0.5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    part.merge(bm, k)

# ---------------------------------------------------------------- wheels
def wheel(kit, name, x, f, R, W, side, rim_r=None, style='steel', twin=False, lugs=22, nuts=5, rimk='paint2', tread='road', vent=None):
    """side +1 = left. Pivot at the centre. Tyre with a stepped sidewall, grooves and shoulder blocks; dished steel rim."""
    p = kit.part(name, (x, f, R)); rim_r = rim_r or R * 0.60
    def one(xo, face_out):
        s = side * face_out
        h = W / 2
        # tyre profile (r, a) from the inner bead to the outer bead; a along the axle (outwards = +)
        prof = [(rim_r, -h * 0.72), (rim_r + 0.012, -h * 0.86), (R * 0.80, -h * 1.0), (R * 0.925, -h * 0.98), (R * 0.965, -h * 0.90),
                (R, -h * 0.80), (R, -h * 0.30), (R - 0.012, -h * 0.26), (R - 0.012, -h * 0.18), (R, -h * 0.14),
                (R, h * 0.14), (R - 0.012, h * 0.18), (R - 0.012, h * 0.26), (R, h * 0.30), (R, h * 0.80),
                (R * 0.965, h * 0.90), (R * 0.925, h * 0.98), (R * 0.80, h * 1.0), (rim_r + 0.012, h * 0.86), (rim_r, h * 0.72)]
        segs = lugs * 2
        deep = R * 0.06 if tread == 'farm' else 0.012
        def rmod(i, j):
            if j in (4, 5, 14, 15) and i % 2 == 0: return 1 - deep / R * (1.0 if j in (5, 14) else 0.6)
            if tread == 'farm' and j in (6, 9, 10, 13) and (i + (j > 9)) % 2 == 0: return 1 - deep / R
            return 1.0
        prof2 = [(r, xo + a * s) for r, a in prof]
        revolve(p, prof2, segs, (x, f, R), 'rubber', 'x', rmod, flip=(s > 0))
        # rim: barrel lip, dish, centre
        o = h * 0.72
        rp = [(rim_r, o), (rim_r - 0.012, o + 0.006), (rim_r - 0.03, o - 0.004), (rim_r - 0.045, o - 0.03), (rim_r * 0.80, o - 0.055),
              (rim_r * 0.52, o - 0.02), (rim_r * 0.36, o - 0.012), (rim_r * 0.33, o + 0.012), (rim_r * 0.2, o + 0.03), (0.0, o + 0.034)]
        if style == 'dish':   # deep truck wheel
            rp = [(rim_r, o), (rim_r - 0.012, o + 0.006), (rim_r - 0.03, o - 0.006), (rim_r - 0.04, o - 0.08), (rim_r * 0.62, o - 0.105),
                  (rim_r * 0.5, o - 0.085), (rim_r * 0.42, o - 0.085), (rim_r * 0.38, o - 0.04), (rim_r * 0.2, o - 0.025), (0.0, o - 0.023)]
        if style == 'hub':    # outward truck front hub
            rp = [(rim_r, o), (rim_r - 0.012, o + 0.006), (rim_r - 0.03, o - 0.006), (rim_r - 0.04, o - 0.04), (rim_r * 0.66, o - 0.05),
                  (rim_r * 0.60, o + 0.0), (rim_r * 0.42, o + 0.04), (rim_r * 0.38, o + 0.09), (rim_r * 0.2, o + 0.11), (0.0, o + 0.112)]
        kf = lambda j: (rimk if j < 7 else 'steel') if style != 'chrome' else 'chrome'
        revolve(p, [(r, xo + a * s) for r, a in rp], 20, (x, f, R), rimk, 'x', kf=kf, flip=(s > 0))
        # inner barrel back (closes the wheel from behind)
        revolve(p, [(rim_r, xo - o * s), (rim_r * 0.5, xo - o * s), (0.0, xo - o * s)], 12, (x, f, R), 'under', 'x', flip=(s < 0))
        old = DETAIL[0]; DETAIL[0] = 2
        # vent slots and nuts
        nv, vl, vw, vr = vent or ((8, 0.20, 0.085, 0.68) if style == 'steel' else (6, 0.20, 0.085, 0.56))
        dz = {'steel': o - 0.040, 'dish': o - 0.094, 'hub': o - 0.046}.get(style, o - 0.04)
        for i in range(nv):
            an = 2 * math.pi * (i + 0.5) / nv; rr = rim_r * vr
            box(p, (x + (xo + dz * s), f + math.cos(an) * rr, R + math.sin(an) * rr), (0.012, rim_r * vl, rim_r * vw), 'under', 0.0,
                rot=(90 - math.degrees(an), 0, 0))
        nr = rim_r * 0.44
        nz = {'steel': o - 0.012, 'dish': o - 0.083, 'hub': o + 0.03}.get(style, o - 0.012)
        for i in range(nuts):
            an = 2 * math.pi * i / nuts
            cyl(p, (x + (xo + nz * s), f + math.cos(an) * nr, R + math.sin(an) * nr), (x + (xo + (nz + 0.022) * s), f + math.cos(an) * nr, R + math.sin(an) * nr), 0.013, 'steel', 6)
        DETAIL[0] = old
    if twin:
        one(-side * (W * 0.56), 1); one(side * (W * 0.56), 1)
    else: one(0.0, 1)
    return p

# ---------------------------------------------------------------- lamps
def round_lamp(kit, node, c, r, k, depth=0.05, bezel='chrome', nf=(0, 1, 0), segs=20):
    """lamp facing +f (nf=(0,1,0)) or -f. Bezel ring + bucket in Body, domed lens in its own node."""
    body = kit.part('Body'); lp = kit.part(node, c)
    d = 1 if nf[1] > 0 else -1
    x, f, z = c
    ring = [(r * 1.16, -0.02), (r * 1.16, 0.012), (r * 1.08, 0.02), (r * 1.0, 0.012), (r * 0.98, -depth * 0.5)]
    revolve(body, [(a, f + b * d) for a, b in ring], segs, (x, 0, z), bezel, 'f', flip=(d < 0))
    lens = [(r * 0.98, -0.004), (r * 0.9, 0.006), (r * 0.6, 0.016), (r * 0.25, 0.021), (0.0, 0.022)]
    revolve(lp, [(a, f + b * d) for a, b in lens], segs, (x, 0, z), k, 'f', flip=(d < 0))

def rect_lamp(kit, node, c, w, h, k, nf=1, depth=0.035, bezel='plastic', bev=0.012, ax='f', sx=1):
    """rectangular lamp: bezel frame (Body) + lens (own node). ax 'f' faces +-f (nf), ax 'x' faces sideways."""
    body = kit.part('Body'); lp = kit.part(node, c)
    x, f, z = c
    if ax == 'f':
        box(body, (x, f - nf * depth * 0.5, z), (w + 0.03, depth, h + 0.03), bezel, bev)
        box(lp, (x, f + nf * 0.004, z), (w, 0.02, h), k, min(bev, 0.008))
    else:
        box(body, (x - sx * depth * 0.5, f, z), (depth, w + 0.03, h + 0.03), bezel, bev)
        box(lp, (x + sx * 0.004, f, z), (0.02, w, h), k, min(bev, 0.008))

# ---------------------------------------------------------------- common small parts
def steering_wheel(kit, c, r=0.19, tilt=25, k='plastic'):
    """pivot at the hub, column leaning back by tilt degrees from the vertical-facing-driver position"""
    p = kit.part('SteeringWheel', c)
    bm = tmp()
    N, Mn = 22, 6
    vs = [[bm.verts.new(Vector(((r + 0.016 * math.cos(2 * math.pi * j / Mn)) * math.cos(2 * math.pi * i / N), (r + 0.016 * math.cos(2 * math.pi * j / Mn)) * math.sin(2 * math.pi * i / N), 0.016 * math.sin(2 * math.pi * j / Mn)))) for j in range(Mn)] for i in range(N)]
    for i in range(N):
        for j in range(Mn): bm.faces.new([vs[i][j], vs[(i + 1) % N][j], vs[(i + 1) % N][(j + 1) % Mn], vs[i][(j + 1) % Mn]])
    for an in (math.radians(200), math.radians(340), math.radians(90)):
        b2 = bmesh.new(); bmesh.ops.create_cube(b2, size=1.0)
        for v in b2.verts: v.co = Vector((v.co.x * r, v.co.y * 0.03, v.co.z * 0.012)) + Vector((r / 2, 0, -0.012))
        Mr = Matrix.Rotation(an, 4, 'Z')
        vm = {v: bm.verts.new(Mr @ v.co) for v in b2.verts}
        for f in b2.faces: bm.faces.new([vm[v] for v in f.verts])
        b2.free()
    b2 = bmesh.new(); bmesh.ops.create_cone(b2, cap_ends=True, segments=12, radius1=0.05, radius2=0.04, depth=0.04)
    vm = {v: bm.verts.new(v.co + Vector((0, 0, -0.02))) for v in b2.verts}
    for f in b2.faces: bm.faces.new([vm[v] for v in f.verts])
    b2.free()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # wheel plane normal: faces the driver (-f) and up
    M = Matrix.Translation(V(*c)) @ Matrix.Rotation(-math.radians(90 - tilt), 4, 'X')
    p.merge(bm, k, M)
    # column into the dash (Body)
    t = math.radians(tilt)
    cyl(kit.part('Body'), c, (c[0], c[1] + 0.45 * math.cos(t), c[2] - 0.45 * math.sin(t)), 0.022, 'plastic', 8)

def person(height=1.8, at=(1.6, 0, 0)):
    """simple 1.8 m reference figure (render only)"""
    bm = bmesh.new(); s = height / 1.8
    def cap(c, r, h):
        b2 = bmesh.new(); bmesh.ops.create_uvsphere(b2, u_segments=12, v_segments=8, radius=r)
        for v in b2.verts: v.co.z = v.co.z * (h / (2 * r))
        vm = {v: bm.verts.new(v.co * s + Vector(c) * s) for v in b2.verts}
        for f in b2.faces: bm.faces.new([vm[v] for v in f.verts])
        b2.free()
    cap((0, 0, 1.68), 0.105, 0.25); cap((0, 0, 1.25), 0.19, 0.62); cap((0, 0, 0.95), 0.175, 0.3)
    for sx in (-1, 1):
        cap((sx * 0.095, 0, 0.47), 0.085, 0.95); cap((sx * 0.26, 0, 1.15), 0.055, 0.72)
    me = bpy.data.meshes.new('Person'); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new('Person', me); bpy.context.scene.collection.objects.link(ob)
    ob.location = V(*at)
    m = bpy.data.materials.new('PersonMat'); m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value = (0.25, 0.42, 0.55, 1); b.inputs['Roughness'].default_value = 0.8
    me.materials.append(m)
    return ob

def ring_rr(part, c, hw, hh, r, width, depth, k, nf=1, n=5, proud=0.0):
    """rounded-rectangle frame in the x-z plane facing +-f. c centre (x,f,z); hw, hh outer half sizes; bar width and depth."""
    x0, f0, z0 = c; path = []
    for (cx, cz, a0) in ((hw - r, hh - r, 0), (-(hw - r), hh - r, 90), (-(hw - r), -(hh - r), 180), (hw - r, -(hh - r), 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n); path.append((cx, cz, math.cos(a), math.sin(a)))
    bm = part.bm; rings = []
    for (cx, cz, ca, sa) in path:
        row = []
        for (rr, df) in ((r, -depth), (r, proud), (r - width * 0.25, proud + width * 0.18), (r - width * 0.75, proud + width * 0.18), (r - width, proud), (r - width, -depth)):
            row.append(bm.verts.new(V(x0 + cx + ca * rr, f0 + nf * df, z0 + cz + sa * rr)))
        rings.append(row)
    N = len(rings)
    for i in range(N):
        for j in range(5):
            part.face([rings[i][j], rings[(i + 1) % N][j], rings[(i + 1) % N][j + 1], rings[i][j + 1]], k, flip=(nf < 0))

def plate(kit, node, c, nf=1, w=0.36, h=0.16):
    """number plate quad (uv 0..1) with a dark backing"""
    x, f, z = c; p = kit.part(node, c)
    q = [V(x - w / 2 * nf, f, z - h / 2), V(x + w / 2 * nf, f, z - h / 2), V(x + w / 2 * nf, f, z + h / 2), V(x - w / 2 * nf, f, z + h / 2)]
    vs = [p.bm.verts.new(v) for v in q]; p.face(vs, 'plate')
    box(kit.part('Body'), (x, f - nf * 0.008, z), (w + 0.02, 0.012, h + 0.02), 'plastic', 0.003, seg=1)


# ---------------------------------------------------------------- machine helpers
def helix(part, c, r0, r1, x0, x1, turns, k, hand=1, segs=14, th=0.006):
    """auger flight on an x axis shaft at c=(_, f, z)"""
    n = max(6, int(abs(turns) * segs)); vs = []
    for i in range(n + 1):
        t = i / n; a = hand * 2 * math.pi * turns * t; x = lerp(x0, x1, t); ca, sa = math.cos(a), math.sin(a)
        vs.append([part.bm.verts.new(V(x + dx, c[1] + ca * r, c[2] + sa * r)) for r, dx in ((r0, 0), (r1, 0), (r1, th), (r0, th))])
    for i in range(n):
        for j in range(3):
            part.face([vs[i][j], vs[i][j + 1], vs[i + 1][j + 1], vs[i + 1][j]], k, flip=(hand > 0))

def sheet(part, outline, x, th, k, bev=0.004):
    """flat plate: outline [(f,z)] of thickness th centred on x"""
    prism(part, outline, x - th / 2, x + th / 2, k, bev)

def plate3(part, pts, th, k, bev=0.0):
    """flat polygon through 3D points (x,f,z), thickened both ways along its normal"""
    P = [V(*p) for p in pts]; n = (P[1] - P[0]).cross(P[2] - P[0]).normalized() * (th / 2); bm = tmp()
    a = [bm.verts.new(p + n) for p in P]; b = [bm.verts.new(p - n) for p in P]; m = len(P)
    bm.faces.new(a); bm.faces.new(b[::-1])
    for i in range(m): bm.faces.new([a[i], b[i], b[(i + 1) % m], a[(i + 1) % m]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bev: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=1, affect='EDGES'); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    part.merge(bm, k)

def tube(part, path, r, k, segs=8):
    """bent round pipe through points (x,f,z), mitred joints"""
    P = [V(*p) for p in path]; bm = tmp(); rings = []; up = None
    for i, p in enumerate(P):
        d = ((P[i + 1] - p).normalized() if i < len(P) - 1 else Vector()) + ((p - P[i - 1]).normalized() if i else Vector()); d.normalize()
        if up is None: up = d.orthogonal().normalized()
        up = (up - d * up.dot(d)).normalized(); s = d.cross(up)
        rings.append([bm.verts.new(p + (up * math.cos(a) + s * math.sin(a)) * r) for a in [2 * math.pi * j / segs for j in range(segs)]])
    for i in range(len(P) - 1):
        for j in range(segs): bm.faces.new([rings[i][j], rings[i][(j + 1) % segs], rings[i + 1][(j + 1) % segs], rings[i + 1][j]])
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); part.merge(bm, k)

def ram(kit, name, base, tip, r=0.045, parent_body='Body', parent_rod=None, rod=0.5):
    """hydraulic cylinder: <name>_Barrel pivots at base, <name>_Rod pivots at tip; point each at the other to animate"""
    b, t = Vector(base), Vector(tip); d = t - b; L = d.length; d.normalize(); g = lambda s: tuple(b + d * s)
    B = kit.part(name + '_Barrel', base, parent_body, 'aim at ' + name + '_Rod'); R = kit.part(name + '_Rod', tip, parent_rod or parent_body, 'aim at ' + name + '_Barrel')
    cyl(B, g(0), g(L * (1 - rod) + 0.06), r, 'clay', 12); cyl(B, g(L * (1 - rod) + 0.06), g(L * (1 - rod) + 0.10), r * 1.15, 'frame', 12)
    cyl(R, g(L * 0.25), tuple(t), r * 0.5, 'chrome', 10)
    for P_, c in ((B, base), (R, tip)): cyl(P_, (c[0] - r * 1.1, c[1], c[2]), (c[0] + r * 1.1, c[1], c[2]), r * 0.85, 'frame', 10)

def bolts(part, pts, axis, r=0.012, h=0.012, k='steel'):
    with detail(2):
        for p in pts:
            q = [p[0], p[1], p[2]]; q['xfz'.index(axis[-1])] += -h if axis[0] == '-' else h
            cyl(part, p, tuple(q), r, k, 6)

def hitch3(kit, z=0.0, f0=0.0, yoke=1.15, k='frame'):
    """three point head: origin of an implement = between the two lower pins; ground is z = -HZ"""
    B = kit.part('Body')
    for s in (1, -1):
        cyl(B, (s * 0.36, f0, z), (s * 0.52, f0, z), 0.018, 'chrome', 10)
        for x in (0.36, 0.46): sheet(B, [(f0 + 0.05, z - 0.06), (f0 + 0.05, z + 0.06), (f0 - 0.22, z + 0.10), (f0 - 0.22, z - 0.08)], s * x, 0.014, k)
        sweep(B, [(s * 0.41, f0 - 0.16, z), (s * 0.07, f0 - 0.16, z + 0.62)], 0.05, 0.07, k, 0.008)
        sheet(B, [(f0 - 0.20, z + 0.52), (f0 - 0.20, z + 0.70), (f0 - 0.02, z + 0.68), (f0 - 0.02, z + 0.58)], s * 0.05, 0.014, k)
    cyl(B, (-0.07, f0 - 0.05, z + 0.63), (0.07, f0 - 0.05, z + 0.63), 0.014, 'chrome', 10)
    kit.anchor('Anchor_Hitch', (0, f0, z)); kit.anchor('Anchor_TopLink', (0, f0 - 0.05, z + 0.63))

def width_marker(kit, w, f, z): 
    kit.anchor('Work_L', (w / 2, f, z)); kit.anchor('Work_R', (-w / 2, f, z)); kit.meta['working_width'] = w

HZ = 0.75   # height of the game tractor's hitch above the ground: root of every implement sits there
def implement(vid, **meta):
    kit = Kit(vid); kit.origin = (0, 0, HZ); kit.meta.update(maker_en='Barseem', maker_ar='برسيم', **meta); return kit
def drawbar(kit, f_to, w=.5, eye_z=.50, k='frame'):
    """A-frame drawbar from the eye at the hitch back to f_to, screw jack and drive shaft stub"""
    B = kit.part('Body'); revolve(B, [(.06, -.02), (.06, .02), (.03, .02), (.03, -.02), (.06, -.02)], 16, (0, 0, eye_z), 'steel', 'z'); box(B, (0, -.16, eye_z), (.10, .24, .07), k, .012)
    for s in (1, -1): sweep(B, [(s * .04, -.25, eye_z), (s * w, f_to, eye_z + .08)], .08, .12, k, .012)
    cyl(B, (.16, -.55, .08), (.16, -.55, .80), .03, 'galv', 10); box(B, (.16, -.55, .05), (.16, .16, .02), 'galv', .004); tube(B, [(.16, -.55, .80), (.16, -.50, .84), (.16, -.38, .84)], .01, 'steel', 6)
    kit.anchor('Anchor_Hitch', (0, 0, eye_z))
def pto(kit, f0, f1, z0, z1):
    B = kit.part('PTOShaft', (0, f0, z0), 'Body', 'spin along its length'); cyl(B, (0, f0, z0), (0, f1, z1), .035, 'plastic', 12); cyl(B, (0, f0, z0), (0, lerp(f0, f1, .12), lerp(z0, z1, .12)), .065, 'plastic', 12, r1=.05); cyl(B, (0, f1, z1), (0, lerp(f1, f0, .12), lerp(z1, z0, .12)), .065, 'plastic', 12, r1=.05)
def disc(part, c, r, k='soil', th=.006, dish=.03, side=1, segs=24):
    """dished cutting disc on an x axis"""
    revolve(part, [(0, side * dish), (r * .5, side * dish * .7), (r, 0), (r - .004, -side * th), (r * .5, side * dish * .7 - side * th), (0, side * dish - side * th)], segs, c, k, 'x', flip=(side > 0))
def arrow_share(part, x, f, z, w=.20, k='soil'):
    plate3(part, [(x, f + .10, z), (x + w / 2, f - .09, z + .035), (x + w / 2 - .035, f - .11, z + .045), (x, f - .01, z + .02)], .008, k); plate3(part, [(x, f + .10, z), (x - w / 2, f - .09, z + .035), (x - w / 2 + .035, f - .11, z + .045), (x, f - .01, z + .02)], .008, k)
def clods(n, x0, x1, f0, f1, seed=1, r=(.02, .07), col=(.17, .115, .07)):
    """turned soil for pictures only"""
    import random; rg = random.Random(seed); bm = bmesh.new()
    for _ in range(n):
        c = V(rg.uniform(x0, x1), rg.uniform(f0, f1), 0); q = rg.uniform(*r); a = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=q)
        for v in a['verts']: v.co = v.co * rg.uniform(.7, 1.25) + c
    me = bpy.data.meshes.new('Clods'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('Clods', me); bpy.context.scene.collection.objects.link(o); m = bpy.data.materials.new('Clods'); m.use_nodes = True; b = m.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = .97; me.materials.append(m)

def farm_lugs(kit, name, side, n=20):
    """open-centre bar tread on a wheel made with wheel(): two staggered rows of angled lugs. R and W are read from the mesh"""
    p = kit.part(name); c = p.pivot; xs = [v.co.x for v in p.bm.verts]; W = max(xs) - min(xs); xm = (max(xs) + min(xs)) / 2; R = max((Vector((0, v.co.y, v.co.z)) - Vector((0, c.y, c.z))).length for v in p.bm.verts); h = R * .045
    with detail(1):
        for i in range(n):
            for s in (1, -1):
                a = 2 * math.pi * (i + (.5 if s > 0 else 0)) / n; bm = tmp(); bmesh.ops.create_cube(bm, size=1.0)
                for v in bm.verts:
                    k = .72 if v.co.z > 0 else 1.0; v.co = Vector((v.co.x * W * .50, v.co.y * R * .085 * k, v.co.z * h))
                for f in [f for f in bm.faces if f.normal.z < -.9]: bm.faces.remove(f)
                M = Matrix.Translation(Vector((xm, c.y, c.z))) @ Matrix.Rotation(a, 4, 'X') @ Matrix.Translation(Vector((s * W * .235, 0, R + h * .30))) @ Matrix.Rotation(math.radians(32 * s), 4, 'Z'); p.merge(bm, 'rubber', M)
def tilled(x0, x1, f0, f1, amp=.06, ridge=0.0, base=.01, seed=1, col=(.13, .085, .05)):
    """worked soil for pictures only: noisy ground with optional ridges along the driving direction, and crumbs"""
    from matlas import noise; N = 512; A = (noise(N, 40, 40, seed) - .5) * 1.6 + (noise(N, 128, 128, seed + 5, 2) - .5) * 1.0; bm = bmesh.new(); st = .035; nx, nf = int((x1 - x0) / st), int((f1 - f0) / st); g = []
    for i in range(nx + 1):
        x = x0 + i * st; e = min(1, min(i, nx - i) / 4); g.append([bm.verts.new(V(x, f0 + j * st, -.03 + e * (base + .03 + amp * (.5 + A[(i * 3) % N, (j * 3) % N]) + (amp * 1.1 * math.cos(2 * math.pi * x / ridge) if ridge else 0)) * min(1, (nf - j) / 6))) for j in range(nf + 1)])
    for i in range(nx):
        for j in range(nf): bm.faces.new((g[i][j + 1], g[i + 1][j + 1], g[i + 1][j], g[i][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new('Tilled'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('Tilled', me); bpy.context.scene.collection.objects.link(o); m = bpy.data.materials.new('Tilled'); m.use_nodes = True; b = m.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = .97; me.materials.append(m); clods(int((x1 - x0) * (f1 - f0) * 45), x0 + .1, x1 - .1, f0, f1 - .15, seed, (.012, .035 + amp * .25), col)

def tele(kit, name, x, f, z0, z1, r=.07, parent_rod='Bed'):
    """upright telescopic lift ram; the rod is scaled along its length (pin distance / rest distance)"""
    B = kit.part(name + '_Barrel', (x, f, z0), 'Body', 'aim at ' + name + '_Rod'); R = kit.part(name + '_Rod', (x, f, z1), parent_rod, 'aim at ' + name + '_Barrel, scale local Y by pin distance / rest distance')
    cyl(B, (x, f, z0 - .02), (x, f, lerp(z0, z1, .85)), r, 'clay', 16); cyl(B, (x - r * 1.5, f, z0), (x + r * 1.5, f, z0), r * .5, 'frame', 10); h = z1 - z0
    for i, (a, b) in enumerate(((0, .42), (.42, .72), (.72, 1))): cyl(R, (x, f, z0 + h * a), (x, f, z0 + h * b), r * (.84 - .16 * i), 'chrome', 14)
    kit.tele = getattr(kit, 'tele', ()) + (name,)
def lamps(kit, xs, f, z, body='Body'):
    """rear lamp clusters facing back at +-xs"""
    for s, sd in ((1, 'L'), (-1, 'R')):
        box(kit.part(body), (s * xs, f + .02, z), (.24, .04, .13), 'plastic', .01); box(kit.part('Lamp_Tail_' + sd, (s * xs, f, z), body), (s * (xs + .06), f - .004, z), (.09, .014, .09), 'lamp_tail', .004); box(kit.part('Lamp_Ind_R' + sd, (s * xs, f, z), body), (s * (xs - .05), f - .004, z), (.09, .014, .09), 'lamp_amber', .004)
def guard(p, x, f, zc, R, w, a0=25, a1=155, k='teal', n=9):
    """mudguard over a wheel"""
    arc = [(f + math.cos(math.radians(a)) * R, zc + math.sin(math.radians(a)) * R) for a in frange(a0, a1, n)]; panel(p, [[V(x + d * w, a, b) for a, b in arc] for d in (-.5, 0, .5)], k, c=(x, f, zc), t=.012, bev=.003)
def reel(R, hw, f, z, r, bats=6, spokes=(-1, 0, 1), tines=14):
    cyl(R, (-hw, f, z), (hw, f, z), r * .10, 'cream', 12)
    for s in spokes:
        x = s * (hw - .03)
        for i in range(bats): a = i * 2 * math.pi / bats; b = a + 2 * math.pi / bats; sweep(R, [(x, f, z), (x, f + math.cos(a) * r, z + math.sin(a) * r)], .010, .035, 'cream'); sweep(R, [(x, f + math.cos(a) * r * .7, z + math.sin(a) * r * .7), (x, f + math.cos(b) * r * .7, z + math.sin(b) * r * .7)], .008, .022, 'cream')
    for i in range(bats):
        a = i * 2 * math.pi / bats; q, w = f + math.cos(a) * r, z + math.sin(a) * r; cyl(R, (-hw, q, w), (hw, q, w), .016, 'teal', 8)
        with detail(1): [cyl(R, (x, q, w), (x, q - .03, w - r * .34), .005, 'steel', 4) for x in frange(-hw + .05, hw - .05, tines - 1)]
def extra_objects(parts):
    """picture props built with the kit (bales, hoses): list of Part, drawn with the atlas"""
    import mfin
    for i, p in enumerate(parts): o, _ = mfin.add(p.bm, 'Prop%d' % i, Vector((0, 0, 0)), None, 0.0)
