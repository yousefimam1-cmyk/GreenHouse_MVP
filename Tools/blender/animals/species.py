"""The animals of Mazraa: proportions, anatomy and coats. Own designs from general anatomy, no reference model was copied."""
import numpy as np
from sculpt import *

def mix(a, b, t):
    t = np.clip(t, 0, 1)
    t = t[:, None] if np.ndim(t) else t
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t
def flat(P, c): return np.tile(np.array(c, float), (len(P), 1))

def quad(name, torso, tb, neck, nb, head, fore, hind, tail, jaw, eye, ear, limb, shoulder=1.0, k=0.05, size=1.0, hoof=True, toe=None):
    """fore / hind: joints [shoulder, elbow, knee, fetlock, toe] (x > 0). limb: (fore radii, hind radii)."""
    m = Model(name); m.meta['size'] = size
    B = m.bone
    zmid = torso[len(torso) // 2]; hz, cz = torso[2], torso[-3]
    B('body', (0, zmid[0], zmid[1]), (0, zmid[0], zmid[1] + .2 * size), None)
    B('hips', (0, hz[0] + hz[2] * .3, hz[1] + .3 * (zmid[1] - hz[1])), (0, hz[0], torso[0][1]), 'body')
    B('chest', (0, cz[0] + cz[2] * .2, cz[1] - .45 * (cz[1] - zmid[1])), (0, cz[0], torso[-1][1]), 'body')
    N = [np.array([0, q[0], q[1]]) for q in neck]; H = [np.array([0, q[0], q[1]]) for q in head]
    names = []; idx = nb
    for i in range(len(idx)):
        a = N[idx[i]]; b = N[idx[i + 1]] if i + 1 < len(idx) else H[0]
        n = 'neck%d' % (i + 1); names.append(n); B(n, a, b, 'chest' if i == 0 else names[i - 1])
    B('head', H[0], H[-1], names[-1])
    B('jaw', jaw[0], jaw[1], 'head')
    B('ear', ear[0], ear[1], 'head', side=True)
    for i in range(len(tail) - 1): B('tail%d' % (i + 1), tail[i][:3], tail[i + 1][:3], 'hips' if i == 0 else 'tail%d' % i)
    for tag, J, root in (('fore', fore, 'chest'), ('hind', hind, 'hips')):
        for i, q in enumerate('UMLH'): B(tag + q, J[i], J[i + 1], root if i == 0 else tag + 'UMLH'[i - 1], side=True)
    # torso, neck, head
    m.loft([('hips', tb[0]), ('body', tb[1]), ('chest', tb[2])], torso, k=k)
    m.loft([('chest', nb[0] - .5 if nb[0] == 0 else 0)] + [(n, idx[i] + .5) for i, n in enumerate(names)], neck, k=k)
    m.loft([('head', 0)], head, k=k * .6, power=2.2)
    m.cone('jaw', jaw[0], jaw[1], jaw[2], jaw[3], side=False, k=k * .5)
    # limbs
    fr, hr = limb; bone = 'UMLH'
    for tag, J, R in (('fore', fore, fr), ('hind', hind, hr)):
        J = [np.array(j, float) for j in J]
        m.cone(tag + 'U', J[0], J[1], R[0], R[1], k=k * 1.4 * shoulder, flat=.62)
        m.cone(tag + 'M', J[1], J[2], R[1] * .92, R[2], k=k * .9)
        m.cone(tag + 'M', J[1] + [0, -.0, -.01 * size], lerp(J[1], J[2], .55) + [0, 0, .012 * size], R[1] * .95, R[2] * .9, k=k * .6)
        m.cone(tag + 'L', J[2], J[3], R[2] * .98, R[3], k=k * .35)
        if tag == 'hind': m.cone(tag + 'L', J[2] + [0, .035 * size, -.03 * size], lerp(J[2], J[3], .35), R[2] * .55, R[3] * .7, k=k * .3)     # hock point and tendon
        else: m.cone(tag + 'L', J[2] + [0, 0, .004], J[2] + [0, -.03 * size, .006], R[2] * 1.12, R[2] * .95, k=k * .3)
        m.cone(tag + 'L', J[3] + [0, .01 * size, -.006 * size], J[3] + [0, -.015 * size, -.004 * size], R[3] * 1.28, R[3] * 1.05, k=k * .25)
        if hoof:
            t = J[4]; m.cone(tag + 'H', J[3], t + [0, R[4] * 1.1, -.01 * size], R[3] * .95, R[4] * .95, k=k * .2)
            m.cone(tag + 'H', t + [0, R[4] * .75, 0], t + [0, R[4] * .1, .012 * size], R[4] * .95, R[4] * 1.12, k=k * .12)
        else: toe(m, tag, J, R, k)
    ex, ey, ez, er = eye
    m.eye = (np.array([ex, ey, ez]), er)
    m.ground = 0.0
    return m

def paws(spread=1.0, n=4):
    def f(m, tag, J, R, k):
        t = J[4]; m.cone(tag + 'H', J[3], t + [0, R[4] * .8, -.2 * R[4]], R[3], R[4], k=k * .3)
        for i in range(n):
            a = (i - (n - 1) / 2) / (n / 2) * spread; m.cone(tag + 'H', t + [a * R[4] * .7, R[4] * .62, 0], t + [a * R[4] * .95, R[4] * .5, R[4] * (1.15 - .35 * abs(a))], R[4] * .5, R[4] * .42, k=k * .08)
    return f

def cloven(m, tag, J, R, k):
    t = J[4]; r = R[4]; s = m.meta['size']
    m.cone(tag + 'H', J[3], t + [0, r * 1.5, -.01 * s], R[3] * .95, r * .85, k=k * .2)
    for sg in (-1, 1): m.cone(tag + 'H', t + [sg * r * .45, r * .85, -r * .15], t + [sg * r * .42, r * .25, r * .75], r * .55, r * .5, k=k * .05)
    for sg in (-1, 1): m.cone(tag + 'H', J[3] + [sg * R[3] * .6, -.02 * s, -R[3] * .95], J[3] + [sg * R[3] * .6, -.045 * s, -R[3] * 1.15], R[3] * .32, R[3] * .22, k=k * .06)

def camel_foot(m, tag, J, R, k):
    t = J[4]; r = R[4]; m.cone(tag + 'H', J[3], t + [0, r * .7, -.02], R[3] * .95, r * .7, k=.03)
    for sg in (-1, 1): m.cone(tag + 'H', t + [sg * r * .42, r * .42, -r * .5], t + [sg * r * .5, r * .34, r * .8], r * .55, r * .42, k=.012)

def tailhair(m, pts, radii, k=.03, flat=.7):
    for i in range(len(pts) - 1):
        m.cone('tail%d' % (i + 1), pts[i], pts[i + 1], radii[i], radii[i + 1], side=False, k=k, flat=flat)

def ears(m, base, tip, width, cup=.45, droop=0., wd=(0, .2, 1), curl=0., thick=.008):
    p = leaf(base, tip, wd, width, 'earR', 'ear', cup=cup, droop=droop, curl=curl, thick=thick); m.extra += [p, mirror(p)]

# =====================================================================================================  equids
def equid(name, s=1.0, donkey=False):
    n = .0 if not donkey else 1.
    torso = [(1.14, -.78, .08, .07), (1.16, -.68, .24, .19), (1.13, -.48, .315, .255), (1.08, -.18, .31, .27, -.08), (1.055, .12, .335, .275, -.12), (1.07, .36, .335, .235, -.2), (1.07, .56, .28, .20), (1.06, .70, .15, .13)]
    if donkey:
        neck = [(1.16, .44, .29, .125), (1.27, .66, .21, .10), (1.38, .83, .16, .083), (1.49, .96, .13, .074), (1.56, 1.02, .10, .07)]
        head = [(1.56, 1.02, .095, .078), (1.51, 1.13, .12, .092), (1.42, 1.245, .105, .078), (1.31, 1.35, .083, .060), (1.225, 1.43, .075, .062), (1.18, 1.47, .045, .045)]
        jaw = ((0, 1.40, 1.09), (0, 1.17, 1.40), .055, .032); eye = (.069, 1.485, 1.175, .027); ear = ((.045, 1.62, 1.0), (.125, 1.90, .98))
    else:
        neck = [(1.17, .44, .33, .125), (1.33, .69, .245, .10), (1.51, .86, .185, .082), (1.67, .985, .145, .072), (1.78, 1.05, .105, .07)]
        head = [(1.78, 1.05, .092, .076), (1.72, 1.16, .122, .092), (1.615, 1.275, .105, .078), (1.49, 1.385, .078, .056), (1.40, 1.465, .068, .057), (1.355, 1.505, .042, .042)]
        jaw = ((0, 1.60, 1.12), (0, 1.345, 1.43), .055, .028); eye = (.069, 1.69, 1.205, .026); ear = ((.045, 1.855, 1.03), (.075, 2.02, 1.045))
    fore = [(.15, 1.10, .53), (.165, .84, .40), (.15, .47, .45), (.148, .14, .445), (.148, 0, .49)]
    hind = [(.14, 1.17, -.46), (.18, .84, -.33), (.15, .52, -.63), (.148, .145, -.585), (.148, 0, -.535)]
    tail = [(0, 1.33, -.74), (0, 1.12, -.86), (0, .82, -.89), (0, .5, -.88)]
    m = quad(name, torso, (1.5, 3.4, 5.6), neck, [0, 1, 3], head, fore, hind, tail, jaw, eye, ear, ((.19, .088, .054, .037, .05), (.215, .115, .058, .040, .05)), k=.06)
    m.cone('hindU', (.13, 1.12, -.58), (.165, .82, -.52), .17, .085, k=.08, flat=.6)        # hamstring
    m.cone('hindM', (.17, .86, -.40), (.155, .62, -.56), .10, .05, k=.05)                    # gaskin
    m.cone('chest', (0, 1.30, .30), (0, 1.36, .12), .10, .07, side=False, k=.10)             # withers
    m.cone('chest', (.07, .98, .62), (.08, .86, .52), .10, .07, k=.05)                       # breast
    m.cone('head', (.045, head[1][0] - .055, head[1][1] - .01), (.04, head[2][0] - .035, head[2][1] - .03), .058, .03, k=.03)     # cheek
    ez = np.array(eye[:3]); m.cone('head', ez + [-.018, .012, -.01], ez + [-.03, .0, .05], .03, .018, k=.025)                    # brow
    q = np.array([0, head[4][0], head[4][1]]); m.cut(q + [.052, .02, .03], q + [.05, .036, .012], .012, .008, k=.012)            # nostril
    m.cut((0, jaw[1][0 + 1] + .038, jaw[1][2] + .05), (.06, jaw[1][1] + .058, jaw[1][2] - .03), .0045, .003, k=.008)             # mouth
    if donkey: tailhair(m, tail, (.035, .025, .02, .045), k=.02, flat=1); ears(m, ear[0], ear[1], .10, cup=.6, wd=(.55, 0, -.4))
    else: tailhair(m, [tail[0], (0, 1.13, -.88), (0, .82, -.92), (0, .42, -.89)], (.045, .075, .085, .035), k=.03); ears(m, ear[0], ear[1], .075, cup=.6, wd=(.6, 0, -.35))
    # mane
    top = [lerp(np.array([0, q[0], q[1]]), np.array([0, q[0], q[1]]), 0) for q in neck]
    c, _ = catmull(neck, 4); d = np.gradient(c[:, :2], axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True)
    crest = np.stack([0 * c[:, 0], c[:, 0] + d[:, 1] * c[:, 2], c[:, 1] - d[:, 0] * c[:, 2]], 1)[5:]
    m.crest = crest
    hts = .055 if donkey else .05
    for i in range(0, len(crest) - 1, 2):
        nb = 'neck%d' % (1 + min(2, int(3 * i / len(crest)))); a, b = crest[i], crest[min(i + 2, len(crest) - 1)]
        if donkey: m.cone(nb, a + [0, .012, -.012], b + [0, .012, -.012], .03, .03, side=False, k=.02, flat=.5)
        else:
            m.cone(nb, a, b, .035, .035, side=False, k=.02, flat=.8)
            m.extra.append(leaf(a + [.012, .03, 0], a + [.105, -.17, .03], (0, .5, .9), .15, nb, 'mane', cup=.1, thick=.012, curl=-.25))
    if not donkey: m.extra.append(leaf(crest[-1] + [0, .03, .0], crest[-1] + [.01, -.10, .16], (1, 0, 0), .07, 'head', 'mane', cup=.3, thick=.012, curl=.2))
    def coat(P, N, W, tag, rnd):
        dark = np.array([.075, .055, .045])
        if donkey:
            base = mix([.47, .43, .39], [.40, .36, .325], fbm(P, 3, 5)); pale = [.80, .77, .72]
            c = mix(base, pale, sstep(.86, .72, P[:, 1]) * (np.abs(P[:, 2]) < .62) * sstep(.95, .8, P[:, 1]) * .9)                 # pale belly
            legs = sum(W[k] for k in W if k[:4] in ('fore', 'hind')); c = mix(c, [.62, .58, .53], legs * sstep(.8, .5, P[:, 1]) * .8)
            h = W['head'] + W['jaw']; mz = sstep(1.30, 1.36, P[:, 2]); c = mix(c, pale, h * mz); c = mix(c, [.25, .22, .21], h * sstep(1.415, 1.46, P[:, 2]) * .8)
            er = np.linalg.norm(P * [np.sign(P[:, 0]).mean() * 0 + 1, 1, 1] - np.stack([np.sign(P[:, 0]) * m.eye[0][0], 0 * P[:, 0] + m.eye[0][1], 0 * P[:, 0] + m.eye[0][2]], 1), axis=1); c = mix(c, pale, sstep(.075, .045, er))
            cross = sstep(.03, .012, np.abs(P[:, 0])) * (N[:, 1] > .2) * (W['body'] + W['hips'] + W['chest']); cross = np.maximum(cross, sstep(.028, .012, np.abs(P[:, 2] - .36)) * sstep(1.0, 1.12, P[:, 1]) * (P[:, 2] < .6)); c = mix(c, dark * 2.2, cross * .85)
            nk = sum(W[k] for k in W if k.startswith('neck')); c = mix(c, dark * 2, nk * sstep(.03, .015, np.abs(P[:, 0])) * (N[:, 1] > .1))
            c = mix(c, dark * 1.6, W['tail3'] * .9)
        else:
            base = mix([.40, .20, .095], [.31, .145, .065], fbm(P, 2.5, 5)); c = mix(base, [.47, .27, .14], sstep(.95, .75, P[:, 1]) * .4)
            legs = sum(W[k] for k in W if k[:4] in ('fore', 'hind')); c = mix(c, dark, legs * sstep(.62, .42, P[:, 1] + .06 * fbm(P, 14, 2)))
            h = W['head'] + W['jaw']; c = mix(c, dark * 1.8, h * sstep(1.40, 1.47, P[:, 2])); c = mix(c, [.92, .89, .85], h * sstep(.022, .012, np.abs(P[:, 0]) + .012 * (fbm(P, 30, 4) - .5) + .05 * np.abs(P[:, 2] - 1.24)) * (N[:, 2] > .15) * (P[:, 2] < 1.40) * (P[:, 2] > 1.13))
            c = mix(c, dark, W['tail1'] * .7 + W['tail2'] + W['tail3'])
            hl = sum(W.get(k, 0) for k in ('hindLL', 'hindHL')); c = mix(c, [.88, .85, .8], hl * sstep(.27, .22, P[:, 1] + .04 * fbm(P, 20, 9)))
        if tag == 'mane': c = mix(flat(P, dark), dark * 1.9, fbm(P, 30, 3))
        c = mix(c, [.16, .13, .115], sstep(.052, .044, P[:, 1] + .3 * np.maximum(0, .0)))
        return c
    m.coat = coat; m.fur = (.0045 if donkey else .0022, 260); m.legs_len = 1.1
    if donkey: scale(m, .77)
    return m

def scale(m, s):
    """Uniform rescale of a finished sculpt."""
    old_sdf, old_w, old_coat = m.sdf, m.weights, m.coat
    m.sdf = lambda P: old_sdf(P / s) * s
    m.weights = lambda P, soft: old_w(P / s, soft)
    m.coat = lambda P, N, W, tag, rnd: old_coat(P / s, N, W, tag, rnd)
    m.bones = {k: (a * s, b * s, p) for k, (a, b, p) in m.bones.items()}
    m.extra = [(V * s, F, b, t) for V, F, b, t in m.extra]
    m.eye = (m.eye[0] * s, m.eye[1] * s); m.meta['size'] = m.meta.get('size', 1) * s

# =====================================================================================================  camel
def camel():
    torso = [(1.36, -.72, .07, .06), (1.38, -.64, .20, .15), (1.37, -.46, .27, .21), (1.36, -.2, .30, .265, .05), (1.32, .1, .36, .30, 0), (1.29, .38, .38, .285, -.1), (1.28, .58, .33, .22), (1.28, .72, .18, .13)]
    neck = [(1.27, .55, .24, .125), (1.16, .80, .165, .095), (1.17, 1.05, .125, .078), (1.36, 1.27, .10, .068), (1.63, 1.38, .088, .062), (1.88, 1.42, .08, .06), (2.02, 1.45, .07, .06)]
    head = [(2.04, 1.44, .075, .066), (2.05, 1.54, .098, .08), (2.005, 1.66, .085, .066), (1.95, 1.77, .067, .052), (1.915, 1.85, .064, .054), (1.89, 1.90, .04, .038)]
    jaw = ((0, 1.965, 1.52), (0, 1.855, 1.80), .05, .03)
    eye = (.066, 2.085, 1.605, .026); ear = ((.055, 2.10, 1.47), (.115, 2.165, 1.415))
    fore = [(.15, 1.28, .50), (.165, 1.0, .42), (.145, .55, .455), (.14, .13, .445), (.14, 0, .50)]
    hind = [(.13, 1.38, -.42), (.165, 1.0, -.32), (.14, .60, -.60), (.135, .14, -.56), (.135, 0, -.50)]
    tail = [(0, 1.46, -.70), (0, 1.25, -.79), (0, 1.02, -.81), (0, .82, -.81)]
    m = quad('camel', torso, (1.4, 3.3, 5.6), neck, [0, 2, 4], head, fore, hind, tail, jaw, eye, ear,
             ((.17, .088, .062, .044, .085), (.175, .095, .056, .043, .08)), k=.06, hoof=False, toe=camel_foot)
    m.loft([('body', 0)], [(1.56, -.42, .06, .12), (1.65, -.24, .16, .17, -.35), (1.745, -.05, .265, .175, -.45), (1.70, .12, .22, .17, -.4), (1.60, .30, .12, .14, -.2), (1.54, .42, .05, .10)], k=.16)     # hump
    m.cone('hindU', (.10, 1.33, -.52), (.145, 1.0, -.46), .13, .075, k=.07, flat=.6)
    m.cone('hindM', (.16, 1.0, -.36), (.145, .74, -.52), .08, .045, k=.05)
    m.cone('chest', (0, .93, .42), (0, .95, .36), .085, .08, side=False, k=.04)                # chest pad
    m.cone('foreL', (.147, .55, .475), (.147, .53, .475), .068, .062, k=.02)                    # knee pad
    e = np.array(eye[:3]); m.cone('head', e + [-.016, .018, -.012], e + [-.022, .012, .035], .030, .022, k=.02)     # heavy brow
    m.cone('head', (.03, 1.925, 1.86), (.028, 1.90, 1.885), .036, .03, k=.012)                  # split upper lip
    m.cone('head', (0, 2.10, 1.50), (0, 2.09, 1.46), .05, .045, side=False, k=.03)
    m.cone('jaw', (0, 1.865, 1.80), (0, 1.845, 1.835), .034, .03, side=False, k=.015)           # hanging lower lip
    m.cut((.030, 1.955, 1.855), (.043, 1.945, 1.80), .0065, .005, k=.012); m.cut((0, 1.895, 1.90), (.055, 1.905, 1.77), .0045, .003, k=.008); m.cut((0, 1.95, 1.92), (0, 1.90, 1.93), .006, .005, k=.01)
    tailhair(m, tail, (.03, .022, .03, .02), k=.02, flat=1)
    ears(m, ear[0], ear[1], .062, cup=.65, wd=(.45, .2, .8))
    # woolly shoulders, hump and throat
    c, _ = catmull(neck, 5)
    def disp(P):
        hump = sstep(1.62, 1.85, P[:, 1]) * (np.abs(P[:, 2]) < .5); thr = sstep(.45, .7, P[:, 2]) * sstep(1.5, 1.3, P[:, 2]) * sstep(1.25, 1.05, P[:, 1]) * (P[:, 1] > .8)
        sh = sstep(.2, .4, P[:, 2]) * sstep(.75, .55, P[:, 2]) * sstep(1.35, 1.5, P[:, 1])
        w = np.maximum(np.maximum(hump, thr * 1.2), sh)
        return w * (.022 * fbm(P * [1, .5, 1], 22, 3) + .006) if w.max() > 0 else 0 * w
    m.meta['disp'] = disp
    def coat(P, N, W, tag, rnd):
        base = mix([.70, .52, .335], [.61, .435, .265], fbm(P, 2.6, 5)); wool = sstep(1.62, 1.86, P[:, 1]) * (np.abs(P[:, 2]) < .55)
        c = mix(base, [.47, .315, .18], wool * .75); nk = sum(W[k] for k in W if k.startswith('neck'))
        c = mix(c, [.50, .34, .20], nk * sstep(.0, -.7, N[:, 1]) * .7); c = mix(c, [.80, .655, .47], sstep(1.12, .95, P[:, 1]) * (np.abs(P[:, 2]) < .45) * .7)
        legs = sum(W[k] for k in W if k[:4] in ('fore', 'hind')); c = mix(c, [.76, .60, .42], legs * sstep(.95, .4, P[:, 1]) * .8)
        pad = np.maximum(sstep(.095, .065, np.linalg.norm(P - [0, .92, .40], axis=1)), sstep(.075, .05, np.linalg.norm(np.stack([np.abs(P[:, 0]) - .147, P[:, 1] - .53, P[:, 2] - .53], 1), axis=1))); c = mix(c, [.30, .235, .185], pad * .85)
        c = mix(c, [.33, .27, .22], sstep(.045, .02, P[:, 1])); h = W['head'] + W['jaw']; c = mix(c, [.78, .64, .48], h * sstep(1.70, 1.84, P[:, 2]) * .7)
        c = mix(c, [.38, .25, .15], W['tail3'] * .9); c = mix(c, [.47, .31, .18], h * sstep(2.09, 2.13, P[:, 1]) * .7)
        return c
    m.coat = coat; m.fur = (.005, 190); return m

# =====================================================================================================  cattle
def bovine(name, buffalo=False):
    if not buffalo:
        torso = [(1.13, -.80, .09, .09), (1.13, -.70, .23, .20), (1.09, -.50, .30, .27), (1.03, -.2, .345, .30, -.15), (.99, .1, .375, .31, -.18), (1.0, .36, .365, .265, -.2), (1.02, .58, .32, .20), (1.03, .73, .19, .13)]
        neck = [(1.06, .50, .31, .13), (1.10, .72, .245, .11), (1.17, .90, .19, .095), (1.23, 1.02, .145, .09)]
        head = [(1.255, 1.0, .10, .098), (1.225, 1.10, .125, .108), (1.13, 1.23, .108, .088), (1.02, 1.345, .088, .073), (.95, 1.415, .082, .078), (.915, 1.455, .05, .058)]
        jaw = ((0, 1.09, 1.07), (0, .905, 1.37), .055, .035); eye = (.094, 1.225, 1.145, .028); ear = ((.10, 1.27, 1.03), (.285, 1.245, .99))
    else:
        torso = [(1.07, -.86, .09, .10), (1.09, -.75, .24, .22), (1.05, -.52, .32, .31), (.99, -.2, .375, .355, -.15), (.965, .12, .40, .36, -.15), (.98, .40, .385, .30, -.2), (1.0, .62, .34, .23), (1.02, .78, .21, .15)]
        neck = [(1.04, .54, .32, .155), (1.09, .76, .255, .13), (1.15, .94, .20, .11), (1.19, 1.05, .155, .10)]
        head = [(1.215, 1.03, .11, .105), (1.205, 1.13, .13, .112), (1.13, 1.27, .112, .095), (1.045, 1.40, .092, .08), (.985, 1.48, .086, .085), (.955, 1.52, .052, .062)]
        jaw = ((0, 1.05, 1.12), (0, .93, 1.42), .058, .038); eye = (.097, 1.215, 1.185, .027); ear = ((.105, 1.20, 1.05), (.30, 1.13, 1.0))
    q = 1.0 if not buffalo else 1.04
    fore = [(.17, 1.0, .54), (.185, .74, .42), (.165, .41, .46), (.16, .125, .45), (.16, 0, .485)]
    hind = [(.16, 1.12, -.50), (.21, .76, -.38), (.17, .49, -.64), (.165, .13, -.60), (.165, 0, -.56)]
    tail = [(0, 1.27 if not buffalo else 1.2, -.80), (0, 1.02, -.90), (0, .74, -.91), (0, .48, -.90)]
    r = 1.0 if not buffalo else 1.14
    m = quad(name, torso, (1.5, 3.4, 5.6), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.19 * r, .098 * r, .062 * r, .046 * r, .062 * r), (.21 * r, .115 * r, .066 * r, .048 * r, .062 * r)), k=.06, hoof=False, toe=cloven)
    m.cone('hips', (.15, 1.30 if not buffalo else 1.25, -.44), (.10, 1.27 if not buffalo else 1.22, -.30), .055, .05, k=.08); m.cone('hips', (.09, 1.22 if not buffalo else 1.17, -.76), (.09, 1.17, -.70), .045, .04, k=.06)   # hip and pin bones
    m.cone('hindU', (.13, 1.05, -.64), (.17, .78, -.54), .14, .08, k=.08, flat=.7); m.cone('hindM', (.19, .78, -.44), (.175, .58, -.58), .085, .05, k=.05)
    m.cone('chest', (0, 1.30, .36), (0, 1.29, .10), .08, .07, side=False, k=.10)
    m.cone('neck1', (0, .82, .60), (0, .80, .74), .075, .05, side=False, k=.10, flat=.5); m.cone('neck2', (0, .80, .74), (0, .98, .98), .05, .025, side=False, k=.09, flat=.4)     # dewlap
    if not buffalo:
        m.cone('hips', (.045, .66, -.42), (.045, .70, -.28), .11, .09, k=.06)                       # udder
        for z in (-.46, -.34): m.cone('hips', (.06, .57, z), (.062, .515, z), .02, .013, k=.015)
    e = np.array(eye[:3]); m.cone('head', e + [-.022, .02, -.015], e + [-.03, .012, .04], .034, .024, k=.03)
    z = np.array([0, head[4][0], head[4][1]]); m.cone('head', z + [.03, .02, .028], z + [.035, -.01, .03], .045, .04, k=.03)                                # broad wet nose
    m.cut(z + [.045, .03, .062], z + [.062, .036, .03], .012, .009, k=.01); m.cut((0, jaw[1][1] + .05, jaw[1][2] + .10), (.07, jaw[1][1] + .065, jaw[1][2] - .02), .005, .003, k=.008)
    m.cone('head', (0, head[0][0] + .085, head[0][1] + .0), (.05, head[0][0] + .075, head[0][1] + .01), .045, .04, k=.03)
    tailhair(m, tail, (.032, .022, .02, .045), k=.02, flat=1)
    if buffalo:
        p = [(.075, 1.29, 1.05), (.17, 1.32, 1.0), (.27, 1.30, .90), (.33, 1.30, .76), (.32, 1.35, .64), (.26, 1.41, .60)]; R = [.045, .043, .037, .03, .02, .006]; h = tube(catmull(p, 3)[0], np.interp(np.arange(16) / 3, range(6), R), 'head', 'horn', n=8, flat=.6)
        ears(m, ear[0], ear[1], .13, cup=.4, droop=.12, wd=(0, .55, .6))
    else:
        p = [(.075, 1.33, 1.02), (.14, 1.365, 1.03), (.19, 1.42, 1.055), (.195, 1.475, 1.075)]; R = [.028, .025, .018, .006]; h = tube(catmull(p, 3)[0], np.interp(np.arange(10) / 3, range(4), R), 'head', 'horn', n=8)
        ears(m, ear[0], ear[1], .115, cup=.45, droop=.05, wd=(0, .6, .5))
    m.extra += [h, mirror(h)]
    def coat(P, N, W, tag, rnd):
        nose = sstep(head[4][1] - .02, head[4][1] + .035, P[:, 2] + .25 * (P[:, 1] - head[4][0])) * (W['head'] + W['jaw'] * .5); hoof = sstep(.075, .062, P[:, 1])
        if tag == 'horn':
            t = np.clip((np.abs(P[:, 0]) - .07) / .2, 0, 1); return mix(flat(P, [.62, .56, .46] if not buffalo else [.17, .16, .155]), [.16, .14, .13] if not buffalo else [.10, .095, .09], t * .9) * (1 - .15 * (np.sin(P[:, 0] * 260) > .5))[:, None]
        if buffalo:
            c = mix([.135, .125, .12], [.20, .18, .165], fbm(P, 4, 5)); c = mix(c, [.33, .285, .235], sstep(.55, .75, fbm(P, 2.2, 8)) * .35 + sstep(.72, .5, P[:, 1]) * .25)       # drying mud
            c = mix(c, [.30, .25, .225], sstep(.05, .0, np.abs(P[:, 1] - .30)) * .3); c = mix(c, [.075, .07, .07], nose); return mix(c, [.09, .085, .08], hoof)
        if rnd == 'holstein':
            f = fbm(P * [1.35, 1, 1] + [7.3, 1.1, 2.2], 2.1, 11, 2) + .06 * (fbm(P, 9, 2) - .5); blk = sstep(.485, .50, f); c = mix(flat(P, [.90, .875, .83]), [.065, .058, .055], blk)
            h = W['head'] + W['jaw']; c = mix(c, [.065, .058, .055], h * sstep(.045, .055, np.abs(P[:, 0]) + .02 * fbm(P, 12, 1))); c = mix(c, [.90, .875, .83], sum(W[k] for k in W if k[4:5] in 'LH' and k[:4] in ('fore', 'hind')) * sstep(.5, .4, P[:, 1])); c = mix(c, [.88, .86, .82], W['tail3']); ns = [.52, .38, .35]
        else:
            c = mix([.56, .335, .175], [.46, .255, .125], fbm(P, 2.5, 5)); c = mix(c, [.70, .50, .32], sstep(.85, .68, P[:, 1]) * .6); h = W['head'] + W['jaw']; c = mix(c, [.33, .18, .095], sum(W[k] for k in W if k.startswith('neck')) * .5 + W['chest'] * sstep(1.0, .8, P[:, 1]) * .4)
            c = mix(c, [.78, .64, .48], h * sstep(head[4][1] - .09, head[4][1] - .03, P[:, 2])); c = mix(c, [.16, .10, .07], W['tail3']); ns = [.17, .13, .12]
        ud = sstep(.76, .68, P[:, 1]) * (np.abs(P[:, 2] + .37) < .17) * (np.abs(P[:, 0]) < .135); c = mix(c, [.80, .60, .53], ud); c = mix(c, ns, nose); return mix(c, [.17, .145, .125], hoof)
    m.coat = coat; m.fur = (.0025 if not buffalo else .003, 240); m.variants = ['baladi', 'holstein'] if not buffalo else ['']; return m

