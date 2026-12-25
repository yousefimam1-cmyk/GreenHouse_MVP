"""Plants: leaf atlases composed from CC0 leaf scans (ambientCG LeafSet / Foliage), trees grown by space colonisation,
crossed picture cards for the far LOD. Sources are looked up in $MZ_LEAFSRC and $MZ_BARKSRC (fetch_plant_sources.sh).
Vertex colours (same convention as FoliageMeshes): R bend, G flutter, B phase, A occlusion."""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(__file__))
import cv2
from mzlib import *
from mzlib import _nodes

LEAF = os.environ.get("MZ_LEAFSRC", "/home/claude/leafsrc")
BARK = os.environ.get("MZ_BARKSRC", "/home/claude/barksrc")
_sp = {}
g = lambda h: tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


# ------------------------------------------------------------------------------------------- sprites and painting
def sprites(name, stem='down', min_area=900, close=0):
    """Single leaves cut out of a scan sheet, turned so the stem is at the bottom: list of (rgb float, alpha, normal xy, mean)."""
    key = (name, stem, min_area)
    if key in _sp: return _sp[key]
    b = os.path.join(LEAF, name, name + "_1K-JPG_")
    c = cv2.imread(b + "Color.jpg")[..., ::-1]; o = cv2.imread(b + "Opacity.jpg", 0); n = cv2.imread(b + "NormalGL.jpg")[..., ::-1]
    m = (o > 100).astype(np.uint8)
    if close: m = cv2.dilate(m, np.ones((close, close), np.uint8))
    k, lab, st, _ = cv2.connectedComponentsWithStats(m)
    out = []
    for i in range(1, k):
        x, y, w, h, a = st[i]
        if a < min_area: continue
        s = np.s_[y:y + h, x:x + w]
        al = np.where(lab[s] == i, o[s], 0).astype(np.uint8)
        rgb = c[s].astype(np.float32) / 255; nn = (n[s].astype(np.float32) / 127.5 - 1)
        rot = {'down': 0, 'left': 1, 'right': 3, 'up': 2}[stem]
        if rot: rgb, al, nn = [np.rot90(q, rot).copy() for q in (rgb, al, nn)]
        mk = (al < 200).astype(np.float32)[..., None]          # colour under the edge: no pale fringe
        blur = cv2.blur(rgb * (1 - mk), (15, 15)); wt = cv2.blur(1 - mk, (15, 15))[..., None]
        rgb = np.where(mk > 0, blur / np.maximum(wt, 0.02), rgb)
        mean = rgb[al > 200].mean(0) if (al > 200).any() else rgb.mean((0, 1))
        out.append((rgb.astype(np.float32), al.astype(np.float32) / 255, nn[..., :2].astype(np.float32), mean))
    _sp[key] = out
    return out


