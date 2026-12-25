"""Madarik Cars D-1: classic single-cab farm pickup, Najd white. Original design (see VEHICLES.md)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from vkit import *
import vfin
from pickup import Pickup

def mirror(pk, D, sx, fa, belt):
    w = pk.w(fa)
    cyl(D, (sx * (w - 0.02), fa - 0.06, belt + 0.03), (sx * (w + 0.15), fa - 0.10, belt + 0.14), 0.008, 'chrome', 6)
    cyl(D, (sx * (w - 0.02), fa - 0.06, belt + 0.25), (sx * (w + 0.15), fa - 0.10, belt + 0.18), 0.008, 'chrome', 6)
    cyl(D, (sx * (w + 0.15), fa - 0.085, belt + 0.16), (sx * (w + 0.15), fa - 0.112, belt + 0.16), 0.075, 'chrome', 14)

def tailgate(pk, T, f, tw, fl, top):
    H = top - fl
    for i in range(3):
        box(T, (0, f - 0.004, fl + H * (0.24 + 0.26 * i)), (2 * tw - 0.20, 0.014, H * 0.13), 'paint', 0.006)
    box(T, (0, f - 0.006, top - 0.045), (0.16, 0.016, 0.03), 'chrome', 0.006)
    for sx in (1, -1): box(T, (sx * (tw - 0.05), f - 0.003, fl + 0.02), (0.07, 0.012, 0.05), 'steel', 0.003)

def front(pk):
    p = pk.p; kit = pk.kit; B = pk.B; fn = pk.fn; go, z0, z1 = p['grille_hw'], p['grille_z0'], p['grille_z1']
    zc = (z0 + z1) / 2; H = z1 - z0; ff = fn + p['bow']
    ring_rr(B, (0, ff, zc), go + 0.032, H / 2 + 0.032, 0.075, 0.04, 0.035, 'chrome', 1, 5, 0.012)
    for i in range(4):
        box(B, (0, fn - 0.03, z0 + H * (i + 0.5) / 4), (2 * 0.40, 0.035, 0.03), 'galv', 0.007)
    box(B, (0, fn - 0.012, zc), (0.075, 0.04, H), 'paint', 0.01)
    revolve(B, [(0.040, ff + 0.004), (0.040, ff + 0.014), (0.030, ff + 0.014), (0.030, ff + 0.004)], 14, (0, 0, zc), 'chrome', 'f')
    box(B, (0, ff + 0.009, zc), (0.012, 0.01, 0.07), 'chrome', rot=(0, 40, 0))
    for sx, sd in ((1, 'L'), (-1, 'R')):
        round_lamp(kit, 'Lamp_Head_' + sd, (sx * 0.515, fn + 0.0, zc), 0.086, 'lamp_head', 0.06)
        box(B, (sx * 0.515, fn - 0.06, zc), (0.24, 0.05, H), 'galv', 0.01)
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (sx * 0.60, p['nose'] - 0.002, 0.485), 0.13, 0.05, 'lamp_amber', 1, 0.03)
        box(B, (sx * 0.34, p['nose'] - 0.10, 0.37), (0.035, 0.10, 0.07), 'chassis', 0.01)
        box(B, (sx * 0.40, fn - 0.06, 0.49), (0.06, 0.16, 0.08), 'chassis')
    wn = pk.w(fn); z = 0.485
    path = [(-(wn + 0.035), p['nose'] - 0.27, z), (-(wn - 0.03), p['nose'] - 0.06, z), (-(wn - 0.16), p['nose'] - 0.035, z), (wn - 0.16, p['nose'] - 0.035, z), (wn - 0.03, p['nose'] - 0.06, z), (wn + 0.035, p['nose'] - 0.27, z)]
    sweep(B, path, 0.07, 0.15, 'chrome', 0.022)
    plate(kit, 'Plate_Front', (0, p['nose'] + 0.004, z), 1)
    cyl(B, (wn - 0.10, 1.75, pk.hood_z(1.75) + 0.0), (wn - 0.13, 1.72, pk.hood_z(1.75) + 0.62), 0.004, 'chrome', 5)

def rear(pk):
    p = pk.p; kit = pk.kit; B = pk.B; xi = pk.bed_xi; top = p['bed_top']; f1 = p['tail'] + p['post']; fl = p['bed_floor']
    for sx, sd in ((1, 'L'), (-1, 'R')):
        x = sx * (xi + 0.042); f = f1 - 0.027
        rect_lamp(kit, 'Lamp_Tail_' + sd, (x, f, top - 0.10), 0.062, 0.075, 'lamp_tail', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (x, f, top - 0.195), 0.062, 0.075, 'lamp_amber', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Reverse_' + sd, (x, f, top - 0.29), 0.062, 0.075, 'lamp_white', -1, 0.02, 'chrome', 0.008)
        box(B, (sx * 0.40, p['tail'] + 0.12, 0.50), (0.06, 0.22, 0.07), 'chassis')
        # pipe rack behind the cab
        rx = xi - 0.05; rf = p['bed_f0'] - 0.07; rz = pk.roof_z + 0.03
        cyl(B, (sx * rx, rf, fl), (sx * rx, rf, rz), 0.021, 'chassis', 8)
        cyl(B, (sx * rx, rf, top + 0.02), (sx * rx, rf - 0.42, top + 0.0), 0.017, 'chassis', 6)
    rx = xi - 0.05; rf = p['bed_f0'] - 0.07; rz = pk.roof_z + 0.03
    for z in (rz, rz - 0.20, rz - 0.40): cyl(B, (-rx, rf, z), (rx, rf, z), 0.019 if z == rz else 0.014, 'chassis', 8)
    for x in (-0.25, 0.25): cyl(B, (x, rf, rz - 0.40), (x, rf, rz), 0.012, 'chassis', 6)
    # step bumper, plate, tow ball
    bz = 0.50; bf = p['tail'] + 0.035
    box(B, (0, bf, bz), (1.66, 0.15, 0.12), 'paint2', 0.025)
    box(B, (0, bf + 0.0, bz + 0.062), (0.55, 0.13, 0.008), 'rubber', 0.002, seg=1)
    plate(kit, 'Plate_Rear', (-0.02, bf - 0.079, bz - 0.0), -1)
    cyl(B, (0.30, bf - 0.03, bz + 0.06), (0.30, bf - 0.03, bz + 0.10), 0.014, 'steel', 8)
    revolve(B, [(0.0, bz + 0.15), (0.018, bz + 0.145), (0.026, bz + 0.125), (0.018, bz + 0.105), (0.0, bz + 0.10)], 10, (0.30, bf - 0.03, 0), 'chrome', 'z')
    kit.anchor('Anchor_Hitch', (0.0, bf - 0.03, bz + 0.125))
    # filler cap on the left bed side
    ff = p['bed_f0'] - 0.30
    cyl(B, (pk.w(ff) - 0.004, ff, 0.80), (pk.w(ff) + 0.01, ff, 0.80), 0.055, 'paint', 14)

P = dict(wb=3.05, R=0.38, Ra=0.455, tw=0.20, track=0.725, hw=0.865, nose=2.375, tail=-2.725, bumper_out=0.10, rc=0.13, taper_f=1.25, taper=0.05,
         sill=0.37, belt=1.10, crease=0.935, step=0.012, zmid=0.885, gap=0.008, door_f0=0.88, door_f0s=[0.88], door_f1=[-0.30], cab_back=-0.50,
         bed_f0=-0.56, post=0.05, bed_top=1.08, bed_floor=0.62, cowl_f=1.02, cowl_len=0.07, hood_z1=1.10, hood_z0=1.035, hood_crown=0.02, hood_bulge=0.012,
         bulge_w=0.5, bow=0.012, nose_z0=0.58, grille_hw=0.61, grille_z0=0.645, grille_z1=0.90, zr=1.66, tumble=0.095, ws_top_f=0.56, a_slant=0.45,
         ring_rf=0.09, ring_rr=0.07, ws_bow=0.035, ws_frame=0.035, rear_glass_hw=0.52, rear_glass_z0=0.13, roof_crown=0.03, flare=0.022, flare_w=0.05,
         frame_z=0.47, driver_x=0.38, seats=[(-0.10, True, 'bench')], seat_h=0.30, mirror=mirror, tailgate=tailgate, front=front, rear=rear, lugs=22)

def build():
    kit = Kit('PickupClassic')
    Pickup(kit, P).build()
    kit.meta.update(maker_en='Madarik Cars', maker_ar='مدارك للسيارات', model_en='D-1', model_ar='د-١', cls='single-cab farm pickup', seats=3, mass_empty=1450, mass_full=2450,
                    paint_default=[0.86, 0.85, 0.80])
    return kit

if __name__ == '__main__':
    mode = sys.argv[1] if len(sys.argv) > 1 else 'preview'
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    if mode == 'preview': vfin.preview(kit, '/tmp/veh', sys.argv[2] if len(sys.argv) > 2 else 'p', 5.1, 1.75, which=tuple(sys.argv[3].split(',')) if len(sys.argv) > 3 else ('front', 'rear', 'side'))
    else:
        style = dict(dust=0.62, rust=0.55, bleach=0.6, dust_rgb=(0.69, 0.60, 0.46))
        vfin.finish(kit, repo, style, None, 5.1, 1.75, tag=sys.argv[2] if len(sys.argv) > 2 else 'final')