# =====================================================================================================  sheep and goat
def sheep():
    """Najdi type: tall, long black fleece that turns brown at the tips, white long head with a bowed nose, drooping ears."""
    torso = [(.70, -.44, .08, .09), (.71, -.38, .18, .17), (.69, -.26, .225, .21), (.665, -.08, .245, .225, -.1), (.655, .10, .25, .22, -.1), (.665, .25, .235, .19), (.68, .36, .18, .14), (.69, .43, .10, .09)]
    neck = [(.70, .27, .20, .13), (.78, .40, .155, .105), (.88, .49, .115, .082), (.965, .55, .08, .066)]
    head = [(.985, .55, .066, .058), (.985, .62, .080, .062), (.945, .70, .073, .05), (.885, .775, .055, .040), (.84, .82, .045, .036), (.82, .84, .026, .026)]
    jaw = ((0, .915, .60), (0, .83, .775), .034, .02); eye = (.052, .985, .655, .0165); ear = ((.055, .995, .575), (.125, .85, .60))
    fore = [(.10, .68, .28), (.105, .52, .23), (.095, .305, .25), (.09, .095, .245), (.09, 0, .275)]
    hind = [(.09, .74, -.27), (.12, .52, -.20), (.095, .345, -.34), (.09, .10, -.32), (.09, 0, -.29)]
    tail = [(0, .80, -.43), (0, .64, -.505), (0, .46, -.515), (0, .28, -.50)]
    m = quad('sheep', torso, (1.4, 3.4, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.12, .068, .034, .025, .032), (.13, .078, .034, .025, .032)), k=.04, size=.55, hoof=False, toe=cloven)
    tailhair(m, tail, (.055, .075, .07, .03), k=.03, flat=.8)
    m.cone('head', (.02, .955, .72), (.018, .915, .765), .035, .025, k=.03)
    m.cut((.024, .85, .845), (.033, .858, .82), .006, .004, k=.007); m.cut((0, .826, .84), (.04, .843, .76), .003, .002, k=.005)
    ears(m, ear[0], ear[1], .065, cup=.35, droop=.05, wd=(0.1, .1, 1), thick=.007)
    def fl(P):
        return sstep(.44, .56, P[:, 1]) * sstep(.60, .50, P[:, 2]) * np.where(P[:, 2] > .42, sstep(1.0, .9, P[:, 1]), 1)
    def disp(P):
        w = fl(P); q = P * [1.0, .45, 1.0]
        v = noise(q, 44, 3) * .55 + noise(q, 92, 4) * .45; return w * (.014 + .036 * v**1.2)
    m.meta['disp'] = disp
    def coat(P, N, W, tag, rnd):
        w = np.maximum(fl(P), W['tail1'] + W['tail2'] + W['tail3']); lock = noise(P * [1, .45, 1], 44, 3) * .55 + noise(P * [1, .45, 1], 92, 4) * .45
        if rnd == 'white': fle = mix([.62, .54, .43], [.90, .86, .77], sstep(.25, .7, lock)); face = flat(P, [.86, .81, .73]); leg = [.82, .76, .67]
        else: fle = mix([.060, .048, .042], [.185, .125, .085], sstep(.42, .85, lock) * sstep(.45, .8, P[:, 1])); face = flat(P, [.88, .85, .80]); leg = [.10, .08, .07]
        if rnd != 'white': face = mix(face, [.12, .09, .08], sstep(.60, .565, P[:, 2] + .15 * (P[:, 1] - .95) + .03 * (fbm(P, 16, 2) - .5)) * .95)
        c = mix(face, leg, sum(W[k] for k in W if k[:4] in ('fore', 'hind'))); c = mix(c, fle, w); h = W['head'] + W['jaw']
        e2 = np.linalg.norm(np.stack([np.abs(P[:, 0]), P[:, 1], P[:, 2]], 1) - m.eye[0], axis=1); c = mix(c, [.62, .53, .46], h * sstep(.075, .03, e2) * .55 * (1 - w)); c = mix(c, [.12, .09, .08], h * sstep(.0245, .0185, e2))
        c = mix(c, [.70, .60, .53], h * sstep(.74, .82, P[:, 2]) * .6); c = mix(c, [.66, .57, .50], (W['jaw'] * .5 + h * sstep(-.1, -.8, N[:, 1]) * .5) * (1 - w)); c = c * (1 - .10 * (h * (1 - w) * fbm(P, 60, 12))[:, None])
        c = mix(c, [.44, .32, .29], h * sstep(.826, .838, P[:, 2])); return mix(c, [.14, .12, .11], sstep(.034, .027, P[:, 1]))
    m.coat = coat; m.fur = (.004, 330); m.iris = [.42, .29, .11]; m.bar = True; m.variants = ['najdi', 'white']; return m

