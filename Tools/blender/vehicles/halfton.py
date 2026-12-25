"""Madarik Cars D-Half: half-ton cab-over light cargo truck. Two bed styles in one file: Bed_Delta (tall hand-painted
wooden boards, original folk patterns) and Bed_Najd (plain low steel drop sides). Original design."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
import numpy as np
from vkit import *
import vfin
from truck import CabOver

def mirror(pk, D, sx, fa, belt):
    w = pk.w(fa); z0 = belt + 0.05
    for dz in (0.0, 0.42): cyl(D, (sx * (w - 0.02), fa - 0.04, z0 + dz), (sx * (w + 0.20), fa + 0.02, z0 + 0.10 + dz * 0.5), 0.009, 'chassis', 6)
    box(D, (sx * (w + 0.21), fa + 0.02, z0 + 0.21), (0.03, 0.15, 0.30), 'plastic', 0.012)
    box(D, (sx * (w + 0.21), fa - 0.058, z0 + 0.21), (0.022, 0.004, 0.27), 'chrome')

def face(pk):
    p = pk.p; kit = pk.kit; B = pk.B; fn = pk.fn; z0, z1 = p['lamp_z0'], p['lamp_z1']; zc = (z0 + z1) / 2; H = z1 - z0
    ff = fn + p['bow']
    ring_rr(B, (0, ff - 0.004, zc), p['lamp_x1'] + 0.035, H / 2 + 0.035, 0.07, 0.035, 0.03, 'chrome', 1, 5, 0.012)
    for i in range(3): box(B, (0, ff + 0.004, z0 + H * (i + 0.5) / 3), (2 * p['lamp_x0'] - 0.06, 0.02, 0.032), 'galv', 0.006)
    revolve(B, [(0.040, ff + 0.014), (0.040, ff + 0.026), (0.030, ff + 0.026), (0.030, ff + 0.014)], 14, (0, 0, zc), 'chrome', 'f')
    box(B, (0, ff + 0.02, zc), (0.012, 0.01, 0.07), 'chrome', rot=(0, 40, 0))
    for sx, sd in ((1, 'L'), (-1, 'R')):
        xm = sx * (p['lamp_x0'] + p['lamp_x1']) / 2
        box(B, (xm, fn - 0.05, zc), (p['lamp_x1'] - p['lamp_x0'], 0.03, H), 'galv', 0.006)
        round_lamp(kit, 'Lamp_Head_' + sd, (sx * (p['lamp_x0'] + 0.10), fn + 0.0, zc), 0.07, 'lamp_head', 0.05)
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (sx * (p['lamp_x1'] - 0.07), fn + 0.0, zc), 0.085, H - 0.05, 'lamp_amber', 1, 0.03, 'chrome', 0.012)
        box(B, (sx * 0.36, p['nose'] - 0.10, 0.50), (0.05, 0.14, 0.09), 'chassis')
    wn = pk.w(fn); z = 0.57
    sweep(B, [(-(wn + 0.02), p['nose'] - 0.16, z), (-(wn - 0.05), p['nose'] - 0.04, z), (wn - 0.05, p['nose'] - 0.04, z), (wn + 0.02, p['nose'] - 0.16, z)], 0.06, 0.14, 'paint2', 0.015)
    plate(kit, 'Plate_Front', (0, p['nose'] - 0.006, z), 1)
    cyl(B, (0.30, p['nose'] - 0.02, z - 0.11), (0.30, p['nose'] + 0.03, z - 0.11), 0.02, 'chassis', 8)
    # sun visor over the screen, roof marker lamps
    zt = p['zr'] + 0.01; fv = p['ws_top_f']
    pts = [[V(x, fv + 0.02 + d * (1 - 0.25 * (x / 0.8) ** 2), zt - d * 0.25) for d in (0.0, 0.09, 0.17)] for x in (-0.80, -0.5, 0, 0.5, 0.80)]
    panel(B, pts, 'paint', c=(0, 1.5, 1.0), t=0.012)
    grid(B, pts, 'paint', c=(0, 1.5, 1.0), inside=True)

def deck(pk):
    p = pk.p; kit = pk.kit; B = pk.B
    f0, f1 = p['deck_f0'], p['tail']; L = f0 - f1; fm = (f0 + f1) / 2; W = p['deck_hw']; zf = p['deck_z']
    for i in range(7): box(B, (0, lerp(f0 - 0.15, f1 + 0.15, i / 6), zf - 0.105), (2 * W - 0.1, 0.07, 0.09), 'wood')
    for sx in (1, -1): box(B, (sx * p.get('frame_x', 0.38), fm, zf - 0.17), (0.08, L - 0.05, 0.06), 'wood')
    box(B, (0, fm, zf - 0.03), (2 * W, L, 0.06), 'wood')
    for sx in (1, -1): box(B, (sx * W, fm, zf - 0.03), (0.02, L + 0.02, 0.07), 'chassis')
    box(B, (0, f1 - 0.005, zf - 0.03), (2 * W, 0.02, 0.07), 'chassis')
    kit.anchor('Anchor_Bed', (0, fm, zf + 0.005)); kit.meta['bed'] = dict(length=round(L - 0.1, 2), width=round(2 * W - 0.08, 2), height=0.40, height_delta=0.88)
    # rear mudguards, lamps bar, bumper, plate
    Rr = p['R']
    for sx, sd in ((1, 'L'), (-1, 'R')):
        for fl_ in (True, False):
            revolve(B, [(Rr + 0.09, sx * (p['track'] - 0.13)), (Rr + 0.09, sx * (p['track'] + 0.13)), (Rr + 0.06, sx * (p['track'] + 0.135))], 10, (0, pk.fR, Rr), 'chassis', 'x', a0=math.radians(10), a1=math.radians(170), flip=fl_)
        x = sx * (W - 0.10); f = f1 + 0.02; zt = zf - 0.10
        box(B, (x, f + 0.02, zt - 0.14), (0.12, 0.03, 0.34), 'chassis', 0.004)
        rect_lamp(kit, 'Lamp_Tail_' + sd, (x, f, zt - 0.045), 0.085, 0.08, 'lamp_tail', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (x, f, zt - 0.14), 0.085, 0.08, 'lamp_amber', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Reverse_' + sd, (x, f, zt - 0.235), 0.085, 0.08, 'lamp_white', -1, 0.02, 'chrome', 0.008)
    box(B, (0, f1 + 0.03, 0.56), (2 * W - 0.5, 0.07, 0.10), 'paint2', 0.012)
    for sx in (1, -1): box(B, (sx * 0.38, f1 + 0.12, 0.60), (0.05, 0.16, 0.10), 'chassis')
    plate(kit, 'Plate_Rear', (0.0, f1 - 0.006, 0.56), -1)
    cyl(B, (0, f1 + 0.02, 0.47), (0, f1 - 0.06, 0.47), 0.022, 'chassis', 8); kit.anchor('Anchor_Hitch', (0, f1 - 0.06, 0.47))
    # ---- Najd: low steel drop sides with pressed ribs, bar guard behind the cab
    N = kit.part('Bed_Najd'); h = 0.40
    for sx in (1, -1):
        box(N, (sx * (W - 0.012), fm, zf + h / 2 + 0.005), (0.024, L - 0.10, h), 'bedsteel', 0.004)
        for i in range(3): box(N, (sx * (W + 0.002), fm, zf + h * (0.22 + 0.28 * i)), (0.012, L - 0.22, 0.05), 'bedsteel', 0.005)
        for f in (f0 - 0.03, fm + 0.02, f1 + 0.03): box(N, (sx * (W - 0.005), f, zf + h / 2 + 0.02), (0.05, 0.06, h + 0.05), 'chassis', 0.004)
        cyl(N, (sx * (W - 0.06), f0 - 0.03, zf), (sx * (W - 0.06), f0 - 0.03, zf + 1.02), 0.022, 'chassis', 8)
    box(N, (0, f1 + 0.012, zf + h / 2 + 0.005), (2 * W - 0.07, 0.024, h), 'bedsteel', 0.004)
    for i in range(3): box(N, (0, f1 - 0.002, zf + h * (0.22 + 0.28 * i)), (2 * W - 0.30, 0.012, 0.05), 'bedsteel', 0.005)
    box(N, (0, f0 - 0.03, zf + h / 2 + 0.005), (2 * W - 0.07, 0.024, h), 'bedsteel', 0.004)
    for z in (zf + 0.60, zf + 0.80, zf + 1.02): cyl(N, (-(W - 0.06), f0 - 0.03, z), (W - 0.06, f0 - 0.03, z), 0.018 if z < zf + 1.0 else 0.022, 'chassis', 8)
    for x in (-0.3, 0.3): cyl(N, (x, f0 - 0.03, zf + h), (x, f0 - 0.03, zf + 1.02), 0.014, 'chassis', 6)
    # ---- Delta: tall plank boards on steel posts, arched crown board at the front, short tail board
    Dl = kit.part('Bed_Delta'); ph = 0.165; n = 5; H = n * (ph + 0.012)
    for sx in (1, -1):
        for i in range(n): box(Dl, (sx * (W - 0.016), fm, zf + 0.012 + ph / 2 + i * (ph + 0.012)), (0.03, L - 0.08, ph), 'woodpaint', 0.004)
        for f in (f0 - 0.05, lerp(f0, f1, 0.34), lerp(f0, f1, 0.67), f1 + 0.05):
            box(Dl, (sx * (W + 0.008), f, zf + H / 2 - 0.04), (0.022, 0.06, H + 0.14), 'chassis', 0.003)
            for k in (0.25, 0.75): cyl(Dl, (sx * (W + 0.018), f, zf + H * k), (sx * (W + 0.026), f, zf + H * k), 0.012, 'steel', 6)
    for i in range(3): box(Dl, (0, f1 + 0.016, zf + 0.012 + ph / 2 + i * (ph + 0.012)), (2 * W - 0.07, 0.03, ph), 'woodpaint', 0.004)
    for x in (-(W - 0.25), W - 0.25): box(Dl, (x, f1 - 0.004, zf + 0.26), (0.05, 0.012, 0.56), 'chassis', 0.003)
    for i in range(n): box(Dl, (0, f0 - 0.03, zf + 0.012 + ph / 2 + i * (ph + 0.012)), (2 * W - 0.07, 0.03, ph), 'woodpaint', 0.004)
    # crown: arched board
    zt = zf + H + 0.005; out = [(-W + 0.03, zt)] + [(-W + 0.03 + (2 * W - 0.06) * i / 12, zt + 0.10 + 0.20 * math.sin(math.pi * i / 12)) for i in range(13)] + [(W - 0.03, zt)]
    bmk = Dl.bm; a = [bmk.verts.new(V(x, f0 - 0.015, z)) for x, z in out]; b = [bmk.verts.new(V(x, f0 - 0.045, z)) for x, z in out]
    nn = len(a); Dl.face(a[::-1], 'woodpaint'); Dl.face(b, 'woodpaint')
    for i in range(nn): Dl.face([a[i], a[(i + 1) % nn], b[(i + 1) % nn], b[i]], 'woodpaint')
    p['_deck'] = dict(f0=f0, f1=f1, W=W, zf=zf, H=H)

def decor(d, base, sm, metal):
    """original hand-painted patterns on the Delta boards: zigzag borders, eight-petal rosettes, diamonds, dots"""
    kb = KINDS['woodpaint']['id']; m = d['k'] == kb
    if not m.any(): return base, sm, metal
    x, f, z, N = d['x'][m], d['f'][m], d['z'][m], d['N'][m]
    dk = DECK; v = (z - dk['zf'] - 0.012) / dk['H']
    side = np.abs(N[:, 0]) > 0.7; back = (-N[:, 1] < -0.7) & (f < dk['f1'] + 0.1)       # tail board faces -f  (N is in Blender axes: y = -f)
    back = (N[:, 1] > 0.7) & (f < dk['f1'] + 0.1); front = (N[:, 1] < -0.7) & (f > dk['f0'] - 0.1)
    outer = (side & (np.abs(x) > dk['W'] - 0.012)) | (back & (f < dk['f1'] + 0.005))
    u = np.where(side, f - dk['f1'], x + dk['W'])
    blue = np.array([0.07, 0.25, 0.42], np.float32); red = np.array([0.56, 0.08, 0.05], np.float32); cream = np.array([0.82, 0.76, 0.60], np.float32)
    yel = np.array([0.80, 0.56, 0.07], np.float32); grn = np.array([0.08, 0.36, 0.17], np.float32)
    col = np.tile(blue, (len(u), 1)); col[~outer] = (0.10, 0.30, 0.40)
    Hm = dk['H']; vz = v * Hm
    tail = back & outer; vmax = np.where(tail, 3 * 0.177 / Hm, 1.0); vv = v / vmax
    o = outer
    # borders
    bw = 0.13
    for lo, hi, dirn in ((0.0, bw, 1), (1 - bw, 1.0, -1)):
        band = o & (vv >= lo) & (vv < hi); t = (vv - lo) / (hi - lo); t = t if dirn > 0 else 1 - t
        tri = np.abs(((u / 0.14) % 1.0) - 0.5) * 2
        col[band] = np.where((tri[band] > t[band])[:, None], cream, red)
    line = o & ((np.abs(vv - bw - 0.025) < 0.012) | (np.abs(vv - (1 - bw - 0.025)) < 0.012)); col[line] = yel
    # field: rosettes every 0.66 m, diamonds between
    fld = o & (vv > bw + 0.05) & (vv < 1 - bw - 0.05)
    cw = 0.66; cu = ((u + cw / 2) % cw) - cw / 2; cv = (vv - 0.5) * vmax * Hm
    r = np.hypot(cu, cv); th = np.arctan2(cv, cu)
    Rm = np.minimum(0.20, 0.36 * vmax * Hm)
    pet = r < Rm * (0.50 + 0.50 * np.abs(np.cos(4 * th)))
    col[fld & pet] = yel
    col[fld & (r < Rm * 0.42)] = red; col[fld & (r < Rm * 0.20)] = cream
    ringm = np.abs(r - Rm * 1.14) < 0.008; col[fld & ringm] = cream
    du = ((u % cw) - cw / 2); dia = np.abs(du) / 0.07 + np.abs(cv) / (Rm * 0.9)
    col[fld & (dia < 1.0)] = grn; col[fld & (np.abs(dia - 1.0) < 0.10)] = cream
    for dv in (-1, 1):
        dot = np.hypot(du, cv - dv * Rm * 1.15) < 0.022; col[fld & dot] = red
    # brush unevenness
    col = col * (0.90 + 0.2 * d['n3'][m, None])
    base[m] = col
    return base, sm, metal

P = dict(wb=2.60, R=0.34, Ra=0.415, tw=0.175, track=0.70, hw=0.84, nose=2.36, tail=-2.54, bumper_out=0.06, rc=0.11, taper_f=1.9, taper=0.03,
         sill=0.50, belt=1.20, crease=1.00, step=0.012, zmid=0.83, gap=0.008, door_f0=2.10, door_f0s=[2.10], door_f1=[1.02], cab_back=0.72,
         bed_f0=0.6, cowl_f=2.27, ws_top_f=2.04, a_slant=0.20, zr=1.94, tumble=0.07, ring_rf=0.10, ring_rr=0.06, ws_bow=0.03, ws_frame=0.035,
         rear_glass_hw=0.45, rear_glass_z0=0.14, roof_crown=0.03, flare=0.015, flare_w=0.04, bow=0.02, nose_z0=0.64, lamp_z0=0.78, lamp_z1=0.94,
         lamp_x0=0.38, lamp_x1=0.68, frame_z=0.62, frame_x=0.36, driver_x=0.40, seats=[(1.42, True, 'bench')], seat_h=0.36, sw_tilt=48, sw_df=0.40, sw_dz=0.30,
         mirror=mirror, lugs=18, nuts=5, deck_f0=0.62, deck_hw=0.87, deck_z=0.93, back_lean=0.0)
DECK = {}

def build():
    kit = Kit('TruckHalfTon'); pk = CabOver(kit, P)
    pk.lower(); pk.cab(); pk.interior(); pk.frame(P['tail'] + 0.05); pk.truck_wheels(False); face(pk); deck(pk)
    DECK.update(P['_deck'])
    box(pk.B, (0, 1.42, P['sill'] + 0.20), (0.50, 0.9, 0.30), 'dash', 0.05)      # engine cover between the seats
    L = P['nose'] - P['tail']
    kit.col('Col_Body', (0, (P['nose'] + P['tail']) / 2, 0.75), (2 * P['deck_hw'], L, 0.5)); kit.col('Col_Cab', (0, (P['nose'] + P['cab_back']) / 2, 1.5), (2 * P['hw'], P['nose'] - P['cab_back'], 1.0))
    kit.col('Col_Bed', (0, (P['deck_f0'] + P['tail']) / 2, 1.15), (2 * P['deck_hw'], P['deck_f0'] - P['tail'], 0.42))
    kit.meta.update(maker_en='Madarik Cars', maker_ar='مدارك للسيارات', model_en='D-Half', model_ar='د-نص', cls='half-ton cab-over light truck', seats=3, mass_empty=1650, mass_full=3100,
                    length=round(L, 3), width=1.74, height=round(pk.roof_z, 3), height_with_boards=round(P['deck_z'] + P['_deck']['H'] + 0.3, 2), wheelbase=P['wb'], track=2 * P['track'],
                    wheel_radius=P['R'], wheel_width=P['tw'], ride_height=P['sill'], paint_default=[0.86, 0.85, 0.80],
                    variants=dict(Delta='show Bed_Delta, hide Bed_Najd', Najd='show Bed_Najd, hide Bed_Delta'))
    return kit

if __name__ == '__main__':
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    style = dict(dust=0.5, rust=0.5, bleach=0.5, mud=0.35, dust_rgb=(0.60, 0.52, 0.40), plate='Plate_Delta')
    vfin.finish(kit, repo, style, decor, 4.9, 2.0, tag=sys.argv[2] if len(sys.argv) > 2 else 'final', variants=('Bed_Delta', 'Bed_Najd'))
