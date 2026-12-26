"""The farm's greenhouse and its control cabinet (own work, replaces the prototype's GreenHouse.fbx / ControlStation.fbx).

Greenhouse: arched galvanised steel tunnel house, 7.5 x 17.5 x 5 m, twin-wall polycarbonate, framed ends with a wide
doorway and parked sliding doors, ridge vent, gutters, circulation fans, concrete walk (the water is its own set of models, see below).
The pad wall and the exhaust fans stand outside (DesertProps.CoolingPads). No colliders: GreenhouseHouse.cs adds boxes.
ControlCabinet: 0.37 x 0.91 x 1.24 m steel cabinet with touch screen, pilot lamps, switches and conduits, front to +Z.
WaterUnit: 1.7 m tank with a goose-neck inlet, pump on a skid, twin disc filter, fertiliser drum; its wall is x = 0, it stands to -X.
WaterPanel: wall box, screen and four bed lamps, front +Z. BedValve + ValveHandle: ball valve on a riser at the head of a bed.
Main pipe, drip lines and drippers are laid at run time along the real beds (GreenhouseWaterView.cs).
Flat materials with small own textures (no bake).  Run: python3 Tools/blender/build_greenhouse.py"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mzlib import *

GROUP = "Greenhouse"
DIR = os.path.join(OUT, GROUP)
W, L, EAVE, RISE = 3.66, 17.5, 3.0, 1.95      # half width, length, eave height, arch above the eave
BAYS = 7
DOOR = 1.95                                    # half width of the doorway
BEDS = ((2.79, 0.72), (1.09, 1.0), (-1.26, 0.9), (-3.0, 0.72))     # centre x, width: the scene's CropA..CropD


def P(x, z, h):
    """Unity local (x right, z forward, h up) -> Blender."""
    return (-x, -z, h)


# ---------------------------------------------------------------- materials (own .mat files + textures)
def write_mat(name, color=(1, 1, 1, 1), metal=0.0, smooth=0.5, tex=None, glass=False, glow=None):
    t = open(os.path.join(TPL, "lit.mat.tpl")).read()
    t = t.replace("m_Name: oil_drum", "m_Name: " + name)
    none = "{fileID: 0}"
    for slot, g in (("e27a9e4b35124b809e7897cfc4e7f9c3", tex), ("8e926f09d68647aeace59a19438de64e", None), ("0bbaf67ce6e0433fa5a09a3e2057f028", None)):
        t = t.replace("{fileID: 2800000, guid: %s, type: 3}" % slot, "{fileID: 2800000, guid: %s, type: 3}" % g if g else none)
    kw = []
    if glow:
        kw.append("_EMISSIVE_COLOR_MAP")
        t = t.replace("    - _MainTex:\n", "    - _EmissiveColorMap:\n        m_Texture: {fileID: 2800000, guid: %s, type: 3}\n        m_Scale: {x: 1, y: 1}\n        m_Offset: {x: 0, y: 0}\n    - _MainTex:\n" % tex)
        t = t.replace("_EmissiveColor: {r: 0, g: 0, b: 0, a: 1}", "_EmissiveColor: {r: %g, g: %g, b: %g, a: 1}" % (glow, glow, glow)).replace("_EmissiveExposureWeight: 1", "_EmissiveExposureWeight: 0.6")
    if glass:
        kw += ["_BLENDMODE_ALPHA", "_BLENDMODE_PRESERVE_SPECULAR_LIGHTING", "_DOUBLESIDED_ON", "_ENABLE_FOG_ON_TRANSPARENT", "_SURFACE_TYPE_TRANSPARENT"]
        for a, b in (("m_CustomRenderQueue: 2000", "m_CustomRenderQueue: 3000"), ("RenderType: Opaque", "RenderType: Transparent"), ("m_DoubleSidedGI: 0", "m_DoubleSidedGI: 1"),
                     ("_AlphaDstBlend: 0", "_AlphaDstBlend: 10"), ("_DstBlend: 0", "_DstBlend: 10"), ("_CullMode: 2", "_CullMode: 0"), ("_CullModeForward: 2", "_CullModeForward: 0"),
                     ("_DoubleSidedEnable: 0", "_DoubleSidedEnable: 1"), ("_SurfaceType: 0", "_SurfaceType: 1"), ("_ZTestDepthEqualForOpaque: 3", "_ZTestDepthEqualForOpaque: 4"), ("_ZWrite: 1", "_ZWrite: 0")):
            assert a in t, a
            t = t.replace(a, b)
    t = t.replace("  m_ValidKeywords:\n  - _MASKMAP\n  - _NORMALMAP\n  - _NORMALMAP_TANGENT_SPACE\n", "  m_ValidKeywords:%s\n" % ("".join("\n  - " + k for k in sorted(kw)) if kw else " []"))
    c = "{r: %g, g: %g, b: %g, a: %g}" % color
    t = t.replace("_BaseColor: {r: 1, g: 1, b: 1, a: 1}", "_BaseColor: " + c).replace("    - _Color: {r: 1, g: 1, b: 1, a: 1}", "    - _Color: " + c)
    t = t.replace("    - _Metallic: 0\n", "    - _Metallic: %g\n" % metal).replace("    - _Smoothness: 1\n", "    - _Smoothness: %g\n" % smooth)
    path = os.path.join(DIR, "Materials", name + ".mat"); _w_(path, t)
    g = guid(os.path.relpath(path, ROOT).replace(os.sep, "/"))
    _w_(path + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % g)
    folder_meta(os.path.dirname(path))
    return g


def _w_(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", newline="\n") as f: f.write(text)


def picture(name, im, wrap=0):
    d = os.path.join(DIR, "Textures"); os.makedirs(d, exist_ok=True); folder_meta(d)
    p = os.path.join(d, name + ".png"); im.save(p)
    return tex_meta(p, True, False, im.size[0], alpha=im.mode == "RGBA", wrap=wrap), p


def sheet_picture():
    """Twin-wall polycarbonate: fine ribs along the fall of the sheet, a little dust. 1 m x 1 m, tiles."""
    n = 512; rnd = np.random.default_rng(4); u = np.arange(n) / n
    rib = (np.abs(((u * 64) % 1) - 0.5) > 0.38).astype(float); joint = (np.minimum(u, 1 - u) < 0.006).astype(float)
    a = np.tile(0.20 + 0.10 * rib + 0.3 * joint, (n, 1)); k = np.fft.fftfreq(n)
    f = np.fft.ifft2(np.fft.fft2(rnd.normal(size=(n, n))) * np.exp(-(k[:, None] ** 2 + k[None] ** 2) * 9000)).real; f /= np.abs(f).max()
    a = np.clip(a + 0.05 * f, 0, 1); c = np.empty((n, n, 4)); c[..., :3] = np.array([225, 238, 238]) + (f[..., None] * np.array([6, 2, -6])); c[..., 3] = a * 255
    return Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), "RGBA")


def screen_picture():
    """The touch screen: climate, water, feed and power at a glance (signs and digits only)."""
    from PIL import ImageFont
    S = Image.new("RGB", (512, 384), (9, 20, 28)); d = ImageDraw.Draw(S)
    big, small = ImageFont.load_default(46), ImageFont.load_default(22)
    d.rectangle((0, 0, 512, 40), fill=(16, 54, 66)); d.text((14, 8), "MAZRAA  GH", font=small, fill=(220, 240, 240)); d.text((428, 8), "08:30", font=small, fill=(220, 240, 240)); d.ellipse((396, 12, 412, 28), fill=(80, 220, 120))
    for i, (v, u, c) in enumerate((("24.5", "°C", (255, 170, 70)), ("65", "%", (80, 190, 255)), ("2.1", "EC", (130, 230, 120)), ("6.2", "pH", (240, 220, 90)))):
        x, y = 12 + (i % 2) * 248, 52 + (i // 2) * 88
        d.rounded_rectangle((x, y, x + 240, y + 80), 10, fill=(18, 38, 48)); d.rectangle((x, y + 12, x + 6, y + 68), fill=c); d.text((x + 22, y + 14), v, font=big, fill=(240, 248, 248)); d.text((x + 172, y + 34), u, font=small, fill=c)
    d.rounded_rectangle((12, 232, 500, 372), 10, fill=(18, 38, 48))
    for k in range(4): d.line((24, 256 + k * 32, 488, 256 + k * 32), fill=(34, 62, 74))
    for c, ph, amp in (((255, 170, 70), 0.0, 38), ((80, 190, 255), 2.4, 26)):
        d.line([(24 + i * 4, 302 - amp * math.sin(i / 116 * 6.0 + ph) - 6 * math.sin(i * 0.31)) for i in range(117)], fill=c, width=4)
    return S


def view_mat(name, col, metal, rough, alpha=1.0, img=None, glow=False):
    m, nt, p = _nodes_(name); p.inputs['Base Color'].default_value = (*col, 1); p.inputs['Metallic'].default_value = metal; p.inputs['Roughness'].default_value = rough
    if img:
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(img); nt.links.new(n.outputs[0], p.inputs['Base Color'])
        if glow: nt.links.new(n.outputs[0], p.inputs['Emission Color']); p.inputs['Emission Strength'].default_value = 1.0
        else: nt.links.new(n.outputs[1], p.inputs['Alpha'])
    return m


from mzlib import _nodes as _nodes_

GUIDS = {}


def materials():
    gs, ps = picture("GhSheet", sheet_picture()); gd, pd = picture("GhScreen", screen_picture(), 1)
    M = {}
    def mk(name, col, metal, smooth, **k):
        tex = k.get("tex"); img = k.pop("img", None)
        GUIDS[name] = write_mat(name, (*[round(float(v), 4) for v in col], 1), metal, smooth, **k)
        lin = [((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in col]
        M[name] = view_mat(name, lin, metal, 1 - smooth, img=img, glow=bool(k.get("glow")))
    mk("GhSteel", (0.70, 0.72, 0.73), 0.85, 0.52)                 # hot-dip galvanised
    mk("GhWhite", (0.90, 0.91, 0.90), 0.0, 0.55)                  # powder-coated aluminium
    mk("GhBlack", (0.07, 0.075, 0.08), 0.0, 0.42)                 # drip hose, seals, fan blades
    mk("GhConcrete", (0.58, 0.56, 0.52), 0.0, 0.16)
    mk("GhCabinet", (0.80, 0.82, 0.81), 0.1, 0.5)                 # RAL 7035 enamel
    mk("GhTank", (0.16, 0.36, 0.50), 0.0, 0.42)                   # blue polyethylene
    mk("GhGreen", (0.10, 0.48, 0.30), 0.0, 0.5)
    mk("GhRed", (0.75, 0.08, 0.06), 0.0, 0.6)
    mk("GhYellow", (0.93, 0.72, 0.10), 0.0, 0.5)
    mk("GhSheet", (1, 1, 1), 0.0, 0.86, tex=gs, glass=True, img=ps)
    mk("GhScreen", (0.25, 0.25, 0.25), 0.0, 0.8, tex=gd, glow=2.2, img=pd)
    return M


# ---------------------------------------------------------------- shapes
def bar(a, b, w, h, mat, lvl=0):
    """Rectangular profile from a to b (Unity points); w sideways, h up."""
    a, b = Vector(P(*a)), Vector(P(*b)); d = b - a; o = box("bar", (w, d.length, h), (0, 0, -h / 2), mat)
    up = Vector((0, 0, 1)) if abs(d.normalized().z) < 0.99 else Vector((0, 1, 0)); y = d.normalized(); x = y.cross(up).normalized(); z = x.cross(y)
    R = Matrix((x, y, z)).transposed().to_4x4(); o.matrix_world = Matrix.Translation((a + b) / 2) @ R
    return tag(apply(o), lvl)


def pipe(pts, r, mat, segs=8, lvl=0):
    return tag(tube("pipe", [P(*p) for p in pts], r, mat, segs=segs), lvl)


def arch(k, n=12, grow=0.0):
    """Point k of n on the roof line, left eave to right eave: (x, h)."""
    t = math.pi * k / n
    return -(W + grow) * math.cos(t), EAVE + (RISE + grow) * math.sin(t)


def sheet_quad(a, b, c, d, mat):
    """Polycarbonate panel; UV in metres: ribs run a -> d (the fall), a -> b is the width."""
    v = [Vector(P(*p)) for p in (a, b, c, d)]; o = raw("sheet", v, [(0, 1, 2, 3)], mat, smooth=False)
    uv = o.data.uv_layers.new(name="UVMap"); wd, ht = (v[1] - v[0]).length, (v[3] - v[0]).length
    want = {tuple(round(q, 4) for q in v[0]): (0, 0), tuple(round(q, 4) for q in v[1]): (wd, 0), tuple(round(q, 4) for q in v[2]): (wd, ht), tuple(round(q, 4) for q in v[3]): (0, ht)}
    for lp in o.data.loops: uv.data[lp.index].uv = want[tuple(round(q, 4) for q in o.data.vertices[lp.vertex_index].co)]
    return o


def greenhouse(M):
    S, H, B, C, G = M["GhSteel"], M["GhWhite"], M["GhBlack"], M["GhConcrete"], M["GhSheet"]; p = []; z0 = L / 2 - 0.06; n = 12
    # footing and walk
    for s in (-1, 1): p.append(bar((s * W, -L / 2, 0.06), (s * W, L / 2, 0.06), 0.2, 0.36, C))
    for e in (-1, 1):
        for s in (-1, 1): p.append(bar((s * DOOR, e * z0, 0.06), (s * W, e * z0, 0.06), 0.2, 0.36, C))
    p.append(bar((-0.1, -L / 2 - 0.05, -0.04), (-0.1, L / 2 + 0.05, -0.04), 1.02, 0.15, C))
    # frames
    for i in range(BAYS + 1):
        z = -z0 + 2 * z0 * i / BAYS
        for s in (-1, 1):
            p.append(bar((s * W, z, 0.2), (s * W, z, EAVE), 0.08, 0.08, S)); p.append(tag(box("foot", (0.2, 0.2, 0.02), P(s * W, z, 0.24), S), 2))
        p.append(pipe([(arch(k, n)[0], z, arch(k, n)[1]) for k in range(n + 1)], 0.04, S))
        if 0 < i < BAYS or True:
            p.append(pipe([(-W, z, EAVE), (W, z, EAVE)], 0.026, S, 6))
            for a, b in ((-1.75, 3), (0, 6), (1.75, 9)):      # hangers from the arch to the tie
                q = arch(b, n); p.append(pipe([(a, z, EAVE), (q[0] if b != 6 else 0, z, q[1])], 0.016, S, 5, 1))
    # purlins, rails, gutters
    for k in (2, 4, 6, 8, 10):
        q = arch(k, n, -0.05); p.append(pipe([(q[0], -z0, q[1]), (q[0], z0, q[1])], 0.022, S, 6, 1))
    for s in (-1, 1):
        for h in (1.15, 2.1): p.append(bar((s * (W - 0.02), -z0, h), (s * (W - 0.02), z0, h), 0.04, 0.05, S, 1))
        p.append(bar((s * (W + 0.03), -L / 2, EAVE + 0.02), (s * (W + 0.03), L / 2, EAVE + 0.02), 0.13, 0.09, H))
        for e in (-1, 1): p.append(pipe([(s * (W + 0.05), e * (z0 - 0.2), EAVE), (s * (W + 0.05), e * (z0 - 0.2), 0.1)], 0.035, H, 8, 1))
        # roll-up curtain along the foot of the wall, with its crank
        p.append(pipe([(s * (W + 0.05), -z0 + 0.4, 1.1), (s * (W + 0.05), z0 - 0.4, 1.1)], 0.045, H, 8, 1))
    # cladding: walls by bay, roof by bay and pair of arch steps
    for i in range(BAYS):
        a, b = -z0 + 2 * z0 * i / BAYS, -z0 + 2 * z0 * (i + 1) / BAYS
        for s in (-1, 1):
            x = s * (W + 0.045); p.append(sheet_quad((x, a, 0.24), (x, b, 0.24), (x, b, EAVE), (x, a, EAVE), G))
        for k in range(n):
            q, r = arch(k, n, 0.045), arch(k + 1, n, 0.045); p.append(sheet_quad((q[0], a, q[1]), (q[0], b, q[1]), (r[0], b, r[1]), (r[0], a, r[1]), G))
    for k in range(1, BAYS):                                    # cover strips over the sheet joints
        z = -z0 + 2 * z0 * k / BAYS; p.append(tag(pipe([(arch(j, n, 0.05)[0], z, arch(j, n, 0.05)[1]) for j in range(n + 1)], 0.018, H, 4), 2))
    # ridge vent: a raised lid on arms
    top = EAVE + RISE
    for s in (-1, 1):
        for a in range(BAYS): z = -z0 + 2 * z0 * (a + 0.5) / BAYS; p.append(bar((s * 0.45, z, top - 0.02), (s * 0.45, z, top + 0.12), 0.03, 0.03, S, 2))
        p.append(bar((s * 0.52, -z0 + 0.5, top + 0.1), (s * 0.52, z0 - 0.5, top + 0.1), 0.04, 0.05, H, 1))
        p.append(sheet_quad((s * 0.54, -z0 + 0.5, top + 0.11), (s * 0.54, z0 - 0.5, top + 0.11), (0, z0 - 0.5, top + 0.17), (0, -z0 + 0.5, top + 0.17), G))
    # ends: door posts, lintel, side panels, gable, sliding doors parked open
    for e in (-1, 1):
        z = e * z0; zo = e * (z0 + 0.05)
        for s in (-1, 1):
            p.append(bar((s * DOOR, z, 0), (s * DOOR, z, EAVE), 0.1, 0.1, S)); p.append(bar((s * DOOR, z, 1.15), (s * W, z, 1.15), 0.04, 0.05, S, 1))
            p.append(sheet_quad((s * DOOR, zo, 0.24), (s * W, zo, 0.24), (s * W, zo, EAVE), (s * DOOR, zo, EAVE), G))
            # door leaf in front of the side panel
            a, b, zd = s * (DOOR + 0.04), s * (W - 0.02), e * (z0 + 0.1)
            for x in (a, b): p.append(bar((x, zd, 0.1), (x, zd, 2.72), 0.06, 0.05, H))
            for h in (0.12, 1.3, 2.7): p.append(bar((a, zd, h), (b, zd, h), 0.05, 0.06, H, 1))
            p.append(bar(((a + b) / 2 - 0.0, zd, 0.4), ((a + b) / 2, zd, 0.4001), 0.01, 0.01, H, 2))
            p.append(pipe([(a + s * 0.12, zd + e * 0.05, 0.95), (a + s * 0.12, zd + e * 0.05, 1.35)], 0.014, B, 6, 2))
        p.append(bar((-W, e * (z0 + 0.09), 2.82), (W, e * (z0 + 0.09), 2.82), 0.05, 0.08, H, 1))       # door rail
        p.append(bar((-W, z, 2.8), (W, z, 2.8), 0.08, 0.1, S))
        for k in range(n):                                        # gable sheet in strips under the arch
            q, r = arch(k, n), arch(k + 1, n); p.append(sheet_quad((q[0], zo, EAVE), (r[0], zo, EAVE), (r[0], zo, max(r[1], EAVE + 0.001)), (q[0], zo, max(q[1], EAVE + 0.001)), G)) if 0 < k < n - 1 else None
        for x in (-1.75, 0, 1.75): p.append(bar((x, z, EAVE), (x, z, EAVE + RISE * math.sqrt(1 - (x / W) ** 2)), 0.05, 0.05, S, 1))
        p.append(bar((-0.55, e * (z0 + 0.08), EAVE + 0.55), (0.55, e * (z0 + 0.08), EAVE + 0.55), 0.03, 0.34, M["GhGreen"], 1))   # name board, blank
    # circulation fans on the ties
    for z in (-z0 + 2 * z0 * 2 / BAYS, -z0 + 2 * z0 * 5 / BAYS):
        for x in (-1.75, 1.75):
            c = P(x, z, 2.68); p.append(tag(lathe("fan", [(0.27, -0.09), (0.3, -0.09), (0.3, 0.09), (0.27, 0.09), (0.27, -0.09)], c, H, segs=16, rot=(math.pi / 2, 0, 0), cap_bottom=False), 1))
            p.append(tag(cyl("hub", 0.06, 0.16, (c[0], c[1] + 0.08, c[2]), B, segs=10, rot=(math.pi / 2, 0, 0)), 2)); p.append(bar((x, z, 2.96), (x, z, EAVE), 0.03, 0.03, S, 2))
            for k in range(3): p.append(tag(box("blade", (0.52, 0.02, 0.09), (c[0], c[1], c[2] - 0.045), B, rot=(0.35, k * math.pi / 3, 0)), 2))
            for k in range(4): a = k * math.pi / 4; p.append(tag(tube("guard", [(c[0] - 0.29 * math.cos(a), c[1] - 0.1, c[2] - 0.29 * math.sin(a)), (c[0] + 0.29 * math.cos(a), c[1] - 0.1, c[2] + 0.29 * math.sin(a))], 0.005, S, segs=4), 2))
    return [q for q in p if q is not None]


def cabinet(M):
    """Front to +Z. Origin on the ground, middle of the cabinet."""
    K, S, B = M["GhCabinet"], M["GhSteel"], M["GhBlack"]; w, h, d = 0.88, 1.24, 0.34; f = d / 2; p = []
    p.append(box("plinth", (w - 0.06, d - 0.06, 0.1), P(0, 0, 0), B)); p.append(box("body", (w, d, h - 0.1), P(0, 0, 0.1), K, bevel=0.012, seg=2)); p.append(box("roof", (w + 0.05, d + 0.06, 0.03), P(0, 0.015, h), K, bevel=0.008))
    p.append(tag(box("door", (w - 0.07, 0.018, h - 0.2), P(0, f + 0.008, 0.15), K, bevel=0.006), 1))
    for hh in (0.3, 0.95): p.append(tag(cyl("hinge", 0.012, 0.09, P(-w / 2 + 0.03, f + 0.02, hh), S, segs=8), 2))
    p.append(tag(box("lock", (0.035, 0.03, 0.13), P(w / 2 - 0.09, f + 0.025, 0.5), B, bevel=0.006), 2))
    # screen: frame, glass
    p.append(tag(box("frame", (0.5, 0.03, 0.385), P(-0.08, f + 0.022, 0.745), B, bevel=0.008), 1))
    a, b, y0, y1, zf = -0.08 - 0.23, -0.08 + 0.23, 0.765, 1.11, f + 0.0385
    o = raw("screen", [P(b, zf, y0), P(a, zf, y0), P(a, zf, y1), P(b, zf, y1)], [(0, 1, 2, 3)], M["GhScreen"], smooth=False)
    uv = o.data.uv_layers.new(name="UVMap")
    for lp in o.data.loops:
        v = o.data.vertices[lp.vertex_index].co; uv.data[lp.index].uv = ((v.x + b) / (b - a), (v.z - y0) / (y1 - y0))
    p.append(o)
    # lamps and switches right of the screen, emergency stop below
    front = (math.pi / 2, 0, 0)
    for i, m in enumerate(("GhGreen", "GhYellow", "GhRed")): p.append(tag(cyl("lamp", 0.021, 0.024, P(0.27, f + 0.017, 1.07 - i * 0.085), M[m], segs=12, rot=front), 1)); p.append(tag(cyl("ring", 0.029, 0.01, P(0.27, f + 0.017, 1.07 - i * 0.085), S, segs=12, rot=front), 2))
    for i in range(2): c = P(0.27, f + 0.017, 0.8 - i * 0.12); p.append(tag(cyl("knob", 0.03, 0.02, c, B, segs=12, rot=front), 1)); p.append(tag(box("grip", (0.012, 0.025, 0.05), (c[0], c[1] - 0.025, c[2] - 0.025), S), 2))
    c = P(-0.22, f + 0.017, 0.63); p.append(tag(box("plate", (0.11, 0.012, 0.11), (c[0], c[1], c[2] - 0.055), M["GhYellow"]), 1)); p.append(tag(cyl("stop", 0.036, 0.05, c, M["GhRed"], segs=14, rot=front, r_top=0.04), 1))
    # vent louvres low on the door, cable glands and conduits up the back to the tie
    for i in range(5): p.append(tag(box("louvre", (0.3, 0.02, 0.012), P(0.0, f + 0.02, 0.24 + i * 0.035), B), 2))
    for x in (-0.28, -0.16, 0.2): p.append(pipe([(x, -0.06, h + 0.02), (x, -0.06, 2.95)], 0.02 if x < 0 else 0.028, S, 8, 1)); p.append(tag(cyl("gland", 0.036, 0.05, P(x, -0.06, h + 0.02), B, segs=10), 2))
    p.append(bar((-0.36, -0.06, 2.0), (0.28, -0.06, 2.0), 0.03, 0.05, S, 2))
    return p


def water_unit(M):
    """Origin on the ground at the wall, tank at -Z, outlet at +Z end (x -0.45, z 1.6, h 0.1)."""
    S, K, B, C, U, R, H = M["GhSteel"], M["GhCabinet"], M["GhBlack"], M["GhConcrete"], M["GhTank"], M["GhRed"], M["GhWhite"]; p = []
    p.append(box("pad", (1.62, 4.05, 0.08), P(-0.8, -0.65, -0.03), C, bevel=0.015))
    # tank: roto-moulded, ribs, sloping shoulder, open neck with a hinged lid leaning on it
    tx, tz, r = -0.82, -1.86, 0.7; prof = [(0.02, 0.05), (r - 0.03, 0.05), (r, 0.09)]
    for i in range(6): y = 0.16 + i * 0.21; prof += [(r, y), (r + 0.022, y + 0.03), (r + 0.022, y + 0.08), (r, y + 0.11)]
    prof += [(r, 1.44), (r - 0.05, 1.52), (0.36, 1.66), (0.25, 1.68), (0.25, 1.78), (0.22, 1.78), (0.22, 1.6)]
    p.append(lathe("tank", prof, P(tx, tz, 0), U, segs=36, cap_top=False)); p.append(tag(lathe("rim", [(0.22, 1.77), (0.275, 1.77), (0.275, 1.8), (0.22, 1.8), (0.22, 1.77)], P(tx, tz, 0), B, segs=24, cap_top=False, cap_bottom=False), 1))
    p.append(tag(cyl("dark", 0.225, 0.01, P(tx, tz, 1.62), B, segs=20), 1))
    c = P(tx + 0.42, tz - 0.02, 1.73); p.append(tag(cyl("lid", 0.27, 0.035, c, U, segs=24, rot=(0, -0.95, 0)), 1))
    # inlet: up the wall, a valve, over the neck; the water falls the last hand's width in the open
    p.append(pipe([(-0.08, tz - 0.05, 0.3), (-0.08, tz - 0.05, 2.12), (-0.16, tz, 2.2), (tx + 0.08, tz, 2.2), (tx, tz, 2.13), (tx, tz, 1.98)], 0.03, S, 10)); p.append(tag(box("inlet valve", (0.09, 0.09, 0.1), P(-0.08, tz - 0.05, 1.2), B), 1)); p.append(tag(box("lever", (0.03, 0.17, 0.02), P(-0.13, tz + 0.02, 1.27), R), 1))
    for h in (0.5, 1.7): p.append(tag(box("clip", (0.1, 0.09, 0.03), P(-0.05, tz - 0.05, h), S), 2))
    # level tube fittings (glass and water come from the game)
    for h in (0.16, 1.5): p.append(tag(pipe([(tx - r + 0.02, tz, h), (tx - r - 0.075, tz, h)], 0.016, B, 8), 1))
    # tank outlet, stop valve, pump
    ax = -0.45; ph = 0.36; p.append(pipe([(ax - 0.1, tz + 0.62, 0.16), (ax, tz + 0.78, 0.2), (ax, -0.98, ph)], 0.04, B, 10)); p.append(tag(box("stop", (0.1, 0.12, 0.1), P(ax, -1.06, 0.31), B), 1)); p.append(tag(box("lever", (0.03, 0.16, 0.015), P(ax, -1.03, 0.4), R), 1))
    for s in (-1, 1): p.append(bar((ax + s * 0.15, -0.95, 0.1), (ax + s * 0.15, -0.12, 0.1), 0.05, 0.07, S))
    lay = (math.pi / 2, 0, 0); q = P(ax, -0.86, ph)
    p.append(cyl("volute", 0.135, 0.12, q, U, segs=22, rot=lay)); p.append(tag(cyl("flange", 0.15, 0.025, P(ax, -0.80, ph), S, segs=22, rot=lay), 1)); p.append(cyl("motor", 0.115, 0.4, P(ax, -0.76, ph), M["GhGreen"], segs=20, rot=(-math.pi / 2, 0, 0)))
    for i in range(7): p.append(tag(cyl("fin", 0.125, 0.012, P(ax, -0.70 + i * 0.045, ph), M["GhGreen"], segs=20, rot=(-math.pi / 2, 0, 0)), 2))
    p.append(tag(cyl("cowl", 0.122, 0.07, P(ax, -0.37, ph), B, segs=20, rot=(-math.pi / 2, 0, 0)), 1)); p.append(tag(box("terminal", (0.13, 0.15, 0.08), P(ax, -0.58, ph + 0.1), K, bevel=0.008), 1))
    for z in (-0.68, -0.44): p.append(tag(box("foot", (0.26, 0.05, 0.15), P(ax, z, 0.12), S), 1))
    # rising pipe over the motor to the filter
    fy = 0.62; p.append(pipe([(ax, -0.86, ph + 0.1), (ax, -0.86, fy + 0.14), (ax, -0.80, fy + 0.2), (ax, 0.0, fy + 0.2), (ax, 0.05, fy + 0.2)], 0.032, B, 10))
    p.append(tag(pipe([(-0.06, -0.55, fy + 0.2), (ax, -0.55, fy + 0.2)], 0.012, S, 6), 2))
    # twin disc filter on a frame: black bodies, red caps, gauge
    for z in (0.18, 0.46):
        c = P(ax, z, fy + 0.2); p.append(cyl("head", 0.075, 0.1, (c[0], c[1], c[2] - 0.05), B, segs=18)); p.append(cyl("body", 0.095, 0.36, (c[0], c[1], c[2] - 0.42), M["GhRed"], segs=20)); p.append(tag(cyl("band", 0.106, 0.03, (c[0], c[1], c[2] - 0.075), S, segs=20), 1)); p.append(tag(cyl("drain", 0.022, 0.06, (c[0], c[1], c[2] - 0.48), B, segs=8), 2))
    p.append(pipe([(ax, 0.05, fy + 0.2), (ax, 0.85, fy + 0.2)], 0.032, B, 10)); p.append(tag(cyl("stem", 0.012, 0.09, P(ax, 0.32, fy + 0.23), S, segs=8), 2)); g = P(ax - 0.02, 0.32, fy + 0.36)
    p.append(tag(cyl("gauge", 0.05, 0.03, g, S, segs=18, rot=(0, math.pi / 2, 0)), 1)); p.append(tag(cyl("dial", 0.043, 0.006, (g[0] + 0.03, g[1], g[2]), H, segs=18, rot=(0, math.pi / 2, 0)), 1))
    for z in (-0.02, 0.66): p.append(bar((-0.03, z, 0.05), (-0.03, z, 1.05), 0.04, 0.04, S)); p.append(tag(bar((-0.03, z, fy + 0.2), (ax, z, fy + 0.2), 0.03, 0.04, S), 1))
    # fertiliser drum with a screw cap, its thin hose sucked into the line at the venturi
    dz = 1.12; p.append(lathe("drum", [(0.02, 0.06), (0.2, 0.06), (0.21, 0.1), (0.21, 0.5), (0.17, 0.57), (0.08, 0.6), (0.08, 0.64)], P(-0.36, dz, 0), H, segs=24)); p.append(cyl("cap", 0.095, 0.05, P(-0.36, dz, 0.63), M["GhGreen"], segs=18)); p.append(tag(cyl("label", 0.2125, 0.2, P(-0.36, dz, 0.2), M["GhGreen"], segs=24), 1))
    p.append(tag(pipe([(-0.36, dz, 0.66), (-0.36, dz, 0.78), (-0.4, dz - 0.16, 0.86), (ax, 0.86, fy + 0.22)], 0.009, B, 6), 1)); p.append(tag(cyl("venturi", 0.05, 0.13, P(ax, 0.8, fy + 0.2), H, segs=14, rot=(-math.pi / 2, 0, 0)), 1))
    p.append(pipe([(ax, 0.85, fy + 0.2), (ax, 1.5, fy + 0.2), (ax, 1.6, fy + 0.1), (ax, 1.6, 0.1)], 0.032, B, 10)); p.append(tag(bar((-0.03, 1.55, 0.05), (-0.03, 1.55, 1.05), 0.04, 0.04, S), 1)); p.append(tag(bar((-0.03, 1.5, fy + 0.2), (ax, 1.5, fy + 0.2), 0.03, 0.04, S), 1))
    return p


def water_panel(M):
    """Wall box 0.62 x 0.5 m, front to +Z, origin at the middle of its back; four lamps under the screen (the game lights them)."""
    K, S, B = M["GhCabinet"], M["GhSteel"], M["GhBlack"]; w, h, d = 0.62, 0.5, 0.15; p = []
    p.append(box("body", (w, d, h), P(0, d / 2, -h / 2), K, bevel=0.014, seg=2)); p.append(tag(box("hood", (w + 0.04, d + 0.06, 0.02), P(0, d / 2 + 0.02, h / 2), K, bevel=0.006), 1)); p.append(tag(box("frame", (0.44, 0.02, 0.3), P(0, d + 0.005, -0.09), B, bevel=0.006), 1))
    a, b, y0, y1, zf = -0.2, 0.2, -0.07, 0.19, d + 0.0165; o = raw("screen", [P(b, zf, y0), P(a, zf, y0), P(a, zf, y1), P(b, zf, y1)], [(0, 1, 2, 3)], M["GhScreen"], smooth=False); uv = o.data.uv_layers.new(name="UVMap")
    for lp in o.data.loops:
        v = o.data.vertices[lp.vertex_index].co; uv.data[lp.index].uv = ((v.x + b) / (b - a), (v.z - y0) / (y1 - y0))
    p.append(o); front = (math.pi / 2, 0, 0)
    for i in range(4): p.append(tag(cyl("ring", 0.026, 0.012, P(-0.18 + i * 0.12, d + 0.001, -0.16), S, segs=14, rot=front), 1))
    p.append(tag(pipe([(0.2, 0.05, -h / 2), (0.2, 0.05, -0.95)], 0.016, S, 8), 1)); p.append(tag(pipe([(-0.2, 0.05, h / 2), (-0.2, 0.05, 1.3)], 0.016, S, 8), 1))
    return p


def bed_valve(M):
    """Riser with a ball valve at the head of a bed: foot on the ground, water in at the bottom, out at the back (+Z) at h 0.2."""
    B, S, U = M["GhBlack"], M["GhSteel"], M["GhTank"]; p = [pipe([(0, 0, -0.05), (0, 0, 0.74), (0, 0.04, 0.79), (0, 0.12, 0.79), (0, 0.16, 0.75), (0, 0.16, 0.2)], 0.022, B, 10)]
    p.append(cyl("ball", 0.045, 0.1, P(0, 0, 0.55), U, segs=16)); p += [tag(cyl("nut", 0.034, 0.03, P(0, 0, h), B, segs=8), 1) for h in (0.52, 0.65)]; p.append(tag(cyl("stem", 0.014, 0.06, P(0, -0.04, 0.6), S, segs=10, rot=(math.pi / 2, 0, 0)), 1))
    p.append(box("stake", (0.035, 0.035, 0.9), P(0, 0.08, -0.15), S)); p.append(tag(box("tie", (0.03, 0.1, 0.02), P(0, 0.05, 0.42), S), 2)); p.append(tag(cyl("collar", 0.05, 0.03, P(0, 0, 0.0), S, segs=12), 2))
    return p


def valve_handle(M):
    """Lever that turns about its own Z; along the pipe (up) = open."""
    R, S = M["GhRed"], M["GhSteel"]; return [box("lever", (0.034, 0.012, 0.17), P(0, 0.006, -0.02), R, bevel=0.004), tag(cyl("bolt", 0.014, 0.014, P(0, 0.0, 0), S, segs=8, rot=(math.pi / 2, 0, 0)), 1)]


def put(parts, name, use, place, views, lod_pct):
    for o in parts:
        if not o.data.uv_layers: o.data.uv_layers.new(name="UVMap")
        for l in o.data.uv_layers: l.name = "UVMap"
    clear = [o for o in parts if o.data.materials[0].name == "GhSheet"]      # own mesh: it casts no shadow (dark inside otherwise)
    ob = join([o for o in parts if o not in clear], name + "_LOD0"); apply(ob); ob.data.name = ob.name
    objs = [ob, lod_detail(ob, name + "_LOD1", 2), lod_detail(ob, name + "_LOD2", 1)]
    if clear:
        g = join(clear, name + "Sheet_LOD0"); apply(g); g.data.name = g.name; objs += [g, dup(g, name + "Sheet_LOD1"), dup(g, name + "Sheet_LOD2")]
    export_fbx(objs, os.path.join(DIR, name + ".fbx"))
    fbx_meta(os.path.join(DIR, name + ".fbx"), {s.material.name: GUIDS[s.material.name] for o in objs for s in o.material_slots}, lod_pct=lod_pct)
    show = [o for o in objs if o.name.endswith("_LOD0")]; lo, hi = size_of(show); dm = hi - lo; tl = [sum(tris(o) for o in objs if o.name.endswith("_LOD%d" % i)) for i in range(3)]
    shots = render_views(show, os.path.join(SHEETS, name), views); sh = sheet(shots, os.path.join(SHEETS, name + ".jpg"), cols=2, label="%s %.2f x %.2f x %.2f m, tris %s" % (name, dm.x, dm.y, dm.z, tl))
    register("%s/%s" % (GROUP, name), path="%s/%s/%s" % (RES, GROUP, name), size=[round(v, 2) for v in dm], tris=tl, tex=512, use=use, place=place, kb=os.path.getsize(os.path.join(DIR, name + ".fbx")) // 1024, sheet=os.path.relpath(sh, ROOT))
    print("DONE", name, tl, [round(v, 2) for v in lo], [round(v, 2) for v in hi],  [o.name for o in objs]); return ob


def inside(ob, path, cam_at, look, lens=22):
    """Eye-level picture inside the house (check only)."""
    sc = bpy.context.scene
    for o in sc.objects: o.hide_render = not o.name.endswith('_LOD0')
    gm, nt, q = _nodes_("__g2"); q.inputs['Base Color'].default_value = (0.35, 0.25, 0.16, 1); g = box("__g2", (300, 300, 0.1), (0, 0, -0.1), gm)
    sl = bpy.data.lights.new("s", 'SUN'); sl.energy = 3; so = bpy.data.objects.new("s", sl); sc.collection.objects.link(so); so.rotation_euler = (0.7, 0.2, 0.6)
    cd = bpy.data.cameras.new("c"); cd.lens = lens; c = bpy.data.objects.new("c", cd); sc.collection.objects.link(c); sc.camera = c; c.location = P(*cam_at); c.rotation_euler = (Vector(P(*look)) - c.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = 960, 540; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.filepath = path; bpy.ops.render.render(write_still=True)
    for o in (g, so, c): bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    reset(); M = materials(); peek = os.environ.get("MZ_PEEK")
    g = put(greenhouse(M), "Greenhouse", "Arched polycarbonate greenhouse, flat shared materials; open doorway at both ends", "The farm's two greenhouses (GreenhouseHouse)", ((40, 14, 0.8), (0, 6, 0.9)), (0.12, 0.05, 0.004))
    if peek: inside(g, os.path.join(peek, "in1.jpg"), (-0.1, -8.2, 1.65), (0, 6, 1.5)); inside(g, os.path.join(peek, "in2.jpg"), (0, 1, 1.65), (3.5, 5, 1.4))
    for o in [o for o in bpy.data.objects if "_LOD" in o.name]: bpy.data.objects.remove(o, do_unlink=True)
    put(cabinet(M), "ControlCabinet", "Climate computer: screen, lamps, switches, conduits to the roof tie. Front +Z", "Control station of each greenhouse (GreenhouseHouse)", ((-25, 12, 0.8), (0, 5, 0.8)), (0.2, 0.06, 0.006))
    near = (0.12, 0.04, 0.006)
    for make, name, use, views in ((water_unit, "WaterUnit", "Water of the house: tank, pump, filter, fertiliser drum. Wall at x 0, outlet at x -0.45 z 1.6 h 0.1", ((-60, 16, 0.8), (-120, 12, 0.8))), (water_panel, "WaterPanel", "Wall panel of the water, front +Z", ((-25, 10, 0.8), (30, 5, 0.8))),
                                   (bed_valve, "BedValve", "Riser and ball valve at the head of a bed", ((-35, 10, 0.8), (40, 10, 0.8))), (valve_handle, "ValveHandle", "Lever of the bed valve, turns about Z", ((-35, 10, 0.8), (40, 10, 0.8)))):
        for o in [o for o in bpy.data.objects if "_LOD" in o.name]: bpy.data.objects.remove(o, do_unlink=True)
        put(make(M), name, use, "Both greenhouses (GreenhouseWaterView)", views, near)