def goat():
    """Ardi type: black, long silky hair, very long drooping ears, thin backswept horns."""
    torso = [(.70, -.41, .07, .07), (.71, -.35, .15, .13), (.69, -.23, .185, .165), (.66, -.06, .205, .185, -.2), (.655, .10, .205, .175, -.15), (.67, .24, .195, .145), (.69, .34, .15, .105), (.70, .40, .08, .07)]
    neck = [(.72, .26, .165, .085), (.81, .37, .125, .072), (.91, .445, .092, .06), (1.0, .50, .068, .054)]
    head = [(1.02, .495, .058, .052), (1.02, .56, .072, .056), (.975, .635, .065, .046), (.92, .71, .049, .036), (.885, .755, .041, .034), (.868, .775, .024, .024)]
    jaw = ((0, .955, .545), (0, .872, .72), .03, .019); eye = (.047, 1.02, .595, .016); ear = ((.05, 1.03, .52), (.115, .81, .56))
    fore = [(.085, .70, .26), (.09, .53, .21), (.08, .315, .23), (.077, .095, .225), (.077, 0, .255)]
    hind = [(.08, .75, -.25), (.10, .53, -.18), (.082, .355, -.325), (.078, .10, -.305), (.078, 0, -.275)]
    tail = [(0, .82, -.40), (0, .87, -.455), (0, .87, -.51)]
    m = quad('goat', torso, (1.4, 3.4, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.105, .056, .031, .023, .029), (.11, .064, .032, .023, .029)), k=.035, size=.5, hoof=False, toe=cloven)
    tailhair(m, tail, (.035, .035, .02), k=.02, flat=1)
    m.cut((.022, .895, .778), (.03, .90, .755), .0055, .004, k=.007); m.cut((0, .872, .775), (.036, .886, .70), .003, .002, k=.005)
    m.cone('jaw', (0, .87, .70), (0, .795, .695), .022, .005, side=False, k=.012)                # beard
    ears(m, ear[0], ear[1], .078, cup=.35, droop=.03, wd=(.15, .1, 1), thick=.007)
    p = [(.028, 1.075, .53), (.04, 1.15, .495), (.065, 1.20, .43), (.10, 1.215, .36), (.13, 1.20, .30)]; h = tube(catmull(p, 3)[0], np.interp(np.arange(13) / 3, range(5), [.018, .016, .013, .009, .003]), 'head', 'horn', n=8, flat=1.5); m.extra += [h, mirror(h)]
    def hair(P): return sstep(.33, .52, P[:, 1]) * sstep(.56, .46, P[:, 2]) * np.where(P[:, 2] > .4, sstep(1.0, .88, P[:, 1]), 1)
    def disp(P):
        w = hair(P); q = P * [1, .22, 1]; low = sstep(.72, .5, P[:, 1]); return w * (.004 + (.022 + .025 * low) * (noise(q, 60, 3) * .6 + noise(q, 120, 4) * .4)**1.4)
    m.meta['disp'] = disp
    def coat(P, N, W, tag, rnd):
        if tag == 'horn': return mix(flat(P, [.33, .29, .25]), [.13, .11, .10], sstep(.45, .3, P[:, 2])) * (.86 + .14 * np.sin(np.linalg.norm(P - [0, 1.05, .52], axis=1) * 420))[:, None]
        l = noise(P * [1, .22, 1], 60, 3) * .6 + noise(P * [1, .22, 1], 120, 4) * .4
        if rnd == 'brown': c = mix([.27, .155, .085], [.45, .28, .16], sstep(.3, .8, l)); lo = [.10, .07, .05]
        else: c = mix([.055, .047, .045], [.175, .145, .128], sstep(.4, .9, l)); lo = [.05, .042, .04]
        legs = sum(W[k] for k in W if k[:4] in ('fore', 'hind')); c = mix(c, lo, legs * .7); h = W['head'] + W['jaw']; c = mix(c, [.20, .165, .15], h * sstep(.75, .775, P[:, 2]))
        if tag == 'ear': c = mix(c, [.52, .50, .48], sstep(.45, .7, fbm(P, 26, 6)) * .55)              # Ardi ears are often roan
        return mix(c, [.12, .10, .09], sstep(.032, .025, P[:, 1]))
    m.coat = coat; m.fur = (.004, 330); m.iris = [.62, .44, .14]; m.bar = True; m.variants = ['ardi', 'brown']; return m

