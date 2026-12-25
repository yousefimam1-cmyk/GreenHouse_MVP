"""MakeHuman CC0 assets -> numpy bodies: base mesh, morph targets, clothes fitting, joints, skin weights.
Data (not in the repo): run fetch.sh, then set MH_DATA / MH_SYS. Own code, only the CC0 data files are read."""
import os, json, glob
import numpy as np

D = os.environ.get('MH_DATA', '/tmp/people/dl/mh/makehuman/data')
S = os.environ.get('MH_SYS', '/tmp/people/dl/sys')

BONES = ['Hips', 'Spine', 'Chest', 'UpperChest', 'Neck', 'Head',
         'LeftShoulder', 'LeftUpperArm', 'LeftLowerArm', 'LeftHand', 'LeftFingers', 'LeftThumb',
         'RightShoulder', 'RightUpperArm', 'RightLowerArm', 'RightHand', 'RightFingers', 'RightThumb',
         'LeftUpperLeg', 'LeftLowerLeg', 'LeftFoot', 'LeftToes',
         'RightUpperLeg', 'RightLowerLeg', 'RightFoot', 'RightToes']
PARENT = [-1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 9, 9, 3, 12, 13, 14, 15, 15, 0, 18, 19, 20, 0, 22, 23, 24]
SKIRT = 6   # chains of the skirt round the hips (0 = front, then towards the person's left), two bones each: hip to knee, knee to hem
for _k in range(SKIRT): BONES += [f'Skirt{_k}A', f'Skirt{_k}B']; PARENT += [0, len(BONES) - 2]
B = {n: i for i, n in enumerate(BONES)}
# joint (bone head) of each of our bones in the MakeHuman default rig; .L is +x (the person's left)
_HEADS = {'Hips': 'spine05', 'Spine': 'spine04', 'Chest': 'spine03', 'UpperChest': 'spine02', 'Neck': 'neck01', 'Head': 'head',
          'Shoulder': 'clavicle', 'UpperArm': 'upperarm01', 'LowerArm': 'lowerarm01', 'Hand': 'wrist', 'Fingers': 'finger3-1', 'Thumb': 'finger1-2',
          'UpperLeg': 'upperleg01', 'LowerLeg': 'lowerleg01', 'Foot': 'foot', 'Toes': 'toe2-1'}


def _map_bone(n):
    side = 'Left' if n.endswith('.L') else 'Right' if n.endswith('.R') else ''
    k = n[:-2] if side else n
    if k in ('spine05', 'root') : return 'Hips'
    if k == 'pelvis': return 'Hips'
    if k == 'spine04': return 'Spine'
    if k == 'spine03': return 'Chest'
    if k in ('spine02', 'spine01', 'breast'): return 'UpperChest'
    if k.startswith('neck'): return 'Neck'
    if k in ('clavicle', 'shoulder01'): return side + 'Shoulder'
    if k.startswith('upperarm'): return side + 'UpperArm'
    if k.startswith('lowerarm'): return side + 'LowerArm'
    if k == 'wrist' or k.startswith('metacarpal') or k == 'finger1-1': return side + 'Hand'
    if k.startswith('finger1'): return side + 'Thumb'
    if k.startswith('finger'): return side + 'Fingers'
    if k.startswith('upperleg'): return side + 'UpperLeg'
    if k.startswith('lowerleg'): return side + 'LowerLeg'
    if k == 'foot': return side + 'Foot'
    if k.startswith('toe'): return side + 'Toes'
    return 'Head'


def load_obj(path):
    v, vt, f, ft, grp, g = [], [], [], [], [], ''
    for l in open(path, errors='ignore'):
        if l.startswith('v '): v.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('vt '): vt.append([float(x) for x in l.split()[1:3]])
        elif l[:2] in ('g ', 'o '): g = l.split()[1] if len(l.split()) > 1 else ''
        elif l.startswith('f '):
            p = [x.split('/') for x in l.split()[1:]]
            f.append([int(x[0]) - 1 for x in p]); ft.append([int(x[1]) - 1 if len(x) > 1 and x[1] else 0 for x in p]); grp.append(g)
    return np.array(v), np.array(vt), f, ft, grp


