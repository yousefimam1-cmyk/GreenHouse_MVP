"""Date palm in 3 ages (DatePalm_Young 2.6 m, _Mid 5.5 m, _Adult 10 m) with real cut leaf bases (karnaf): broad, overlapping, fibrous, in
diagonal rows. The trunk picture (PalmTrunk, tiles once round and every metre) and the boots built on the near LOD share one lattice, so the
boots and the picture behind them match. Fronds and date bunches are cards (PalmFrond, cut-out). LOD3 = picture cards.
Vertex colour: R bend, G flutter, B phase, A occlusion."""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from plantlib import *
GROUP = "DatePalm"
NX, NY, SHIFT, ROWS = 7, 8, 5 / 8, 2.35        # boots round the trunk, rows per metre, how far a row is turned against the one below, boot length in rows


def trunk_picture(size=1024):
    rs = np.random.RandomState(4); yy, xx = np.mgrid[0:size, 0:size].astype(np.float32); X = (xx + .5) / size; Y = 1 - (yy + .5) / size

    def wrapnoise(nx, ny, seed):
        a = np.random.RandomState(seed).rand(ny, nx).astype(np.float32); a = np.concatenate([a, a[:, :1]], 1); a = np.concatenate([a, a[:1]], 0)
        gx = X * nx; gy = Y * ny; x0 = gx.astype(int); y0 = gy.astype(int); fx = gx - x0; fy = gy - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
        return (a[y0, x0] * (1 - fx) + a[y0, x0 + 1] * fx) * (1 - fy) + (a[y0 + 1, x0] * (1 - fx) + a[y0 + 1, x0 + 1] * fx) * fy
    fib = .5 * wrapnoise(230, 14, 1) + .3 * wrapnoise(110, 7, 2) + .2 * wrapnoise(420, 40, 3); mesh = .5 * wrapnoise(190, 60, 5) + .5 * wrapnoise(60, 190, 6); blot = wrapnoise(9, 11, 7) * .6 + wrapnoise(27, 31, 8) * .4; rag = wrapnoise(90, 16, 9)
    z = np.full((size, size), -1, np.float32); col = np.array(g('4b3a2a'), np.float32) * (.5 + .8 * mesh[..., None]); hu = np.zeros_like(z); cut = np.zeros_like(z); tt = np.zeros_like(z)
    for j in range(NY):
        for i in range(NX):
            cx = ((i + SHIFT * j) / NX) % 1; base = j / NY; r2 = random.Random(i * 31 + j * 7); tone = r2.uniform(.8, 1.16); warm = r2.uniform(-.04, .05); ln = ROWS * r2.uniform(.94, 1.05); sl = r2.uniform(-.09, .09); lean = r2.uniform(-.1, .1)
            t = ((Y - base) % 1) * NY / ln; dx = ((X - cx + .5) % 1 - .5) * NX - lean * t; hw = .66 - .34 * np.clip(t, 0, 1) ** .75 + (rag - .5) * .07; u = dx / hw
            top = 1 + sl * u - .05 * u * u + (rag - .5) * .10; m = (np.abs(u) < 1) & (t < top) & (t > z)
            if not m.any(): continue
            base_c = np.array(g('8d7860'), np.float32) * tone * np.array([1 + warm, 1, 1 - warm], np.float32)
            k = (.52 + .75 * fib) * (.82 + .36 * blot) * (1 - .22 * np.clip(np.abs(u) - .72, 0, 1) / .28) * np.clip(.42 + 1.5 * (t - .28), .3, 1.04); c = base_c * k[..., None]
            rim = np.clip((t - (top - .085)) / .03, 0, 1); c = c * (1 - rim[..., None]) + np.array(g('b79d78'), np.float32) * (.55 + .7 * fib[..., None]) * tone * rim[..., None]
            col[m] = c[m]; z[m] = t[m]; hu[m] = u[m]; cut[m] = rim[m]; tt[m] = t[m]
    H = np.where(z >= 0, .15 + .85 * tt + .22 * (1 - hu ** 2), 0) + .10 * fib
    w = lambda a, s: cv2.GaussianBlur(cv2.copyMakeBorder(a, 96, 96, 96, 96, cv2.BORDER_WRAP), (0, 0), s)[96:-96, 96:-96]
    ao = np.clip(1 - 1.15 * np.clip(w(H, 14) - H, 0, 1) - .7 * np.clip(w(H, 5) - H, 0, 1), .25, 1); col = np.clip(col * (.35 + .65 * ao[..., None]), 0, 1)
    P = cv2.copyMakeBorder(cv2.GaussianBlur(H, (0, 0), .8), 4, 4, 4, 4, cv2.BORDER_WRAP); gy, gx = np.gradient(P); gx = gx[4:-4, 4:-4]; gy = gy[4:-4, 4:-4]
    n = np.dstack([-gx * 14, gy * 14, np.ones_like(gx)]); n[..., :2] = np.clip(n[..., :2], -1.6, 1.6); n /= np.linalg.norm(n, axis=2, keepdims=True)
    mask = np.dstack([np.zeros_like(ao), ao, np.full_like(ao, .5), .12 + .12 * cut]); u8 = lambda a: (np.clip(a, 0, 1) * 255).astype(np.uint8)
    return u8(col), u8(n * .5 + .5), u8(mask)


