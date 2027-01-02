"""human.py - reads the MakeHuman base mesh, shape targets, rig and fitted pieces (all CC0, makehumancommunity.org) and poses them for the game."""
import json, glob, os
from core import *
MH = os.environ.get('MH', '/tmp/body/mh'); D = MH + '/makehuman/makehuman/data/'; SYS = MH + '/x_makehuman_system_assets/'
def obj(path):
    v, vt, f, ft, g, cur = [], [], [], [], [], ''
    for l in open(path, errors='ignore'):
        p = l.split()
        if not p: continue
        if p[0] == 'v': v.append([float(x) for x in p[1:4]])
        elif p[0] == 'vt': vt.append([float(x) for x in p[1:3]])
        elif p[0] == 'g': cur = p[1] if len(p) > 1 else ''
        elif p[0] == 'f':
            q = [x.split('/') for x in p[1:]]; i = [int(x[0]) - 1 for x in q]; j = [int(x[1]) - 1 if len(x) > 1 and x[1] else 0 for x in q]
            for k in range(1, len(i) - 1): f.append((i[0], i[k], i[k + 1])); ft.append((j[0], j[k], j[k + 1])); g.append(cur)
    return np.array(v), np.array(vt if vt else [[0, 0]]), np.array(f), np.array(ft), np.array(g)
BV, BT, BF, BFT, BG = obj(D + '3dobjs/base.obj')
def target(name):
    o = np.zeros_like(BV); p = D + 'targets/' + name + '.target'
    for l in open(p):
        q = l.split()
        if len(q) == 4 and q[0][0] != '#': o[int(q[0])] = [float(x) for x in q[1:]]
    return o
BONES = ['hips', 'spine', 'chest', 'neck', 'head', 'jaw', 'eyeR', 'lidR', 'eyeL', 'lidL']; PARENT = [-1, 0, 1, 2, 3, 4, 4, 4, 4, 4]
for s in 'RL':
    b = len(BONES); BONES += [x + s for x in ('uarm', 'farm', 'hand', 'fing', 'tip', 'thumb', 'thigh', 'shin', 'foot')]; PARENT += [2, b, b + 1, b + 2, b + 3, b + 2, 0, b + 6, b + 7]
BI = {b: i for i, b in enumerate(BONES)}
def mine(n):
    """MakeHuman bone -> ours. Their .L is at +x seen in their right handed space; in the engine +x is the right side."""
    s = 'R' if n.endswith('.L') else 'L'; b = n.split('.')[0]
    if b.startswith('finger1'): return 'thumb' + s
    if b.startswith('finger'): return ('fing' if b.endswith('-1') else 'tip') + s
    for k, m in (('metacarpal', 'hand'), ('wrist', 'hand'), ('lowerarm', 'farm'), ('upperarm', 'uarm'), ('upperleg', 'thigh'), ('lowerleg', 'shin'), ('foot', 'foot'), ('toe', 'foot'), ('eye', 'eye'), ('orbicularis03', 'lid')):
        if b.startswith(k): return m + s
    if b.startswith(('clavicle', 'shoulder', 'breast')): return 'chest'
    if b in ('root', 'spine05') or b.startswith('pelvis'): return 'hips'
    if b in ('spine04', 'spine03'): return 'spine'
    if b in ('spine02', 'spine01'): return 'chest'
    if b in ('neck01', 'neck02'): return 'neck'
    if b == 'jaw' or b.startswith(('tongue', 'oris04', 'oris05', 'oris06', 'oris07', 'special04')): return 'jaw'
    return 'head'
_rig = json.load(open(D + 'rigs/default.mhskel')); _w = json.load(open(D + 'rigs/default_weights.mhw'))['weights']
BW = np.zeros((len(BV), len(BONES)))
for b, L in _w.items():
    for i, w in L: BW[i, BI[mine(b)]] += w