# =====================================================================================================  dog, fox, cat
def canid(name, fox=False):
    s = 1.0
    if not fox:   # saluki
        torso = [(.60, -.33, .05, .05), (.61, -.28, .105, .085), (.595, -.18, .115, .095), (.58, -.04, .105, .09), (.545, .09, .15, .10, -.1), (.54, .20, .165, .095, -.1), (.56, .29, .13, .08), (.57, .35, .07, .055)]
        neck = [(.62, .24, .115, .06), (.71, .33, .078, .05), (.79, .38, .062, .045), (.855, .415, .05, .042)]
        head = [(.87, .41, .045, .042), (.875, .455, .052, .046), (.85, .52, .042, .034), (.822, .59, .031, .023), (.805, .645, .025, .019), (.80, .665, .014, .013)]
        jaw = ((0, .835, .46), (0, .785, .625), .02, .011); eye = (.0335, .88, .492, .0098); ear = ((.036, .902, .432), (.066, .785, .452))
        fore = [(.055, .60, .22), (.06, .455, .165), (.055, .24, .19), (.053, .07, .185), (.053, 0, .205)]
        hind = [(.055, .63, -.19), (.07, .45, -.11), (.055, .245, -.29), (.053, .065, -.265), (.053, 0, -.24)]
        tail = [(0, .635, -.315), (0, .52, -.375), (0, .40, -.42), (0, .31, -.485), (0, .30, -.57)]; limb = ((.072, .036, .021, .016, .021), (.082, .044, .02, .016, .021)); tr = (.017, .014, .018, .021, .007)
        ew, eh, sz, kk = .066, .02, .42, .026
    else:
        torso = [(.265, -.18, .03, .03), (.27, -.15, .065, .055), (.265, -.09, .078, .066), (.26, 0, .076, .066), (.255, .07, .08, .066), (.258, .125, .076, .058), (.265, .165, .055, .045), (.27, .19, .03, .03)]
        neck = [(.28, .125, .066, .05), (.315, .17, .058, .048), (.345, .20, .05, .046), (.365, .215, .042, .042)]
        head = [(.37, .215, .038, .042), (.372, .245, .042, .05), (.358, .285, .031, .034), (.343, .325, .018, .017), (.335, .355, .0135, .012), (.333, .366, .008, .008)]
        jaw = ((0, .35, .25), (0, .327, .345), .016, .007); eye = (.030, .376, .275, .0085); ear = ((.032, .398, .225), (.068, .50, .215))
        fore = [(.032, .26, .12), (.034, .185, .095), (.031, .095, .108), (.03, .03, .105), (.03, 0, .118)]
        hind = [(.032, .275, -.10), (.040, .185, -.055), (.032, .11, -.15), (.03, .028, -.135), (.03, 0, -.12)]
        tail = [(0, .285, -.175), (0, .24, -.25), (0, .20, -.33), (0, .185, -.41), (0, .195, -.475)]; limb = ((.042, .021, .0125, .010, .0135), (.05, .027, .0125, .010, .0135)); tr = (.022, .036, .044, .038, .010)
        ew, eh, sz, kk = .062, .02, .22, .016
    m = quad(name, torso, (1.4, 3.3, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, limb, k=kk, size=sz, hoof=False, toe=paws())
    n = np.array([0, head[-1][0], head[-1][1]]); r = head[-1][2]
    m.cone('head', n + [0, r * .35, -r * .2], n + [0, r * .4, r * .4], r * .8, r * .72, side=False, k=.003); m.cut(n + [r * .5, r * .4, r * 1.0], n + [r * .8, r * .4, r * .4], r * .2, r * .16, k=.002)
    m.cut((0, jaw[1][1] + jaw[1][2] * 0 + jaw[3] * 1.15, jaw[1][2] + jaw[3] * 1.4), (head[3][3] * 1.0, jaw[1][1] + jaw[3] * 1.7, head[2][1] + .01), .0018, .0012, k=.003)
    e = np.array(eye[:3]); er = eye[3]; m.cone('head', e + [-er * .9, er * .75, -er * .4], e + [-er * 1.2, er * .6, er * 1.4], er * 1.35, er * .9, k=er * 1.2)
    tailhair(m, tail, tr, k=kk, flat=1 if fox else .6)
    if fox: ears(m, ear[0], ear[1], ew, cup=.55, wd=(.75, .25, -.45), thick=.004)
    else:
        p = leaf(ear[0], ear[1], (.12, .15, 1), ew, 'earR', 'ear', cup=-.30, thick=.008, nl=9, nw=5, shape=lambda t: (.45 + .75 * t) if t < .55 else (.86 * np.sqrt(max(0, 1 - ((t - .55) / .47)**2)) + .02)); m.extra += [p, mirror(p)]     # soft hanging ear, wide and round at the tip
        m.cone('head', (.020, .853, .470), (.016, .842, .515), .026, .019, k=.02); m.cone('head', (0, .905, .455), (0, .893, .49), .024, .016, side=False, k=.02)     # cheeks and the stop
    m.cone('hindU', lerp(np.array(hind[0]), np.array(hind[1]), .2) + [0, 0, -.05 * sz / .42], lerp(np.array(hind[1]), np.array(hind[2]), .15) + [0, 0, -.04 * sz / .42], limb[1][0] * .8, limb[1][1], k=kk * 1.4, flat=.6)
    if fox: m.meta['disp'] = lambda P: .003 * sstep(.12, .2, P[:, 1]) * sstep(.25, .18, P[:, 2]) * noise(P * [1, .6, .6], 90, 3) + (P[:, 2] < -.2) * .008 * noise(P * [1, 1, .4], 80, 5)
    nose = n
    def coat(P, N, W, tag, rnd):
        h = W['head'] + W['jaw']; nz = sstep(r * 1.5, r * 1.15, np.linalg.norm(P - nose - [0, r * .35, r * .25], axis=1))
        if fox:
            c = mix([.80, .645, .44], [.70, .53, .34], fbm(P, 9, 5)); c = mix(c, [.60, .43, .27], sstep(.3, .9, N[:, 1]) * .6 * (P[:, 1] < .36)); wh = [.95, .91, .84]
            c = mix(c, wh, sstep(-.1, -.65, N[:, 1]) * .95); c = mix(c, wh, h * sstep(.355, .338, P[:, 1] - .02 * (P[:, 2] - .3)) * .9); c = mix(c, [.74, .52, .32], h * sstep(.375, .40, P[:, 1]) * .5)
            c = mix(c, [.12, .09, .075], W['tail4'] * sstep(-.42, -.455, P[:, 2])); legs = sum(W[k] for k in W if k[4:5] in ('L', 'H') and k[:4] in ('fore', 'hind')); c = mix(c, [.86, .73, .55], legs * .7)
            if tag == 'ear': inner = N[:, 2] > .15; c = mix(c, [.90, .78, .66], inner * .9); c = mix(c, [.32, .22, .15], sstep(.47, .50, P[:, 1]) * .5 * ~inner)
        else:
            c = mix([.80, .64, .43], [.70, .53, .335], fbm(P, 5, 5)); c = mix(c, [.47, .335, .215], sstep(.25, .95, N[:, 1]) * sstep(.30, .62, fbm(P * [1, 1, .5], 16, 9)) * .50 * (1 - np.clip(h, 0, 1))); wh = [.93, .875, .775]; c = mix(c, wh, sstep(-.1, -.7, N[:, 1]) * .85); legs = sum(W[k] for k in W if k[4:5] in ('L', 'H') and k[:4] in ('fore', 'hind')); c = mix(c, wh, legs * .7)
            c = mix(c, wh, (W['tail3'] + W['tail4']) * sstep(.0, -.6, N[:, 1])); c = mix(c, [.42, .30, .20], h * sstep(.575, .635, P[:, 2]) * .45)
            c = mix(c, [.55, .39, .25], h * sstep(.87, .905, P[:, 1]) * .45); c = mix(c, [.90, .80, .66], h * sstep(.022, .012, np.abs(P[:, 0])) * sstep(.47, .52, P[:, 2]) * .5)
            if tag == 'ear': c = mix([.52, .36, .225], [.40, .27, .17], sstep(.88, .80, P[:, 1]))
        er2 = np.linalg.norm(np.stack([np.abs(P[:, 0]), P[:, 1], P[:, 2]], 1) - m.eye[0], axis=1); c = mix(c, [.09, .07, .06], sstep(er * (1.7 if fox else 1.45), er * 1.15, er2) * h); c = mix(c, [.95, .88, .76], sstep(er * 2.6, er * 1.8, er2) * sstep(er * 1.3, er * 1.6, er2) * h * .35); c = mix(c, [.06, .05, .05], nz)
        return c
    m.coat = coat; m.fur = (.0022 if not fox else .004, 420); m.iris = [.25, .13, .05]; return m

def cat():
    torso = [(.205, -.165, .025, .028), (.21, -.14, .058, .05), (.205, -.08, .068, .06), (.198, 0, .066, .06), (.195, .06, .067, .055), (.20, .115, .062, .048), (.21, .15, .046, .038), (.215, .175, .025, .025)]
    neck = [(.22, .115, .052, .042), (.25, .15, .041, .037), (.275, .175, .036, .036), (.292, .195, .036, .038)]
    head = [(.298, .19, .036, .042), (.301, .215, .042, .049), (.292, .245, .036, .042), (.282, .268, .024, .026), (.277, .28, .017, .019), (.276, .287, .009, .012)]
    jaw = ((0, .276, .225), (0, .265, .272), .018, .011); eye = (.0225, .305, .2535, .0100); ear = ((.027, .328, .205), (.040, .378, .208))
    fore = [(.028, .195, .11), (.031, .135, .088), (.028, .07, .098), (.027, .022, .095), (.027, 0, .108)]
    hind = [(.03, .215, -.09), (.037, .14, -.045), (.029, .08, -.13), (.028, .02, -.112), (.028, 0, -.095)]
    tail = [(0, .235, -.16), (0, .245, -.225), (0, .22, -.29), (0, .205, -.355), (0, .235, -.41)]
    m = quad('cat', torso, (1.4, 3.3, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.038, .020, .0135, .0115, .0145), (.048, .026, .0135, .0115, .0145)), k=.014, size=.2, hoof=False, toe=paws())
    m.cone('head', (.010, .2765, .280), (.0135, .272, .276), .0115, .0105, k=.005); m.cone('head', (0, .2865, .290), (0, .2855, .291), .0042, .0036, side=False, k=.002)
    m.cone('head', (.022, .285, .24), (.02, .28, .25), .021, .018, k=.012); m.cut((0, .2795, .296), (0, .270, .296), .0014, .0012, k=.0015)
    tailhair(m, tail, (.016, .0145, .0135, .0125, .009), k=.012, flat=1); ears(m, ear[0], ear[1], .040, cup=.5, wd=(.85, .0, -.35), thick=.003, )
    m.cone('hindU', (.03, .195, -.105), (.036, .145, -.075), .042, .026, k=.02, flat=.65)
    def coat(P, N, W, tag, rnd):
        c = mix([.60, .49, .36], [.52, .41, .29], fbm(P, 14, 5)); h = W['head'] + W['jaw']; warp = .010 * (fbm(P, 18, 3) - .5); legs = sum(W[k] for k in W if k[:4] in ('fore', 'hind')); tl = sum(W[k] for k in W if k.startswith('tail'))
        st = np.sin((P[:, 2] + warp + .15 * np.abs(P[:, 1] - .25)) * 210); body = 1 - np.clip(h + legs + tl, 0, 1); d = [.16, .115, .08]
        if rnd == 'ginger': c = mix([.83, .55, .28], [.76, .46, .20], fbm(P, 14, 5)); d = [.58, .29, .11]
        c = mix(c, d, body * sstep(.25, .75, st) * sstep(.16, .20, P[:, 1]) * .8); c = mix(c, d, legs * sstep(.3, .8, np.sin((P[:, 1] + warp) * 300)) * .6); c = mix(c, d, tl * sstep(.0, .6, np.sin(P[:, 2] * 230)) * .85); c = mix(c, d, W['tail4'] * sstep(-.38, -.40, P[:, 2]))
        c = mix(c, d, h * sstep(.35, .8, np.sin(np.abs(P[:, 0]) * 620)) * sstep(.312, .325, P[:, 1]) * .8); wh = [.93, .89, .82]
        c = mix(c, wh, h * sstep(.288, .276, P[:, 1]) * sstep(.23, .25, P[:, 2])); c = mix(c, wh, sstep(-.35, -.8, N[:, 1]) * body * .8); c = mix(c, wh, sum(W[k] for k in W if k[4:5] == 'H') * .9)
        e2 = np.linalg.norm(np.stack([np.abs(P[:, 0]), P[:, 1], P[:, 2]], 1) - m.eye[0], axis=1); c = mix(c, [.10, .08, .07], sstep(.0145, .0118, e2) * h); c = mix(c, [.72, .42, .38], sstep(.0068, .005, np.linalg.norm(P - [0, .2865, .2935], axis=1)))
        if tag == 'ear': c = mix(c, [.78, .60, .52], (N[:, 2] > .1) * .8)
        return c
    m.coat = coat; m.fur = (.0022, 520); m.iris = [.62, .60, .20]; m.slit = True; m.variants = ['tabby', 'ginger']; return m