def frond_picture():
    rnd = random.Random(7); out = []
    for base, tip, rach, n in ((g('4f7434'), g('7f9c4a'), g('a8a860'), 92), (g('a5824e'), g('c3a56c'), g('8e6c40'), 62)):
        c = Cell(700, 1960); bl = S1 = [s for s in sprites('Foliage001', min_area=1500)][1:7]; L = 1960 / 700; lay = []
        for i in range(n):
            t = i / (n - 1); y = .05 + t * (L - .25); env = min(1, .35 + t * 4) * (1 - .55 * t ** 2.2); a = 66 - 44 * t
            for s in (-1, 1): lay.append((rnd.random(), y, s * (a + rnd.uniform(-7, 7)), .53 * env * rnd.uniform(.88, 1.06), t))
        lay.sort()
        for q, (d, y, a, ln, t) in enumerate(lay):
            cc = [base[k] + (tip[k] - base[k]) * (.15 + .85 * t) for k in range(3)]; c.stamp(rnd.choice(bl), 0, y, a, ln, jit(rnd, cc, .14), keep=.55, wide=1.0, gain=.72 + .3 * q / len(lay), tilt=(rnd.uniform(-.3, .3), .2), shadow=.25)
        c.stroke([(0, k / 20 * (L - .22)) for k in range(21)], .021, .004, rach); out.append(c)
    c = Cell(640, 900)                                                                                    # a bunch of dates: strands with fruit
    for q in range(34):
        x = rnd.uniform(-.03, .03); p = curve(rnd, x, 1.36, 180 + rnd.uniform(-34, 34), rnd.uniform(.75, 1.15), 0, 8); p = [(a_ * .95, b_) for a_, b_ in p]; k = .6 + .4 * q / 34; c.stroke(p, .005, .003, [v * k for v in g('d3a54a')])
        for j in range(15): x, y, a = at(p, .22 + .78 * j / 14); c.disc(x + rnd.uniform(-.022, .022), y, .027, [v * k for v in jit(rnd, g('c07a2a') if rnd.random() < .7 else g('8a4a20'), .14)], spec=.25, squash=1.35)
    c.stroke([(0, 1.4), (0, 1.28)], .02, .012, g('d3a54a')); out.append(c)
    return atlas([(out[0], 0, 0, 390, 1024), (out[1], 390, 0, 330, 1024), (out[2], 720, 0, 304, 430)], 1024, 1.12)


