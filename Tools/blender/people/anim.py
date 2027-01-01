"""Clips for the shared rig: retargeted from Quaternius' Universal Animation Library (CC0) plus our own farm work, carry and greeting poses.
Output: list of (name, fps, loop, hips offsets (T,3) in leg lengths, local quaternions (T,N,4))."""
import json, os, sys
import numpy as np
from mh import BONES, PARENT, B
from rig import *

G = os.environ.get('UAL', '/tmp/people/dl/ual/glTF/AnimationLibrary_Godot_Standard.gltf')
FPS = 15
SRC = {'Hips': 'DEF-hips', 'Spine': 'DEF-spine.001', 'Chest': 'DEF-spine.002', 'UpperChest': 'DEF-spine.003', 'Neck': 'DEF-neck', 'Head': 'DEF-head'}
for s, c in (('Left', 'L'), ('Right', 'R')):
    for a, b in (('Shoulder', 'shoulder'), ('UpperArm', 'upper_arm'), ('LowerArm', 'forearm'), ('Hand', 'hand'), ('Fingers', 'f_middle.01'), ('Thumb', 'thumb.02'),
                 ('UpperLeg', 'thigh'), ('LowerLeg', 'shin'), ('Foot', 'foot'), ('Toes', 'toe')): SRC[s + a] = f'DEF-{b}.{c}'


class Lib:
    def __init__(s):
        s.g = json.load(open(G)); s.bin = open(os.path.join(os.path.dirname(G), s.g['buffers'][0]['uri']), 'rb').read()
        s.n = s.g['nodes']; s.par = {c: i for i, n in enumerate(s.n) for c in n.get('children', [])}; s.id = {n['name']: i for i, n in enumerate(s.n)}
        s.rest = s.world({})
        s.clips = {a['name']: a for a in s.g['animations']}

    def acc(s, i):
        a = s.g['accessors'][i]; bv = s.g['bufferViews'][a['bufferView']]; n = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4}[a['type']]
        o = bv.get('byteOffset', 0) + a.get('byteOffset', 0); st = bv.get('byteStride', 4 * n)
        assert a['componentType'] == 5126 and st == 4 * n
        return np.frombuffer(s.bin, np.float32, a['count'] * n, o).reshape(-1, n).astype(float)

    def world(s, over):
        out = {}
        def w(i):
            if i in out: return out[i]
            n = s.n[i]; o = over.get(i, {})
            t = np.array(o.get('translation', n.get('translation', [0, 0, 0]))); r = mat(o.get('rotation', n.get('rotation', [0, 0, 0, 1])))
            if i in s.par: pr, pt = w(s.par[i]); out[i] = (pr @ r, pr @ t + pt)
            else: out[i] = (r, t)
            return out[i]
        for i in range(len(s.n)): w(i)
        return out

    def sample(s, name):
        a = s.clips[name]; ch = []
        for c in a['channels']:
            if c['target']['path'] == 'scale': continue
            sm = a['samplers'][c['sampler']]; ch.append((c['target']['node'], c['target']['path'], s.acc(sm['input'])[:, 0], s.acc(sm['output'])))
        dur = max(c[2][-1] for c in ch); n = max(2, int(round(dur * FPS)) + 1); fr = []
        for t in np.linspace(0, dur, n):
            o = {}
            for node, path, ti, va in ch:
                k = int(np.clip(np.searchsorted(ti, t) - 1, 0, max(0, len(ti) - 2))); k2 = min(k + 1, len(ti) - 1)
                f = 0 if ti[k2] == ti[k] else np.clip((t - ti[k]) / (ti[k2] - ti[k]), 0, 1); x, y = va[k], va[k2]
                if path == 'rotation' and x @ y < 0: y = -y
                z = x * (1 - f) + y * f; o.setdefault(node, {})[path] = z / np.linalg.norm(z) if path == 'rotation' else z
            fr.append(s.world(o))
        return fr, dur


def align(lib, rest):
    """Per bone: rotation from our rest direction to the library's rest direction."""
    p = {b: lib.rest[lib.id[SRC[b]]][1] for b in BONES[:26]}; A = np.stack([np.eye(3)] * N); j = {b: rest[i] for i, b in enumerate(BONES)}
    for s in ('Left', 'Right'):
        for a, c in (('UpperArm', 'LowerArm'), ('LowerArm', 'Hand'), ('UpperLeg', 'LowerLeg'), ('LowerLeg', 'Foot')):
            A[B[s + a]] = between(j[s + c] - j[s + a], p[s + c] - p[s + a])
        fr = lambda q: frame(q[s + 'Fingers'] - q[s + 'Hand'], q[s + 'Thumb'] - q[s + 'Hand'])
        A[B[s + 'Hand']] = A[B[s + 'Fingers']] = A[B[s + 'Thumb']] = fr(p) @ fr(j).T
    return A


