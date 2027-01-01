"""Reversible mounted plough, 5 furrows x 0.48 m = 2.4 m. Two mirrored sets of bodies on one beam; the beam turns over 180 degrees."""
from mkit import *
import mfin
ZS, DEP, SP, FW = .82, .20, .80, .48
def body(p, x0, f0, up):
    m = lambda x, f, z: (x, f, 2 * ZS - z if up else z); S = lambda pts: [m(*q) for q in pts]; fx = lambda pts, k, **a: grid(p, [[V(*m(*q)) for q in r] for r in pts], k, c=m(x0 + .5, f0 - .6, .25), **a)
    def mb(s, t, o=0.0):
        bx, bf = lerp(x0 + .01, x0 - FW + .02, s), lerp(f0 + .42, f0 - .06, s); h = .16 + .44 * min(1, t * 1.02) * (.80 + .28 * s)
        return (bx - .06 * t * t - .26 * s * t ** 1.4 + o * .3, bf - .30 * t - .28 * s * t + .10 * s * t * t - o, -DEP + .035 + (h - .10) * t + .02 * s)
    N = frange(0, 1, 6); fx([[mb(s, t) for t in N] for s in N], 'soil'); fx([[mb(s, t, .012) for t in N] for s in N], 'frame', inside=True)
    e = [mb(s, 0) for s in (0, .33, .66, 1)]; plate3(p, S([e[0], e[3], (e[3][0] - .02, e[3][1] + .13, -DEP + .008), (e[0][0] + .01, e[0][1] + .17, -DEP)]), .014, 'steel', .003)
    plate3(p, S([(x0 + .012, f0 + .60, -DEP), (x0 - .06, f0 + .40, -DEP + .012), (x0 + .012, f0 + .28, -DEP + .05)]), .03, 'soil', .004)
    plate3(p, S([(x0 + .022, f0 + .35, -DEP + .02), (x0 + .022, f0 - .24, -DEP + .02), (x0 + .022, f0 - .24, -DEP + .15), (x0 + .022, f0 + .28, -DEP + .15)]), .016, 'soil', .003)     # landside
    with detail(1): plate3(p, S([(x0, f0 + .30, -DEP + .15), (x0, f0 - .06, -DEP + .15), (x0, f0 - .10, .44), (x0, f0 + .16, .44)]), .05, 'frame', .006)
    plate3(p, S([(x0, f0 + .16, .36), (x0, f0 - .10, .36), (x0, f0 - .06, ZS - .05), (x0, f0 + .10, ZS - .05)]), .04, 'clay', .008)
    with detail(2):
        for z in (.40, .47): cyl(p, m(x0 - .03, f0 + .03, z), m(x0 + .035, f0 + .03, z), .014, 'steel', 6)
        for s, t in ((.25, .35), (.3, .7), (.6, .5)): a = mb(s, t); cyl(p, m(*a), m(a[0] - .004, a[1] + .006, a[2] + .004), .012, 'steel', 6)