def gerbil():
    torso = [(.030, -.045, .010, .010), (.034, -.036, .023, .022), (.036, -.018, .029, .026), (.036, 0, .028, .025), (.036, .014, .025, .022), (.038, .026, .021, .018), (.040, .034, .015, .014), (.041, .04, .008, .008)]
    neck = [(.042, .024, .019, .017), (.046, .034, .018, .0165), (.049, .041, .017, .016), (.051, .045, .015, .015)]
    head = [(.051, .044, .015, .0155), (.051, .052, .016, .0165), (.0475, .062, .012, .012), (.044, .071, .007, .007), (.043, .076, .004, .004), (.043, .078, .002, .002)]
    jaw = ((0, .045, .054), (0, .040, .070), .007, .003); eye = (.0125, .0545, .0585, .0046); ear = ((.0095, .064, .045), (.0155, .076, .043))
    fore = [(.012, .036, .024), (.0135, .026, .019), (.012, .015, .023), (.011, .005, .024), (.011, 0, .029)]
    hind = [(.013, .036, -.020), (.019, .027, -.006), (.016, .016, -.026), (.016, .005, -.018), (.016, 0, -.004)]
    tail = [(0, .032, -.042), (0, .022, -.066), (0, .014, -.092), (0, .012, -.118), (0, .018, -.142)]
    m = quad('gerbil', torso, (1.4, 3.3, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.012, .007, .0042, .0034, .0045), (.018, .011, .005, .004, .0052)), k=.007, size=.09, hoof=False, toe=paws())
    m.meta['pad'] = .06; tailhair(m, tail, (.0058, .0042, .0038, .0048, .003), k=.004, flat=1); ears(m, ear[0], ear[1], .0135, cup=.5, wd=(.85, 0, -.4), thick=.0012)
    def coat(P, N, W, tag, rnd):
        c = mix([.76, .585, .37], [.66, .48, .285], fbm(P, 60, 5)); c = mix(c, [.95, .92, .86], sstep(-.05, -.5, N[:, 1])); c = mix(c, [.93, .89, .82], sum(W[k] for k in W if k[4:5] in 'LH' and k[:4] in ('fore', 'hind')) * .8)
        c = mix(c, [.28, .20, .14], W['tail4']); c = mix(c, [.75, .50, .45], sstep(.0055, .004, np.linalg.norm(P - [0, .043, .0785], axis=1)))
        if tag == 'ear': c = mix(c, [.80, .60, .50], .6)
        return c
    m.coat = coat; m.fur = (.0012, 1500); m.iris = [.02, .015, .01]; return m