def retarget(lib, A, rest, name):
    fr, dur = lib.sample(name); T = len(fr); W = np.zeros((T, N, 3, 3)); H = np.zeros((T, 3))
    leg = p_leg(lib)
    for t, w in enumerate(fr):
        W[t] = np.eye(3)
        for i, b in enumerate(BONES[:26]):
            k = lib.id[SRC[b]]; W[t, i] = w[k][0] @ lib.rest[k][0].T @ A[i]
        H[t] = (w[lib.id['DEF-hips']][1] - lib.rest[lib.id['DEF-hips']][1]) / leg
    return W, H, dur


def p_leg(lib): return lib.rest[lib.id['DEF-thigh.L']][1][1] - lib.rest[lib.id['DEF-foot.L']][1][1]


def leg_len(rest): return rest[B['LeftUpperLeg']][1] - rest[B['LeftFoot']][1]


def ik(rest, W, p, a, b, c, target, pole):
    """Two-bone IK: set world rotations of bones a, b so joint c reaches target; pole = bend direction."""
    la, lb = np.linalg.norm(rest[b] - rest[a]), np.linalg.norm(rest[c] - rest[b]); d = target - p[a]
    L = np.clip(np.linalg.norm(d), abs(la - lb) + 1e-3, la + lb - 1e-3); d = norm(d); po = norm(np.array(pole, float) - d * (np.array(pole, float) @ d))
    x = (la * la - lb * lb + L * L) / (2 * L); h = np.sqrt(max(0, la * la - x * x)); el = p[a] + d * x + po * h; end = p[a] + d * L
    # frames keep the hinge axis steady: (bone direction, bend normal)
    n = norm(np.cross(d, po)); rn = np.array([1.0, 0, 0]) if 'Leg' in BONES[a] else norm(np.cross(rest[c] - rest[a], [0, 0, 1.0]))
    for i, q, r in ((a, el - p[a], rest[b] - rest[a]), (b, end - el, rest[c] - rest[b])):
        if 'Leg' in BONES[a]: W[i] = frame(q, -n) @ frame(r, rn).T if (np.cross(d, po) @ [1, 0, 0]) < 0 else frame(q, n) @ frame(r, rn).T
        else: W[i] = between(W[i] @ r, q) @ W[i]
    p[b] = el; p[c] = end


def pose(rest, base, hips=(0, 0, 0), yaw=0, bend=(0, 0, 0), twist=0, head=(0, 0), lh=None, rh=None, lp=(0.6, -0.5, -0.6), rp=(-0.6, -0.5, -0.6), lhr=None, rhr=None, feet=None, knee=(0, 0, 1)):
    """A frame from the idle frame `base` (world rots): hip move (m), spine bend per joint (deg, forward), hand targets (m, character space)."""
    W = base.copy(); hy = axis_angle([0, 1, 0], yaw); hips = np.array(hips, float)
    acc = np.eye(3)
    for i, b in enumerate(('Hips', 'Spine', 'Chest', 'UpperChest')):
        k = (bend + (0,))[i] if len(bend) < 4 else bend[i]
        acc = axis_angle([0, 1, 0], (yaw if i == 0 else twist / 3)) @ acc @ axis_angle([1, 0, 0], k); W[B[b]] = acc
    W[B['Neck']] = acc @ axis_angle([1, 0, 0], head[0] / 2) @ axis_angle([0, 1, 0], head[1] / 2)
    W[B['Head']] = acc @ axis_angle([1, 0, 0], head[0]) @ axis_angle([0, 1, 0], head[1])
    for s in ('Left', 'Right'): W[B[s + 'Shoulder']] = acc
    p = fk(rest, W, hips)
    for s, t, po, hr in (('Left', lh, lp, lhr), ('Right', rh, rp, rhr)):
        if t is None: continue
        u, l, h = B[s + 'UpperArm'], B[s + 'LowerArm'], B[s + 'Hand']; W[u] = acc; W[l] = acc
        ik(rest, W, p, u, l, h, np.array(t, float), po)
        if hr is None: H = W[l]
        else: H = frame(*hr) @ frame(rest[B[s + 'Fingers']] - rest[h], rest[B[s + 'Thumb']] - rest[h]).T
        W[h] = W[B[s + 'Fingers']] = W[B[s + 'Thumb']] = H
    for k, s in enumerate(('Left', 'Right')):
        u, l, f = B[s + 'UpperLeg'], B[s + 'LowerLeg'], B[s + 'Foot']; t = rest[f] if feet is None else np.array(feet[k], float)
        ik(rest, W, p, u, l, f, t, knee); W[f] = W[B[s + 'Toes']] = np.eye(3)
    return W, hips / leg_len(rest)


def curl(W, deg_f=55, deg_t=25, sides=('Left', 'Right'), rest=None):
    """Close the hand around a handle."""
    for s in sides:
        h = W[B[s + 'Hand']]; d = rest[B[s + 'Fingers']] - rest[B[s + 'Hand']]; t = rest[B[s + 'Thumb']] - rest[B[s + 'Hand']]
        ax = norm(np.cross(np.cross(d, t), d)); sg = 1 if s == 'Left' else -1
        W[B[s + 'Fingers']] = h @ axis_angle(ax, sg * -deg_f); W[B[s + 'Thumb']] = h @ axis_angle(norm(d), sg * deg_t)
    return W


