"""Madarik Cars D-Tank: two-axle water tanker (about 10 000 litres). Original design."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
import numpy as np
from vkit import *
import vfin
from truck import CabOver
import halfton

def face(pk):
    p = pk.p; kit = pk.kit; B = pk.B; fn = pk.fn; z0, z1 = p['lamp_z0'], p['lamp_z1']; zc = (z0 + z1) / 2; H = z1 - z0
    ff = fn + p['bow']
    ring_rr(B, (0, ff - 0.004, zc), p['lamp_x1'] + 0.04, H / 2 + 0.04, 0.08, 0.04, 0.03, 'chrome', 1, 5, 0.014)
    for i in range(4): box(B, (0, ff + 0.004, z0 + H * (i + 0.5) / 4), (2 * p['lamp_x0'] - 0.08, 0.02, 0.03), 'galv', 0.006)
    revolve(B, [(0.050, ff + 0.014), (0.050, ff + 0.028), (0.038, ff + 0.028), (0.038, ff + 0.014)], 14, (0, 0, zc), 'chrome', 'f')
    box(B, (0, ff + 0.022, zc), (0.014, 0.01, 0.088), 'chrome', rot=(0, 40, 0))
    # air intake slots under the screen
    zs = p['crease'] + 0.10
    for i in range(3): box(B, (0, ff - 0.012, zs + i * 0.045), (0.9, 0.02, 0.022), 'under', 0.004)
    for sx, sd in ((1, 'L'), (-1, 'R')):
        xm = sx * (p['lamp_x0'] + p['lamp_x1']) / 2
        box(B, (xm, fn - 0.05, zc), (p['lamp_x1'] - p['lamp_x0'], 0.03, H), 'galv', 0.006)
        round_lamp(kit, 'Lamp_Head_' + sd, (sx * (p['lamp_x0'] + 0.12), fn + 0.0, zc), 0.085, 'lamp_head', 0.05)
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (sx * (p['lamp_x1'] - 0.08), fn + 0.0, zc), 0.10, H - 0.05, 'lamp_amber', 1, 0.03, 'chrome', 0.012)
        box(B, (sx * 0.40, p['nose'] - 0.12, 0.64), (0.06, 0.18, 0.12), 'chassis')
        # steps to the cab
        for k in range(2): box(B, (sx * (p['hw'] - 0.10), p['door_f0'] - 0.20, p['sill'] - 0.16 - 0.22 * k), (0.20, 0.30, 0.03), 'galv', 0.006)
        box(B, (sx * (p['hw'] - 0.19), p['door_f0'] - 0.20, p['sill'] - 0.22), (0.02, 0.26, 0.40), 'chassis')
    wn = pk.w(fn); z = 0.72
    sweep(B, [(-(wn + 0.02), p['nose'] - 0.20, z), (-(wn - 0.06), p['nose'] - 0.05, z), (wn - 0.06, p['nose'] - 0.05, z), (wn + 0.02, p['nose'] - 0.20, z)], 0.08, 0.20, 'paint2', 0.02)
    plate(kit, 'Plate_Front', (0, p['nose'] - 0.004, z), 1)
    cyl(B, (0.36, p['nose'] - 0.02, z - 0.15), (0.36, p['nose'] + 0.04, z - 0.15), 0.025, 'chassis', 8)
    zt = p['zr'] + 0.012; fv = p['ws_top_f']
    pts = [[V(x, fv + 0.02 + d * (1 - 0.25 * (x / 1.0) ** 2), zt - d * 0.25) for d in (0.0, 0.10, 0.20)] for x in (-1.02, -0.6, 0, 0.6, 1.02)]
    panel(B, pts, 'paint', c=(0, 2.4, 1.5), t=0.012); grid(B, pts, 'paint', c=(0, 2.4, 1.5), inside=True)
    for x in (-0.5, 0, 0.5): box(B, (x, fv - 0.10, pk.roof_z + 0.0), (0.09, 0.05, 0.04), 'lamp_amber', 0.01)
    # beacon
    bp = kit.part('Lamp_Beacon', (0.0, fv - 0.55, pk.roof_z - 0.01))
    cyl(B, (0.0, fv - 0.55, pk.roof_z - 0.02), (0.0, fv - 0.55, pk.roof_z + 0.02), 0.07, 'plastic', 12)
    revolve(bp, [(0.055, pk.roof_z + 0.02), (0.055, pk.roof_z + 0.09), (0.035, pk.roof_z + 0.12), (0.0, pk.roof_z + 0.125)], 12, (0.0, fv - 0.55, 0), 'lamp_amber', 'z')

def tank(pk):
    p = pk.p; kit = pk.kit; B = pk.B
    a, b = p['tank_a'], p['tank_b']; f0, f1 = p['tank_f0'], p['tank_f1']; zc = p['tank_z']; L = f0 - f1
    ell = lambda th: a * b / math.hypot(b * math.cos(th), a * math.sin(th)) / a
    segs = 24
    prof = [(0.0, f0 + 0.16), (a * 0.45, f0 + 0.14), (a * 0.82, f0 + 0.08), (a * 0.97, f0 + 0.02), (a, f0 - 0.04)]
    n = 6
    for i in range(1, n): prof.append((a, lerp(f0 - 0.04, f1 + 0.04, i / n)))
    prof += [(a, f1 + 0.04), (a * 0.97, f1 - 0.02), (a * 0.82, f1 - 0.08), (a * 0.45, f1 - 0.14), (0.0, f1 - 0.16)]
    revolve(B, prof, segs, (0, 0, zc), 'tank', 'f', rmod=lambda i, j: ell(2 * math.pi * i / segs), flip=True)
    # weld bands
    for f in (f0 - 0.06, lerp(f0, f1, 0.33), lerp(f0, f1, 0.67), f1 + 0.06):
        revolve(B, [(a + 0.004, f + 0.03), (a + 0.012, f + 0.02), (a + 0.012, f - 0.02), (a + 0.004, f - 0.03)], segs, (0, 0, zc), 'tank', 'f', rmod=lambda i, j: ell(2 * math.pi * i / segs), flip=True)
    # cradles on the frame, long bearers
    fz = p['frame_z'] + 0.08
    for f in (f0 - 0.45, lerp(f0, f1, 0.5), f1 + 0.45):
        pts2 = [(0.80, fz)] + [(a * 1.005 * math.cos(math.radians(-40 - 100 * i / 8)), zc + b * 1.005 * math.sin(math.radians(-40 - 100 * i / 8))) for i in range(9)] + [(-0.80, fz)]
        bmk = tmp(); A_ = [bmk.verts.new(V(x, f + 0.05, z)) for x, z in pts2]; B_ = [bmk.verts.new(V(x, f - 0.05, z)) for x, z in pts2]; nn = len(A_)
        bmk.faces.new(A_); bmk.faces.new(B_[::-1])
        for i in range(nn): bmk.faces.new([A_[i], B_[i], B_[(i + 1) % nn], A_[(i + 1) % nn]])
        bmesh.ops.recalc_face_normals(bmk, faces=bmk.faces); B.merge(bmk, 'chassis')
    for sx in (1, -1): box(B, (sx * 0.42, (f0 + f1) / 2, fz - 0.03), (0.10, L - 0.2, 0.08), 'chassis')
    # top: walkway, manhole with lid, hand rail
    zt = zc + b
    box(B, (0, lerp(f0, f1, 0.5), zt + 0.02), (0.55, L - 0.7, 0.03), 'galv', 0.006)
    mf = lerp(f0, f1, 0.30)
    cyl(B, (0, mf, zt - 0.02), (0, mf, zt + 0.12), 0.27, 'tank', 18)
    revolve(B, [(0.0, zt + 0.19), (0.16, zt + 0.18), (0.27, zt + 0.15), (0.29, zt + 0.12), (0.29, zt + 0.10)], 18, (0, mf, 0), 'galv', 'z')
    box(B, (0.0, mf, zt + 0.21), (0.05, 0.36, 0.03), 'chassis', 0.008)
    kit.anchor('Anchor_Fill', (0, mf, zt + 0.20))
    for sx in (1, -1):
        hx = sx * 0.33
        cyl(B, (hx, f0 - 0.5, zt + 0.30), (hx, f1 + 0.5, zt + 0.30), 0.014, 'galv', 6)
        for f in (f0 - 0.5, lerp(f0, f1, 0.5), f1 + 0.5): cyl(B, (hx, f, zt - 0.02), (hx, f, zt + 0.30), 0.012, 'galv', 6)
    # ladder at the rear left
    lx = 0.42; lf = f1 - 0.20
    for dx in (-0.17, 0.17): cyl(B, (lx + dx, lf, fz + 0.05), (lx + dx, lf + 0.05, zt + 0.32), 0.014, 'galv', 6)
    for i in range(7): cyl(B, (lx - 0.17, lf + 0.006 * i, fz + 0.25 + i * 0.26), (lx + 0.17, lf + 0.006 * i, fz + 0.25 + i * 0.26), 0.011, 'galv', 6)
    # rear valve box, outlet with a hand wheel, spray bar, hose in the side tray
    vz = fz + 0.16; vf = f1 - 0.24
    cyl(B, (0, f1 - 0.10, zc - b * 0.86), (0, vf, vz + 0.02), 0.055, 'galv', 10)
    cyl(B, (-0.35, vf, vz), (0.10, vf, vz), 0.05, 'galv', 10)
    cyl(B, (-0.35, vf, vz), (-0.35, vf - 0.16, vz - 0.02), 0.05, 'galv', 10); cyl(B, (-0.35, vf - 0.16, vz - 0.02), (-0.35, vf - 0.20, vz - 0.02), 0.065, 'steel', 10)
    kit.anchor('Anchor_Outlet', (-0.35, vf - 0.20, vz - 0.02))
    revolve(B, [(0.085, vz + 0.17), (0.085, vz + 0.19), (0.07, vz + 0.19), (0.07, vz + 0.17)], 12, (0.0, vf, 0), 'red', 'z'); cyl(B, (0, vf, vz + 0.04), (0, vf, vz + 0.18), 0.012, 'steel', 6)
    for k in range(2): box(B, (0, vf, vz + 0.18), (0.16, 0.014, 0.012), 'red', rot=(0, 0, 90 * k))
    cyl(B, (-0.95, f1 - 0.33, 0.62), (0.95, f1 - 0.33, 0.62), 0.028, 'galv', 8)
    for i in range(7): cyl(B, (-0.9 + 0.3 * i, f1 - 0.33, 0.62), (-0.9 + 0.3 * i, f1 - 0.35, 0.58), 0.012, 'steel', 5)
    cyl(B, (0.10, vf, vz), (0.10, f1 - 0.33, 0.62), 0.03, 'galv', 8)
    for sx in (1, -1):
        ty = fz + 0.02
        box(B, (sx * 0.98, lerp(f0, f1, 0.5), ty), (0.20, L - 1.2, 0.02), 'chassis'); box(B, (sx * 1.07, lerp(f0, f1, 0.5), ty + 0.05), (0.015, L - 1.2, 0.10), 'chassis')
        for f in (f0 - 0.9, lerp(f0, f1, 0.5), f1 + 0.9): box(B, (sx * 0.70, f, ty - 0.02), (0.60, 0.05, 0.04), 'chassis')
    cyl(B, (0.98, f0 - 0.8, fz + 0.09), (0.98, f1 + 0.8, fz + 0.09), 0.05, 'hose', 8)
    cyl(B, (-0.98, f0 - 0.8, fz + 0.09), (-0.98, f1 + 1.4, fz + 0.09), 0.05, 'hose', 8)
    # rear: mudguards, lamps, bumper bar, plate
    Rr = p['R']; trr = p['track_rear']; wv = p['tw'] * 1.25
    for sx, sd in ((1, 'L'), (-1, 'R')):
        for fl_ in (True, False):
            revolve(B, [(Rr + 0.10, sx * (trr - wv)), (Rr + 0.10, sx * (trr + wv)), (Rr + 0.07, sx * (trr + wv + 0.005))], 10, (0, pk.fR, Rr), 'chassis', 'x', a0=math.radians(5), a1=math.radians(175), flip=fl_)
        x = sx * 0.92; f = f1 - 0.42; zl = 0.98
        box(B, (x, f + 0.02, zl - 0.10), (0.13, 0.03, 0.42), 'chassis', 0.004)
        rect_lamp(kit, 'Lamp_Tail_' + sd, (x, f, zl + 0.02), 0.095, 0.10, 'lamp_tail', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (x, f, zl - 0.10), 0.095, 0.10, 'lamp_amber', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Reverse_' + sd, (x, f, zl - 0.22), 0.095, 0.10, 'lamp_white', -1, 0.02, 'chrome', 0.008)
        box(B, (sx * 0.42, f1 - 0.2, fz - 0.14), (0.08, 0.5, 0.10), 'chassis')
    box(B, (0, f1 - 0.44, 0.66), (2.1, 0.08, 0.12), 'paint2', 0.014)
    plate(kit, 'Plate_Rear', (0.55, f1 - 0.482, 0.66), -1)
    cyl(B, (0, f1 - 0.40, 0.56), (0, f1 - 0.50, 0.56), 0.028, 'chassis', 8); kit.anchor('Anchor_Hitch', (0, f1 - 0.50, 0.56))
    p['_tank'] = dict(a=a, b=b, zc=zc, f0=f0, f1=f1)

TK = {}
def decor(d, base, sm, metal):
    """blue water band along the tank with a wave edge and one big drop mark on each side (no text)"""
    m = d['k'] == KINDS['tank']['id']
    if not m.any(): return base, sm, metal
    x, f, z = d['x'][m], d['f'][m], d['z'][m]; t = TK
    blue = np.array([0.08, 0.30, 0.52], np.float32); col = base[m].copy()
    side = np.abs(x) > t['a'] * 0.55
    wave = t['zc'] - 0.12 + 0.05 * np.sin(f * 7.0)
    band = side & (z < wave) & (z > t['zc'] - t['b'] * 0.80)
    col[band] = blue
    col[side & (np.abs(z - (wave + 0.05)) < 0.012)] = blue
    fm = lerp(t['f0'], t['f1'], 0.62); dz = z - (t['zc'] + 0.20); df = f - fm
    drop = (np.hypot(df, dz + 0.04) < 0.15) | ((dz > 0) & (dz < 0.30) & (np.abs(df) < 0.135 * (1 - dz / 0.30) ** 0.8))
    col[side & drop] = blue
    base[m] = col
    return base, sm, metal

P = dict(wb=3.90, R=0.47, Ra=0.56, tw=0.24, track=0.93, track_rear=0.84, hw=1.10, nose=3.20, tail=-3.35, bumper_out=0.07, rc=0.13, taper_f=2.6, taper=0.03,
         sill=0.74, belt=1.52, crease=1.30, step=0.014, zmid=1.10, gap=0.009, door_f0=2.93, door_f0s=[2.93], door_f1=[1.80], cab_back=1.50,
         bed_f0=1.4, cowl_f=3.10, ws_top_f=2.84, a_slant=0.22, zr=2.33, tumble=0.08, ring_rf=0.12, ring_rr=0.07, ws_bow=0.04, ws_frame=0.04,
         rear_glass_hw=0.55, rear_glass_z0=0.16, roof_crown=0.035, flare=0.015, flare_w=0.05, bow=0.025, nose_z0=0.84, lamp_z0=1.00, lamp_z1=1.20,
         lamp_x0=0.50, lamp_x1=0.92, frame_z=0.86, frame_x=0.42, driver_x=0.52, seats=[(2.02, False, 'front')], seat_h=0.40, sw_tilt=52, sw_df=0.42, sw_dz=0.30, sw_r=0.23,
         mirror=halfton.mirror, lugs=20, nuts=8, rim_r=0.29, back_lean=0.0, tank_a=1.02, tank_b=0.72, tank_f0=1.32, tank_f1=-3.10, tank_z=1.78)

def build():
    kit = Kit('TruckTanker'); pk = CabOver(kit, P)
    pk.lower(); pk.cab(); pk.interior(); pk.frame(P['tail'] + 0.35, twin=True); pk.truck_wheels(True); face(pk); tank(pk)
    TK.update(P['_tank'])
    box(pk.B, (0, 2.05, P['sill'] + 0.22), (0.46, 0.9, 0.34), 'dash', 0.05)
    L = P['nose'] - P['tail']; t = P['_tank']
    kit.col('Col_Body', (0, (P['nose'] + P['tail']) / 2, 0.95), (2 * P['hw'], L, 0.5)); kit.col('Col_Cab', (0, (P['nose'] + P['cab_back']) / 2, 1.8), (2 * P['hw'], P['nose'] - P['cab_back'], 1.2))
    kit.col('Col_Tank', (0, (t['f0'] + t['f1']) / 2, t['zc']), (2 * t['a'], t['f0'] - t['f1'] + 0.3, 2 * t['b']))
    litres = int(math.pi * t['a'] * t['b'] * (t['f0'] - t['f1']) * 1000 / 500) * 500
    kit.meta.update(maker_en='Madarik Cars', maker_ar='مدارك للسيارات', model_en='D-Tank', model_ar='د-وايت', cls='two-axle water tanker', seats=2, mass_empty=6200, mass_full=6200 + litres, tank_litres=litres,
                    length=round(L, 3), width=2.2, height=round(t['zc'] + t['b'] + 0.22, 3), wheelbase=P['wb'], track=2 * P['track'], wheel_radius=P['R'], wheel_width=P['tw'], rear_twin=True,
                    ride_height=P['sill'], paint_default=[0.80, 0.62, 0.20])
    return kit

if __name__ == '__main__':
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    style = dict(dust=0.55, rust=0.4, bleach=0.5, dust_rgb=(0.69, 0.60, 0.46), rgb={'paint': (0.80, 0.62, 0.20), 'paint2': (0.80, 0.78, 0.72)})
    vfin.finish(kit, repo, style, decor, 6.6, 2.7, tag=sys.argv[2] if len(sys.argv) > 2 else 'final')
