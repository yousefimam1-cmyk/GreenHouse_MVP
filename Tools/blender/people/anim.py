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
        W, h = pose(rest, base, bend=(4 * k, 5 * k, 4 * k), head=(9 * k, 0), rh=tgt, rp=(-1, -0.7, 0.1))
        if k > 0.3: W2, _ = pose(rest, base, bend=(4 * k, 5 * k, 4 * k), head=(9 * k, 0), rh=tgt, rp=(-1, -0.7, 0.1), rhr=((0.95, 0.35, 0.0), (0, 1, 0.1))); f = min(1, (k - 0.3) / 0.5); W[B['RightHand']] = mat(nl(W[B['RightHand']], W2[B['RightHand']], f)); W[B['RightFingers']] = W[B['RightThumb']] = W[B['RightHand']]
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
    out['carry-walk'] = (np.stack([hold(w, h) for w, h in zip(walkW, walkH)]), walkH, (len(walkW) - 1) / FPS, True)
    def cid(t, i): return hold(base, np.zeros(3)), np.zeros(3) + [0, -0.004 * np.sin(t * 2 * np.pi), 0]
    clip('carry-idle', 2.0, cid)
    return out


def nl(a, b, f):
    x, y = quat(a), quat(b); y = -y if x @ y < 0 else y; z = x * (1 - f) + y * f; return z / np.linalg.norm(z)


# our name -> library clip, loop. Names keep the keywords Actor / ThirdPersonView look for.
CLIPS = [('idle', 'Idle_Loop', 1), ('walk', 'Walk_Loop', 1), ('walk-formal', 'Walk_Formal_Loop', 1), ('run', 'Jog_Fwd_Loop', 1), ('sprint', 'Sprint_Loop', 1),
         ('talk', 'Idle_Talking_Loop', 1), ('drive', 'Driving_Loop', 1), ('sit', 'Sitting_Idle_Loop', 1), ('sit-talk', 'Sitting_Talking_Loop', 1),
         ('kneel-work', 'Fixing_Kneeling', 1), ('interact-right', 'Interact', 0), ('pick-up', 'PickUp_Table', 0), ('push', 'Push_Loop', 1), ('crouch', 'Crouch_Idle_Loop', 1),
         ('jump', 'Jump_Loop', 1)]


def skirt(W, H, rest, leg):
    """Skirt chains of a frame: each follows the leg that reaches furthest its way; between the legs, and when both go together (sitting), their mean."""
    K = (N - 26) // 2; p = fk(rest, W, H * leg); yaw = W[0][:, 2] * [1, 0, 1]; yaw = norm(yaw); right = np.cross([0, 1, 0], yaw); L, R_ = 'Left', 'Right'
    for lv, (bone, end) in enumerate((('UpperLeg', 'LowerLeg'), ('LowerLeg', 'Foot'))):
        a, b = W[B[L + bone]], W[B[R_ + bone]]; pa, pb = p[B[L + end]], p[B[R_ + end]]
        if lv: pa = pa + a @ np.array([0, -.03, -.05]); pb = pb + b @ np.array([0, -.03, -.05])
        for k in range(K):
            t = 2 * np.pi * k / K; d = yaw * np.cos(t) + right * np.sin(t); g = np.clip((pa - pb) @ d / (.24 if lv else .16), -1, 1); f = .5 - .5 * np.sin(g * np.pi / 2); W[26 + 2 * k + lv] = mat(nl(a, b, f))
    return W


RELAX = {'idle', 'walk', 'walk-formal', 'talk', 'sit', 'sit-talk', 'emote-greet', 'emote-wave', 'crouch', 'jump'}


def build(rest):
    lib = Lib(); A = align(lib, rest); out = []; raw = {}
    for n, src, loop in CLIPS:
        W, H, dur = retarget(lib, A, rest, src); raw[n] = (W, H, dur, bool(loop))
    raw.update(authored(rest, raw['idle'][0][0], raw['walk'][0], raw['walk'][1]))
    leg = leg_len(rest)
    for n, (W, H, dur, loop) in raw.items():
        if n in RELAX: W = np.stack([curl(w.copy(), 16, 6, rest=rest) for w in W])   # loose hands, not fists
        W = np.stack([skirt(w.copy(), h, rest, leg) for w, h in zip(W, H)])
        T = len(W); L = np.zeros((T, N, 3, 3))
        for i in range(N): L[:, i] = W[:, i] if PARENT[i] < 0 else np.transpose(W[:, PARENT[i]], (0, 2, 1)) @ W[:, i]
        q = quat(L)
        for t in range(1, T):
            f = (q[t] * q[t - 1]).sum(-1) < 0; q[t][f] *= -1
        out.append((n, (T - 1) / dur, loop, H, q))
    return out, raw