def lizard():
    """Spiny-tailed desert lizard (dhab): flat broad body, blunt head, ringed spiny tail."""
    torso = [(.050, -.15, .018, .020), (.052, -.13, .030, .038), (.053, -.08, .036, .058), (.054, -.02, .038, .070), (.056, .04, .038, .066), (.058, .09, .035, .050), (.060, .12, .030, .038), (.061, .14, .020, .028)]
    neck = [(.060, .10, .029, .036), (.064, .125, .027, .033), (.067, .145, .026, .034), (.069, .155, .025, .035)]
    head = [(.069, .15, .024, .034), (.070, .175, .026, .038), (.066, .20, .021, .033), (.061, .22, .016, .025), (.058, .235, .011, .017), (.057, .24, .006, .010)]
    jaw = ((0, .053, .17), (0, .049, .222), .015, .009); eye = (.030, .080, .193, .0058); ear = ((.034, .068, .158), (.036, .068, .152))
    fore = [(.045, .055, .09), (.085, .050, .075), (.105, .025, .105), (.110, .008, .115), (.112, 0, .13)]
    hind = [(.045, .050, -.11), (.090, .050, -.085), (.105, .026, -.135), (.115, .008, -.125), (.118, 0, -.10)]
    tail = [(0, .050, -.14), (0, .040, -.21), (0, .030, -.28), (0, .022, -.35), (0, .018, -.41)]
    m = quad('lizard', torso, (1.4, 3.3, 5.4), neck, [0, 1, 2], head, fore, hind, tail, jaw, eye, ear, ((.018, .013, .0095, .007, .010), (.022, .015, .010, .007, .010)), k=.012, size=.25, hoof=False, toe=paws(1.3, 5))
    for i in range(4): a, b = np.array(tail[i]), np.array(tail[i + 1]); R = [.032, .030, .025, .018, .006]; m.cone('tail%d' % (i + 1), a, b, R[i], R[i + 1], side=False, k=.012, flat=1.35)
    m.meta['disp'] = lambda P: (P[:, 2] < -.16) * .0045 * np.clip(np.sin(P[:, 2] * 420), 0, 1) * (.35 + .65 * np.clip(np.sin(np.arctan2(P[:, 0], P[:, 1] - .035) * 12), 0, 1)); m.meta['pad'] = .12
    def coat(P, N, W, tag, rnd):
        c = mix([.58, .49, .34], [.46, .385, .26], fbm(P, 16, 5)); c = mix(c, [.27, .22, .155], sstep(.56, .66, fbm(P, 42, 8, 2)) * (N[:, 1] > 0) * .75); c = mix(c, [.74, .67, .50], sstep(-.1, -.6, N[:, 1])); c = mix(c, [.33, .28, .21], (W['head'] + W['jaw']) * .5)
        return mix(c, [.40, .33, .23], (P[:, 2] < -.17) * (np.sin(P[:, 2] * 420) < 0) * .7)
    m.coat = coat; m.fur = (.0, 0); m.scales = 260; m.iris = [.05, .035, .02]; return m