def keys(ks, n, loop=True):
    """Smooth interpolation of keyframes [(t 0..1, vector)] sampled n times (cosine ease between keys)."""
    ts = [k[0] for k in ks]; vs = [np.array(k[1], float) for k in ks]; out = []
    for t in np.linspace(0, 1, n):
        i = max(0, min(len(ts) - 2, int(np.searchsorted(ts, t, 'right')) - 1)); f = (t - ts[i]) / (ts[i + 1] - ts[i]); f = f * f * (3 - 2 * f); out.append(vs[i] * (1 - f) + vs[i + 1] * f)
    return out


def authored(rest, idle, walkW, walkH):
    """Our own clips. Distances are for the reference man (1.75 m); hips offsets are stored per leg length."""
    base = idle; sh = rest[B['LeftUpperArm']][1]; out = {}; hipY = rest[0][1]
    def clip(name, dur, fn, loop=True):
        n = int(round(dur * FPS)) + 1; F = [fn(i / (n - 1), i) for i in range(n)]; out[name] = (np.stack([f[0] for f in F]), np.stack([f[1] for f in F]), dur, loop)
    lf, rf = rest[B['LeftFoot']], rest[B['RightFoot']]; stance = [lf + [0.02, 0, 0.17], rf + [-0.05, 0, -0.12]]
    # hoe: lift over the right shoulder, strike, drag back
    n = int(round(1.9 * FPS)) + 1
    top = keys([(0, (0.02, sh + 0.02, 0.42)), (0.3, (-0.12, sh + 0.42, 0.18)), (0.42, (-0.12, sh + 0.45, 0.14)), (0.58, (0.02, sh - 0.36, 0.62)), (0.68, (0.02, sh - 0.40, 0.60)), (0.85, (0.02, sh - 0.42, 0.38)), (1, (0.02, sh + 0.02, 0.42))], n)
    dirn = keys([(0, (0.1, 0.35, 1)), (0.3, (0.0, 1, -0.45)), (0.42, (0, 1, -0.6)), (0.58, (0.05, -0.62, 1)), (0.68, (0.05, -0.75, 1)), (0.85, (0.05, -0.85, 0.8)), (1, (0.1, 0.35, 1))], n)
    bn = keys([(0, (4, 3)), (0.3, (-4, -4)), (0.42, (-5, -5)), (0.58, (17, 12)), (0.68, (20, 14)), (0.85, (19, 13)), (1, (4, 3))], n)
    def hoe(t, i):
        r = top[i]; d = norm(dirn[i]); l = r - d * 0.36 + np.array([0.05, 0, 0])
        W, h = pose(rest, base, hips=(0, -0.05 - 0.0025 * max(0, bn[i][0]), 0.0), bend=(bn[i][0] * 0.8, bn[i][1], bn[i][1]), head=(-6, 0), lh=l, rh=r,
                    lhr=(np.cross(d, [1, 0, 0]) * 0.6 + [-0.8, 0, 0.2], d), rhr=(np.cross(d, [1, 0, 0]) * 0.6 + [0.8, 0, 0.2], d), feet=stance)
        return curl(W, 75, 30, rest=rest), h
    clip('work-hoe', 1.9, hoe)
    # sow: left hand holds the seed bag at the hip, right hand scoops and casts in an arc
    m = int(round(2.4 * FPS)) + 1
    rh = keys([(0, (0.08, sh - 0.42, 0.26)), (0.18, (0.10, sh - 0.46, 0.24)), (0.42, (-0.10, sh - 0.22, 0.52)), (0.6, (-0.58, sh - 0.14, 0.34)), (0.72, (-0.62, sh - 0.2, 0.2)), (1, (0.08, sh - 0.42, 0.26))], m)
    tw = keys([(0, (8, 0)), (0.18, (10, 0)), (0.6, (-16, 0)), (0.72, (-18, 0)), (1, (8, 0))], m)
    def sow(t, i):
        W, h = pose(rest, base, hips=(0, -0.02, 0), bend=(5, 4, 4), twist=tw[i][0], head=(10, -tw[i][0] * 0.3), lh=(0.17, sh - 0.44, 0.20), rh=rh[i],
                    lhr=((-1, 0.0, 0.35), (0, 1, 0.3)), rhr=((0.1, -0.3, 1) if 0.3 < t < 0.8 else (0.6, -0.8, 0.3), (0.6, 0.6, 0)), feet=stance)
        return curl(W, 45 if t < 0.35 or t > 0.85 else 12, 15, rest=rest), h
    clip('work-sow', 2.4, sow)
    # pick: bend down to the plant, pluck, bring to the basket at the left hip
    m2 = int(round(2.6 * FPS)) + 1
    pr = keys([(0, (-0.05, sh - 0.95, 0.50)), (0.15, (-0.02, sh - 1.0, 0.52)), (0.25, (-0.04, sh - 0.92, 0.46)), (0.55, (0.12, sh - 0.62, 0.34)), (0.65, (0.12, sh - 0.66, 0.34)), (1, (-0.05, sh - 0.95, 0.50))], m2)
    bp = keys([(0, (30, 16)), (0.15, (33, 17)), (0.55, (22, 13)), (0.65, (22, 13)), (1, (30, 16))], m2)
    def pick(t, i):
        W, h = pose(rest, base, hips=(0, -0.16 - bp[i][0] * 0.002, -0.10), bend=(bp[i][0], bp[i][1], bp[i][1]), head=(-10, 0), lh=(0.20, sh - 0.72, 0.36), rh=pr[i], lhr=((-0.6, -0.5, 0.4), (0, 0.4, 1)), rhr=((0.2, -1, 0.25), (0.5, 0.1, 1)), feet=stance)
        return curl(W, 35, 20, rest=rest), h
    clip('work-pick', 2.6, pick)
    # water: can in the right hand, slow sweep
    def water(t, i):
        a = np.sin(t * 2 * np.pi)
        W, h = pose(rest, base, hips=(0, -0.02, 0), bend=(9, 6, 5), twist=a * 10, head=(12, 0), lh=(0.06 + a * 0.05, sh - 0.40, 0.42), rh=(-0.10 + a * 0.08, sh - 0.46, 0.36), lhr=((-0.8, -0.3, 0.5), (0, 0.3, 1)), rhr=((0.3, -1, 0.3), (0.3, 0.3, 1)), feet=stance)
        return curl(W, 70, 25, rest=rest), h
    clip('work-water', 3.0, water)
    # greet: right hand to the heart with a small bow, back to rest
    m3 = int(round(2.2 * FPS)) + 1; idl = base
    q = keys([(0, (0,)), (0.25, (1,)), (0.65, (1,)), (1, (0,))], m3); p0 = fk(rest, base)[B['RightHand']]
    def greet(t, i):
        k = q[i][0]; tgt = p0 * (1 - k) + np.array([0.01, sh - 0.13, 0.17]) * k; tgt = tgt + np.array([-0.05, 0, 0.09]) * np.sin(np.pi * k)
        W, h = pose(rest, base, bend=(4 * k, 5 * k, 4 * k), head=(1 + 4 * k, 0), rh=tgt, rp=(-1, -0.7, 0.1))
        if k > 0.3: W2, _ = pose(rest, base, bend=(4 * k, 5 * k, 4 * k), head=(1 + 4 * k, 0), rh=tgt, rp=(-1, -0.7, 0.1), rhr=((0.95, 0.35, 0.0), (0, 1, 0.1))); f = min(1, (k - 0.3) / 0.5); W[B['RightHand']] = mat(nl(W[B['RightHand']], W2[B['RightHand']], f)); W[B['RightFingers']] = W[B['RightThumb']] = W[B['RightHand']]
        for b in ('LeftUpperArm', 'LeftLowerArm', 'LeftHand', 'LeftFingers', 'LeftThumb'): W[B[b]] = W[B['UpperChest']] @ base[B['UpperChest']].T @ base[B[b]]
        return W, h
    clip('emote-greet', 2.2, greet, False)
    m4 = int(round(2.0 * FPS)) + 1; q4 = keys([(0, (0,)), (0.2, (1,)), (0.8, (1,)), (1, (0,))], m4)
    def wave(t, i):
        k = q4[i][0]; s = np.sin(t * 2 * np.pi * 3) * k; tgt = p0 * (1 - k) + np.array([-0.40 - 0.07 * s, sh + 0.30, 0.16]) * k + np.array([-0.08, 0, 0.12]) * np.sin(np.pi * k)
        W, h = pose(rest, base, head=(0, 0), rh=tgt, rp=(-0.8, -1, -0.1), rhr=((-0.25 * s - 0.05, 1, 0.05), (1, 0, 0.15)) if k > 0.6 else None)
        for b in ('LeftUpperArm', 'LeftLowerArm', 'LeftHand', 'LeftFingers', 'LeftThumb'): W[B[b]] = base[B[b]]
        return W, h
    clip('emote-wave', 2.0, wave, False)
    # carry: walking legs, arms hold a crate in front; and standing
    def hold(W, H):
        W = W.copy(); u = W[B['UpperChest']]; p = fk(rest, W, H * leg_len(rest))
        for s, sx in (('Left', 1), ('Right', -1)):
            a, l, h = (B[s + x] for x in ('UpperArm', 'LowerArm', 'Hand')); W[a] = u; W[l] = u
            ik(rest, W, p, a, l, h, p[B['Hips']] + np.array([sx * 0.19, 0.10, 0.40]), (sx * 0.7, -1, -0.5)); W[h] = W[B[s + 'Fingers']] = W[B[s + 'Thumb']] = frame((-sx * 0.35, 0.1, 1), (sx * 0.1, 1, 0)) @ frame(rest[B[s + 'Fingers']] - rest[h], rest[B[s + 'Thumb']] - rest[h]).T
        return curl(W, 30, 10, rest=rest)
    out['carry-walk'] = (np.stack([hold(w, h) for w, h in zip(walkW, walkH)]), walkH, 1.07, True)
    def cid(t, i): return hold(base, np.zeros(3)), np.zeros(3) + [0, -0.004 * np.sin(t * 2 * np.pi), 0]
    clip('carry-idle', 2.0, cid)
    return out


