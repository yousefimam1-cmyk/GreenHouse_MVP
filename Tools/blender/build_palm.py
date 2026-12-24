"""Date palm in 3 ages (Young 2.5 m, Mid 5 m, Adult 9.5 m). Trunk, leaf boots, date bunches: one baked 1K atlas (PalmTrunk).
Fronds: folded cards with a painted alpha texture (PalmFrond, cutout, double sided). Vertex colour for wind:
R = sway weight (0 at the frond base, 1 at the tip), G = random phase per frond, B = 1 on fronds, 0 on wood."""
import sys, os, random; sys.path.insert(0, os.path.dirname(__file__))
from mzlib import *
from mzlib import _only_piece

GROUP = "DatePalm"


def frond_texture(folder):
    S = 2
    W, H = 1024 * S, 1024 * S
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    rnd = random.Random(7)
    for cell, (base, tipc, rach) in enumerate((((52, 104, 44), (118, 158, 62), (150, 160, 80)), ((150, 118, 62), (196, 168, 104), (132, 100, 58)))):
        x0 = cell * W // 2; cx = x0 + W // 4
        n = 60
        for i in range(n):
            t = i / (n - 1)                                  # 0 = base (bottom of the image), 1 = tip
            y = H - 30 * S - t * (H - 70 * S)
            env = (math.sin(math.pi * min(1.0, t * 1.15 + 0.08)) ** 0.6) * (1.0 - 0.3 * t)
            L = (W / 4 - 14 * S) * max(0.12, env) * rnd.uniform(0.86, 1.0)
            ang = math.radians(62 - 34 * t + rnd.uniform(-5, 5))
            for sgn in (-1, 1):
                k = rnd.uniform(0.82, 1.12)
                c = tuple(int((base[j] + (tipc[j] - base[j]) * (0.25 + 0.75 * t)) * k) for j in range(3))
                tx, ty = cx + sgn * L * math.sin(ang), y - L * math.cos(ang) * 0.9
                wd = 15 * S
                d.polygon([(cx, y + wd), (cx, y - wd), (tx, ty)], fill=c + (255,))
                d.line([(cx, y), (tx, ty)], fill=tuple(int(v * 1.18) for v in c) + (255,), width=S)
            if cell == 0 and t < 0.16:                       # spines near the base
                pass
        d.polygon([(cx - 9 * S, H), (cx + 9 * S, H), (cx + 2 * S, 30 * S), (cx - 2 * S, 30 * S)], fill=rach + (255,))
    im = im.resize((1024, 1024), Image.LANCZOS)
    a = np.asarray(im).copy()
    for cell, fill in enumerate(((70, 120, 50), (165, 135, 78))):       # no white halo in the mips
        sl = a[:, cell * 512:(cell + 1) * 512]
        m = sl[..., 3] < 8
        sl[m, 0], sl[m, 1], sl[m, 2] = fill
    os.makedirs(folder, exist_ok=True); folder_meta(folder)
    pa = os.path.join(folder, "PalmFrond_d.png"); Image.fromarray(a).save(pa)
    alpha = a[..., 3].astype(np.float32) / 255
    lum = a[..., :3].mean(-1).astype(np.float32) / 255
    hgt = np.asarray(Image.fromarray((lum * alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), dtype=np.float32) / 255
    gy, gx = np.gradient(hgt)
    nx, ny = -gx * 6, gy * 6
    nz = np.ones_like(nx); ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], -1)
    pn = os.path.join(folder, "PalmFrond_n.png"); Image.fromarray((nrm * 255).astype(np.uint8)).save(pn)
    mask = np.zeros((1024, 1024, 4), np.uint8); mask[..., 1] = (np.clip(0.55 + lum * 0.9, 0, 1) * 255).astype(np.uint8); mask[..., 2] = 128; mask[..., 3] = 56
    pm = os.path.join(folder, "PalmFrond_m.png"); Image.fromarray(mask).save(pm)
    g = (tex_meta(pa, True, False, 1024, alpha=True), tex_meta(pn, False, True, 1024), tex_meta(pm, False, False, 1024))
    return g, (pa, pn, pm)


