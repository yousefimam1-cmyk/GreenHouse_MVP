"""Dhalool farm trailer: one axle, welded frame, plank floor, drop sides of pressed steel with corner posts, A drawbar with a
ring eye, a wind-down jockey wheel and chocks. Original design from what the thing has to do."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vkit import *
import vfin

R, TW, TRK = 0.36, 0.22, 0.76
W, F0, F1, ZF, H = 0.96, 1.62, -1.72, 0.90, 0.46      # half width, front, rear, floor height, side height
EYE = 2.62

def build():
    kit = Kit('TrailerFarm'); B = kit.part('Body'); L = F0 - F1; fm = (F0 + F1) / 2
    # frame: two long members, cross members, floor planks
    for sx in (1, -1):
        box(B, (sx * 0.52, fm, ZF - 0.13), (0.07, L - 0.04, 0.12), 'chassis', 0.006)
        box(B, (sx * (W - 0.02), fm, ZF - 0.045), (0.04, L, 0.09), 'chassis', 0.005)
        for f in (1.2, 0.55, -0.55, -1.25): box(B, (sx * (W - 0.02), f, ZF - 0.12), (0.03, 0.05, 0.07), 'steel', 0.004)      # rope hooks
    for i in range(6): box(B, (0, lerp(F0 - 0.06, F1 + 0.06, i / 5), ZF - 0.075), (2 * W - 0.08, 0.06, 0.05), 'chassis', 0.004)
    n = 9; pw = (2 * W - 0.10) / n
    for i in range(n): box(B, (-W + 0.05 + pw * (i + 0.5), fm, ZF - 0.018), (pw - 0.008, L - 0.05, 0.036), 'wood', 0.004)
    # sides: pressed panels in a rim, hinges below, latches at the posts
    def side(cx, cf, len_, alongf, out):
        d = lambda a, b: (a, b) if not alongf else (b, a)
        def bx(u, off, z, su, sv, sz, k, bev=0.004):
            c = (cx + out * off, cf + u, z) if alongf else (cx + u, cf + out * off, z); s = (sv, su, sz) if alongf else (su, sv, sz); box(B, c, s, k, bev)
        bx(0, 0, ZF + H / 2, len_, 0.018, H - 0.02, 'paint')
        for z in (ZF + 0.025, ZF + H - 0.02): bx(0, 0.006, z, len_, 0.045, 0.045, 'paint', 0.008)
        m = max(3, int(round(len_ / 0.60)))
        for i in range(m): bx(-len_ / 2 + len_ * (i + 0.5) / m, 0.016, ZF + H / 2, len_ / m * 0.62, 0.014, H * 0.52, 'paint', 0.006)
        for i in range(m + 1): bx(-len_ / 2 + 0.03 + (len_ - 0.06) * i / m, 0.012, ZF + H / 2, 0.035, 0.03, H - 0.06, 'paint', 0.005)
        for u in (-len_ * 0.32, 0, len_ * 0.32): bx(u, 0.03, ZF - 0.005, 0.09, 0.03, 0.05, 'steel', 0.004)
    side(W, fm, L - 0.12, True, 1); side(-W, fm, L - 0.12, True, -1)
    side(0, F0, 2 * W - 0.12, False, 1)
    for sx in (1, -1):
        for f in (F0, F1):
            box(B, (sx * W, f, ZF + H / 2 + 0.01), (0.07, 0.07, H + 0.08), 'chassis', 0.006)
            box(B, (sx * (W + 0.045), f, ZF + H - 0.08), (0.02, 0.05, 0.10), 'steel', 0.004); cyl(B, (sx * (W + 0.06), f, ZF + H - 0.05), (sx * (W + 0.075), f - 0.07 * (1 if f > 0 else -1), ZF + H - 0.12), 0.009, 'steel', 6)
    # ladder rack at the front
    for sx in (1, -1): cyl(B, (sx * (W - 0.04), F0, ZF + H), (sx * (W - 0.04), F0, ZF + H + 0.42), 0.02, 'chassis', 8)
    for z in (0.22, 0.42): cyl(B, (-(W - 0.04), F0, ZF + H + z), (W - 0.04, F0, ZF + H + z), 0.018, 'chassis', 8)
    # tail board
    T = kit.part('Tailgate', (0, F1, ZF))
    box(T, (0, F1, ZF + H / 2), (2 * W - 0.12, 0.018, H - 0.02), 'paint', 0.004)
    for z in (ZF + 0.025, ZF + H - 0.02): box(T, (0, F1 - 0.006, z), (2 * W - 0.12, 0.045, 0.045), 'paint', 0.008)
    for i in range(4): box(T, (-0.66 + 0.44 * i, F1 - 0.016, ZF + H / 2), (0.28, 0.014, H * 0.52), 'paint', 0.006)
    for i in range(5): box(T, (-0.87 + 0.435 * i, F1 - 0.012, ZF + H / 2), (0.035, 0.03, H - 0.06), 'paint', 0.005)
    # axle, leaf springs, hangers, wheels, mudguards
    cyl(B, (-TRK, 0, R), (TRK, 0, R), 0.035, 'chassis', 12)
    for sx, sd in ((1, 'L'), (-1, 'R')):
        for k in range(4):
            l = 0.44 - 0.085 * k; z = R + 0.05 + 0.014 * (3 - k)
            sweep(B, [(sx * 0.52, l, z + 0.075 * (l / 0.44) ** 2), (sx * 0.52, l / 2, z + 0.02 * (l / 0.44) ** 2), (sx * 0.52, 0, z), (sx * 0.52, -l / 2, z + 0.02 * (l / 0.44) ** 2), (sx * 0.52, -l, z + 0.075 * (l / 0.44) ** 2)], 0.055, 0.011, 'steel')
        for f in (0.45, -0.45): box(B, (sx * 0.52, f, (ZF - 0.19 + R + 0.13) / 2 + 0.02), (0.05, 0.06, ZF - 0.19 - R - 0.10), 'chassis', 0.005)
        for f in (0.04, -0.04): cyl(B, (sx * 0.49, f, R - 0.05), (sx * 0.49, f, R + 0.13), 0.008, 'steel', 6); cyl(B, (sx * 0.55, f, R - 0.05), (sx * 0.55, f, R + 0.13), 0.008, 'steel', 6)
        wheel(kit, f'Wheel_Back_{sd}', sx * TRK, 0, R, TW, sx, 0.21, 'steel', lugs=20, nuts=5)
        box(B, (sx * (TRK + 0.0), -0.52, 0.54), (0.25, 0.012, 0.42), 'rubber', 0.003); box(B, (sx * TRK, -0.52, 0.76), (0.27, 0.03, 0.04), 'chassis', 0.004)
        # lamp boards
        x = sx * (W - 0.17); f = F1 - 0.012; zt = ZF - 0.14
        box(B, (x, F1 + 0.01, zt), (0.30, 0.03, 0.13), 'chassis', 0.005)
        rect_lamp(kit, 'Lamp_Tail_' + sd, (x + sx * 0.02, f, zt), 0.10, 0.085, 'lamp_tail', -1, 0.02, 'chrome', 0.008)
        rect_lamp(kit, 'Lamp_Ind_R' + sd, (x + sx * 0.10, f, zt), 0.05, 0.085, 'lamp_amber', -1, 0.02, 'chrome', 0.008)
        box(B, (sx * (W + 0.004), 1.1, ZF - 0.045), (0.012, 0.07, 0.035), 'lamp_amber', 0.003)
        # wheel chock on its bracket
        prism(B, [(0.60, 0.70), (0.78, 0.70), (0.78, 0.80)], sx * (W - 0.11), sx * (W - 0.03), 'steel', 0.004)
    # drawbar: two arms to the eye, brace, ring, safety chain, jockey wheel
    zd = 0.60; ze = 0.50
    for sx in (1, -1): sweep(B, [(sx * 0.52, 0.80, ZF - 0.22), (sx * 0.52, 1.45, ZF - 0.22), (sx * 0.05, EYE - 0.22, ze + 0.02)], 0.06, 0.08, 'chassis', 0.006)
    box(B, (0, 1.72, 0.638), (0.86, 0.05, 0.06), 'chassis', 0.005)
    for sx in (1, -1): box(B, (sx * 0.52, 0.80, ZF - 0.20), (0.08, 0.14, 0.05), 'chassis', 0.004)
    box(B, (0, EYE - 0.17, ze + 0.01), (0.12, 0.22, 0.09), 'steel', 0.008)
    ring = [(0.055 * math.cos(a), EYE + 0.055 * math.sin(a), ze) for a in [2 * math.pi * i / 14 for i in range(14)]]; sweep(B, ring, 0.024, 0.024, 'steel', 0.004, closed=True)
    chain = [(0.07, EYE - 0.20, ze - 0.03), (0.10, EYE - 0.12, ze - 0.12), (0.06, EYE - 0.02, ze - 0.14), (0.03, EYE + 0.05, ze - 0.10)]; sweep(B, chain, 0.012, 0.012, 'galv')
    jx = 0.26; jf = 1.86; J = kit.part('Jockey', (jx, jf, 0.60))      # goes up when the trailer is hitched
    box(B, (jx - 0.03, jf, 0.60), (0.09, 0.08, 0.08), 'steel', 0.005); cyl(J, (jx, jf, 0.24), (jx, jf, 0.98), 0.024, 'galv', 10); cyl(J, (jx, jf, 0.98), (jx, jf, 1.02), 0.03, 'chassis', 10)
    cyl(J, (jx, jf, 1.02), (jx + 0.11, jf, 1.02), 0.008, 'steel', 6); cyl(J, (jx + 0.11, jf, 1.02), (jx + 0.11, jf, 1.10), 0.013, 'plastic', 8)
    for s in (1, -1): box(J, (jx + s * 0.035, jf, 0.21), (0.008, 0.05, 0.15), 'steel', 0.002)
    revolve(J, [(0.03, -0.022), (0.095, -0.024), (0.105, -0.014), (0.105, 0.014), (0.095, 0.024), (0.03, 0.022)], 20, (jx, jf, 0.155), 'rubber', 'x')
    box(B, (0, F1 + 0.0, ZF - 0.15), (0.42, 0.02, 0.20), 'chassis', 0.004); plate(kit, 'Plate_Rear', (0, F1 - 0.014, ZF - 0.15), -1)
    kit.anchor('Anchor_Bed', (0, fm, ZF + 0.005)); kit.anchor('Anchor_Hitch', (0, EYE, ze))
    kit.col('Col_Bed', (0, fm, ZF + 0.15), (2 * W, L, 0.6))
    kit.meta.update(maker_en='Dhalool', maker_ar='ذلول', model_en='D-Trail', model_ar='د-مقطورة', cls='single axle farm trailer', seats=0, mass_empty=700, mass_full=3200,
                    length=round(EYE - F1, 2), width=2 * W, height=round(ZF + H + 0.44, 2), wheelbase=1.0, track=2 * TRK, wheel_radius=R, wheel_width=TW,
                    bed=dict(length=round(L - 0.12, 2), width=round(2 * W - 0.12, 2), height=H), paint_default=[0.86, 0.85, 0.80])
    return kit

if __name__ == '__main__':
    repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../..'))
    vfin.reset(); kit = build()
    if 'preview' in sys.argv: vfin.preview(kit, '/tmp/drv', 'pre', 4.5, 1.5)
    else: vfin.finish(kit, repo, dict(dust=0.6, rust=0.6, bleach=0.5, mud=0.35, dust_rgb=(0.60, 0.50, 0.36), plate='Plate_Najd'), None, 4.5, 1.5, tag='final')