def nl(a, b, f):
    x, y = quat(a), quat(b); y = -y if x @ y < 0 else y; z = x * (1 - f) + y * f; return z / np.linalg.norm(z)


# our name -> library clip, loop. Names keep the keywords Actor / ThirdPersonView look for.
CLIPS = [('run', 'Jog_Fwd_Loop', 1), ('sprint', 'Sprint_Loop', 1),
         ('drive', 'Driving_Loop', 1), ('sit', 'Sitting_Idle_Loop', 1), ('sit-talk', 'Sitting_Talking_Loop', 1),
         ('kneel-work', 'Fixing_Kneeling', 1), ('interact-right', 'Interact', 0), ('pick-up', 'PickUp_Table', 0), ('push', 'Push_Loop', 1), ('crouch', 'Crouch_Idle_Loop', 1),
         ('jump', 'Jump_Loop', 1)]


GAIT = {}   # clip -> metres per second of the reference man, for GroundSpeed in PeopleData.cs


def arm(W, rest, s, chest, swing=0., elbow=14., out=9., turn=0.):
    """A hanging arm: swing forward (deg), elbow bend (deg), away from the body (deg). Palms face the thighs."""
    sx = 1 if s == 'Left' else -1; u, l, h = (B[s + n] for n in ('UpperArm', 'LowerArm', 'Hand')); r = np.radians
    a = chest @ np.array([sx * np.tan(r(out)), -1, np.tan(r(swing))]); b = chest @ np.array([sx * np.tan(r(out * .35)) - sx * np.tan(r(turn)), -1, np.tan(r(min(swing + elbow, 80)))])
    W[u] = between(chest @ (rest[l] - rest[u]), a) @ chest; W[l] = between(W[u] @ (rest[h] - rest[l]), b) @ W[u]; W[h] = W[B[s + 'Fingers']] = W[B[s + 'Thumb']] = W[l]


