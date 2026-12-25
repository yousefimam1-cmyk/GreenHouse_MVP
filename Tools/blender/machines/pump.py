"""Irrigation pump set: single-cylinder diesel, open flywheels, flat belt, centrifugal pump, on a two-wheel hand cart."""
from mkit import *
import mfin
def build():
    kit = Kit('PumpSet'); kit.meta.update(maker_en='Barseem', maker_ar='برسيم', model_en='Canal 6', model_ar='ترعة ٦', cls='diesel irrigation pump set', flow_m3h=90); B = kit.part('Body')
    for s in (1, -1): box(B, (s * .27, 0, .40), (.07, 1.70, .09), 'frame', .01); sweep(B, [(s * .27, .85, .40), (s * .24, 1.30, .58), (s * .24, 1.52, .62)], .035, .035, 'frame', .006); cyl(B, (s * .24, 1.42, .60), (s * .24, 1.56, .625), .024, 'plastic', 10)
    for f in (-.80, -.35, .15, .62): box(B, (0, f, .40), (.50, .07, .07), 'frame', .008)
    for s in (1, -1): cyl(B, (s * .27, .70, .38), (s * .27, .70, .02), .022, 'frame', 8); box(B, (s * .27, .70, .012), (.12, .12, .02), 'frame', .004)
    cyl(B, (-.44, -.42, .28), (.44, -.42, .28), .022, 'steel', 8)
    for s, sd in ((1, 'L'), (-1, 'R')):
        wheel(kit, 'Wheel_' + sd, s * .47, -.42, .28, .11, s, .17, 'steel', lugs=14, nuts=4, tread='road', rimk='cream'); kit.moves['Wheel_' + sd] = 'spin X'; box(B, (s * .27, -.42, .33), (.06, .10, .10), 'frame', .008)
    # engine: crankcase, lying cylinder, water hopper, fuel tank, exhaust
    box(B, (0, .30, .66), (.30, .42, .40), 'teal', .045, seg=2); box(B, (0, .02, .66), (.24, .22, .26), 'teal', .03, seg=2); box(B, (0, -.11, .66), (.26, .07, .28), 'teal', .02); [cyl(B, (x, -.145, z), (x, -.165, z), .014, 'steel', 6) for x in (-.09, .09) for z in (.57, .75)]
    box(B, (0, .08, .95), (.30, .34, .22), 'teal', .03, seg=2, taper=(1.08, 1.06)); cyl(B, (0, .05, 1.06), (0, .05, 1.09), .06, 'steel', 16); box(B, (0, .42, .99), (.28, .30, .24), 'clay', .05, seg=2); cyl(B, (0, .46, 1.10), (0, .46, 1.145), .035, 'plastic', 12); tube(B, [(.10, .40, .88), (.17, .30, .80), (.15, .0, .74)], .008, 'hose', 5); [sweep(B, [(s * .1, .42, .84), (s * .1, .42, .88)], .04, .05, 'frame') for s in (1, -1)]
    tube(B, [(-.10, -.10, .78), (-.10, -.24, .82), (-.10, -.27, 1.00)], .024, 'steel', 10); cyl(B, (-.10, -.27, 1.00), (-.10, -.27, 1.30), .055, 'steel', 14); tube(B, [(-.10, -.27, 1.30), (-.10, -.27, 1.44), (-.10, -.34, 1.50)], .020, 'steel', 8); kit.anchor('Anchor_Exhaust', (-.10, -.35, 1.51)); cyl(B, (.17, -.02, .74), (.30, -.02, .74), .06, 'plastic', 14); cyl(B, (.145, .30, .56), (.165, .30, .56), .05, 'steel', 12); box(B, (.153, .30, .74), (.006, .13, .13), 'badge')
    # flywheels
    fw = kit.part('Flywheel', (0, .30, .66), 'Body', 'spin X (running)'); cyl(fw, (-.27, .30, .66), (.36, .30, .66), .028, 'steel', 12)
    for x in (.23, -.23):
        revolve(fw, [(.215, x - .032), (.26, x - .032), (.26, x + .032), (.215, x + .032), (.215, x - .032)], 32, (0, .30, .66), 'clay', 'x', flip=True); cyl(fw, (x - .03, .30, .66), (x + .03, .30, .66), .055, 'clay', 14)
        for i in range(5): a = i * 2 * math.pi / 5; sweep(fw, [(x, .30 + math.cos(a) * .05, .66 + math.sin(a) * .05), (x, .30 + math.cos(a) * .22, .66 + math.sin(a) * .22)], .026, .045, 'clay', .006)
    cyl(fw, (.265, .30, .66), (.345, .30, .66), .10, 'steel', 20)
    # pump: volute, suction and delivery
    pf, pz = -.60, .66; box(B, (-.02, pf, .47), (.30, .22, .08), 'frame', .01); cyl(B, (-.02, pf, pz), (.20, pf, pz), .065, 'clay', 14); vol = [(math.cos(a) * (.155 + .055 * a / (2 * math.pi)), math.sin(a) * (.155 + .055 * a / (2 * math.pi))) for a in frange(0, 2 * math.pi, 26)][:-1]; prism(B, [(pf + f, pz + z) for f, z in vol], -.16, -.04, 'clay', .018); cyl(B, (-.16, pf, pz), (-.20, pf, pz), .10, 'clay', 18); cyl(B, (-.20, pf, pz), (-.23, pf, pz), .115, 'steel', 18)
    bolts(B, [(-.23, pf + math.cos(a) * .092, pz + math.sin(a) * .092) for a in frange(0, 2 * math.pi, 6)[:-1]], '-x', .012, .014)
    pp = kit.part('PumpPulley', (.305, pf, pz), 'Body', 'spin X (running, 1.25 x flywheel)'); cyl(pp, (.20, pf, pz), (.35, pf, pz), .020, 'steel', 10); cyl(pp, (.265, pf, pz), (.345, pf, pz), .08, 'steel', 18)
    bl = kit.part('Belt', (.305, -.15, .66), 'Body', 'scroll the texture (running)'); L_ = [(.30 + math.cos(a) * .104, .66 + math.sin(a) * .104) for a in frange(-math.pi / 2, math.pi / 2, 9)] + [(pf + math.cos(a) * .084, pz + math.sin(a) * .084) for a in frange(math.pi / 2, 3 * math.pi / 2, 9)]; L_.append(L_[0])
    for r_, fl in ((1, False),): sweep(bl, [(.305, f, z) for f, z in L_], .06, .006, 'belt')
    # suction hose to the canal, strainer; delivery pipe with a swan neck
    S = kit.part('SuctionHose', (-.23, pf, pz), 'Body', 'fixed; hide when the set is moved'); pts = [(-.23, pf, pz), (-.42, pf, pz + .01), (-.75, pf, pz - .10), (-1.05, pf - .05, pz - .42), (-1.30, pf - .12, pz - .72), (-1.62, pf - .20, pz - .98)]
    sm = []; 
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = (pts[max(0, min(len(pts) - 1, i + d))] for d in (-1, 0, 1, 2))
        for j in range(6): t = j / 6; sm.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(p0, p1, p2, p3)))
    sm.append(pts[-1]); tube(S, sm, .070, 'hose', 14); [cyl(S, a, tuple(u + (v - u) * .35 for u, v in zip(a, b)), .079, 'hose', 14) for a, b in zip(sm[1:-1], sm[2:])]; e, d = sm[-1], [v - u for u, v in zip(sm[-2], sm[-1])]; m = math.sqrt(sum(q * q for q in d)); cyl(S, e, tuple(u + v / m * .24 for u, v in zip(e, d)), .095, 'galv', 16)
    tube(B, [(-.10, pf - .16, pz + .02), (-.10, pf - .17, 1.02), (-.10, pf - .24, 1.13), (-.10, pf - .36, 1.17), (-.10, pf - 1.10, 1.15), (-.10, pf - 1.24, 1.10), (-.10, pf - 1.30, .98)], .062, 'galv', 16); [cyl(B, (-.10, f, z), (-.10, f - .03, z), .088, 'clay', 16) for f, z in ((pf - .44, 1.17),)]; cyl(B, (-.10, pf - .165, .86), (-.10, pf - .165, .89), .088, 'clay', 16); sweep(B, [(-.10, pf - .95, 1.10), (.12, pf - 1.0, .02)], .03, .03, 'frame', .004); sweep(B, [(-.10, pf - .95, 1.10), (-.32, pf - 1.0, .02)], .03, .03, 'frame', .004)
    kit.anchor('Anchor_Outlet', (-.10, pf - 1.30, .97)); kit.anchor('Anchor_Intake', tuple(e)); kit.anchor('Anchor_Crank', (.36, .30, .66)); kit.anchor('Anchor_Fill', (0, .46, 1.15)); kit.col('Col_Body', (0, 0, .65), (.75, 1.7, 1.0)); kit.poses = {}
    def sc():
        o = bpy.data.objects['Ground']; w = bpy.data.materials.new('Water'); w.use_nodes = True; b = w.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value = (.05, .07, .045, 1); b.inputs['Roughness'].default_value = .06; bpy.data.objects.remove(o); m = bpy.data.materials['G']; bm = bmesh.new()
        for q in ([(80, 0), (-.85, 0), (-1.75, -.75), (-3.8, -.75), (-4.7, 0), (-80, 0)],): R_ = [[bm.verts.new(V(x, f, z)) for f in (60, -60)] for x, z in q]; [bm.faces.new((a[0], a[1], b_[1], b_[0])) for a, b_ in zip(R_, R_[1:])]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new('Bank'); bm.to_mesh(me); bm.free(); me.materials.append(m); bpy.context.scene.collection.objects.link(bpy.data.objects.new('Bank', me)); me = bpy.data.meshes.new('W'); me.from_pydata([V(-1.2, 60, -.28), V(-4.4, 60, -.28), V(-4.4, -60, -.28), V(-1.2, -60, -.28)], [], [(0, 1, 2, 3)]); me.materials.append(w); bpy.context.scene.collection.objects.link(bpy.data.objects.new('W', me))
    kit.scene = sc; return kit
VIEWS = {'front': (None, (3.0, 2.9, 1.7), (0, -.25, .65), 42, (-.65, 1.0, 0)), 'rear': (None, (3.0, -3.7, 1.8), (0, -.5, .65), 42, (.9, 1.0, 0)), 'work': (None, (-3.6, 2.9, 1.5), (-.35, -.6, .42), 40, (.9, -.7, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (1, 0, 0), 5000, 1200)