GREEN, DRY, DATES = (3 / 1024, .003, 387 / 1024, .997), (393 / 1024, .003, 717 / 1024, .997), (723 / 1024, 1 - 427 / 1024, 1021 / 1024, .997)
AGES = [("DatePalm_Young", 0.75, 0.21, 17, 1, 2.3, .95, 0), ("DatePalm_Mid", 2.7, 0.24, 26, 4, 3.3, 1.15, 0), ("DatePalm_Adult", 7.0, 0.205, 38, 8, 4.0, 1.3, 7)]   # trunk height, radius, fronds green / dry, length, width, bunches


def palm(age, lod):
    name, h, r, ng, nd, fl, fw, nb = AGES[age]; rnd = random.Random(11 + age); K = Kit(); lx, ly = rnd.uniform(-.5, .5) * h / 7, rnd.uniform(-.35, .35) * h / 7
    ax = lambda z: Vector((lx * (z / h) ** 2, ly * (z / h) ** 2, z)) if z > 0 else Vector((0, 0, z))
    rad = lambda z: r * (1 + (.5 * math.exp(-max(z, 0) / .28) if h > 1 else .15 * math.exp(-max(z, 0) / .2)) + .06 * math.sin(z * 2.1 + 1) + (.12 if z > h - .5 else 0)); top = ax(h)
    zs = [-.2, 0, .18, .45] + [z for z in np.arange(1.0, h - .3, (.8, 1.4, 2.6)[min(lod, 2)])] + [h - .1, h + .3] if h > 1 else [-.1, 0, .3, h, h + .15]; sd = (12, 8, 5)[lod]; pin = (1, 1, 1)[lod]
    ring = []
    for z in zs:                                                                                          # trunk; u once round, v = metres
        c = ax(min(z, h)); c.z = z; R = rad(z) * (.35 if z > h + .1 else 1) * (1 + (.0 if lod == 0 else .10)); row = []
        for j in range(sd + 1): a = 2 * math.pi * j / sd; n = Vector((math.cos(a), math.sin(a), 0)); row.append(K.vert(c + n * R, n, (j / sd, z), (.25 * (max(z, 0) / (h + 3)) ** 2, 0, .5, 1)))
        ring.append(row)
    for a, b in zip(ring, ring[1:]):
        for j in range(sd): K.f.append((a[j], a[j + 1], b[j + 1], b[j])); K.m.append(0)
    if lod < 2:                                                                                           # the boots themselves
        for row in range(int(.12 * NY), int((h + .12) * NY)):
            if lod == 1 and row < (h - 1.2) * NY: continue
            for i in range(NX):
                z0 = row / NY; cu = ((i + SHIFT * row) / NX); th = 2 * math.pi * cu; r2 = random.Random(i * 31 + (row % NY) * 7); [r2.uniform(0, 1) for _ in range(2)]; r2.uniform(0, 1); r3 = random.Random(row * 97 + i); up = max(0, (z0 - h + .8) / .8); L = ROWS / NY * (1 + .75 * up); o = (.028 + .045 * min(1, z0 / 2.5) + .1 * up) * r3.uniform(.7, 1.25)
                if r3.random() < .05 and up == 0: o *= .25                                              # a worn one here and there
                pr = []
                for t, w, off in ((.12, .62, .004), (.62, .43, o * .55), (.985, .31, o)):
                    z = z0 + L * t; R = rad(min(z, h)) + off; c = ax(min(z, h)); c.z = z; dv = w * 2 * math.pi / NX; vv = z0 + ROWS / NY * t; pr.append([(c + Vector((math.cos(th + s * dv), math.sin(th + s * dv), 0)) * (R - (.35 * off if s else 0)), Vector((math.cos(th + s * dv * 1.3), math.sin(th + s * dv * 1.3), .12)).normalized(), (cu + s * w / NX, vv)) for s in (-1, 0, 1)])
                col = (.25 * (z0 / (h + 3)) ** 2, 0, .5, 1); ids = [[K.vert(p, n, uv, col) for p, n, uv in rw] for rw in pr]
                for a, b in zip(ids, ids[1:]):
                    for q in (0, 1): K.f.append((a[q], a[q + 1], b[q + 1], b[q])); K.m.append(0)
                z = z0 + L * .97; c = ax(min(z, h)); c.z = z; R = rad(min(z, h)) * .97; vv = z0 + ROWS / NY * .955; dv = .31 * 2 * math.pi / NX; tn = Vector((math.cos(th), math.sin(th), 1.6)).normalized()   # the cut end, looking up
                e = [K.vert(p, tn, (uv[0], vv + .003), col) for p, n, uv in pr[-1]]; b = [K.vert(c + Vector((math.cos(th + s * dv), math.sin(th + s * dv), 0)) * R, tn, (cu + s * .31 / NX, vv - .012), col) for s in (-1, 1)]
                K.f.append((e[0], e[1], b[1], b[0])); K.m.append(0); K.f.append((e[1], e[2], b[1])); K.m.append(0)
                if lod == 0:                                                                              # the sides
                    for s, k in ((-1, 0), (1, 2)):
                        q = K.vert(c + Vector((math.cos(th + s * dv), math.sin(th + s * dv), 0)) * R - Vector((0, 0, L * .5)), Vector((-s * math.sin(th), s * math.cos(th), 0)), (cu + s * .30 / NX, vv - .15), (0, 0, .5, .6)); f = (ids[1][k], ids[2][k], q); K.f.append(f if s < 0 else f[::-1]); K.m.append(0)
    segs = (7, 4, 2)[lod]; ng2, nd2 = [max(1, int(n * (1, .8, .5)[lod])) if n else 0 for n in (ng, nd)]; crown = top + Vector((0, 0, .25))
    for f in range(ng2 + nd2):
        dry = f >= ng2; yaw = rnd.uniform(0, 2 * math.pi) if dry else math.radians(f * 137.5 + rnd.uniform(-9, 9)); tier = 1 if dry else (f + .5) / ng2; pitch = math.radians(rnd.uniform(-66, -42) if dry else 82 - 78 * tier ** 1.1 + rnd.uniform(-7, 7)); L = fl * (rnd.uniform(.55, .72) if dry else rnd.uniform(.86, 1.05) * (.72 + .28 * min(1, tier * 2.2))); droop = math.radians(14 if dry else 30 + 42 * tier)
        d = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-d.y, d.x, 0)); roll = rnd.uniform(-.35, .35); p = crown + d * r * (.5 + .5 * tier) - Vector((0, 0, .45 * tier)); ph = rnd.random(); W = fw * (.62 if dry else 1) * (1.0, 1.08, 1.4)[lod]; pts = []; nn = []; cs = []; fo = []; sd_ = []
        for k in range(segs + 1):
            u = k / segs; a = pitch - droop * u ** 1.5; dr = d * math.cos(a) + Vector((0, 0, math.sin(a))); un = d * -math.sin(a) + Vector((0, 0, math.cos(a)))
            if k: p = p + dr * (L / segs)
            sv = side * math.cos(roll * u) + un * math.sin(roll * u); pts.append(p.copy()); sd_.append(sv); nn.append((un * .6 + d * .3 + Vector((0, 0, .45))).normalized()); cs.append(((.1 + .9 * u ** 1.4), u, ph, .6 + .4 * u)); fo.append(un * -.16 * W)
        K.strip(pts, sd_, [W] * (segs + 1), DRY if dry else GREEN, nn, cs, 1, fold=fo if lod < 2 else None)
    for b in range(nb if lod < 2 else 0):
        a = 2 * math.pi * b / nb + .4; d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0)); p = top + d * (r + .32) + Vector((0, 0, .1)); H = 1.0
        for q in range(2 if lod == 0 else 1): w = s if q == 0 else d; K.strip([p - Vector((0, 0, H)), p], [w, w], [H * .72] * 2, DATES, [(d * .8 + Vector((0, 0, .4))).normalized()] * 2, [(.12, .1, .3, .9), (.05, 0, .3, .9)], 1)
        K.strip([top + Vector((0, 0, .2)), top + d * (r + .2) + Vector((0, 0, .3)), p - Vector((0, 0, .05))], [s] * 3, [.05] * 3, (DATES[0] + .138, .985, DATES[0] + .152, .996), [Vector((0, 0, 1))] * 3, [(0, 0, 0, 1)] * 3, 1)
    return K