class Cell:
    """A picture being painted: x from the middle, y runs up from the bottom; units = fractions of the width."""
    def __init__(self, px=1024, h=None):
        self.w = px; self.h = h or px
        self.rgb = np.zeros((self.h, self.w, 3), np.float32); self.a = np.zeros((self.h, self.w), np.float32)
        self.n = np.zeros((self.h, self.w, 2), np.float32)

    def stamp(self, sp, x, y, ang, length, col=None, keep=0.6, wide=1.0, gain=1.0, tilt=(0, 0), shadow=0.35, flip=False):
        """Leaf with its stem at (x, y), pointing ang degrees from up (clockwise), length in widths."""
        rgb, al, nn, mean = sp
        sh, sw = al.shape; k = length * self.w / sh
        if k < 0.6:                                             # shrink first: no aliasing
            f = max(k, 0.03); s2 = (max(2, int(sw * f)), max(2, int(sh * f)))
            rgb, al, nn = [cv2.resize(q, s2, interpolation=cv2.INTER_AREA) for q in (rgb, al, nn)]
            sh, sw = al.shape; k = length * self.w / sh
        kx = k * wide * (-1 if flip else 1); a = math.radians(ang); ca, sa = math.cos(a), math.sin(a)
        px, py = (x + 0.5) * self.w, self.h - y * self.w
        # sprite u (right) -> (ca, sa), sprite v (down) -> (-sa, ca); the point (sw/2, sh) lands on (px, py)
        M = np.array([[kx * ca, -k * sa, px - kx * ca * sw / 2 + k * sa * sh], [kx * sa, k * ca, py - kx * sa * sw / 2 - k * ca * sh]], np.float32)
        cs = np.array([[0, 0, 1], [sw, 0, 1], [0, sh, 1], [sw, sh, 1]], np.float32) @ M.T
        x0, y0 = np.floor(cs.min(0) - 8).astype(int); x1, y1 = np.ceil(cs.max(0) + 8).astype(int)
        x0, y0, x1, y1 = max(0, x0), max(0, y0), min(self.w, x1), min(self.h, y1)
        if x1 - x0 < 2 or y1 - y0 < 2: return
        M[0, 2] -= x0; M[1, 2] -= y0; sz = (int(x1 - x0), int(y1 - y0))
        c = cv2.warpAffine(rgb, M, sz, flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        al = cv2.warpAffine(al, M, sz, flags=cv2.INTER_LINEAR); n2 = cv2.warpAffine(nn, M, sz, flags=cv2.INTER_LINEAR)
        if flip: n2[..., 0] *= -1
        n3 = np.dstack([n2[..., 0] * ca + n2[..., 1] * sa + tilt[0], -n2[..., 0] * sa + n2[..., 1] * ca + tilt[1]])
        if col is not None: c = np.asarray(col, np.float32) * (1 + keep * (c / np.maximum(mean, 0.03) - 1))
        r = np.s_[y0:y1, x0:x1]
        if shadow > 0:
            d = max(3, int(self.w * 0.008)); self.rgb[r] *= (1 - shadow * cv2.GaussianBlur(np.roll(al, d, 0), (0, 0), d))[..., None]
        A = al[..., None]
        self.rgb[r] = self.rgb[r] * (1 - A) + np.clip(c * gain, 0, 1) * A
        self.n[r] = self.n[r] * (1 - A) + n3 * A
        self.a[r] = np.maximum(self.a[r], al)

    def stroke(self, pts, r0, r1, col):
        """Twig: a tapering line with a lit left side."""
        n = len(pts)
        for i in range(n - 1):
            t = i / max(1, n - 1); w = (r0 + (r1 - r0) * t) * self.w
            p, q = [(int((x + 0.5) * self.w * 16), int((self.h - y * self.w) * 16)) for x, y in (pts[i], pts[i + 1])]
            for lay, (dx, k) in enumerate(((0, 0.72), (-0.25, 1.0))):
                ww = max(1, int(round(w * 2 * (1 - 0.45 * lay)))); o = int(dx * w * 16)
                if lay and ww < 2: continue
                cv2.line(self.rgb, (p[0] + o, p[1]), (q[0] + o, q[1]), tuple(float(v * (k if w > 1 else 0.9)) for v in col), ww, cv2.LINE_AA, 4)
                if not lay: cv2.line(self.a, p, q, 1.0, ww, cv2.LINE_AA, 4)

    def disc(self, x, y, r, col, spec=0.35, squash=1.0):
        """A round fruit with a baked soft light."""
        px, py, R = (x + 0.5) * self.w, self.h - y * self.w, r * self.w
        x0, x1, y0, y1 = max(0, int(px - R - 2)), min(self.w, int(px + R + 3)), max(0, int(py - R * squash - 2)), min(self.h, int(py + R * squash + 3))
        if x1 <= x0 or y1 <= y0: return
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32); u, v = (xx - px) / R, (yy - py) / (R * squash); d = np.sqrt(u * u + v * v)
        al = np.clip((1 - d) * R, 0, 1); z = np.sqrt(np.clip(1 - d * d, 0, 1))
        li = 0.55 + 0.45 * z - 0.18 * v; hi = np.clip(1 - np.hypot(u + 0.35, v + 0.4) / 0.35, 0, 1) ** 2 * spec
        c = np.clip(np.asarray(col, np.float32) * li[..., None] + hi[..., None], 0, 1); A = al[..., None]; q = np.s_[y0:y1, x0:x1]
        self.rgb[q] = self.rgb[q] * (1 - A) + c * A; self.n[q] = self.n[q] * (1 - A) + np.dstack([u, -v]) * 0.8 * A; self.a[q] = np.maximum(self.a[q], al)

    def out(self, w, h=None):
        f = lambda q: cv2.resize(q, (w, h or w), interpolation=cv2.INTER_AREA)
        return f(self.rgb), f(self.a), f(self.n)


def jit(rnd, col, v=0.12, hue=0.05):
    k = 1 + rnd.uniform(-v, v); return tuple(max(0, c * k * (1 + rnd.uniform(-hue, hue))) for c in col)


def curve(rnd, x, y, ang, length, bend, n=9, wob=3):
    """Points of a bending shoot starting at (x, y)."""
    pts = [(x, y)]; a = ang
    for i in range(n):
        a += bend / n + rnd.uniform(-wob, wob); r = math.radians(a); x += math.sin(r) * length / n; y += math.cos(r) * length / n; pts.append((x, y))
    return pts


def at(pts, t):
    f = min(max(t, 0), 1) * (len(pts) - 1); i = min(int(f), len(pts) - 2); u = f - i
    (x0, y0), (x1, y1) = pts[i], pts[i + 1]
    return x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, math.degrees(math.atan2(x1 - x0, y1 - y0))