def torso(W, hips, lean, yaw=0., roll=0., head=0., look=0., breath=0.):
    """Pelvis rotation and a spine that brings the chest back to the front; returns the chest rotation."""
    W[0] = hips; k = [axis_angle([0, 1, 0], y) @ axis_angle([0, 0, 1], ro) @ axis_angle([1, 0, 0], p) for y, ro, p in ((-yaw * .5, -roll * .6, lean * .4), (-yaw * 1.0, -roll, lean * .8), (-yaw * 1.5, -roll, lean + breath))]
    for b, m in zip(('Spine', 'Chest', 'UpperChest'), k): W[B[b]] = axis_angle([0, 1, 0], yaw * .4) @ m
    c = W[B['UpperChest']]
    for s in ('Left', 'Right'): W[B[s + 'Shoulder']] = c
    W[B['Neck']] = axis_angle([0, 1, 0], look * .5) @ axis_angle([1, 0, 0], lean * .5 + head * .5); W[B['Head']] = axis_angle([0, 1, 0], look) @ axis_angle([1, 0, 0], head); return c


def gait(rest, name, T=1.07, stride=1.18, lean=2.5, swing=17., elbow=16., width=.075, lift=.035, head=0., bob=.014, behind=False, out=9., stance=.62):
    """A calm walk with feet that stand still on the ground: ankles from footstep geometry, knees by IK, the rest counter-swings."""
    n = int(round(T * 30)) + 1; v = stride / T; leg = leg_len(rest); an = rest[B['LeftFoot']][1]; GAIT[name] = v; heel, ball = np.array([0, -an, -.055]), np.array([0, -an, .125])
    ph = [(0, 20), (.09, 0), (.36, 0), (stance, -44), (.78, -20), (.93, 16), (1, 20)]; pt, pv = zip(*ph)
    from scipy.interpolate import PchipInterpolator; F = PchipInterpolator(pt, pv)
    def ground(t):
        f = float(F(t)); R = axis_angle([1, 0, 0], -f); p = heel if f > 0 else ball; z = v * T * (stance / 2 - t) - .02; return np.array([0, an, z]) + p - R @ p, f
    e = 1e-3; p1, p0 = ground(stance)[0], ground(0)[0]; d1 = (p1 - ground(stance - e)[0]) / e; d0 = (ground(e)[0] - p0) / e
    def foot(t):
        t = t % 1
        if t <= stance: return ground(t)
        w = 1 - stance; s = (t - stance) / w; h = np.array([2 * s**3 - 3 * s**2 + 1, s**3 - 2 * s**2 + s, -2 * s**3 + 3 * s**2, s**3 - s**2]); p = h[0] * p1 + h[1] * w * d1 + h[2] * p0 + h[3] * w * d0
        p[1] = max(p[1], an) + lift * np.sin(np.pi * s) ** 2; return p, float(F(t))
    Ws, Hs = [], []; la = np.linalg.norm(rest[B['LeftLowerLeg']] - rest[B['LeftUpperLeg']]) + np.linalg.norm(rest[B['LeftFoot']] - rest[B['LeftLowerLeg']]); drop = []
    for final in (False, True):
        for i in range(n):
            t = i / (n - 1); W = np.stack([np.eye(3)] * N); c = np.cos(2 * np.pi * t); mid = np.cos(2 * np.pi * (t - stance / 2))   # mid = 1: standing on the left foot
            yaw = -5 * np.cos(2 * np.pi * (t - .02)); roll = 1.8 * np.cos(2 * np.pi * (t - .12)); hp = axis_angle([0, 1, 0], yaw) @ axis_angle([0, 0, 1], roll)
            H = np.array([.016 * mid, bob * np.cos(4 * np.pi * (t - stance / 2)) - bob, .006 * np.sin(4 * np.pi * t)])
            if final: H[1] -= max(drop)
            ch = torso(W, hp, lean, yaw, roll, head)
            for s, sx, o in (('Left', 1, 0), ('Right', -1, .5)):
                if behind:
                    pass
                else: arm(W, rest, s, ch, swing=-swing * np.cos(2 * np.pi * (t + o - .02)) - 1, elbow=elbow + 7 * -np.cos(2 * np.pi * (t + o)), out=out)
            p = fk(rest, W, H)
            for s, sx, o in (('Left', 1, 0), ('Right', -1, .5)):
                q, f = foot(t + o); q = q + [sx * width, 0, rest[B[s + 'Foot']][2]]; u, l, a = (B[s + x] for x in ('UpperLeg', 'LowerLeg', 'Foot')); D = q - p[u]; L = np.linalg.norm(D); lim = .9985 * la
                if not final and L > lim: drop.append(-D[1] - np.sqrt(max(1e-6, lim * lim - D[0]**2 - D[2]**2)))
                ik(rest, W, p, u, l, a, q, (sx * .03, 0, 1)); W[a] = axis_angle([1, 0, 0], -f); W[B[s + 'Toes']] = axis_angle([1, 0, 0], -max(f, -8) if (t + o) % 1 < stance else -f * .5)
            if behind: hands_behind(rest, W, H, ch)
            if final: Ws.append(W); Hs.append(H / leg)
        drop = drop or [0.]
    Ws[-1] = Ws[0].copy(); Hs[-1] = Hs[0].copy(); return np.stack(Ws), np.stack(Hs), T, True