def fronds(name, top, n_green, n_dry, length, width, segs, fold, seed, mat, lean=(0, 0)):
    """Frond cards around `top`. Returns one object with UVMap and the wind colours."""
    rnd = random.Random(seed)
    verts, faces, uvs, cols = [], [], [], []
    for f in range(n_green + n_dry):
        dry = f >= n_green
        yaw = rnd.uniform(0, 2 * math.pi) if dry else math.radians(f * 137.5 + rnd.uniform(-8, 8))
        tier = 0.0 if dry else (f % 3) / 2.0                         # young upright, middle, old drooping
        pitch = math.radians(rnd.uniform(-70, -50) if dry else (64 - 52 * tier) + rnd.uniform(-7, 7))
        L = length * (rnd.uniform(0.6, 0.75) if dry else rnd.uniform(0.85, 1.05) * (0.85 + 0.15 * tier))
        droop = math.radians(10 if dry else 34 + 40 * tier)
        h = Vector((math.cos(yaw), math.sin(yaw), 0)); side = Vector((-math.sin(yaw), math.cos(yaw), 0)); up = Vector((0, 0, 1))
        p = Vector(top) + h * 0.12 - up * (0.2 * tier + (0.35 if dry else 0))
        phase = rnd.random(); u0 = 0.5 if dry else 0.0
        b0 = len(verts)
        for k in range(segs + 1):
            t = k / segs
            a = pitch - droop * t * t
            d = h * math.cos(a) + up * math.sin(a)
            nrm = (-h * math.sin(a) + up * math.cos(a))
            if k > 0: p = p + d * (L / segs)
            w = width * (0.5 if dry else 1.0) / 2
            fv = (0.18 * width if fold else 0.0)
            for j, (su, fz) in enumerate(((-1, fv), (0, 0), (1, fv)) if fold else ((-1, 0), (1, 0))):
                verts.append(tuple(p + side * su * w * math.cos(0.5 if fold and su else 0) + nrm * fz))
                uu = (su + 1) / 2
                uvs.append((u0 + 0.5 * (0.02 + 0.96 * uu), 0.01 + 0.98 * t))
                cols.append((t * t, phase, 1.0, 1.0))
        rw = 3 if fold else 2
        for k in range(segs):
            for j in range(rw - 1):
                a0 = b0 + k * rw + j
                faces.append((a0, a0 + 1, a0 + rw + 1, a0 + rw))
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    uvl = me.uv_layers.new(name="UVMap")
    for l in me.loops: uvl.data[l.index].uv = uvs[l.vertex_index]
    ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
    for i, c in enumerate(cols): ca.data[i].color = c
    me.materials.append(mat)
    for p_ in me.polygons: p_.use_smooth = True
    return ob


AGES = [  # name, trunk height, base radius, frond count green/dry, frond length, width, dates, x offset in the bake layout
    ("DatePalm_Young", 0.6, 0.24, 14, 0, 2.1, 1.0, 0, 0.0),
    ("DatePalm_Mid", 2.6, 0.36, 24, 3, 3.1, 1.3, 0, 5.0),
    ("DatePalm_Adult", 7.0, 0.33, 36, 7, 4.0, 1.5, 6, 10.0),
]


def trunk(M, name, h, r, dates, x, seed):
    rnd = random.Random(seed)
    lx, ly = rnd.uniform(-0.5, 0.5) * h / 7, rnd.uniform(-0.35, 0.35) * h / 7
    rings = max(3, int(h / 0.42))
    prof = []
    for i in range(rings):
        z0, z1 = h * i / rings, h * (i + 1) / rings
        rr = r * (1.0 - 0.22 * i / rings) + (0.14 * max(0, 1 - z0 / 0.6) if h > 2 else 0)
        prof += [(rr * 0.86, z0), (rr * 1.06, z0 + (z1 - z0) * 0.8)]
    prof += [(r * 0.95, h), (r * 1.14, h + 0.3), (r * 0.9, h + 0.55), (0.02, h + 0.6)]
    t = lathe(name + "_t", prof, (0, 0, 0), M['bark'], segs=8, sharp=30)
    for v in t.data.vertices:                                  # gentle lean
        k = (v.co.z / max(h, 0.1)) ** 2
        v.co.x += lx * k; v.co.y += ly * k
    top = (lx, ly, h + 0.45)
    P = [t]
    for i in range(dates):
        a = 2 * math.pi * i / dates + 0.4
        o = Vector((lx + 0.34 * math.cos(a), ly + 0.34 * math.sin(a), h + 0.15))
        e = o + Vector((0.5 * math.cos(a), 0.5 * math.sin(a), -0.35))
        P.append(tag(tube("stalk", [tuple(Vector(top) - Vector((0, 0, 0.35))), tuple(o + Vector((0, 0, 0.2))), tuple(e)], 0.03, M['stalk'], segs=4), 2))
        P.append(tag(lathe("dates", [(0.02, 0), (0.15, -0.12), (0.2, -0.38), (0.13, -0.66), (0.02, -0.78)][::-1], tuple(e), M['dates'], segs=6, cap_bottom=False), 1))
    ob = join(P, name)
    move(ob, (x, 0, 0))
    return ob, (top[0], top[1], top[2])


