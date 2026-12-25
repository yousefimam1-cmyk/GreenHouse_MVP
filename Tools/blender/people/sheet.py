"""Reads people.bytes the way the game does and draws preview sheets (same meshes, LODs, weights, clips and atlases). python3 sheet.py out.jpg [recipe,recipe...] """
import struct, sys, os, numpy as np, view
from rig import mat, norm
OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../../Assets/Resources/People'))


class Data:
    def __init__(s, path=OUT + '/people.bytes'):
        b = open(path, 'rb').read(); s.p = 0
        def r(f): v = struct.unpack_from('<' + f, b, s.p); s.p += struct.calcsize('<' + f); return v if len(v) > 1 else v[0]
        def st(): n = r('B'); t = b[s.p:s.p + n].decode(); s.p += n; return t
        def arr(t, n, k): a = np.frombuffer(b, t, n * k, s.p).reshape(n, k); s.p += a.nbytes; return a
        assert b[:4] == b'MZPL'; s.p = 4; ver, N = r('BB'); s.par = arr('i1', N, 1)[:, 0]; s.bones = [st() for _ in range(N)]; s.bodies = []; s.parts = []; s.rec = {}; s.clips = {}
        for _ in range(r('B')): n = st(); sex, sk, h = r('BBf'); s.bodies.append(dict(name=n, sex=sex, skin=sk, h=h, j=arr('<f4', N, 3).astype(float)))
        for _ in range(r('B')):
            n = st(); ch, at, two = r('BBB'); L = []
            for _ in range(r('B')): nv, nt = r('HH'); L.append(dict(uv=arr('<u2', nv, 2) / 65535, w=arr('u1', nv, 8), t=arr('<u2', nt, 3).astype(int)))
            s.parts.append(dict(name=n, ch=ch, atlas=at, two=two, lods=L))
        for _ in range(r('H')): a, c = r('BB'); s.rec[a, c] = [(arr('<i2', len(l['uv']), 3) / 16000, arr('i1', len(l['uv']), 3) / 127) for l in s.parts[c]['lods']]
        for _ in range(r('B')): n = st(); loop, fps, T = r('BfH'); s.clips[n] = (loop, fps, arr('<f4', T, 3), arr('<i2', T * N, 4).reshape(T, N, 4) / 32767)
        s.morph = {}
        for _ in range(r('B')):
            n = st(); s.morph[n] = {}
            for _ in range(r('B')): pi, k = r('BH'); ix = arr('<u2', k, 1)[:, 0]; s.morph[n][pi] = (ix, arr('<i2', k, 3) / 16000)
        assert s.p == len(b); s.pi = {p['name']: i for i, p in enumerate(s.parts)}; s.bi = {p['name']: i for i, p in enumerate(s.bodies)}; s.N = N

    def pose(s, body, clip, t):
        j = s.bodies[body]['j']; W = np.zeros((s.N, 3, 3)); p = np.zeros((s.N, 3)); leg = j[18, 1] - j[20, 1]
        if clip is None: return np.stack([np.eye(3)] * s.N), j
        _, _, H, q = s.clips[clip]; k = int(t * (len(q) - 1)); L = mat(q[k]); 
        for i in range(s.N): a = s.par[i]; W[i] = L[i] if a < 0 else W[a] @ L[i]; p[i] = j[0] + H[k] * leg if a < 0 else p[a] + W[a] @ (j[i] - j[a])
        return W, p


SKIN = {'light': (1.06, 1.02, .98), 'olive': (.97, .93, .88), 'tan': (.84, .77, .70), 'brown': (.66, .57, .50), 'dark': (.47, .39, .34)}
_C = {'white': (.97, .96, .93), 'cream': (.93, .88, .76), 'grey': (.62, .63, .64), 'brown': (.48, .37, .27), 'navy': (.16, .20, .32), 'black': (.085, .085, .092), 'blue': (.42, .48, .56), 'sand': (.74, .70, .60), 'olive': (.36, .42, .36), 'burgundy': (.42, .10, .16), 'green': (.10, .30, .24), 'plum': (.38, .20, .36), 'teal': (.10, .36, .42), 'rose': (.70, .42, .44), 'hblack': (.17, .15, .14), 'hbrown': (.36, .25, .18), 'hgrey': (1.25, 1.23, 1.2)}


def add(D, S, body, parts, main='white', head='white', hair='hblack', skin='olive', printed=(), clip=None, t=0, lod=0, at=(0, 0, 0), yaw=0, morph=None):
    """parts: names. Unity space is mirrored back for the renderer."""
    from rig import axis_angle
    bi = D.bi[body]; W, p = D.pose(bi, clip, t); j = D.bodies[bi]['j']; Y = axis_angle([0, 1, 0], yaw); n_ = 0; m_ = 0
    for n in parts:
        pi = D.pi[n]; P = D.parts[pi]
        if lod >= len(P['lods']): continue
        l = P['lods'][lod]; v, nn = D.rec[bi, pi][lod]; w = l['w'][:, 4:] / 255; b = l['w'][:, :4]; v = v.copy()
        for mn, k_ in (morph or {}).items():
            if lod == 0 and pi in D.morph[mn]: v[D.morph[mn][pi][0]] += D.morph[mn][pi][1] * k_
        x = np.zeros_like(v); nx = np.zeros_like(v)
        for k in range(4): x += w[:, k:k + 1] * (np.einsum('nij,nj->ni', W[b[:, k]], v - j[b[:, k]]) + p[b[:, k]]); nx += w[:, k:k + 1] * np.einsum('nij,nj->ni', W[b[:, k]], nn)
        x = x * [-1, 1, 1] @ Y.T + at; nx = nx * [-1, 1, 1] @ Y.T; uv = l['uv'].copy(); a = P['atlas']
        if a == 0: k = D.bodies[bi]['skin']; uv = uv + [(k % 4) * .25, -(k // 4) * .5]
        f = OUT + '/' + ('people_cloth_c' if a == 1 and P['ch'] in printed else ('people_skin', 'people_cloth_a', 'people_cloth_b', 'people_hair')[a]); col = {0: SKIN[skin], 1: _C[main], 2: _C[head], 3: (1, 1, 1), 4: _C[hair]}[P['ch']]
        S.add(x, l['t'], uv, dict(color=np.array(col), tex=f + '.png', nrm=None if a == 3 else (f[:-1] + 'a' if f.endswith('_c') else f) + '_n.png', cut=a == 3, clip=.42, skin=a == 0, rough=.55 if a == 0 else .5 if a == 3 else .85), nx); n_ += len(v); m_ += len(l['t'])
    return n_, m_