# =====================================================================================================  birds, fish
def bird(name, spec):
    """spec: body stations, neck, head, beak path, legs, wing span etc. Folded wings are part of the body; 'wing' parts are spread wings for flight."""
    s = spec; m = Model(name); m.meta['size'] = s['size']; m.meta['pad'] = s['size'] * .9; B = m.bone
    b = s['body']; mid = b[len(b) // 2]; B('body', (0, mid[0], mid[1]), (0, mid[0], mid[1] + .1), None)
    N = [np.array([0, q[0], q[1]]) for q in s['neck']]; H = [np.array([0, q[0], q[1]]) for q in s['head']]; k2 = len(N) // 2
    B('neck1', N[0], N[k2], 'body'); B('neck2', N[k2], H[0], 'neck1'); B('head', H[0], H[-1], 'neck2'); B('tail1', s['tail'][0], s['tail'][1], 'body')
    L = s['leg']; B('legU', L[0], L[1], 'body', side=True); B('legM', L[1], L[2], 'legU', side=True); B('legF', L[2], L[2] + np.array([0, 0, s['toe']]), 'legM', side=True)
    W = s['wing']; B('wingA', W['root'], W['mid'], 'body', side=True); B('wingB', W['mid'], W['tip'], 'wingA', side=True)
    kk = s['k']; m.loft([('body', 0)], b, k=kk, n=10); m.loft([('body', -.4), ('neck1', .8), ('neck2', len(N) - 1.4)], s['neck'], k=kk, n=12); m.loft([('head', 0)], s['head'], k=kk * .5)
    m.cone('legU', L[0], L[1], s['thigh'], s['shank'] * 1.4, k=kk * .6)
    for p in s.get('more', []): m.cone(*p[:5], side=p[5], k=p[6], flat=p[7] if len(p) > 7 else 1)
    r = s['shank']; t = tube([L[1] + np.array([0, r, 0]), lerp(np.array(L[1]), np.array(L[2]), .5), np.array(L[2]) + [0, r * .6, 0]], [r * 1.25, r, r * 1.15], 'legMR', 'leg', n=6); m.extra += [t, mirror(t)]
    f = np.array(L[2]); tl = s['toe']
    for a in (-.55, 0, .55):
        d = np.array([np.sin(a), 0, np.cos(a)]); q = tube([f + [0, r * .7, 0], f + d * tl * .55 + [0, r * .75, 0], f + d * tl + [0, r * .25, 0]], [r * .95, r * .75, r * .3], 'legFR', 'leg', n=5); m.extra += [q, mirror(q)]
    q = tube([f + [0, r * .7, 0], f + [0, r * .4, -tl * .5]], [r * .9, r * .35], 'legFR', 'leg', n=5); m.extra += [q, mirror(q)]
    bk = s['beak']; m.extra.append(tube(catmull(bk[0], 3)[0], np.interp(np.arange(3 * (len(bk[0]) - 1) + 1) / 3, range(len(bk[0])), bk[1]), 'head', 'beak', n=7, flat=bk[2]))
    # folded wing: overlapping feather sheets on the flank, tail fan
    for (a, c, w, tg, lift) in s['folded']: p = leaf(a, c, (0, 1, .15), w, 'body', tg, cup=lift, thick=s['size'] * .02, curl=s.get('foldcurl', .06), shape=lambda t: (np.sin(np.pi * min(1, .10 + .90 * t))**.55) if t < 1 else .1); m.extra += [p, mirror(p)]
    T0, T1 = np.array(s['tail'][0]), np.array(s['tail'][1]); n = s.get('tailn', 5); sp = s.get('tailspread', .35)
    for i in range(n):
        a = (i - (n - 1) / 2) / max(1, (n - 1) / 2); d = T1 - T0; e = T0 + d * (1 - .08 * abs(a)) + np.array([np.linalg.norm(d) * sp * a, -abs(a) * np.linalg.norm(d) * s.get('taildrop', .05), 0]); m.extra.append(leaf(T0 + [a * s['tailw'] * .4, -.002 * abs(a), 0], e, (1, s.get('tailroll', 0) * a, 0), s['tailw'], 'tail1', 'tail', cup=.08, thick=s['size'] * .012, nl=5, nw=2, curl=s.get('tailcurl', 0), shape=lambda t: .55 + .45 * np.sin(np.pi * min(t * .7 + .2, 1)) if t < .95 else .5))
    # spread wings (own tag: hidden while the bird stands)
    R, M_, T = np.array(W['root'], float), np.array(W['mid'], float), np.array(W['tip'], float); ch = W['chord']; nf = W.get('n', 11)
    arm = tube([R, M_, lerp(M_, T, .6)], [ch * .10, ch * .075, ch * .03], 'wingAR', 'wing', n=6, flat=.6); m.extra += [arm, mirror(arm)]
    for i in range(nf):
        u = i / (nf - 1); inner = u < .5; base = lerp(R, M_, u / .5) if inner else lerp(M_, lerp(M_, T, .55), (u - .5) / .5); out = max(0, (u - .45) / .55)
        d = np.array([out**1.2 * .95, 0, -(1 - .85 * out**1.6)]); d /= np.linalg.norm(d); ln = ch * (1.0 if inner else 1.0 + W.get('point', .35) * np.sin(np.pi * min(out, 1) * .62)); w = ch * W.get('fw', .34)
        p = leaf(base + [0, .004 * s['size'] * i / nf, ch * .06], base + d * ln, np.cross(d, [0, 1, 0]), w, 'wingAR' if inner else 'wingBR', 'wing', cup=.06, thick=s['size'] * .012, nl=5, nw=2, curl=.05, shape=lambda t: .75 + .25 * np.sin(np.pi * t) if t < .92 else .45); m.extra += [p, mirror(p)]
        c = leaf(base + [0, .006 * s['size'], ch * .10], base + d * ln * .5, np.cross(d, [0, 1, 0]), w * 1.25, 'wingAR' if inner else 'wingBR', 'wingc', cup=.12, thick=s['size'] * .016, nl=4, nw=2, shape=lambda t: .8 if t < .9 else .5); m.extra += [c, mirror(c)]
    m.eye = (np.array(s['eye'][:3]), s['eye'][3]); m.coat = s['coat']; m.fur = (0.0, 0); m.feather = s.get('feather', 60); m.iris = s.get('iris', [.30, .12, .03]); m.variants = s.get('variants', ['']); return m

def V3(*a): return np.array(a, float)

def chicken():
    def coat(P, N, W, tag, rnd):
        hen = rnd != 'white'
        if tag in ('leg', 'beak'): return flat(P, [.80, .60, .24])
        if tag == 'comb': return mix(flat(P, [.70, .075, .05]), [.52, .04, .03], fbm(P, 90, 2))
        c = mix([.50, .235, .095], [.36, .15, .06], fbm(P, 22, 5)) if hen else mix([.93, .91, .86], [.85, .81, .74], fbm(P, 16, 5))
        if hen: nk = W['neck1'] + W['neck2'] + W['head']; c = mix(c, [.68, .37, .13], nk * .8); c = mix(c, [.63, .40, .22], sstep(-.2, -.8, N[:, 1]) * .7)
        if tag == 'tail' and hen: c = mix(c, [.07, .06, .06], .85)
        if tag in ('wing', 'wingc') and hen: c = mix(c, [.24, .11, .06], .5)
        if tag == 'body': h = W['head']; c = mix(c, [.72, .13, .09], h * sstep(.030, .022, np.linalg.norm(np.stack([np.abs(P[:, 0]) - .02, P[:, 1] - .412, P[:, 2] - .152], 1), axis=1)))
        return c
    m = bird('chicken', dict(size=.4, k=.02, body=[(.285, -.155, .02, .02), (.27, -.12, .06, .05), (.235, -.06, .088, .078), (.215, 0, .10, .088), (.22, .06, .092, .08), (.24, .105, .062, .056), (.255, .13, .03, .03)],
        neck=[(.25, .075, .065, .058), (.30, .10, .046, .043), (.35, .118, .034, .033), (.392, .128, .028, .027)], head=[(.40, .125, .026, .025), (.412, .142, .030, .026), (.405, .162, .020, .018), (.40, .172, .010, .010)],
        beak=([(0, .409, .162), (0, .406, .182), (0, .396, .196)], [.012, .009, .002], .9), eye=(.021, .417, .150, .0052), leg=(V3(.045, .17, .0), V3(.045, .115, -.005), V3(.045, 0, .005)), toe=.05, thigh=.034, shank=.0068,
        wing=dict(root=(.06, .27, .05), mid=(.17, .275, .06), tip=(.32, .275, .02), chord=.12, point=.1), tail=((0, .30, -.12), (0, .425, -.235)), tailw=.045, tailspread=.28, tailroll=.0, tailcurl=-.22, tailn=9,
        folded=[((.074, .255, .085), (.074, .245, -.135), .125, 'wingf', .22), ((.086, .235, .03), (.066, .25, -.165), .085, 'wingf', .16)], coat=coat, feather=75, variants=['baladi', 'white']))
    for i, (z, h) in enumerate(((.128, .026), (.142, .034), (.157, .032), (.170, .020))): m.extra.append(leaf((0, .430 - .06 * max(0, z - .15), z), (0, .434 + h - .1 * max(0, z - .15), z - .008), (0, 0, 1), .021, 'head', 'comb', cup=.0, thick=.008, nl=4, nw=2))
    for sg in (-1, 1): m.extra.append(leaf((sg * .009, .395, .170), (sg * .011, .357, .166), (0, 0, 1), .022, 'head', 'comb', cup=.1, thick=.007, nl=4, nw=2))
    return m

def pigeon():
    def coat(P, N, W, tag, rnd):
        if tag == 'leg': return flat(P, [.72, .25, .22])
        if tag == 'beak': return mix(flat(P, [.16, .15, .15]), [.85, .83, .80], sstep(.133, .127, P[:, 2]))
        if rnd == 'white': return mix([.93, .92, .90], [.86, .85, .83], fbm(P, 40, 5)) if tag != 'x' else None
        c = mix([.50, .53, .58], [.42, .45, .505], fbm(P, 30, 5)); nk = W['neck1'] + W['neck2']; sh = .5 + .5 * np.sin(N[:, 1] * 6 + P[:, 1] * 60)
        c = mix(c, mix(flat(P, [.10, .34, .25]), [.36, .17, .37], sh), nk * .8); c = mix(c, [.27, .30, .35], W['head'])
        if tag in ('wing', 'wingf', 'wingc'):
            c = mix([.63, .655, .69], [.56, .585, .625], fbm(P, 40, 6))
            if tag == 'wingf': c = mix(c, [.10, .10, .115], sstep(.4, .7, np.sin((P[:, 2] + .3 * P[:, 1]) * 150)) * (P[:, 2] < -.02))
            if tag == 'wing': c = mix(c, [.13, .13, .15], sstep(.17, .24, np.abs(P[:, 0])) * .8)
        if tag == 'tail': c = mix(c, [.09, .09, .105], sstep(-.155, -.17, P[:, 2]))
        return c
    return bird('pigeon', dict(size=.3, k=.014, body=[(.105, -.105, .012, .014), (.108, -.08, .030, .034), (.112, -.035, .045, .050), (.118, .01, .054, .055), (.125, .05, .048, .046), (.135, .078, .03, .03)],
        neck=[(.135, .045, .042, .038), (.165, .066, .029, .027), (.190, .080, .021, .020), (.207, .088, .018, .0175)], head=[(.212, .086, .017, .0165), (.217, .098, .019, .017), (.213, .112, .0125, .0105), (.210, .119, .006, .006)],
        beak=([(0, .2125, .113), (0, .2115, .128), (0, .207, .139)], [.0058, .0044, .001], .85), eye=(.0148, .220, .104, .0034), iris=[.75, .28, .05], leg=(V3(.024, .085, .0), V3(.024, .045, -.012), V3(.024, 0, .0)), toe=.027, thigh=.018, shank=.0032,
        wing=dict(root=(.035, .145, .045), mid=(.13, .150, .065), tip=(.33, .150, .02), chord=.105, point=.75, n=13, fw=.26), tail=((0, .112, -.085), (0, .100, -.205)), tailw=.028, tailspread=.14, tailn=7,
        folded=[((.050, .137, .052), (.030, .118, -.15), .074, 'wingf', .24), ((.054, .125, .01), (.018, .112, -.175), .045, 'wingf', .15)], coat=coat, feather=120, variants=['blue', 'white']))

def hoopoe():
    def coat(P, N, W, tag, rnd):
        if tag == 'leg': return flat(P, [.32, .29, .27])
        if tag == 'beak': return mix(flat(P, [.50, .40, .34]), [.12, .10, .10], sstep(.10, .13, P[:, 2]))
        c = mix([.80, .53, .345], [.71, .45, .28], fbm(P, 40, 5)); c = mix(c, [.90, .84, .76], sstep(.090, .065, P[:, 1]) * .9 * (P[:, 2] < .03)); z = P[:, 2]; bk, wh = [.055, .05, .05], [.93, .90, .84]
        if tag == 'crest': return mix(c, bk, sstep(.041, .045, np.hypot(P[:, 1] - .168, P[:, 2] - .064)))
        if tag == 'wingf': return mix(flat(P, bk), wh, (np.sin(z * 190 + 1.2) > .35) * 1.0)
        if tag in ('wing', 'wingc'): return mix(flat(P, bk), wh, (np.sin((np.abs(P[:, 0]) * .35 - z) * 175) > .4) * 1.0) if tag == 'wing' else mix(c, bk, sstep(.035, .0, z) * .5)
        if tag == 'tail': return mix(flat(P, bk), wh, (np.abs(z + .135) < .012) * 1.0)
        return c
    m = bird('hoopoe', dict(size=.28, k=.011, body=[(.082, -.08, .010, .010), (.083, -.06, .022, .024), (.085, -.02, .031, .033), (.090, .015, .034, .034), (.098, .042, .028, .027), (.106, .058, .017, .017)],
        neck=[(.105, .035, .025, .023), (.125, .049, .019, .018), (.142, .058, .0155, .015), (.153, .063, .014, .0135)], head=[(.156, .062, .0135, .013), (.159, .071, .0145, .013), (.156, .081, .009, .008), (.154, .086, .005, .005)],
        beak=([(0, .1565, .080), (0, .153, .105), (0, .145, .128), (0, .134, .146)], [.0048, .0032, .0022, .0006], 1), eye=(.0112, .161, .0745, .0026), iris=[.04, .02, .01], leg=(V3(.015, .066, .0), V3(.015, .034, -.008), V3(.015, 0, .0)), toe=.018, thigh=.012, shank=.0022,
        wing=dict(root=(.024, .107, .035), mid=(.095, .112, .045), tip=(.215, .112, .005), chord=.095, point=.12, n=11, fw=.34), tail=((0, .086, -.065), (0, .074, -.175)), tailw=.022, tailspread=.13, tailn=5,
        folded=[((.033, .106, .038), (.020, .092, -.098), .056, 'wingf', .22)], coat=coat, feather=170))
    for i in range(6): a = .30 + i * .17; m.extra.append(leaf((0, .168 - .001 * i, .070 - .004 * i), (0, .168 + .055 * np.cos(a * 1.25), .064 - .055 * np.sin(a * 1.25)), (0, np.sin(a), np.cos(a)), .017, 'head', 'crest', cup=0, thick=.003, nl=5, nw=2))
    return m

def egret():
    def coat(P, N, W, tag, rnd):
        if tag == 'leg': return flat(P, [.13, .13, .12])
        if tag == 'beak': return mix(flat(P, [.88, .66, .20]), [.80, .56, .15], fbm(P, 40, 2))
        c = mix([.95, .945, .93], [.885, .875, .85], fbm(P, 26, 5)); return mix(c, [.90, .74, .50], (W['head'] * .30 + W['neck1'] * .12) * (tag == 'body'))
    m = bird('egret', dict(size=.55, k=.016, body=[(.215, -.135, .012, .012), (.220, -.10, .035, .034), (.232, -.04, .056, .052), (.248, .02, .062, .055), (.265, .065, .050, .044), (.275, .095, .028, .026)],
        neck=[(.272, .065, .044, .036), (.31, .105, .027, .023), (.35, .10, .020, .018), (.385, .072, .0175, .016), (.42, .070, .0165, .015), (.45, .092, .016, .015)], head=[(.455, .09, .0165, .0155), (.460, .108, .0195, .0165), (.455, .130, .013, .011), (.452, .142, .007, .007)],
        beak=([(0, .4555, .132), (0, .451, .165), (0, .443, .200)], [.0082, .0055, .0008], 1), eye=(.0142, .464, .121, .0036), iris=[.85, .70, .20], leg=(V3(.026, .20, .0), V3(.026, .125, -.012), V3(.026, 0, .0)), toe=.052, thigh=.022, shank=.0042,
        wing=dict(root=(.04, .275, .055), mid=(.20, .285, .085), tip=(.46, .285, .02), chord=.17, point=.2, n=13, fw=.28), tail=((0, .222, -.10), (0, .188, -.19)), tailw=.036, tailspread=.12, tailn=5,
        folded=[((.050, .268, .072), (.022, .205, -.165), .095, 'wingf', .24), ((.054, .245, .02), (.012, .195, -.185), .055, 'wingf', .15)], coat=coat, feather=90))
    for i, a in enumerate((-.4, 0, .4)): m.extra.append(leaf((a * .03, .285, -.03), (a * .05, .222, -.20 + abs(a) * .04), (1, 0, 0), .03, 'body', 'wingf', cup=.3, thick=.004))
    return m

def eagle():
    def coat(P, N, W, tag, rnd):
        if tag == 'leg': return flat(P, [.85, .66, .18])
        if tag == 'beak': return mix(flat(P, [.85, .68, .20]), [.10, .10, .11], sstep(.150, .165, P[:, 2]))
        c = mix([.27, .175, .105], [.175, .11, .068], fbm(P, 18, 5)); nk = W['neck2'] + W['head'] + W['neck1'] * .5
        if rnd == 'falcon':
            c = mix([.36, .345, .335], [.27, .26, .255], fbm(P, 24, 5)); ch = sstep(.0, .6, N[:, 2] - .4 * N[:, 1]); c = mix(c, [.88, .81, .70], ch * (tag == 'body')); c = mix(c, [.20, .17, .15], ch * (tag == 'body') * (fbm(P, 70, 9, 2) > .60)); c = mix(c, [.20, .19, .19], W['head'] * sstep(.33, .345, P[:, 1]))
        else: c = mix(c, [.60, .42, .22], nk * .75)
        if tag in ('wing', 'tail'): c = mix(c, [.13, .09, .065], .5) * (1 - .22 * (np.sin((np.abs(P[:, 0]) + P[:, 2]) * 130) > .5))[:, None]
        return c
    return bird('eagle', dict(size=.5, k=.02, body=[(.17, -.15, .015, .015), (.18, -.12, .045, .045), (.20, -.05, .072, .072), (.222, .01, .084, .080), (.245, .06, .072, .068), (.262, .095, .042, .042)],
        neck=[(.262, .055, .062, .056), (.292, .078, .045, .042), (.318, .092, .037, .035), (.335, .10, .034, .032)], head=[(.342, .098, .032, .030), (.347, .118, .034, .029), (.342, .140, .023, .019), (.339, .150, .012, .012)],
        beak=([(0, .3425, .142), (0, .343, .162), (0, .334, .178), (0, .320, .181)], [.0155, .0125, .007, .001], .8), eye=(.0265, .353, .1265, .0062), iris=[.75, .45, .08], leg=(V3(.045, .15, .0), V3(.045, .075, -.004), V3(.045, 0, .0)), toe=.055, thigh=.036, shank=.0105,
        wing=dict(root=(.055, .275, .06), mid=(.30, .295, .10), tip=(.80, .30, .03), chord=.27, point=.45, n=15, fw=.24), tail=((0, .185, -.12), (0, .145, -.33)), tailw=.056, tailspread=.20, tailn=7,
        folded=[((.072, .262, .068), (.038, .185, -.24), .135, 'wingf', .24), ((.080, .235, .02), (.022, .170, -.28), .08, 'wingf', .15)], coat=coat, feather=70, variants=['', 'falcon'],
        more=[('head', (.022, .360, .112), (.024, .358, .140), .009, .006, True, .008)]))

def fish():
    """Nile tilapia."""
    m = Model('fish'); m.meta.update(size=.3, pad=.12); B = m.bone; B('body', (0, .08, .03), (0, .08, .12), None); B('head', (0, .08, .07), (0, .075, .15), 'body'); B('tail1', (0, .08, -.02), (0, .08, -.08), 'body'); B('tail2', (0, .08, -.08), (0, .08, -.17), 'tail1'); B('fin', (.02, .068, .062), (.05, .055, .02), 'body', side=True)
    m.loft([('tail2', .4), ('tail1', 2), ('body', 3.6), ('head', 5.4)], [(.080, -.115, .014, .006), (.080, -.09, .017, .009), (.081, -.05, .032, .016), (.082, 0, .050, .023), (.080, .045, .054, .026), (.077, .09, .044, .024), (.073, .125, .026, .017), (.071, .142, .011, .010)], k=.01)
    m.cone('head', (0, .071, .140), (0, .066, .146), .010, .008, side=False, k=.006); m.cut((0, .069, .158), (.014, .064, .138), .0016, .001, k=.002)
    f = lambda t: .4 + .6 * t if t < .95 else .85
    m.extra += [leaf((0, .080, -.108), (0, .080, -.170), (0, 1, 0), .085, 'tail2', 'fin', cup=0, thick=.003, shape=f), leaf((0, .122, .055), (0, .108, -.095), (0, 1, .2), .048, 'body', 'fin', cup=0, thick=.003, curl=0), leaf((0, .040, -.01), (0, .050, -.085), (0, 1, 0), .034, 'tail1', 'fin', cup=0, thick=.003)]
    p = leaf((.024, .068, .065), (.055, .052, .012), (0, 1, .2), .028, 'finR', 'fin', cup=.1, thick=.002); q = leaf((.012, .034, .055), (.022, .012, .015), (0, .3, 1), .022, 'body', 'fin', cup=.1, thick=.002); m.extra += [p, mirror(p), q, mirror(q)]
    m.eye = (V3(.0185, .087, .110), .0062)
    def coat(P, N, W, tag, rnd):
        c = mix([.36, .385, .37], [.70, .715, .68], sstep(.105, .055, P[:, 1])); c = mix(c, [.22, .24, .24], (np.sin(P[:, 2] * 210) > .3) * sstep(.05, .08, P[:, 1]) * .45)
        if tag == 'fin': c = mix([.33, .33, .32], [.60, .34, .29], sstep(-.10, -.165, P[:, 2]) * .7) * (.85 + .15 * np.sin((P[:, 1] + .2 * P[:, 2]) * 900))[:, None]
        return c
    m.coat = coat; m.fur = (0, 0); m.scales = 210; m.iris = [.70, .55, .25]; return m

ALL = dict(horse=lambda: equid('horse'), donkey=lambda: equid('donkey', donkey=True), camel=camel, cow=lambda: bovine('cow'), buffalo=lambda: bovine('buffalo', True), sheep=sheep, goat=goat,
           dog=lambda: canid('dog'), fox=lambda: canid('fox', True), cat=cat, gerbil=gerbil, lizard=lizard, chicken=chicken, pigeon=pigeon, hoopoe=hoopoe, egret=egret, eagle=eagle, fish=fish)
BIRDS = ('chicken', 'pigeon', 'hoopoe', 'egret', 'eagle')