def hands_behind(rest, W, H, ch):
    p = fk(rest, W, H)
    for s, sx in (('Left', 1), ('Right', -1)):
        u, l, h = (B[s + n] for n in ('UpperArm', 'LowerArm', 'Hand')); W[u] = ch; W[l] = ch; g = p[0] + W[0] @ np.array([sx * .035, .03 + (.02 if sx > 0 else 0), -.215]); ik(rest, W, p, u, l, h, g, (sx * .9, -.1, -.55)); W[h] = W[B[s + 'Fingers']] = W[B[s + 'Thumb']] = frame((-sx * .9, -.45, .05), (0, .35, -1)) @ frame(rest[B[s + 'Fingers']] - rest[h], rest[B[s + 'Thumb']] - rest[h]).T


def stand(rest, dur=5., n=61, behind=False, hands=None, head=None, lean=1.0, weight=1.0):
    """Upright and at ease: weight on one leg, slow sway, breathing. hands(t) -> targets or None per side; head(t) -> (nod, look)."""
    Ws, Hs = [], []; leg = leg_len(rest)
    for i in range(n):
        t = i / (n - 1); W = np.stack([np.eye(3)] * N); a = np.sin(2 * np.pi * t); br = np.sin(4 * np.pi * t); hp = axis_angle([0, 1, 0], 2.5 * weight) @ axis_angle([0, 0, 1], 1.6 * weight + .4 * a); H = np.array([.020 * weight + .006 * a, -.012 - .001 * br, 0]); hd = head(t) if head else (1.0 + .8 * a, 3 * np.sin(2 * np.pi * t + 1)); ch = torso(W, hp, lean, 2.5 * weight, 1.6 * weight, hd[0], hd[1], -.7 * br)
        for s, o in (('Left', .4), ('Right', -.3)): arm(W, rest, s, ch, swing=1.5 * o + .6 * br, elbow=13, out=8.5)
        p = fk(rest, W, H)
        for s, sx in (('Left', 1), ('Right', -1)): u, l, f = (B[s + x] for x in ('UpperLeg', 'LowerLeg', 'Foot')); ik(rest, W, p, u, l, f, rest[f] + ([.005, 0, -.015] if sx > 0 else [-.03, 0, .05]), (sx * .05, 0, 1)); W[f] = W[B[s + 'Toes']] = axis_angle([0, 1, 0], 0 if sx > 0 else -8)
        if behind: hands_behind(rest, W, H, ch)
        if hands:
            for s, sx, g in zip(('Left', 'Right'), (1, -1), hands(t)):
                if g is None: continue
                k, tg, fd, th = g
                if k < .01: continue
                q = p[B['UpperChest']] + ch @ (np.array(tg, float) * [sx, 1, 1]); W2 = W.copy(); p2 = p.copy(); u, l, h = (B[s + x] for x in ('UpperArm', 'LowerArm', 'Hand')); q0 = p[h]; q = q0 * (1 - k) + q * k + np.array([sx * .04, 0, .05]) * np.sin(np.pi * k); W2[u] = ch; W2[l] = ch; ik(rest, W2, p2, u, l, h, q, (sx * .55, -1, -.45)); hw = ch @ frame(np.array(fd, float) * [sx, 1, 1], np.array(th, float) * [sx, 1, 1]) @ frame(rest[B[s + 'Fingers']] - rest[h], rest[B[s + 'Thumb']] - rest[h]).T
                f_ = k * k * (3 - 2 * k)
                for b, m in ((u, W2[u]), (l, W2[l])): W[b] = mat(nl(W[b], m, min(1, k * 1.6)))
                W[h] = W[B[s + 'Fingers']] = W[B[s + 'Thumb']] = mat(nl(W[l], hw, f_))
        Ws.append(W); Hs.append(H / leg)
    Ws[-1] = Ws[0].copy(); Hs[-1] = Hs[0].copy(); return np.stack(Ws), np.stack(Hs), dur, True