def build():
    kit = implement('PloughReversible', model_en='Turn 5', model_ar='قلّاب ٥', cls='reversible plough, 5 furrows', tool='Plough'); B = kit.part('Body'); hitch3(kit, HZ, 0)
    box(B, (0, -.16, HZ + .02), (.96, .10, .12), 'frame', .012); cyl(B, (0, -.12, ZS), (0, -.62, ZS), .12, 'clay', 20); cyl(B, (0, -.62, ZS), (0, -.66, ZS), .15, 'frame', 20); sweep(B, [(0, -.17, ZS + .58), (0, -.50, ZS + .10)], .07, .07, 'frame', .01)
    A = kit.part('Beam', (0, -.66, ZS), 'Body', 'turn over: Z 0..180 (raise the plough first)'); cyl(A, (0, -.66, ZS), (0, -.74, ZS), .15, 'clay', 20); box(A, (0, -.84, ZS), (.40, .24, .20), 'clay', .02)
    fs = [-1.20 - SP * i for i in range(5)]; xs = [FW * 2 - FW * i + FW / 2 for i in range(5)]; dx = FW / SP
    a, b = (xs[0] + .30 * dx, fs[0] + .34, ZS), (xs[4] - .55 * dx, fs[4] - .55, ZS); sweep(A, [a, b], .13, .13, 'clay', .014); sweep(A, [(0, -.84, ZS), (xs[1] + .05, fs[1] + .05, ZS)], .10, .10, 'clay', .012); sweep(A, [(.1, -.84, ZS), (xs[0] + .1, fs[0] + .22, ZS)], .10, .10, 'clay', .012)
    ram(kit, 'Ram_Width', (.05, -.92, ZS + .14), (xs[1] - .10, fs[1] + .10, ZS + .12), .035, 'Beam', 'Beam')
    for i in range(5):
        x0 = xs[i]; box(A, (x0 - .02, fs[i] + .02, ZS), (.13, .30, .16), 'frame', .012)
        for up in (False, True):
            body(A, x0, fs[i], up); z = lambda q: 2 * ZS - q if up else q
            if i == 4: d = kit.part('Coulter_' + ('Up' if up else 'Down'), (x0 + .05, fs[i] + .52, z(.06)), 'Beam', 'spin X'); disc(d, (x0 + .05, fs[i] + .52, z(.06)), .22, 'soil', .006, .0, 1, 28); cyl(d, (x0 + .01, fs[i] + .52, z(.06)), (x0 + .10, fs[i] + .52, z(.06)), .045, 'frame', 12); sweep(A, [(x0 + .10, fs[i] + .52, z(.06)), (x0 + .10, fs[i] + .46, z(.40)), (x0 + .02, fs[i] + .30, ZS)], .035, .05, 'frame', .006)
    wf, wx = fs[4] - .10, xs[4] - .62; sweep(A, [(xs[4] - .2, fs[4] - .2, ZS), (wx + .16, wf - .05, ZS)], .07, .07, 'frame', .01)
    w = kit.part('DepthWheel', (wx, wf - .35, .29), 'Beam', 'spin X; swings over with the beam'); revolve(w, [(.12, -.09), (.26, -.10), (.29, -.07), (.29, .07), (.26, .10), (.12, .09)], 28, (wx, wf - .35, .29), 'rubber', 'x', flip=True); cyl(w, (wx - .05, wf - .35, .29), (wx + .05, wf - .35, .29), .135, 'cream', 20); cyl(w, (wx - .085, wf - .35, .29), (wx + .085, wf - .35, .29), .05, 'frame', 12)
    with detail(2): [cyl(w, (wx - .062, wf - .35 + math.cos(a) * .085, .29 + math.sin(a) * .085), (wx + .062, wf - .35 + math.cos(a) * .085, .29 + math.sin(a) * .085), .011, 'steel', 6) for a in frange(0, 2 * math.pi, 5)[:-1]]
    sweep(A, [(wx + .16, wf - .05, ZS), (wx + .16, wf - .35, .29)], .05, .06, 'clay', .008); cyl(A, (wx + .18, wf - .35, .29), (wx, wf - .35, .29), .022, 'steel', 8); box(A, (xs[2] + .12, fs[2] + .20, ZS + .072), (.12, .12, .004), 'badge')
    width_marker(kit, 2.4, fs[2], 0); kit.col('Col_Body', (0, -2.6, .85), (2.6, 4.6, 1.3)); kit.scene = lambda: tilled(-1.75, .55, -9.5, -4.6, .075, .48, .03, 3)
    kit.poses = {'raised': {'Body': ('f', 0, (0, 0, .45))}, 'turning': {'Body': ('f', 0, (0, 0, .75)), 'Beam': ('f', 90)}}; return kit
VIEWS = {'front': ('raised', (5.6, 3.6, 2.0), (0, -2.4, .95), 46, (-2.2, -3.2, 0)), 'rear': ('turning', (5.6, -9.6, 2.2), (0, -2.4, 1.45), 44, (2.2, -1.6, 0)), 'work': (None, (-5.6, -7.2, 2.5), (0, -2.6, .45), 46, (1.9, -1.6, 0))}
if __name__ == '__main__': mfin.main(build, VIEWS, 0, (1.9, -.5, 0), 5000, 1500)