def twig(rnd, sps, col, leaf, n_side=7, per=9, spread=52, side_len=0.42, leaf_ang=50, gain=1.0, wood=(0.36, 0.28, 0.2), main=0.86, bend=14, hang=0.0, wide=1.0, vary=0.16, fruit=None, px=1024, tip=True, keep=0.6, young=None):
    """One leafy branch end filling a cell: a main shoot, side shoots, leaves back to front. fruit = (colour, radius, count, squash)."""
    c = Cell(px); M = curve(rnd, 0, 0.0, rnd.uniform(-4, 4), main, rnd.uniform(-bend, bend)); shoots = [(M, 0.010, 0.18)]
    for i in range(n_side):
        t = 0.1 + 0.8 * i / max(1, n_side - 1); x, y, a = at(M, t); s = 1 if i % 2 else -1
        shoots.append((curve(rnd, x, y, a + s * spread * rnd.uniform(0.75, 1.2), side_len * (1 - 0.55 * t) * rnd.uniform(0.8, 1.15), -s * 18 + hang * s * 40), 0.006, 0.05))
    todo = []
    for pts, r, t0 in shoots: c.stroke(pts, r, 0.002, [v * gain for v in wood])
    for si, (pts, r, t0) in enumerate(shoots):
        n = int(per * (1.6 if si == 0 else 1))
        for j in range(n):
            t = t0 + (1 - t0) * (j + 0.5) / n; x, y, a = at(pts, t); s = 1 if j % 2 else -1
            todo.append((rnd.random() + 0.25 * t, x, y, a + s * leaf_ang * rnd.uniform(0.6, 1.25) * (1 - 0.45 * t), t))
        if tip: x, y, a = at(pts, 1.0); todo.append((1.1, x, y, a, 1.0))
    todo.sort(); N = len(todo); fq = [int(N * f) for f in (0.7, 0.8, 0.88, 0.94, 0.6, 0.97)][:fruit[2]] if fruit else []
    for q, (d, x, y, a, t) in enumerate(todo):
        if hang: a = a + ((180 if a > 0 else -180) - a) * hang * rnd.uniform(0.6, 1.1)
        c.stamp(rnd.choice(sps), x, y, a, leaf * rnd.uniform(0.75, 1.15), jit(rnd, young if (young and t > 0.86) else col, vary), keep=keep, wide=wide * rnd.uniform(0.7, 1.05), gain=gain * (0.62 + 0.38 * q / N),
                tilt=(rnd.uniform(-.45, .45), rnd.uniform(-.3, .45)), flip=rnd.random() < 0.5)
        if q in fq: c.disc(x, y - fruit[1] * 0.6, fruit[1] * rnd.uniform(0.85, 1.1), jit(rnd, [v * gain for v in fruit[0]], 0.08), squash=fruit[3] if len(fruit) > 3 else 1.0)
    return c


def needles(rnd, col, gain, n_side=9, per=16, length=0.3, r=0.0022, hang=0.5, spread=35, wood=(0.4, 0.32, 0.24), main=0.85, side_len=0.4, dots=None):
    """Fine leafless green twigs (casuarina, rimth): many thin strokes along the shoots."""
    c = Cell(1024); M = curve(rnd, 0, 0, 0, main, rnd.uniform(-15, 15)); sh = [M]; c.stroke(M, 0.009, 0.003, [v * gain for v in wood])
    for i in range(n_side):
        t = 0.08 + 0.85 * i / max(1, n_side - 1); x, y, a = at(M, t); s = 1 if i % 2 else -1; p = curve(rnd, x, y, a + s * spread * rnd.uniform(.7, 1.3), side_len * (1 - .5 * t), s * 60 * hang); sh.append(p); c.stroke(p, 0.005, 0.002, [v * gain for v in wood])
    tot = per * len(sh)
    for q in range(tot):
        p = sh[rnd.randrange(len(sh))]; x, y, a = at(p, rnd.uniform(.05, 1)); s = rnd.choice((-1, 1)); b = a + s * rnd.uniform(5, 45); b += ((180 if b > 0 else -180) - b) * hang * rnd.uniform(.5, .9)
        pts = curve(rnd, x, y, b, length * rnd.uniform(.6, 1.1), s * 25 * hang, 5); c.stroke(pts, r, r * .6, [v * gain * (0.6 + .45 * q / tot) for v in jit(rnd, col, .16)])
        if dots and rnd.random() < dots[1]: x, y, a = at(pts, .95); c.disc(x, y, dots[2], [v * gain for v in jit(rnd, dots[0], .1)], spec=.1)
    return c


def atlas(cells, size, bright=1.0):
    """cells: list of (Cell, x, y, w, h) in pixels from the top left of a size x size atlas. Returns rgb, alpha, normal xy."""
    rgb = np.zeros((size, size, 3), np.float32); a = np.zeros((size, size), np.float32); n = np.zeros((size, size, 2), np.float32)
    for c, x, y, w, h in cells:
        p = 3; R, A, N = c.out(w - 2 * p, h - 2 * p); r = np.s_[y + p:y + h - p, x + p:x + w - p]; rgb[r] = R * bright; a[r] = A; n[r] = N
    return rgb, a, n


def bleed(rgb, a):
    """Colours spread outwards under the transparent part, so mips stay green."""
    w = (a > 0.35).astype(np.float32); out = rgb * w[..., None]; acc = out.copy(); done = w > 0
    for s in (2, 5, 12, 30):
        k = int(s * 6) | 1; b = cv2.blur(out, (k, k)); bw = cv2.blur(w, (k, k)); f = ~done & (bw > 0.004); acc[f] = (b / np.maximum(bw, 1e-4)[..., None])[f]; done |= f
    acc[~done] = out.sum((0, 1)) / max(1, w.sum())
    return acc