def ease(t, *ks):
    """Value of keyframes (t, v) with soft ends."""
    ts, vs = zip(*ks); i = max(0, min(len(ts) - 2, int(np.searchsorted(ts, t, 'right')) - 1)); f = (t - ts[i]) / (ts[i + 1] - ts[i]); f = f * f * (3 - 2 * f); return vs[i] * (1 - f) + vs[i + 1] * f


def people_clips(rest):
    """How people here stand, walk and talk."""
    o = {}; o['idle'] = stand(rest); o['idle-back'] = stand(rest, behind=True)
    def talk_h(t):
        r = ease(t, (0, 0), (.10, 1), (.42, 1), (.52, .0), (.62, 0), (.72, 1), (.90, 1), (1, 0)); l = ease(t, (0, 0), (.24, 0), (.32, 1), (.44, 1), (.54, 0), (1, 0)); b = np.sin(2 * np.pi * t * 5) * .035
        return (l, (.17, -.20 + b, .33), (-.25, .35, 1), (.35, .8, -.2)), (r, (.16 + .5 * b, -.17 - b, .34), (-.1, .5, 1), (.4, .85, -.3))
    o['talk'] = stand(rest, 5.2, 79, hands=talk_h, head=lambda t: (2 + 3.5 * np.sin(2 * np.pi * t * 4) * (.4 + .6 * np.sin(np.pi * t) ** 2), 5 * np.sin(2 * np.pi * t)))
    o['walk'] = gait(rest, 'walk'); o['walk-woman'] = gait(rest, 'walk-woman', T=1.0, stride=1.02, lean=2, swing=11, elbow=20, width=.055, lift=.028, out=10, bob=.011)
    o['walk-old'] = gait(rest, 'walk-old', T=1.25, stride=.86, lean=11, swing=9, elbow=22, width=.085, lift=.022, head=6, bob=.008, stance=.66)
    o['walk-formal'] = gait(rest, 'walk-formal', T=1.2, stride=1.08, lean=3, width=.08, lift=.03, head=1, behind=True); return o


SEATED = {'drive', 'sit', 'sit-talk', 'kneel-work', 'crouch'}


def skirt(W, H, rest, leg):
    """Skirt chains of a seated frame: each follows the leg that reaches furthest its way; when both go together, their mean."""
    K = (N - 26) // 2; p = fk(rest, W, H * leg); yaw = W[0][:, 2] * [1, 0, 1]; yaw = norm(yaw); right = np.cross([0, 1, 0], yaw); L, R_ = 'Left', 'Right'
    for lv, (bone, end) in enumerate((('UpperLeg', 'LowerLeg'), ('LowerLeg', 'Foot'))):
        a, b = W[B[L + bone]], W[B[R_ + bone]]; pa, pb = p[B[L + end]], p[B[R_ + end]]
        if lv: pa = pa + a @ np.array([0, -.03, -.05]); pb = pb + b @ np.array([0, -.03, -.05])
        for k in range(K):
            t = 2 * np.pi * k / K; d = yaw * np.cos(t) + right * np.sin(t); g = np.clip((pa - pb) @ d / (.24 if lv else .16), -1, 1); f = .5 - .5 * np.sin(g * np.pi / 2); W[26 + 2 * k + lv] = mat(nl(a, b, f))
    return W