BW[BW.sum(1) == 0, BI['head']] = 1; BW /= BW.sum(1)[:, None]
def turn(ax, a): ax = unit(np.asarray(ax, float)); K = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]]); return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K
class Human:
    def __init__(s, mix, arm=24, size=None):
        v = BV.copy()
        for n, w in mix.items(): v += w * target(n)
        v *= .1; J = lambda k: v[_rig['joints'][k]].mean(0); hd = lambda b: J(_rig['bones'][b]['head']); R = np.zeros((len(BONES), 3))
        for k, b in dict(hips='spine05', spine='spine04', chest='spine02', neck='neck01', head='head', jaw='jaw').items(): R[BI[k]] = hd(b)
        for s_, q in (('R', '.L'), ('L', '.R')):
            for k, b in dict(uarm='upperarm01', farm='lowerarm01', hand='wrist', fing='finger3-1', tip='finger3-2', thumb='finger1-1', thigh='upperleg01', shin='lowerleg01', foot='foot', eye='eye', lid='eye').items(): R[BI[k + s_]] = hd(b + q)
        body = np.unique(BF[BG == 'body']); k = (size / (v[body, 1].max() - v[body, 1].min())) if size else 1; v *= k; R *= k; lo = v[body, 1].min(); v[:, 1] -= lo; R[:, 1] -= lo
        # a calm stance: arms down to `arm` degrees from the vertical, elbows nearly straight, feet under the hips
        Q = {}
        for s_ in 'RL':
            j = lambda b: R[BI[b + s_]]; sg = 1 if s_ == 'R' else -1; u = j('farm') - j('uarm'); f = j('hand') - j('farm'); Q['uarm' + s_] = turn((0, 0, 1), sg * np.radians(arm) - np.arctan2(u[0], -u[1])); f2 = Q['uarm' + s_] @ f
            ty = unit(np.array([sg * np.sin(np.radians(arm - 7)), -np.cos(np.radians(arm - 7)), .17])); ax = np.cross(unit(f2), ty); W_ = turn(ax, np.arcsin(min(1, np.linalg.norm(ax)))); Q['farm' + s_] = Q['uarm' + s_].T @ W_ @ Q['uarm' + s_]
            l = j('foot') - j('thigh'); a = np.arctan2(sg * .098 - j('thigh')[0], -l[1]) - np.arctan2(l[0], -l[1]); Q['thigh' + s_] = turn((0, 0, 1), a); Q['foot' + s_] = turn((0, 0, 1), -a)
        M = np.tile(np.eye(4), (len(BONES), 1, 1))
        for i, b in enumerate(BONES):
            m = np.eye(4)
            if b in Q: m[:3, :3] = Q[b]; m[:3, 3] = R[i] - Q[b] @ R[i]
            M[i] = (M[PARENT[i]] if PARENT[i] >= 0 else np.eye(4)) @ m
        s.v = np.einsum('vb,bij,vj->vi', BW, M[:, :3, :3], v) + BW @ M[:, :3, 3]; s.R = np.einsum('bij,bj->bi', M[:, :3, :3], R) + M[:, :3, 3]
        sh = np.array([0, s.v[body, 1].min(), (s.R[BI['hips']][2] + s.R[BI['neck']][2]) / 2 + .012]); s.v -= sh; s.R -= sh
        t = BF[BG == 'body']; s.n = np.zeros_like(s.v); s.n = vnorm(s.v, t); s.j = {b: s.R[i] for b, i in BI.items()}; s.body = np.unique(t)
    def fit(s, path):
        """a .mhclo piece on this body -> positions, weights, uv corners"""
        sc = {}; rows = []; on = False; d = os.path.dirname(path); o = None
        for l in open(path, errors='ignore'):
            p = l.split()
            if not p or p[0][0] == '#': 
                continue
            if p[0] in ('x_scale', 'y_scale', 'z_scale'): sc[p[0][0]] = (int(p[1]), int(p[2]), float(p[3]))
            elif p[0] == 'obj_file': o = d + '/' + p[1]
            elif p[0] == 'verts': on = True
            elif on and p[0].lstrip('-').isdigit():
                if len(p) == 1: rows.append([int(p[0])] * 3 + [1, 0, 0, 0, 0, 0])
                elif len(p) >= 9: rows.append([int(x) for x in p[:3]] + [float(x) for x in p[3:9]])
            elif on and p[0] in ('delete_verts', 'weights'): on = False
        A = np.array(rows); i = A[:, :3].astype(int); w = A[:, 3:6]; k = [abs(s.v[sc[c][0]][q] - s.v[sc[c][1]][q]) / sc[c][2] if c in sc else .1 for q, c in enumerate('xyz')]
        v, vt, f, ft, _ = obj(o); P = np.einsum('ik,ikj->ij', w, s.v[i]) + A[:, 6:9] * k; W = np.einsum('ik,ikj->ij', w, BW[i]); W = np.clip(W, 0, None); W /= W.sum(1)[:, None]; return P, W, vt, f, ft
def corners(P, W, vt, f, ft, N=None):
    """one vertex per (position, uv)"""
    N = vnorm(P, f) if N is None else N; u, inv = np.unique(np.stack([f.ravel(), ft.ravel()], 1), axis=0, return_inverse=True); t = inv.reshape(f.shape).astype(np.int32)
    return dict(P=P[u[:, 0]].astype(F), W=W[u[:, 0]], uv=vt[u[:, 1]].astype(F), N=N[u[:, 0]].astype(F), t=t)
class Solid:
    """distance to a dense skin of points with normals"""
    def __init__(s, *parts): s.p = np.concatenate([a for a, _ in parts]); s.n = np.concatenate([b for _, b in parts]); s.k = cKDTree(s.p)
    def q(s, P): d, j = s.k.query(P, 8); w = 1 / (d + .004)**2; w /= w.sum(1)[:, None]; n = s.n[j]; e = ((P[:, None] - s.p[j]) * n).sum(2); return (e * w).sum(1), unit((n * w[..., None]).sum(1)), d[:, 0]
    def __call__(s, P): return s.q(P)[0]
MAN = {'macrodetails/caucasian-male-young': .62, 'macrodetails/asian-male-young': .18, 'macrodetails/african-male-young': .20, 'macrodetails/universal-male-young-averagemuscle-averageweight': .8, 'macrodetails/universal-male-young-averagemuscle-maxweight': .2}
WOMAN = {'macrodetails/caucasian-female-young': .66, 'macrodetails/asian-female-young': .17, 'macrodetails/african-female-young': .17, 'macrodetails/universal-female-young-averagemuscle-averageweight': 1.}