class Base:
    def __init__(s):
        s.v, s.vt, s.f, s.ft, s.grp = load_obj(D + '/3dobjs/base.obj')
        s.body = [i for i, g in enumerate(s.grp) if g == 'body']
        sk = json.load(open(D + '/rigs/default.mhskel')); s.joints = sk['joints']; s.mhb = sk['bones']
        w = json.load(open(D + '/rigs/default_weights.mhw'))['weights']
        s.w = np.zeros((len(s.v), len(BONES)))
        for b, l in w.items():
            if not l: continue
            a = np.array(l); np.add.at(s.w[:, B[_map_bone(b)]], a[:, 0].astype(int), a[:, 1])
        t = s.w.sum(1); s.w[t > 0] /= t[t > 0][:, None]
        s.cache = {}

    def target(s, name):
        if name not in s.cache:
            a = [l.split() for l in open(f'{D}/targets/{name}.target') if l.strip() and l[0] != '#']
            s.cache[name] = (np.array([int(x[0]) for x in a], int), np.array([[float(y) for y in x[1:4]] for x in a]).reshape(-1, 3))
        return s.cache[name]

    def morph(s, sex='male', age=0.3, child=0.0, eth=(0.68, 0.24, 0.08), weight=0.0, muscle=0.0, height=0.0, prop=0.0, extra=None):
        """age = weights of (young, old) by one number 0..1 when child == 0; extra = {target: amount}. Decimetres, y up, z front."""
        v = s.v.copy()
        def add(n, k):
            if abs(k) < 1e-4: return
            i, d = s.target(n); v[i] += d * k
        ages = {'child': child, 'old': (1 - child) * age, 'young': (1 - child) * (1 - age)}
        wn = {'averageweight': 1 - abs(weight), 'maxweight': max(0, weight), 'minweight': max(0, -weight)}
        mn = {'averagemuscle': 1 - abs(muscle), 'maxmuscle': max(0, muscle), 'minmuscle': max(0, -muscle)}
        for a, ka in ages.items():
            for e, ke in zip(('caucasian', 'african', 'asian'), eth): add(f'macrodetails/{e}-{sex}-{a}', ka * ke)
            for m, km in mn.items():
                for w, kw in wn.items():
                    k = ka * km * kw
                    if k <= 0: continue
                    add(f'macrodetails/universal-{sex}-{a}-{m}-{w}', k)
                    if height: add(f'macrodetails/height/{sex}-{a}-{m}-{w}-' + ('maxheight' if height > 0 else 'minheight'), k * abs(height))
                    if prop: add(f'macrodetails/proportions/{sex}-{a}-{m}-{w}-' + ('idealproportions' if prop > 0 else 'uncommonproportions'), k * abs(prop))
        for n, k in (extra or {}).items():
            for t in ([n.replace('*', 'l'), n.replace('*', 'r')] if '*' in n else [n]): add(t, k)
        return v

    def relax_hands(s, v):
        """The scan pose has spread, straight fingers: bring them together and let them curl a little, as hanging hands do."""
        from rig import axis_angle, norm, between
        if not hasattr(s, 'fw'): s.fw = json.load(open(D + '/rigs/default_weights.mhw'))['weights']
        v = v.copy(); J = lambda b, e='head': s.joint(v, s.mhb[b][e])
        for c in 'LR':
            w = J('wrist.' + c); mid = norm(J(f'finger3-3.{c}', 'tail') - J('finger3-1.' + c)); ac = norm(J('finger2-1.' + c) - J('finger5-1.' + c)); n = norm(np.cross(mid, ac)); n = n * np.sign((J(f'finger1-3.{c}', 'tail') - w) @ n); out = v.copy()
            for f in (1, 2, 3, 4, 5):
                P = [J(f'finger{f}-{k}.{c}') for k in (1, 2, 3)]; tip = J(f'finger{f}-3.{c}', 'tail'); d = norm(tip - P[0]); fl = d - n * (d @ n); R = np.eye(3); p = P[0]; prev = P[0]
                ang = {1: (0, 8, 10), 2: (9, 17, 12), 3: (13, 20, 14), 4: (17, 23, 15), 5: (21, 25, 16)}[f]; ax = norm(np.cross(norm(fl), n))
                R = between(norm(fl), norm(mid * .72 + norm(fl) * .28 + ac * (3 - f) * .03)) if f > 1 else axis_angle(np.cross(d, mid), 16)
                for k in range(3):
                    p = p if k == 0 else p + R @ (P[k] - prev); prev = P[k]; R = axis_angle(ax, ang[k]) @ R; l = np.array(s.fw[f'finger{f}-{k + 1}.{c}']); i = l[:, 0].astype(int); g = l[:, 1:2]; out[i] += g * ((v[i] - P[k]) @ R.T + p - v[i])
            v = out
        return v

    def joint(s, v, name): return v[s.joints[name]].mean(0)

    def rest(s, v):
        out = []
        for n in BONES[:26]:
            side = 'Left' if n.startswith('Left') else 'Right' if n.startswith('Right') else ''
            k = _HEADS[n[len(side):]] + ('.' + side[0] if side else '')
            out.append(s.joint(v, s.mhb[k]['head']))
        j = np.array(out)
        up = [s.joint(v, s.mhb['upperleg01.' + c]['head']) for c in 'LR']
        j[0] = np.array([0, (up[0][1] + up[1][1]) / 2 + 0.25, (up[0][2] + j[0][2]) / 2])
        return np.concatenate([j, np.zeros((2 * SKIRT, 3))])