def main():
    reset(); folder = os.path.join(OUT, GROUP); col, nrm, mask = trunk_picture(); gt, paths = save_textures(os.path.join(folder, "Textures"), "PalmTrunk", col, nrm, mask, wrap=0)
    g_tr = mat_file(os.path.join(folder, "Materials", "PalmTrunk.mat"), "PalmTrunk", *gt, smooth_max=1.0); folder_meta(os.path.join(folder, "Materials")); tm = final_material("PalmTrunk", paths)
    rgb, a, n = frond_picture(); g_fr, fm = save_atlas(GROUP, "PalmFrond", rgb, a, n, smooth=.34); shots = []; cells = []; keep = []
    for i, A in enumerate(AGES):
        obs = []; T = []
        for lod in range(3): K = palm(i, lod); obs.append(K.obj("%s_LOD%d" % (A[0], lod), [tm, fm])); T.append(K.tris())
        im, al, lo, hi = shoot([obs[0]], 700, .3); x, y = [(0, 0, 512), (512, 0, 512), (0, 0, 0)][i][:2]; keep.append((A[0], obs, T, im, al, lo, hi)); print("PALM", A[0], T, [round(v, 1) for v in hi - lo], flush=True)
    R = [(512, 0, 512, 512), (512, 512, 512, 512), (0, 0, 512, 1024)]; rgb, a, n = atlas([(Raw(k[3], k[4]),) + R[i] for i, k in enumerate(keep)], 1024); g_far, farm = save_atlas(GROUP, "PalmFar", rgb, a, n, smooth=.15, cutoff=.33)
    for i, (nm, obs, T, im, al, lo, hi) in enumerate(keep):
        x, y, w, h = R[i]; K = cross_card(lo, hi, ((x + 3) / 1024, 1 - (y + h - 3) / 1024, (x + w - 3) / 1024, 1 - (y + 3) / 1024)); obs.append(K.obj(nm + "_LOD3", [farm])); T.append(K.tris()); fbx = os.path.join(folder, nm + ".fbx"); export_fbx(obs, fbx)
        fbx_meta(fbx, {"PalmTrunk": g_tr, "PalmFrond": g_fr, "PalmFar": g_far}, lod_pct=(.38, .14, .05, .008), readable=True); d = hi - lo
        register(nm, path="%s/%s/%s" % (RES, GROUP, nm), size=[round(d.x, 2), round(d.y, 2), round(d.z, 2)], tris=T, tex=1024, use="Date palm, %s: real leaf bases on the trunk, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion" % nm.split('_')[1].lower(), place="Groves, farm rows (orchard growth stages), canal banks", kb=os.path.getsize(fbx) // 1024, sheet="docs/art/sheets/DatePalm.jpg")
    rows = [("%s %s" % (k[0], "/".join(map(str, k[2]))), [k[1][0]], .9) for k in keep] + [("Adult LOD%d" % l, [keep[2][1][l]], .9) for l in (1, 2, 3)]
    preview(rows, "/tmp/_p1.jpg", cols=3)
    for i in (0, 1): f = render_views([keep[2][1][i]], "/tmp/_cl%d" % i, ((30, -4, .16),), res=(780, 700), person_at=(.75, -.3, 0), samples=32); shots += f
    A_ = Image.open("/tmp/_p1.jpg"); B = [Image.open(f) for f in shots]; Sx = Image.new('RGB', (1560, A_.size[1] + 700)); Sx.paste(A_, (0, 0)); [Sx.paste(b, (780 * i, A_.size[1])) for i, b in enumerate(B)]; Sx.save(os.path.join(SHEETS, "DatePalm.jpg"), quality=88)


if __name__ == "__main__":
    main()