def main():
    reset()
    M = {'bark': m_brick("bark", hexc('8d6d49'), hexc('6a4e31'), hexc('3c2b1d'), bw=0.21, bh=0.15, gap=0.022, bump=1.1, bevel=0.03, ground=(hexc('5a4330'), 0.4)),
         'dates': m_flat("dates", hexc('d8862a'), rough=0.55, vary=0.3, scale=26, bevel=0.0, bump=0.9, col2=hexc('8e3a1c')),
         'stalk': m_flat("stalk", hexc('d0a445'), rough=0.7, vary=0.1)}
    folder = os.path.join(OUT, GROUP)
    trunks = []
    for i, (name, h, r, ng, nd, fl, fw, dates, x) in enumerate(AGES):
        t, top = trunk(M, name, h, r, dates, x, 11 + i)
        piece(t, i + 1); trunks.append((t, top))
    ob = join([t for t, _ in trunks], "palms")
    apply(ob); unwrap(ob)
    col8, nrm8, mask8, _ = bake_all(ob, 1024, ao_dist=0.6, paint_ao=0.5)
    guids, paths = save_textures(os.path.join(folder, "Textures"), "PalmTrunk", col8, nrm8, mask8)
    g_tr = mat_file(os.path.join(folder, "Materials", "PalmTrunk.mat"), "PalmTrunk", guids[0], guids[1], guids[2], smooth_max=0.5)
    fg, fpaths = frond_texture(os.path.join(folder, "Textures"))
    g_fr = mat_file(os.path.join(folder, "Materials", "PalmFrond.mat"), "PalmFrond", fg[0], fg[1], fg[2], cutout=True, smooth_max=0.4)
    folder_meta(os.path.join(folder, "Materials"))
    to_final(ob, final_material("PalmTrunk", paths))
    fm = final_material("PalmFrond", fpaths, cutout=True)
    shots = []
    for i, (name, h, r, ng, nd, fl, fw, dates, x) in enumerate(AGES):
        top = trunks[i][1]
        base = _only_piece(ob, i + 1, name + "_tr", (x, 0, 0))
        lods = []
        for li, (ratio, drop, fr, segs, fold) in enumerate(((1.0, 9, 1.0, 6, True), (0.5, 2, 0.75, 4, True), (0.22, 1, 0.45, 2, False))):
            tr = lod_detail(base, "tr%d" % li, drop)
            if ratio < 1.0:
                sel([tr]); m = tr.modifiers.new("d", 'DECIMATE'); m.ratio = ratio; bpy.ops.object.modifier_apply(modifier=m.name)
            fr_ob = fronds("fr", top, max(5, int(ng * fr)), int(nd * fr), fl, fw * (1.0 if li < 2 else 1.25), segs, fold, 100 + i, fm)
            o = join([tr, fr_ob], "%s_LOD%d" % (name, li))
            lods.append(o)
        fbx = os.path.join(folder, name + ".fbx")
        export_fbx(lods, fbx)
        fbx_meta(fbx, {"PalmTrunk": g_tr, "PalmFrond": g_fr}, lod_pct=(0.35, 0.12, 0.01))
        lo, hi = size_of([lods[0]]); dims = hi - lo
        tl = [tris(o) for o in lods]
        shots += render_views([lods[0]], os.path.join(SHEETS, name), ((30, 8, 1.0),), person_at=(1.2, 0, 0), samples=32)
        if i == 2:
            shots += render_views([lods[0]], os.path.join(SHEETS, name + "c"), ((30, -12, 0.45),), person_at=False, samples=32)
            shots += render_views([lods[1]], os.path.join(SHEETS, name + "l1"), ((30, 8, 1.0),), person_at=(1.2, 0, 0))
            shots += render_views([lods[2]], os.path.join(SHEETS, name + "l2"), ((30, 8, 1.0),), person_at=(1.2, 0, 0))
        register(name, path="%s/%s/%s" % (RES, GROUP, name), size=[round(dims.x, 2), round(dims.y, 2), round(dims.z, 2)], tris=tl, tex=1024,
                 use="Date palm, %s. Two materials: PalmTrunk (lit), PalmFrond (cutout, double sided). Wind weights in vertex colour (R sway, G phase, B frond)" % name.split('_')[1].lower(),
                 place="Oasis groves, farm rows (date orchard growth stages), Delta canal banks", kb=(sum(os.path.getsize(p) for p in list(paths) + list(fpaths)) // 1024 if i == 0 else 0) + os.path.getsize(fbx) // 1024,
                 sheet="docs/art/sheets/DatePalm.jpg")
        print("PALM", name, tl, [round(v, 2) for v in dims])
    sheet(shots, os.path.join(SHEETS, "DatePalm.jpg"), cols=3, label="DatePalm Young / Mid / Adult, crown from below, Adult LOD1, LOD2")
    print("DONE palms")


if __name__ == "__main__":
    main()
