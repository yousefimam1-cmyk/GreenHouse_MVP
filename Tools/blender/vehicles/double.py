"""Madarik Cars D-2: modern double-cab pickup. Original design (see VEHICLES.md)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from vkit import *
import vfin
from pickup import Pickup

def mirror(pk, D, sx, fa, belt):
    w = pk.w(fa)
    box(D, (sx * (w + 0.03), fa - 0.13, belt + 0.07), (0.14, 0.05, 0.035), 'plastic', 0.012)
    box(D, (sx * (w + 0.15), fa - 0.15, belt + 0.14), (0.15, 0.075, 0.20), 'paint', 0.03, seg=2)
    box(D, (sx * (w + 0.15), fa - 0.191, belt + 0.14), (0.125, 0.006, 0.17), 'chrome', 0.0)

def tailgate(pk, T, f, tw, fl, top):
    H = top - fl
    box(T, (0, f - 0.004, fl + H * 0.42), (2 * tw - 0.16, 0.016, H * 0.42), 'paint', 0.012)
    box(T, (0, f - 0.012, fl + H * 0.42), (2 * tw - 0.60, 0.012, H * 0.20), 'paint', 0.008)
    box(T, (0, f - 0.006, top - 0.075), (0.22, 0.02, 0.045), 'plastic', 0.01)
    revolve(T, [(0.045, f - 0.016), (0.045, f - 0.026), (0.034, f - 0.026), (0.034, f - 0.016)], 14, (0, 0, fl + H * 0.42), 'chrome', 'f', flip=True)
    box(T, (0, f - 0.021, fl + H * 0.42), (0.012, 0.01, 0.078), 'chrome', rot=(0, 40, 0))
    box(T, (0, f + 0.0, top + 0.006), (2 * tw - 0.02, 0.07, 0.012), 'plastic', 0.004)

def front(pk):
    p = pk.p; kit = pk.kit; B = pk.B; fn = pk.fn; go, z0, z1 = p['grille_hw'], p['grille_z0'], p['grille_z1']
    zc = (z0 + z1) / 2; H = z1 - z0; ff = fn + p['bow']
    ring_rr(B, (0, ff - 0.012, zc), go + 0.03, H / 2 + 0.03, 0.10, 0.045, 0.04, 'plastic', 1, 5, 0.012)
    for i in range(3):
        z = z0 + H * (i + 0.5) / 3
        box(B, (0, fn - 0.01, z), (2 * 0.50, 0.05, 0.055), 'plastic' if i != 1 else 'paint', 0.014)
    revolve(B, [(0.052, ff + 0.012), (0.052, ff + 0.024), (0.040, ff + 0.024), (0.040, ff + 0.012)], 16, (0, 0, zc), 'chrome', 'f')
    box(B, (0, ff + 0.019, zc), (0.014, 0.01, 0.09), 'chrome', rot=(0, 40, 0))
    for sx, sd in ((1, 'L'), (-1, 'R')):
        x = sx * (go - 0.115); fx = pk.nose_f(x) - 0.012
        box(B, (x, fx - 0.035, zc), (0.25, 0.06, H - 0.02), 'chrome', 0.02)
        rect_lamp(kit, 'Lamp_Head_' + sd, (x - sx * 0.022, fx + 0.004, zc), 0.135, H - 0.10, 'lamp_head', 1, 0.03, 'plastic', 0.03)
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (x + sx * 0.085, fx - 0.004, zc), 0.035, H - 0.10, 'lamp_amber', 1, 0.03, 'plastic', 0.012)
        # fog lamps in the bumper, tow hooks
        round_lamp(kit, 'Lamp_Fog_' + sd, (sx * 0.62, p['nose'] - 0.015, 0.60), 0.045, 'lamp_white', 0.04, 'plastic', segs=12)
        box(B, (sx * 0.30, p['nose'] - 0.04, 0.47), (0.04, 0.10, 0.07), 'red', 0.012)
    # bumper: body colour upper bar, dark lower skid with an opening
    wn = pk.w(fn); zb = 0.60
    path = [(-(wn + 0.012), p['nose'] - 0.36, zb), (-(wn - 0.06), p['nose'] - 0.12, zb), (-(wn - 0.24), p['nose'] - 0.05, zb), (wn - 0.24, p['nose'] - 0.05, zb), (wn - 0.06, p['nose'] - 0.12, zb), (wn + 0.012, p['nose'] - 0.36, zb)]
    sweep(B, path, 0.09, 0.20, 'paint', 0.035)
    path2 = [(x * 0.97, f - 0.01, 0.455) for x, f, z in path[1:-1]]
    sweep(B, path2, 0.07, 0.12, 'plastic', 0.03)
    box(B, (0, p['nose'] - 0.035, 0.44), (0.9, 0.05, 0.07), 'galv', 0.02)
    plate(kit, 'Plate_Front', (0, p['nose'] - 0.002, zb + 0.005), 1)

def rear(pk):
    p = pk.p; kit = pk.kit; B = pk.B; xi = pk.bed_xi; top = p['bed_top']; f1 = p['tail'] + p['post']; fl = p['bed_floor']
    for sx, sd in ((1, 'L'), (-1, 'R')):
        x = sx * (xi + 0.042); f = f1 - 0.027
        box(B, (x, f + 0.006, top - 0.25), (0.082, 0.012, 0.40), 'plastic', 0.004)
        rect_lamp(kit, 'Lamp_Tail_' + sd, (x, f, top - 0.13), 0.062, 0.14, 'lamp_tail', -1, 0.02, 'plastic', 0.01)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (x, f, top - 0.265), 0.062, 0.085, 'lamp_amber', -1, 0.02, 'plastic', 0.01)
        rect_lamp(kit, 'Lamp_Reverse_' + sd, (x, f, top - 0.37), 0.062, 0.085, 'lamp_white', -1, 0.02, 'plastic', 0.01)
        # side step bars
        sweep(B, [(sx * (p['hw'] + 0.035), 0.95, p['sill'] - 0.02), (sx * (p['hw'] + 0.035), -0.95, p['sill'] - 0.02)], 0.10, 0.045, 'plastic', 0.016)
        for f in (0.75, -0.1, -0.8): box(B, (sx * (p['hw'] - 0.06), f, p['sill'] - 0.0), (0.20, 0.04, 0.035), 'chassis')
        box(B, (sx * 0.74, p['tail'] + 0.02, 0.57), (0.26, 0.20, 0.17), 'paint', 0.04, seg=2)
        box(B, (sx * 0.74, p['tail'] + 0.02, 0.66), (0.20, 0.14, 0.008), 'plastic', 0.002)
    bz = 0.57; bf = p['tail'] + 0.03
    box(B, (0, bf, bz - 0.02), (1.30, 0.17, 0.13), 'plastic', 0.03)
    plate(kit, 'Plate_Rear', (0, bf - 0.088, bz - 0.02), -1)
    cyl(B, (0, bf - 0.06, bz - 0.10), (0, bf - 0.13, bz - 0.10), 0.03, 'chassis', 8)
    revolve(B, [(0.0, bz + 0.0), (0.018, bz - 0.005), (0.026, bz - 0.025), (0.018, bz - 0.045), (0.0, bz - 0.05)], 10, (0.0, bf - 0.14, 0), 'chrome', 'z')
    kit.anchor('Anchor_Hitch', (0.0, bf - 0.14, bz - 0.025))
    # high brake lamp on the roof edge, roof aerial, filler flap
    rect_lamp(kit, 'Lamp_Brake', (0, pk.roof_f[1] - 0.03, p['zr'] + 0.012), 0.30, 0.022, 'lamp_tail', -1, 0.02, 'plastic', 0.006)
    cyl(B, (0, pk.roof_f[0] - 0.25, pk.roof_z - 0.005), (0, pk.roof_f[0] - 0.45, pk.roof_z + 0.22), 0.005, 'plastic', 5)
    ff = p['bed_f0'] - 0.24
    box(B, (pk.w(ff) - 0.004, ff, 1.0), (0.012, 0.15, 0.15), 'paint', 0.004)
    # bed liner lip and inner hooks
    for sx in (1, -1): box(B, (sx * (xi + 0.035), (p['bed_f0'] + f1) / 2, top + 0.006), (0.10, p['bed_f0'] - f1 - 0.04, 0.012), 'plastic', 0.004)

P = dict(wb=3.10, R=0.40, Ra=0.475, arch_n=2.7, tw=0.245, track=0.775, hw=0.925, nose=2.42, tail=-2.86, bumper_out=0.06, rc=0.20, taper_f=1.30, taper=0.085,
         sill=0.43, belt=1.21, crease=1.06, step=0.02, zmid=0.94, gap=0.007, door_f0=0.98, door_f0s=[0.98, 0.0], door_f1=[0.0, -0.85], cab_back=-1.02,
         bed_f0=-1.07, post=0.05, bed_top=1.21, bed_floor=0.70, cowl_f=1.10, cowl_len=0.08, hood_z1=1.21, hood_z0=1.15, hood_crown=0.03, hood_bulge=0.022, hood_pow=2.0,
         bulge_w=0.62, bow=0.05, nose_z0=0.70, grille_hw=0.72, grille_z0=0.735, grille_z1=1.03, zr=1.77, tumble=0.13, ws_top_f=0.47, a_slant=0.60,
         ring_rf=0.13, ring_rr=0.09, ws_bow=0.07, ws_frame=0.03, rear_glass_hw=0.60, rear_glass_z0=0.12, roof_crown=0.04, flare=0.045, flare_w=0.075,
         frame_z=0.52, driver_x=0.40, seats=[(0.20, False, 'front'), (-0.62, True, 'rear')], seat_h=0.30, mirror=mirror, tailgate=tailgate, front=front, rear=rear,
         lugs=20, nuts=6, rim_r=0.26, rimk='galv', vent=(6, 0.36, 0.20, 0.66), handle='bar', front_flaps=True, tail_taper=0.012)

def build():
    kit = Kit('PickupDouble')
    Pickup(kit, P).build()
    kit.meta.update(maker_en='Madarik Cars', maker_ar='مدارك للسيارات', model_en='D-2', model_ar='د-٢', cls='double-cab pickup', seats=5, mass_empty=1950, mass_full=2950,
                    paint_default=[0.30, 0.35, 0.40])
    return kit

if __name__ == '__main__':
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    style = dict(dust=0.42, rust=0.12, bleach=0.15, dust_rgb=(0.69, 0.60, 0.46), rgb={'paint': (0.30, 0.35, 0.40), 'paint2': (0.30, 0.35, 0.40), 'galv': (0.50, 0.50, 0.49)})
    vfin.finish(kit, repo, style, None, 5.3, 1.85, tag=sys.argv[2] if len(sys.argv) > 2 else 'final')