def hoop(Ws, Hs, rest, leg, loop):
    """Skirt of a standing or walking clip: cloth hangs straight down and each side is only pushed out as far as a leg reaches that way."""
    from scipy.ndimage import gaussian_filter1d
    K = (N - 26) // 2; T = len(Ws); need = np.zeros((2, T, K)); V = np.zeros((2, T, K, 3)); D = np.zeros((T, K, 3)); Y = np.zeros((T, 3, 3)); low = rest[B['LeftFoot']][1]
    ra = [(rest[26 + 2 * k][[0, 2]] - rest[0][[0, 2]]) for k in range(K)]
    def angle(q, r, piv, d, c=None):
        v = q - piv
        if c is not None:   # the leg may stand between two chains: turn up to 24 degrees towards it, so the cloth between them clears it too
            h = (q - c) * [1, 0, 1]; m = np.linalg.norm(h)
            if m > .02: g = np.arccos(np.clip(h @ d / m, -1, 1)); v = v + d * (m * (np.cos(max(0, g - np.radians(24))) - np.cos(g)) if g < np.radians(100) else 0)
        return np.degrees(np.arctan2(v @ d + r, max(.06, -v[1])))
    def points(p, W, s, lv):
        u, l, f = (p[B[s + x]] for x in ('UpperLeg', 'LowerLeg', 'Foot'))
        if lv == 0: return [(l, .068), (u * .4 + l * .6, .082)]
        R = W[B[s + 'Foot']]; return [(l * .75 + f * .25, .075), (l * .45 + f * .55, .072), (f, .062), (f + R @ np.array([0, -.03, -.045]), .02), (f + R @ np.array([0, -.03, .03]), .035)]
    def rest_angle(k, lv, d):
        piv = rest[26 + 2 * k + lv]; I = np.stack([np.eye(3)] * N); return max(angle(q, r, piv, d, rest[0]) for s in ('Left', 'Right') for q, r in points(rest, I, s, lv))
    for t in range(T):
        f = norm(Ws[t][0][:, 2] * [1, 0, 1]); Y[t] = np.stack([np.cross([0, 1, 0], f), [0, 1, 0], f], 1)
    for lv in (0, 1):
        for t in range(T):
            W = Ws[t]; p = fk(rest, W, Hs[t] * leg)
            for k in range(K):
                a = 2 * np.pi * k / K; d0 = np.array([np.sin(a), 0, np.cos(a)]); d = Y[t] @ d0; D[t, k] = d; piv = p[0] + Y[t] @ (rest[26 + 2 * k] - rest[0])
                if lv: piv = piv + W[26 + 2 * k] @ (rest[27 + 2 * k] - rest[26 + 2 * k])
                slack = max(0, 2 - rest_angle(k, lv, d0)) if lv else 2.5   # the robe already stands off the leg by this much
                ra_ = rest_angle(k, lv, d0) + slack; best = (max(-3, max(angle(q, r, piv, d) for s in ('Left', 'Right') for q, r in points(p, W, s, lv)) - ra_), d)
                for o, f in ((-50, .92), (-25, 1), (25, 1), (50, .92)):   # a leg between two chains takes both with it, its own way
                    e = axis_angle([0, 1, 0], o) @ d; m = (max(angle(q, r, piv, e) for s in ('Left', 'Right') for q, r in points(p, W, s, lv)) - ra_) * f
                    if m > max(best[0], 4): best = (m, e)
                need[lv, t, k] = min(80, best[0]); V[lv, t, k] = best[1] * need[lv, t, k]
        g = V[lv]; sm = np.concatenate([gaussian_filter1d(g[:-1], 1.2, axis=0, mode='wrap'), np.zeros((1, K, 3))]) if loop and T > 6 else gaussian_filter1d(g, 1.2, axis=0, mode='nearest')
        if loop and T > 6: sm[-1] = sm[0]
        for t in range(T):
            for k in range(K):   # cloth is slower than the leg, but never inside it
                v = sm[t, k]; m = np.linalg.norm(g[t, k]); u_ = g[t, k] / max(m, 1e-6); v = v + u_ * max(0, m - v @ u_); a = np.linalg.norm(v)
                Ws[t][26 + 2 * k + lv] = (axis_angle(np.cross([0, -1, 0], v / a), min(a, 80)) if a > .05 else np.eye(3)) @ Y[t]
    return Ws


RELAX = {'sit', 'sit-talk', 'crouch', 'jump', 'emote-greet', 'emote-wave'}


def build(rest):
    lib = Lib(); A = align(lib, rest); out = []; raw = {}
    for n, src, loop in CLIPS:
        W, H, dur = retarget(lib, A, rest, src); raw[n] = (W, H, dur, bool(loop))
    ours = people_clips(rest); raw.update(authored(rest, ours['idle'][0][0], ours['walk'][0], ours['walk'][1])); raw.update(ours)
    leg = leg_len(rest)
    for n, (W, H, dur, loop) in raw.items():
        if n in RELAX or n in ours: W = np.stack([curl(w.copy(), 10, 4, rest=rest) for w in W])   # loose hands, not fists
        W = np.stack([skirt(w.copy(), h, rest, leg) for w, h in zip(W, H)]) if n in SEATED else hoop(W.copy(), H, rest, leg, loop)
        T = len(W); L = np.zeros((T, N, 3, 3))
        for i in range(N): L[:, i] = W[:, i] if PARENT[i] < 0 else np.transpose(W[:, PARENT[i]], (0, 2, 1)) @ W[:, i]
        q = quat(L)
        for t in range(1, T):
            f = (q[t] * q[t - 1]).sum(-1) < 0; q[t][f] *= -1
        out.append((n, (T - 1) / dur, loop, H, q))
    return out, raw
