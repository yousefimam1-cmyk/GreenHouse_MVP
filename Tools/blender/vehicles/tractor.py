"""Madarik Machines farm tractor (about 90 hp class, open station with a sun canopy) and its look. Original design.
Sized for the game's tractor: 4.5 m long, centred, wheels on the ground (Build.TryModel fit 4.5)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from vkit import *
import vfin

FF, FR = 1.22, -1.20          # axles
RF, RR = 0.47, 0.80           # tyre radius
TF, TR = 0.80, 0.86           # half track

def build():
    kit = Kit('TractorFarm'); B = kit.part('Body')
    # ---- bonnet: arched section, dropping to a nose cone
    fs_ = [0.02, 0.45, 0.95, 1.45, 1.62, 1.80, 1.98, 2.06]
    def sect(f):
        t = (f - 0.02) / 2.04; hw = lerp(0.335, 0.275, t); zt = lerp(1.68, 1.50, t ** 1.3); zb = lerp(1.10, 0.86, smooth((f - 1.5) / 0.28))
        if f > 2.0: hw -= 0.02; zt -= 0.02
        r = [(hw, zb), (hw, zb + 0.5 * (zt - 0.12 - zb)), (hw, zt - 0.12), (hw - 0.03, zt - 0.04), (hw - 0.11, zt), (0.0, zt + 0.018)]
        return r + [(-x, z) for x, z in r[-2::-1]]
    pts = [[V(x, f, z) for x, z in sect(f)] for f in fs_]
    panel(B, pts, 'paint', c=(0, 1.0, 1.2), t=0.012)
    grid(B, [[V(x * 0.94, f, z - 0.018) for x, z in sect(f)] for f in fs_], 'under', c=(0, 1.0, 1.2), inside=True)
    # nose face with the tall narrow grille (vertical slots) and two low lamps close together
    fn = 2.06; s0 = sect(fn); hw = s0[0][0]; zt = s0[4][1]
    xs = [-hw, -0.15, 0.15, hw]; zs = [0.86, 1.02, 1.40, zt - 0.02]
    def np_(x, z): return V(x * (1.0 if z < zt - 0.1 else 0.72), fn + 0.035 * (1 - (x / hw) ** 2), z)
    panel(B, [[np_(x, z) for z in zs] for x in xs], 'paint', c=(0, 1.0, 1.2), cell=lambda i, j: None if (i == 1 and j == 1) else 'paint', t=0.012)
    box(B, (0, fn - 0.03, 1.21), (0.34, 0.02, 0.42), 'under')
    for i in range(6): box(B, (-0.125 + 0.05 * i, fn + 0.018, 1.21), (0.022, 0.03, 0.38), 'galv', 0.006)
    sweep(B, [(-0.16, fn + 0.03, 1.015), (-0.16, fn + 0.03, 1.405), (0.16, fn + 0.03, 1.405), (0.16, fn + 0.03, 1.015)], 0.022, 0.03, 'chrome', 0.006, closed=True)
    for k, (dx, sz) in enumerate(((0.0, 0.03), (-0.033, 0.022), (0.033, 0.022))):     # three-leaf mark
        cyl(B, (dx, fn + 0.03, 1.47 - (0.0 if k == 0 else 0.035)), (dx, fn + 0.042, 1.47 - (0.0 if k == 0 else 0.035)), sz, 'chrome', 8)
    for sx, sd in ((1, 'L'), (-1, 'R')):
        round_lamp(kit, 'Lamp_Head_' + sd, (sx * 0.085, fn + 0.03, 0.94), 0.052, 'lamp_head', 0.04, 'chrome', segs=14)
    # ---- engine, radiator, front support, weights
    box(B, (0, 1.05, 0.86), (0.40, 1.25, 0.52), 'chassis', 0.04)
    box(B, (0, 1.0, 1.15), (0.30, 1.0, 0.10), 'steel', 0.02)
    box(B, (0, 1.80, 1.08), (0.50, 0.10, 0.62), 'chassis', 0.01)
    box(B, (0, 1.66, 0.62), (0.34, 1.05, 0.16), 'chassis', 0.03)
    cyl(B, (0.26, 0.55, 0.98), (0.26, 1.0, 0.98), 0.085, 'steel', 10)              # air cleaner, left
    cyl(B, (-0.23, 1.25, 0.92), (-0.23, 0.85, 0.92), 0.05, 'steel', 8)             # manifold, right
    cyl(B, (-0.23, 0.85, 0.92), (-0.37, 0.75, 1.15), 0.04, 'steel', 8)
    cyl(B, (-0.37, 0.75, 1.15), (-0.37, 0.75, 1.72), 0.038, 'steel', 10); cyl(B, (-0.37, 0.75, 1.72), (-0.37, 0.75, 2.02), 0.055, 'steel', 10)
    cyl(B, (-0.37, 0.75, 2.02), (-0.37, 0.75, 2.20), 0.03, 'steel', 8)
    box(B, (-0.37, 0.735, 2.215), (0.08, 0.09, 0.008), 'steel', rot=(20, 0, 0))
    kit.anchor('Anchor_Exhaust', (-0.37, 0.75, 2.22))
    for i in range(5): box(B, (0, 2.115 + 0.033 * i, 0.70), (0.34 if i < 4 else 0.26, 0.028, 0.30), 'chassis', 0.008)
    box(B, (0, 2.10, 0.86), (0.36, 0.10, 0.03), 'chassis')
    # front axle
    box(B, (0, FF, RF + 0.04), (2 * TF - 0.36, 0.10, 0.11), 'chassis', 0.02)
    box(B, (0, FF, RF + 0.14), (0.20, 0.18, 0.14), 'chassis', 0.02)
    for sx in (1, -1):
        cyl(B, (sx * (TF - 0.19), FF, RF - 0.06), (sx * (TF - 0.19), FF, RF + 0.18), 0.045, 'steel', 8)
        cyl(B, (sx * (TF - 0.19), FF, RF), (sx * (TF - 0.10), FF, RF), 0.05, 'chassis', 8)
    cyl(B, (-(TF - 0.25), FF - 0.16, RF + 0.02), (TF - 0.25, FF - 0.16, RF + 0.02), 0.016, 'steel', 6)   # track rod
    # ---- transmission, rear axle, fenders
    box(B, (0, -0.40, 0.84), (0.44, 1.75, 0.46), 'chassis', 0.06)
    box(B, (0, -1.05, 1.02), (0.50, 0.55, 0.30), 'chassis', 0.05)
    cyl(B, (-(TR - 0.20), FR, RR), (TR - 0.20, FR, RR), 0.15, 'chassis', 12)
    for sx, sd in ((1, 'L'), (-1, 'R')):
        cyl(B, (sx * 0.30, FR, RR), (sx * 0.44, FR, RR), 0.24, 'chassis', 14)
        x0, x1 = sx * 0.58, sx * 1.10
        for fl_ in (True, False):
            revolve(B, [(0.90, x0), (0.93, x0 + sx * 0.03), (0.93, x1 - sx * 0.03), (0.90, x1), (0.87, x1)], 14, (0, FR, RR), 'paint', 'x', a0=math.radians(18), a1=math.radians(176), flip=fl_)
            revolve(B, [(0.90, x0), (0.30, x0)], 14, (0, FR, RR), 'paint', 'x', a0=math.radians(18), a1=math.radians(176), flip=fl_)
        # lamps on the fender: amber front, red + amber rear
        rect_lamp(kit, 'Lamp_Ind_F' + sd, (sx * 0.98, FR + 0.90, RR + 0.34), 0.10, 0.055, 'lamp_amber', 1, 0.03, 'plastic', 0.01)
        rect_lamp(kit, 'Lamp_Tail_' + sd, (sx * 0.98, FR - 0.935, RR + 0.16), 0.11, 0.07, 'lamp_tail', -1, 0.03, 'plastic', 0.01)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (sx * 0.98, FR - 0.925, RR + 0.07), 0.11, 0.07, 'lamp_amber', -1, 0.03, 'plastic', 0.01)
        box(B, (sx * 0.98, FR - 0.90, RR + 0.115), (0.14, 0.04, 0.20), 'plastic', 0.006)
        # foot plates, steps
        box(B, (sx * 0.40, -0.18, 0.83), (0.34, 0.95, 0.025), 'bedfloor', 0.004)
        box(B, (sx * 0.47, 0.20, 0.50), (0.26, 0.20, 0.025), 'bedfloor', 0.004)
        for df in (-0.08, 0.08): box(B, (sx * 0.56, 0.20 + df, 0.66), (0.02, 0.02, 0.34), 'chassis')
        # canopy posts
        cyl(B, (sx * 0.50, 0.22, 0.84), (sx * 0.56, 0.10, 2.46), 0.028, 'chassis', 8)
        cyl(B, (sx * 0.62, -1.62, 1.55), (sx * 0.60, -1.50, 2.46), 0.032, 'chassis', 8)
        cyl(B, (sx * 0.62, -1.62, 1.55), (sx * 0.62, -1.50, 1.05), 0.032, 'chassis', 8)
    cyl(B, (-0.62, -1.60, 1.60), (0.62, -1.60, 1.60), 0.028, 'chassis', 8)
    # canopy roof (painted) with a white liner
    A = [-1, -0.9, -0.5, 0, 0.5, 0.9, 1]; Bv = [0, 0.08, 0.5, 0.92, 1]
    def rp(a, b, dz=0.0): return V(a * 0.74, lerp(0.32, -1.72, b), 2.47 + dz + 0.05 * (1 - a * a) * (1 - (2 * b - 1) ** 4) - (0.03 if abs(a) == 1 or b in (0, 1) else 0))
    panel(B, [[rp(a, b) for a in A] for b in Bv], 'paint', c=(0, -0.7, 1.5), t=0.03)
    grid(B, [[rp(a, b, -0.03) for a in A] for b in Bv], 'liner', c=(0, -0.7, 1.5), inside=True)
    bp = kit.part('Lamp_Beacon', (0.0, -1.45, 2.53))
    cyl(B, (0.0, -1.45, 2.50), (0.0, -1.45, 2.545), 0.07, 'plastic', 12)
    revolve(bp, [(0.055, 2.545), (0.055, 2.615), (0.035, 2.645), (0.0, 2.65)], 12, (0.0, -1.45, 0), 'lamp_amber', 'z')
    rect_lamp(kit, 'Lamp_Work', (0.45, -1.69, 2.40), 0.12, 0.08, 'lamp_white', -1, 0.04, 'plastic', 0.012)
    # ---- operator station: dash, wheel, seat, levers
    box(B, (0, -0.06, 1.50), (0.56, 0.14, 0.44), 'paint', 0.03)
    box(B, (0, -0.135, 1.62), (0.44, 0.02, 0.16), 'dash', 0.006, rot=(-12, 0, 0))
    for dx in (-0.11, 0.11): cyl(B, (dx, -0.150, 1.63), (dx, -0.142, 1.632), 0.055, 'dial', 12)
    steering_wheel(kit, (0.0, -0.42, 1.80), 0.21, 58)
    box(B, (0, -0.86, 1.26), (0.46, 0.44, 0.10), 'seat', 0.04, seg=2)
    box(B, (0, -1.08, 1.50), (0.44, 0.10, 0.42), 'seat', 0.04, rot=(-10, 0, 0), seg=2)
    box(B, (0, -0.88, 1.16), (0.30, 0.30, 0.12), 'chassis', 0.02)
    for sx in (1, -1): box(B, (sx * 0.27, -0.90, 1.40), (0.05, 0.30, 0.03), 'plastic', 0.01)
    for (x, f, h) in ((0.30, -0.45, 0.36), (0.36, -0.60, 0.30), (-0.30, -0.50, 0.40)):
        cyl(B, (x, f, 1.05), (x + 0.02, f + 0.06, 1.05 + h), 0.011, 'steel', 6); cyl(B, (x + 0.02, f + 0.06, 1.05 + h), (x + 0.022, f + 0.066, 1.05 + h + 0.05), 0.022, 'plastic', 8)
    hip = (0.0, -0.88, 1.36)
    kit.anchor('Anchor_Driver', hip); kit.anchor('Anchor_CabCam', (0.0, -0.93, 1.36 + 0.62)); kit.anchor('Anchor_Exit', (1.75, -0.2, 0.0))
    box(B, (-0.52, -0.30, 1.02), (0.26, 0.40, 0.24), 'chassis', 0.02)       # battery box
    cyl(B, (0.52, -0.42, 1.0), (0.52, 0.0, 1.0), 0.13, 'paint', 12)         # fuel tank, left side of the station
    # ---- rear linkage: lower links, lift rods, top link, drawbar, PTO guard
    for sx in (1, -1):
        sweep(B, [(sx * 0.30, -1.42, 0.58), (sx * 0.43, -2.22, 0.52)], 0.03, 0.06, 'chassis', 0.008)
        cyl(B, (sx * 0.40, -2.05, 0.53), (sx * 0.34, -1.50, 1.12), 0.016, 'steel', 6)
        sweep(B, [(sx * 0.20, -1.30, 1.16), (sx * 0.34, -1.50, 1.12)], 0.04, 0.05, 'chassis', 0.008)
        revolve(B, [(0.035, sx * 0.43 - 0.03), (0.035, sx * 0.43 + 0.03)], 8, (0, -2.22, 0.52), 'steel', 'x')
    cyl(B, (0, -1.42, 1.00), (0, -2.10, 0.90), 0.022, 'steel', 8)
    box(B, (0, -1.72, 0.44), (0.09, 1.02, 0.035), 'chassis', 0.006); cyl(B, (0, -2.18, 0.40), (0, -2.18, 0.50), 0.016, 'steel', 6)
    box(B, (0, -1.50, 0.70), (0.22, 0.20, 0.10), 'bedfloor', 0.02)
    kit.anchor('Anchor_Hitch', (0, -2.18, 0.46))
    # ---- wheels
    for sx, sd in ((1, 'L'), (-1, 'R')):
        wheel(kit, f'Wheel_Front_{sd}', sx * TF, FF, RF, 0.27, sx, 0.27, 'hub', lugs=14, nuts=6, tread='farm')
        wheel(kit, f'Wheel_Back_{sd}', sx * TR, FR, RR, 0.44, sx, 0.50, 'dish', lugs=18, nuts=8, tread='farm')
    kit.col('Col_Body', (0, 0.25, 1.0), (1.2, 4.0, 1.0)); kit.col('Col_Fenders', (0, FR, 1.1), (2.2, 1.9, 1.3)); kit.col('Col_Canopy', (0, -0.7, 2.5), (1.5, 2.05, 0.12))
    kit.meta.update(maker_en='Madarik Machines', maker_ar='مدارك للمعدات', model_en='B-90', model_ar='ب-٩٠', cls='farm tractor, open station with canopy', seats=1, mass_empty=3400,
                    length=4.5, width=2.2, height=2.65, wheelbase=round(FF - FR, 2), track_front=2 * TF, track_rear=2 * TR, wheel_radius_front=RF, wheel_radius_rear=RR,
                    wheel_width_front=0.27, wheel_width_rear=0.44, paint_default=[0.60, 0.09, 0.06],
                    game=dict(note='drop-in for Resources/Models/Tractor: fit 4.5, bottom -0.75; front is +Z; wheel nodes Wheel_Front_*/Wheel_Back_*'))
    return kit

if __name__ == '__main__':
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../..'))
    vfin.reset(); kit = build()
    style = dict(dust=0.5, rust=0.45, bleach=0.25, dust_rgb=(0.66, 0.57, 0.43), rgb={'paint': (0.60, 0.09, 0.06), 'paint2': (0.80, 0.76, 0.62)})
    vfin.finish(kit, repo, style, None, 4.5, 2.65, tag=sys.argv[2] if len(sys.argv) > 2 else 'final')