def save_atlas(group, name, rgb, a, n, smooth=0.3, cutoff=0.4):
    """Textures + a double-sided cut-out material that keeps the crown normals on both faces. Returns (mat guid, preview material)."""
    folder = os.path.join(OUT, group, "Textures"); os.makedirs(folder, exist_ok=True); folder_meta(folder)
    s = rgb.shape[0]; col = (np.clip(bleed(rgb, a), 0, 1) * 255).astype(np.uint8); al = (np.clip(a, 0, 1) * 255).astype(np.uint8)
    l = np.sqrt((n ** 2).sum(-1) + 1); nr = ((np.dstack([n[..., 0] / l, n[..., 1] / l, 1 / l]) * 0.5 + 0.5) * 255).astype(np.uint8)
    lum = rgb.mean(-1); m = np.zeros((s, s, 4), np.uint8); m[..., 1] = (np.clip(0.6 + lum * 1.2, 0, 1) * 255).astype(np.uint8); m[..., 2] = 128; m[..., 3] = int(255 * smooth)
    m = cv2.resize(m, (s // 2, s // 2), interpolation=cv2.INTER_AREA)
    pa, pn, pm = [os.path.join(folder, name + e) for e in ("_d.png", "_n.png", "_m.png")]
    Image.fromarray(np.dstack([col, al])).save(pa); Image.fromarray(nr).save(pn); Image.fromarray(m).save(pm)
    gd = (tex_meta(pa, True, False, s, alpha=True), tex_meta(pn, False, True, s), tex_meta(pm, False, False, s // 2))
    mp = os.path.join(OUT, group, "Materials", name + ".mat"); os.makedirs(os.path.dirname(mp), exist_ok=True)
    gm = mat_file(mp, name, *gd, cutout=True, smooth_max=1.0); folder_meta(os.path.dirname(mp))
    t = open(mp).read().replace("_DoubleSidedNormalMode: 1", "_DoubleSidedNormalMode: 2").replace("_DoubleSidedConstants: {r: 1, g: 1, b: -1, a: 0}", "_DoubleSidedConstants: {r: 1, g: 1, b: 1, a: 0}")
    t = t.replace("_AlphaCutoff: 0.45", "_AlphaCutoff: %g" % cutoff).replace("_AlphaCutoffShadow: 0.45", "_AlphaCutoffShadow: %g" % cutoff); open(mp, "w", newline="\n").write(t)
    return gm, leaf_material(name, pa)


def leaf_material(name, pa):
    """Preview and far-card material: flat lit on both faces, light shines through (Unity lights the cards by their crown normals)."""
    m, nt, p = _nodes(name); N = nt.nodes.new; L = nt.links.new; uv = N('ShaderNodeUVMap'); uv.uv_map = "UVMap"; t = N('ShaderNodeTexImage'); t.image = bpy.data.images.load(pa, check_existing=False); L(uv.outputs[0], t.inputs[0])
    d = N('ShaderNodeBsdfDiffuse'); r = N('ShaderNodeBsdfTranslucent'); a = N('ShaderNodeAddShader'); x = N('ShaderNodeBsdfTransparent'); c = N('ShaderNodeMath'); c.operation = 'GREATER_THAN'; c.inputs[1].default_value = 0.4; q = N('ShaderNodeMixShader')
    ge = N('ShaderNodeNewGeometry'); L(ge.outputs['True Normal'], d.inputs['Normal']); L(ge.outputs['True Normal'], r.inputs['Normal'])      # Cycles turns bent normals black on the back of a card
    L(t.outputs[0], d.inputs[0]); L(t.outputs[0], r.inputs[0]); L(d.outputs[0], a.inputs[0]); L(r.outputs[0], a.inputs[1]); L(t.outputs[1], c.inputs[0]); L(c.outputs[0], q.inputs[0]); L(x.outputs[0], q.inputs[1]); L(a.outputs[0], q.inputs[2])
    o = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'); L(q.outputs[0], o.inputs[0]); return m


def bark_material(group, name, src, mean, gamma=1.0, size=1024):
    """Tiling bark from a CC0 scan: big colour patches flattened, graded to a mean colour."""
    folder = os.path.join(OUT, group, "Textures"); os.makedirs(folder, exist_ok=True); folder_meta(folder)
    d = cv2.resize(cv2.imread(os.path.join(BARK, src + "_d.jpg"))[..., ::-1], (size, size)).astype(np.float32) / 255
    pad = size // 4; big = cv2.GaussianBlur(cv2.copyMakeBorder(d, pad, pad, pad, pad, cv2.BORDER_WRAP), (0, 0), size / 14)[pad:-pad, pad:-pad]
    f = d / np.maximum(big, 0.02); f = f.mean(-1, keepdims=True) * 0.8 + f * 0.2
    col = np.clip(np.asarray(mean, np.float32) * f ** gamma, 0, 1)
    arm = cv2.resize(cv2.imread(os.path.join(BARK, src + "_arm.jpg"))[..., ::-1], (size // 2, size // 2)); nr = cv2.resize(cv2.imread(os.path.join(BARK, src + "_n.jpg")), (size, size))
    pa, pn, pm = [os.path.join(folder, name + e) for e in ("_d.jpg", "_n.jpg", "_m.png")]
    Image.fromarray((col * 255).astype(np.uint8)).save(pa, quality=90); cv2.imwrite(pn, nr, [cv2.IMWRITE_JPEG_QUALITY, 92])
    Image.fromarray(np.dstack([np.zeros_like(arm[..., 0]), arm[..., 0], np.full_like(arm[..., 0], 128), 255 - arm[..., 1]])).save(pm)
    gd = (tex_meta(pa, True, False, size, wrap=0), tex_meta(pn, False, True, size, wrap=0), tex_meta(pm, False, False, size // 2, wrap=0))
    mp = os.path.join(OUT, group, "Materials", name + ".mat"); os.makedirs(os.path.dirname(mp), exist_ok=True)
    gm = mat_file(mp, name, *gd, smooth_max=0.5); folder_meta(os.path.dirname(mp))
    return gm, final_material(name, (pa, pn, pm))


# ------------------------------------------------------------------------------------------- mesh kit
class Kit:
    def __init__(self): self.v = []; self.n = []; self.uv = []; self.c = []; self.f = []; self.m = []

    def vert(self, p, n, uv, c): self.v.append(tuple(p)); self.n.append(tuple(n)); self.uv.append(uv); self.c.append(c); return len(self.v) - 1

    def tube(self, path, radii, sides, tile, mat=0, cols=None, flute=0.0, uvrect=None):
        path = [Vector(p) for p in path]; ref = Vector((0, 1, 0)); along = 0; rings = []
        rep = max(1, round(2 * math.pi * radii[min(1, len(radii) - 1)] / tile))
        for i, p in enumerate(path):
            t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            if abs(t.dot(ref)) > 0.95: ref = Vector((1, 0, 0))
            s = t.cross(ref).normalized(); ref = s.cross(t).normalized()
            if i: along += (p - path[i - 1]).length
            ring = []
            for j in range(sides + 1):
                a = 2 * math.pi * j / sides; k = 1 + (flute * math.sin(a * 5 + 1.3) * max(0, 1 - i / 4) if flute else 0)
                nn = s * math.cos(a) + ref * math.sin(a)
                uv = (j / sides * rep, along / tile) if not uvrect else (uvrect[0] + (uvrect[2] - uvrect[0]) * j / sides, uvrect[1] + (uvrect[3] - uvrect[1]) * i / (len(path) - 1))
                ring.append(self.vert(p + nn * radii[i] * k, nn, uv, cols[i] if cols else (0, 0, 0, 1)))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for j in range(sides): self.f.append((a[j], b[j], b[j + 1], a[j + 1])); self.m.append(mat)

    def strip(self, pts, sides, widths, rect, norms, cols, mat=1, fold=None):
        """Ribbon along pts; sides = across vectors; rect = (u0, v0, u1, v1) with v along the ribbon; fold = centre offsets (a V-shaped blade)."""
        prev = None; N = len(pts)
        for i in range(N):
            v = rect[1] + (rect[3] - rect[1]) * i / (N - 1); h = sides[i] * (widths[i] / 2)
            row = [self.vert(pts[i] - h, norms[i], (rect[0], v), cols[i])]
            if fold is not None: row.append(self.vert(pts[i] + fold[i], norms[i], ((rect[0] + rect[2]) / 2, v), cols[i]))
            row.append(self.vert(pts[i] + h, norms[i], (rect[2], v), cols[i]))
            if prev:
                for j in range(len(row) - 1): self.f.append((prev[j], prev[j + 1], row[j + 1], row[j])); self.m.append(mat)
            prev = row

    def tris(self): return sum(len(f) - 2 for f in self.f)

    def obj(self, name, mats):
        me = bpy.data.meshes.new(name); me.from_pydata(self.v, [], self.f); me.update()
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        idx = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", idx)
        uvl = me.uv_layers.new(name="UVMap"); uvl.data.foreach_set("uv", np.array(self.uv, np.float32)[idx].ravel())
        ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set("color", np.array(self.c, np.float32).ravel())
        for m in mats: me.materials.append(m)
        me.polygons.foreach_set("material_index", [min(m, len(mats) - 1) for m in self.m]); me.polygons.foreach_set("use_smooth", [True] * len(self.f))
        me.normals_split_custom_set_from_vertices([Vector(n).normalized() for n in self.n])
        return ob


# ------------------------------------------------------------------------------------------- trees
def grow(rnd, stems, attract, step=0.28, reach=1.6, kill=0.5, tropism=(0, 0, 0.0), maxn=1500, wob=0.06, limbs=()):
    """Space colonisation. stems: list of point lists (trunks). Returns points, parents (a parent always comes first)."""
    P = []; par = []
    for st in stems:
        last = -1
        for q in st: P.append(np.array(q, float)); par.append(last); last = len(P) - 1
    base = len(P) - 1
    for lb in limbs:                                            # main limbs leave the top of the (last) trunk
        last = base
        for q in lb: P.append(np.array(q, float)); par.append(last); last = len(P) - 1
    A = np.array(attract, float); trop = np.array(tropism, float); nr = np.random.RandomState(rnd.randrange(1 << 30)); alive = np.ones(len(A), bool); have = set()
    for it in range(240):
        if not alive.any() or len(P) > maxn: break
        Q = np.array(P); d = np.linalg.norm(A[alive][:, None] - Q[None], axis=2); near = d.argmin(1); dm = d.min(1); ok = dm < reach
        if not ok.any(): ok = dm <= dm.min() + 0.2
        Al = A[alive]; new = 0
        for k in np.unique(near[ok]):
            v = Al[ok & (near == k)] - Q[k]; u = (v / np.linalg.norm(v, axis=1, keepdims=True)).sum(0); u /= max(np.linalg.norm(u), 1e-6)
            u = u + trop + nr.uniform(-wob, wob, 3) * 3; u /= np.linalg.norm(u)
            q = Q[k] + u * step; key = (int(k), tuple(np.round(q / (step * 0.35)).astype(int)))
            if key in have: continue
            have.add(key); P.append(q); par.append(int(k)); new += 1
        if not new: break
        Q = np.array(P[-new:]); idx = np.where(alive)[0]; dd = np.linalg.norm(A[idx][:, None] - Q[None], axis=2).min(1); alive[idx[dd < kill]] = False
    return np.array(P), par


def skeleton(P, par, r0, r_tip=0.008, power=0.47):
    n = len(P); kids = [[] for _ in range(n)]
    for i, p in enumerate(par):
        if p >= 0: kids[p].append(i)
    cnt = np.zeros(n)
    for i in range(n - 1, -1, -1): cnt[i] = 1 if not kids[i] else sum(cnt[k] for k in kids[i])
    tot = max(cnt[i] for i in range(n) if par[i] < 0); rad = np.maximum(r_tip, r0 * (cnt / tot) ** power)
    chains = []; stack = [(i, None) for i in range(n) if par[i] < 0]
    while stack:
        i, frm = stack.pop(); ch = [frm] if frm is not None else []
        while True:
            ch.append(i)
            if not kids[i]: break
            ks = sorted(kids[i], key=lambda k: -cnt[k]); stack += [(k, i) for k in ks[1:]]; i = ks[0]
        chains.append(ch)
    return cnt, rad, chains


def simplify(pts, eps):
    if len(pts) < 3: return list(range(len(pts)))
    keep = [0, len(pts) - 1]; st = [(0, len(pts) - 1)]
    while st:
        a, b = st.pop()
        if b - a < 2: continue
        d = pts[b] - pts[a]; L = np.linalg.norm(d) + 1e-9; q = pts[a + 1:b] - pts[a]; e = np.linalg.norm(q - np.outer(q @ d / L / L, d), axis=1); k = int(e.argmax())
        if e[k] > eps: k += a + 1; keep.append(k); st += [(a, k), (k, b)]
    return sorted(keep)


RECT4 = [(0, 0.5, 0.5, 1), (0.5, 0.5, 1, 1), (0, 0, 0.5, 0.5), (0.5, 0, 1, 0.5)]     # cells 0, 1 bright (outside), 2, 3 dark (inside)


def tree(seed, sp):
    """sp: dict of a species variant. Returns [Kit LOD0, LOD1, LOD2]."""
    rnd = random.Random(seed); H = sp['fork']; lean = sp.get('lean', 0.3); ns = sp.get('stems', 1); out = sp.get('stem_out', 0.0); stems = []
    for s in range(ns):
        a = 2 * math.pi * s / ns + rnd.uniform(-.4, .4); lx, ly = rnd.uniform(-lean, lean), rnd.uniform(-lean, lean); n = max(3, int(H / 0.35)); st = []
        for i in range(n + 1):
            t = i / n; o = (min(0.12, out * .4) if ns > 1 else 0) + out * t ** 1.3
            st.append((math.cos(a) * o + lx * t * t + 0.02 * H * math.sin(t * 5 + s), math.sin(a) * o + ly * t * t + 0.02 * H * (math.cos(t * 4 + s) - math.cos(s)), H * t))
        stems.append(st)
    limbs = []; T = np.array(stems[-1][-1]); nl = sp.get('limbs', 0)
    for i in range(nl):                                         # limbs: number, limb_r: how far out, limb_z: height they reach
        a = 2 * math.pi * i / nl + rnd.uniform(-.35, .35); lr = sp['limb_r'] * rnd.uniform(.75, 1.15); lz = sp['limb_z'] * rnd.uniform(.88, 1.06); E_ = np.array([math.cos(a) * lr, math.sin(a) * lr, lz]); m = max(3, int(np.linalg.norm(E_ - T) / 0.32)); kx = rnd.uniform(-.25, .25); B0 = np.array([-math.sin(a), math.cos(a), 0]); start = T
        limbs.append([start + (E_ - start) * (k / m) + B0 * kx * math.sin(k / m * math.pi * 1.5) + np.array([0, 0, -sp.get('limb_sag', .18) * lr * math.sin(k / m * math.pi)]) for k in range(1, m + 1)])
    att = []
    while len(att) < sp['points']:
        p = sp['crown'](rnd)
        if p is not None and p[2] > sp.get('leaf_from', 0.6) * .6: att.append(p)
    P, par = grow(rnd, stems, att, step=sp.get('step', 0.28), reach=sp.get('reach', 1.7), kill=sp.get('kill', 0.5), tropism=sp.get('trop', (0, 0, 0)), wob=sp.get('wob', 0.06), limbs=limbs)
    cnt, rad, chains = skeleton(P, par, sp['r0'], r_tip=min(0.008, sp['r0'] * .15), power=sp.get('power', 0.47))
    A = np.array(att); C = A.mean(0); C[2] = A[:, 2].min() + (A[:, 2].max() - A[:, 2].min()) * sp.get('centre', 0.3); ext = np.maximum((A.max(0) - A.min(0)) / 2, 0.2); top = A[:, 2].max()
    cand = [i for i in range(len(P)) if cnt[i] <= sp.get('twigs', 3) and par[i] >= 0 and P[i][2] > sp.get('leaf_from', 0.6)]; rnd.shuffle(cand)
    order = [cand[0]]; Cd = np.array([P[i] for i in cand]); dist = np.linalg.norm(Cd - Cd[0], axis=1)      # spread evenly: the farthest free twig next
    for _ in range(min(len(cand), sp['cards']) - 1): k = int(dist.argmax()); order.append(cand[k]); dist = np.minimum(dist, np.linalg.norm(Cd - Cd[k], axis=1)); dist[k] = -1
    while len(order) < sp['cards']: order.append(rnd.choice(cand))
    lods = []
    for lod, (rmin, eps, sides, frac, big) in enumerate(((0.0, 0.03, (10, 6, 4, 3), 1.0, 1.0), (0.022, 0.09, (6, 4, 3, 3), 0.42, 1.45), (0.05, 0.2, (4, 3, 3, 3), 0.13, 2.35))):
        rl = random.Random(seed * 7 + lod); K = Kit()
        for ch in chains:
            root = par[ch[0]] < 0 and (len(ch) < 2 or ch[0] in [c0 for c0 in range(len(P)) if par[c0] < 0]); r = rad[ch].copy(); pts = P[ch]
            if not root and len(r) > 1: r[0] = min(r[0], r[1] * 1.15)
            if r[min(1, len(r) - 1)] < max(rmin * min(1, sp['r0'] / .15), sp.get('rmin', 0.011)): continue
            if root:                                            # root flare, sunk a little into the ground
                f = sp.get('flare', 1.4); pts = np.vstack([pts[0] - [0, 0, min(0.25, H * .3)], pts]); r = np.concatenate([[r[0] * f * 1.15, r[0] * f], r[1:]])
            ks = simplify(pts, eps * max(0.3, min(1.5, r[0] / 0.08)))
            if root and lod < 2: ks = sorted(set(ks) | {k for k in (1, 2, 3) if k < len(pts)})
            b = max(r[0], r[-1]); s = sides[0] if b > 0.13 else sides[1] if b > 0.06 else sides[2] if b > 0.03 else sides[3]
            K.tube([pts[k] for k in ks], [r[k] for k in ks], s, sp.get('tile', 0.8), 0, [(min(1, max(0, pts[k][2]) / top) ** 2 * 0.5, 0, 0.5, 1) for k in ks], flute=sp.get('flute', 0) if root and lod == 0 else 0)
        for i in order[:max(4, int(len(order) * frac))]:
            p = Vector(P[i]); d = Vector(P[i] - P[par[i]]).normalized(); rel = Vector([(P[i][k] - C[k]) / ext[k] for k in range(3)]); depth = min(1.0, rel.length)
            ow = Vector(P[i] - C); ow.z *= 0.6; ow = ow.normalized() if ow.length > 1e-3 else Vector((0, 0, 1))
            dr = (d * 0.5 + ow * sp.get('out', 0.6) + Vector((rl.uniform(-.35, .35), rl.uniform(-.35, .35), rl.uniform(-.25, .25) + sp.get('lift', 0.0)))).normalized()
            size = sp['size'] * rl.uniform(0.8, 1.2) * big; side = dr.cross(Vector((rl.uniform(-1, 1), rl.uniform(-1, 1), 0.9 if abs(dr.z) < 0.8 else 0)).normalized())
            if side.length < 0.1: side = Vector((1, 0, 0))
            side.normalize(); up = side.cross(dr).normalized()
            if up.z < 0: up = -up
            droop = sp.get('droop', 0.25); segs = 2 if lod == 0 else 1; inner = depth < 0.55 or (rel.z < -0.35 and rl.random() < 0.7)
            cell = RECT4[(2 if inner else 0) + rl.randrange(2)]
            if rl.random() < 0.5: cell = (cell[2], cell[1], cell[0], cell[3])
            ph = rl.random(); start = p - dr * size * (0.22 if lod == 0 else 0.35); pts = []; nn = []; cs = []
            for k in range(segs + 1):
                t = k / segs; q = start + dr * size * t - Vector((0, 0, 1)) * (droop * size * t * t); pts.append(q)
                nn.append((Vector([(q[a] - C[a]) / ext[a] for a in range(3)]).normalized() * 0.75 + up * 0.3 + Vector((0, 0, 0.3))).normalized())
                cs.append((min(1, (0.25 + 0.6 * depth) * (0.5 + 0.5 * t)), 0.25 + 0.75 * t, ph, 0.65 + 0.35 * depth))
            K.strip(pts, [side] * (segs + 1), [size * sp.get('aspect', 1.0)] * (segs + 1), cell, nn, cs, 1)
        lods.append(K)
    return lods


def cross_card(lo, hi, rect, quads=3, normal_up=1.1):
    """Far LOD: vertical cards through the middle carrying a picture of the whole plant."""
    K = Kit(); w = max(hi.x - lo.x, hi.y - lo.y); c = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, 0))
    for q in range(quads):
        a = math.pi * q / quads; s = Vector((math.cos(a), math.sin(a), 0)); f = Vector((-s.y, s.x, 0)); prev = None
        for k in range(2):
            row = [K.vert(c + Vector((0, 0, lo.z + (hi.z - lo.z) * k)) + s * sg * w / 2, (s * sg * 0.6 + f * 0.25 + Vector((0, 0, normal_up))).normalized(),
                          (rect[0] if sg < 0 else rect[2], rect[1] + (rect[3] - rect[1]) * k), (0.4 * k, 0.1 * k, 0.5, 1)) for sg in (-1, 1)]
            if prev: K.f.append((prev[0], prev[1], row[1], row[0])); K.m.append(0)
            prev = row
    return K


def shoot(obs, px=512, yaw=0.0, samples=24):
    """Picture of the plant from the side in flat sky light, cut to the box its cross_card covers: rgb, alpha, lo, hi."""
    sc = bpy.context.scene
    for o in sc.objects: o.hide_render = o not in obs
    lo, hi = size_of(obs); lo.z = max(lo.z, 0); w = max(hi.x - lo.x, hi.y - lo.y); h = hi.z - lo.z; W = max(w, h)
    cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); cd.type = 'ORTHO'; cd.ortho_scale = W; cd.clip_end = 200; sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = px; cam.location = (lo + hi) / 2 + Vector((math.sin(yaw), -math.cos(yaw), 0)) * 60; cam.rotation_euler = (math.pi / 2, 0, yaw)
    sc.world.use_nodes = True; nt = sc.world.node_tree; bg = nt.nodes.get('Background') or nt.nodes.new('ShaderNodeBackground'); wo = next((n for n in nt.nodes if n.type == 'OUTPUT_WORLD'), None) or nt.nodes.new('ShaderNodeOutputWorld')
    nt.links.new(bg.outputs[0], wo.inputs[0]); bg.inputs[0].default_value = (1, 1, 1, 1); bg.inputs[1].default_value = 1.15
    sc.render.film_transparent = True; sc.cycles.samples = samples; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 4; sc.cycles.transparent_max_bounces = 64; sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; f = "/tmp/_shoot%d.png" % os.getpid(); sc.render.filepath = f
    bpy.ops.render.render(write_still=True); sc.render.film_transparent = False; sc.render.image_settings.color_mode = 'RGB'
    im = np.asarray(Image.open(f)).astype(np.float32) / 255; bpy.data.objects.remove(cam, do_unlink=True)
    cw, ch = max(2, int(round(px * w / W))), max(2, int(round(px * h / W))); x0, y0 = (px - cw) // 2, (px - ch) // 2; im = im[y0:y0 + ch, x0:x0 + cw]
    return im[..., :3].copy(), im[..., 3].copy(), lo, hi


class Raw:
    """A finished picture put into an atlas as if it were a Cell."""
    def __init__(self, rgb, a): self.rgb, self.a = rgb, a

    def out(self, w, h=None):
        f = lambda q: cv2.resize(q, (w, h or w), interpolation=cv2.INTER_AREA); a = f(self.a); r = f(self.rgb * self.a[..., None]) / np.maximum(a, 0.02)[..., None]
        return np.clip(r, 0, 1), np.clip(a * 1.15, 0, 1), np.zeros(a.shape + (2,), np.float32)


def preview(rows, path, res=(520, 520), az=30, el=8, k=1.0, samples=24, cols=4):
    """rows: list of (label, objs, person_x). One picture each beside a person."""
    out = []
    for i, (lab, obs, px) in enumerate(rows):
        f = render_views(obs, "/tmp/_pv%d_%d" % (os.getpid(), i), ((az, el, k),), res=res, samples=samples, person_at=(px, 0, 0), ground_col=(0.45, 0.3, 0.2))[0]
        im = Image.open(f).convert('RGB'); ImageDraw.Draw(im).text((6, 6), lab, fill=(255, 255, 160)); os.remove(f); f = f[:-3] + "png"; im.save(f); out.append(f)
    return sheet(out, path, cols=cols)