def skirt_joints(j):
    """Pivots of the skirt chains on a posed body."""
    hip, kn = j[0], j[B['LeftLowerLeg']][1]; s = (j[B['LeftUpperLeg']][1] - j[B['LeftFoot']][1]) / .85; j = j.copy()
    for k in range(SKIRT):
        a = 2 * np.pi * k / SKIRT; d = np.array([np.sin(a), 0, np.cos(a)]); j[26 + 2 * k] = [d[0] * .15 * s, hip[1] - .02, hip[2] + d[2] * .11 * s]; j[27 + 2 * k] = [d[0] * .19 * s, kn, hip[2] + d[2] * .16 * s]
    return j


def fit(mhclo, v, dir_=None):
    """Fit an .mhclo / .proxy asset (3 base verts + offsets) to a morphed base. Returns verts, vt, faces, facevt, ref index (n,3), ref weights."""
    p = {'x_scale': None, 'y_scale': None, 'z_scale': None}; rows = []; on = False; obj = None
    for l in open(mhclo, errors='ignore'):
        t = l.split()
        if not t or t[0] == '#': continue
        if t[0] in p: p[t[0]] = (int(t[1]), int(t[2]), float(t[3])); continue
        if t[0] == 'obj_file': obj = t[1]; continue
        if t[0] == 'verts': on = True; continue
        if on:
            try: x = [float(a) for a in t]
            except ValueError: on = not rows; continue   # some files name the material after 'verts'
            if len(x) == 1: rows.append([x[0], x[0], x[0], 1, 0, 0, 0, 0, 0])
            elif len(x) >= 9: rows.append(x[:9])
            elif len(x) == 6: rows.append(x + [0, 0, 0])
            else: on = False
    r = np.array(rows); idx = r[:, :3].astype(int); w = r[:, 3:6]; off = r[:, 6:9]
    sc = np.array([abs(v[p[k][0]][i] - v[p[k][1]][i]) / p[k][2] if p[k] else 1.0 for i, k in enumerate(('x_scale', 'y_scale', 'z_scale'))])
    pos = (v[idx] * w[:, :, None]).sum(1) + off * sc
    _, vt, f, ft, _ = load_obj(os.path.join(os.path.dirname(mhclo), obj))
    return pos, vt, f, ft, idx, w
