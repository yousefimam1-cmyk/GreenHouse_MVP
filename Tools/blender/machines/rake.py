"""Two-rotor hay rake, 5 m, one windrow in the middle: trailed frame, rotors on their own small wheels, rotors lift for the road."""
from mkit import *
import mfin
RR, RX, RF = 1.28, 1.22, -2.55
def build():
    kit = implement('RakeRotor', model_en='Windrow 2', model_ar='سطر ٢', cls='two-rotor hay rake', tool='Mower', note='turns cut fodder into one windrow for the baler'); B = kit.part('Body'); drawbar(kit, -1.0, .16); AX = -4.55
    sweep(B, [(0, -.85, .60), (0, -1.5, .98), (0, AX, .92)], .13, .15, 'clay', .015); box(B, (0, RF + .05, .95), (.34, .30, .24), 'frame', .02); box(B, (0, AX, .80), (.22, .20, .30), 'frame', .02); box(B, (0, AX, .56), (1.9, .11, .11), 'frame', .012); box(B, (0, -3.55, 1.02), (.16, .46, .008), 'teal'); box(B, (0, -3.2, 1.0225), (.12, .12, .008), 'badge')
    for s, sd in ((1, 'L'), (-1, 'R')):
        n = 'Wheel_' + sd; sweep(B, [(s * .95, AX, .56), (s * .95, AX, .36)], .08, .08, 'frame', .01); wheel(kit, n, s * 1.10, AX, .36, .22, s, .19, 'steel', lugs=14, nuts=5, tread='road'); kit.parents[n] = 'Body'; kit.moves[n] = 'spin X'; guard(B, s * 1.10, AX, .36, .46, .26, 30, 150, 'teal'); box(B, (s * 1.0, AX, .72), (.05, .05, .24), 'frame'); farm_lugs(kit, n, s, 14)
        A = kit.part('RotorArm_' + sd, (s * .20, RF, .95), 'Body', 'lift Z ' + ('' if s < 0 else '-') + '70 (up)'); sweep(A, [(s * .20, RF, .95), (s * .80, RF, .98), (s * RX, RF, .72)], .10, .12, 'clay', .012); cyl(B, (s * .20, RF - .12, .95), (s * .20, RF + .12, .95), .045, 'steel', 12); ram(kit, 'Ram_Rotor_' + sd, (s * .10, RF + .22, 1.10), (s * .82, RF + .06, 1.05), .032, 'Body', 'RotorArm_' + sd)
        cyl(A, (s * RX, RF, .50), (s * RX, RF, .78), .15, 'frame', 20); cyl(A, (s * RX, RF, .78), (s * RX, RF, .84), .11, 'clay', 20)
        # rotor chassis with four small castor wheels
        for i, (dx, df) in enumerate(((.42, .38), (-.42, .38), (.42, -.38), (-.42, -.38))):
            c = (s * RX + dx, RF + df, .15); sweep(A, [(s * RX, RF, .52), (c[0], c[1], .42), (c[0] + .055, c[1], .16)], .04, .05, 'frame', .006); w = kit.part(f'Castor_{sd}{i + 1}', c, 'RotorArm_' + sd, 'spin X'); revolve(w, [(0, -.04), (.10, -.04), (.15, -.028), (.15, .028), (.10, .04), (0, .04)], 16, c, 'rubber', 'x', flip=True); cyl(w, (c[0] - .045, c[1], c[2]), (c[0] + .045, c[1], c[2]), .05, 'cream', 10)
        R = kit.part('Rotor_' + sd, (s * RX, RF, .62), 'RotorArm_' + sd, 'spin Y, ' + ('clockwise' if s > 0 else 'anticlockwise') + ' from above (throws to the middle)'); cyl(R, (s * RX, RF, .58), (s * RX, RF, .70), .24, 'cream', 24)
        for i in range(10):
            a = i * math.pi / 5 + (.31 if s < 0 else 0); q = lambda r, z, t=0: (s * RX + math.cos(a) * r - math.sin(a) * t, RF + math.sin(a) * r + math.cos(a) * t, z); sweep(R, [q(.18, .64), q(1.05, .52), q(RR - .04, .44)], .036, .036, 'galv', .004)
            for r in (.86, 1.00, 1.14, RR - .05):
                with detail(1 if r < 1.2 else 0): [tube(R, [q(r, .50 if r < 1.1 else .46, t), q(r + .01, .30, t * 1.4), q(r + .03, .035, t * 1.4 + s * .07)], .0065, 'steel', 5) for t in (-.035, .035)]
        tube(A, [(s * RX + math.cos(t) * (RR + .06) * s, RF + math.sin(t) * (RR + .06), .60) for t in frange(-1.2, 1.5, 9)], .018, 'clay', 8); [sweep(A, [(s * RX, RF, .80), (s * RX + math.cos(t) * (RR + .06) * s, RF + math.sin(t) * (RR + .06), .62)], .03, .03, 'clay', .004) for t in (-1.0, .15, 1.3)]; cyl(A, (s * (RX + RR + .06), RF + .12, .66), (s * (RX + RR + .06), RF - .12, .66), .035, 'hazard', 10)
    lamps(kit, .70, AX - .08, .60); width_marker(kit, 5.0, RF, 0); kit.col('Col_Body', (0, -2.6, .7), (.6, 4.4, .7)); kit.col('Col_Rotors', (0, RF, .45), (4.9, 2.5, .6)); kit.poses = {'folded': {'RotorArm_L': ('f', 72), 'RotorArm_R': ('f', -72)}, 'raised': {'RotorArm_L': ('f', 14), 'RotorArm_R': ('f', -14)}}
    def sc():
        import random; g = random.Random(3); p = Part('hay')
        for _ in range(3000): x, f, l = g.gauss(0, .30), g.uniform(-10, -2.7), g.uniform(.10, .28); a = g.uniform(0, 6.28); z = .02 + .30 * max(0, 1 - (x / .75) ** 2) * g.random(); plate3(p, [(x, f, z), (x + math.cos(a) * l, f + math.sin(a) * l, z + g.uniform(-.01, .08)), (x + math.cos(a) * l - .014, f + math.sin(a) * l + .014, z + .02)], .003, 'straw')
        extra_objects([p])
    kit.scene = sc; return kit
VIEWS = {'front': ('folded', (4.6, 4.6, 2.2), (0, -2.0, 1.25), 38, (-2.0, -.9, 0)), 'rear': ('raised', (4.4, -9.2, 2.6), (0, -2.6, .65), 36, (3.1, -2.0, 0)), 'work': (None, (-5.0, -8.6, 3.0), (0, -2.6, .3), 36, (-1.5, .3, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (2, 0, 0), 7000, 1800)
