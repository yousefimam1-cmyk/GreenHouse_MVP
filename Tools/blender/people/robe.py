"""Robes that hang like cloth. Works on people.bytes in place, after make.py and jog.py: python3 robe.py [original bytes]
1. skirt bones of every standing and walking clip: each side only moves as far as a leg really reaches the cloth, the whole side from the hip, neighbours go along;
2. skirt weights: even between two chains (the cloth between a leg in front and one behind used to stretch over a few centimetres);
3. mesh: folds half as deep, a straight fall from the hip to the hem (no pinched thighs), and normals of the fall instead of the walls of the folds
   (stretched fold walls were the dark hatched patches)."""
import struct, sys
import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from anim import *
from sheet import Data, OUT
ROBES = ('thobe', 'galabeya', 'abaya', 'bisht'); STAY = {'drive', 'sit', 'sit-talk', 'kneel-work', 'crouch', 'push', 'jump'}
K = 6; M = np.array([-1, 1, 1])
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


def surface(v, c, hem, top, n=12, m=10):
    """Radius of a robe round the hips by direction (n) and height (m)."""
    a = np.arctan2(v[:, 0], v[:, 2] - c[2]); r = np.hypot(v[:, 0], v[:, 2] - c[2]); ys = np.linspace(hem, top, m); R = np.full((n, m), np.nan)
    for i in range(n):
        g = abs((a - 2 * np.pi * i / n + np.pi) % (2 * np.pi) - np.pi)
        for k, y in enumerate(ys):
            s = (g < .5) & (abs(v[:, 1] - y) < .09) & (r < .40)
            if s.sum() > 1: w = np.exp(-(g[s] / .25) ** 2 - ((v[s, 1] - y) / .05) ** 2); R[i, k] = (r[s] * w).sum() / w.sum()
    for k in range(m):
        b = np.isnan(R[:, k]); 
        if b.any() and not b.all(): x = np.arange(n); R[b, k] = np.interp(x[b], x[~b], R[~b, k], period=n)
    for k in range(m):
        if np.isnan(R[:, k]).any(): R[:, k] = R[:, k - 1] if k and not np.isnan(R[:, k - 1]).any() else np.nanmean(R, 1)
    return ys, R


def drape(W, H, rest, leg, loop, ys, R):
    """W (T,N,3,3) world rotations; fills the skirt bones."""
    T = len(W); th = np.zeros((2, T, K)); Y = np.zeros((T, 3, 3)); D0 = np.array([[np.sin(2 * np.pi * k / K), 0, np.cos(2 * np.pi * k / K)] for k in range(K)])
    sr = lambda k, y: np.interp(y, ys, R[2 * k])
    for t in range(T):
        f = norm(W[t][0][:, 2] * [1, 0, 1]); Y[t] = np.stack([np.cross([0, 1, 0], f), [0, 1, 0], f], 1)
        p = fk(rest, W[t], H[t] * leg); c = p[0]; q = []
        for s in ('Left', 'Right'):
            u, l, a = (p[B[s + x]] for x in ('UpperLeg', 'LowerLeg', 'Foot')); F = W[t][B[s + 'Foot']]
            q += [(u * .5 + l * .5, .085, 0), (l, .070, 0), (l * .7 + a * .3, .092, 1), (l * .35 + a * .65, .085, 1), (a, .066, 1), (a + F @ np.array([0, -.02, -.05]), .018, 1), (a + F @ np.array([0, -.03, .05]), .03, 1)]
        for lv in (0, 1):
            for k in range(K):
                d = Y[t] @ D0[k]; A = axis_angle(np.cross([0, -1, 0], d), th[0, t, k]) if lv else np.eye(3); piv = p[0] + Y[t] @ (rest[26 + 2 * k] - rest[0]); off = rest[27 + 2 * k] - rest[26 + 2 * k]
                if lv: piv = piv + A @ Y[t] @ off
                pr = (piv - c) @ d; rest_r = np.hypot(*(rest[26 + 2 * k + lv] - rest[0])[[0, 2]]); best = .5 * th[0, t, k] if lv else 0.
                for x, r, low in q:
                    h = (x - c) * [1, 0, 1]; m = np.linalg.norm(h); g = np.degrees(np.arccos(np.clip(h @ d / max(m, 1e-6), -1, 1))); out = m * np.cos(np.radians(max(0, g - 34))) if g < 90 else h @ d
                    dn = piv[1] - x[1]
                    if dn < .05: continue
                    y0 = rest[26 + 2 * k + lv][1] - dn; a = np.degrees(np.arctan2(out + r - pr, dn) - np.arctan2(sr(k, y0) - rest_r, dn))
                    best = max(best, a * (.7 if low and not lv else 1) if lv or not low or a > 0 else 0)
                th[lv, t, k] = min(75, best)
    for lv in (0, 1):   # neighbours go along, and cloth is a little slower than the leg (never inside it)
        g = th[lv]; g = np.maximum(g, .5 * np.maximum(np.roll(g, 1, 1), np.roll(g, -1, 1)))
        s = np.concatenate([gaussian_filter1d(g[:-1], T * .035, axis=0, mode='wrap'), np.zeros((1, K))]) if loop and T > 6 else gaussian_filter1d(g, 1.2, axis=0, mode='nearest')
        if loop and T > 6: s[-1] = s[0]
        th[lv] = np.maximum(s, g * .97)
    th[1] = np.maximum(th[1], .45 * th[0])
    for t in range(T):
        for k in range(K):
            d = Y[t] @ D0[k]
            for lv in (0, 1): W[t][26 + 2 * k + lv] = axis_angle(np.cross([0, -1, 0], d), th[lv, t, k]) @ Y[t]
    return W, th


def weld(v, t):
    """Vertices at one place (texture seams) act as one; neighbours over the edges."""
    _, ix = np.unique(np.round(v * 2000).astype(int), axis=0, return_inverse=True); ix = ix.ravel(); n = ix.max() + 1; e = np.concatenate([ix[t[:, [0, 1]]], ix[t[:, [1, 2]]], ix[t[:, [2, 0]]]]); e = np.concatenate([e, e[:, ::-1]])
    A = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)).tocsr(); A.data[:] = 1; return ix, A, np.maximum(np.asarray(A.sum(1)).ravel(), 1)


def fall(v, n, t, j, arm):
    """Softer folds, a straight fall, normals of the fall. arm: how much of a vertex belongs to a sleeve."""
    hip = j[0][1]; c = j[0]; ix, A, deg = weld(v, t); N_ = A.shape[0]; cnt = np.bincount(ix, minlength=N_); P = np.stack([np.bincount(ix, v[:, a], N_) / cnt for a in range(3)], 1); a_ = np.bincount(ix, arm, N_) / cnt
    k = sm(hip + .06, hip - .16, P[:, 1]) * (1 - sm(.05, .3, a_)); z = P[:, 2] - c[2]; r = np.hypot(P[:, 0], z); s = r.copy()
    for _ in range(10 if N_ > 800 else 4 if N_ > 250 else 2): s = s * .4 + .6 * (A @ s) / deg
    r2 = r + k * ((s + .45 * (r - s)) - r)
    an = np.arctan2(P[:, 0], z); hem = P[:, 1].min(); ys, R = surface(np.stack([P[:, 0], P[:, 1], P[:, 2]], 1)[a_ < .2], c, hem, hip - .02)   # a fall at least as wide as the line from hip to hem
    b = (an / (2 * np.pi) * 12) % 12; b0 = np.floor(b).astype(int) % 12; f = b - np.floor(b); top = R[b0, -1] * (1 - f) + R[(b0 + 1) % 12, -1] * f; bot = R[b0, 1] * (1 - f) + R[(b0 + 1) % 12, 1] * f; now = np.array([np.interp(y, ys, R[i]) * (1 - q) + np.interp(y, ys, R[(i + 1) % 12]) * q for y, i, q in zip(P[:, 1], b0, f)])
    line = bot + (top - bot) * np.clip((P[:, 1] - hem) / (hip - hem), 0, 1); r2 = r2 + k * np.maximum(0, line - now) * .9
    dn = np.clip((hip - .02 - P[:, 1]) / .35, 0, 1); el = 1 / np.sqrt((np.sin(an) / (.175 + .03 * dn)) ** 2 + (np.cos(an) / (.115 + .035 * dn)) ** 2) * (hip / .96); r2 = r2 + k * dn * np.maximum(0, el - now) * .9   # room for the calves behind
    g = r2 / np.maximum(r, 1e-4); Q = P.copy(); Q[:, 0] *= g; Q[:, 2] = c[2] + z * g
    T_ = ix[t]; fn = np.cross(Q[T_[:, 1]] - Q[T_[:, 0]], Q[T_[:, 2]] - Q[T_[:, 0]]); nn = np.zeros((N_, 3))
    for a in range(3): np.add.at(nn, T_[:, a], fn)
    nn = norm(nn); old = np.stack([np.bincount(ix, n[:, a], N_) for a in range(3)], 1)
    if (nn * old).sum() < 0: nn = -nn
    for _ in range(6 if N_ > 800 else 2): nn = norm(nn * .4 + .6 * (A @ nn) / deg[:, None])
    rad = np.stack([P[:, 0], 0 * r, z * 1.25], 1); nn = norm(nn * .35 + .65 * norm(rad) + [0, .06, 0]); nn = nn[ix]; kk = k[ix][:, None]
    return Q[ix], norm(n * (1 - kk) + nn * kk)


def main(src):
    D = Data(src); raw = bytearray(open(src, 'rb').read()); rest = D.bodies[0]['j'] * M; leg = leg_len(rest)
    # where everything lies in the file
    p = 6 + 38 + sum(1 + len(b) for b in D.bones)+ 1 + sum(1 + len(b['name']) + 6 + 38 * 12 for b in D.bodies) + 1; W_ = {}
    for i, P in enumerate(D.parts):
        p += 1 + len(P['name']) + 4
        for l, L in enumerate(P['lods']): n = len(L['uv']); p += 4 + n * 4; W_[i, l] = p; p += n * 8 + len(L['t']) * 6
    p += 2; S_ = {}
    for a, c in D.rec:
        p += 2
        for l in range(len(D.parts[c]['lods'])): S_[a, c, l] = p; p += len(D.parts[c]['lods'][l]['uv']) * 9
    even = {}
    for g in ROBES:
        pi = D.pi[g]
        for l, L in enumerate(D.parts[pi]['lods']):
            w = L['w'].copy(); b, q = w[:, :4].astype(int), w[:, 4:].astype(float); sk = b >= 26; ch = np.where(sk & (q > 0), (b - 26) // 2, -1)
            for i in np.nonzero((ch >= 0).any(1))[0]:
                cs = np.unique(ch[i][ch[i] >= 0])
                if len(cs) != 2: continue
                m0, m1 = ch[i] == cs[0], ch[i] == cs[1]; s0, s1 = q[i][m0].sum(), q[i][m1].sum(); f = s1 / (s0 + s1); x = .5 - np.sin(np.arcsin(np.clip(1 - 2 * f, -1, 1)) / 3)   # the smooth step undone
                q[i][m0] *= (1 - x) * (s0 + s1) / s0; q[i][m1] *= x * (s0 + s1) / s1
            z = np.floor(q).astype(int); z[np.arange(len(z)), q.argmax(1)] += 255 - z.sum(1); w[:, 4:] = np.clip(z, 0, 255); o = W_[pi, l]; raw[o:o + w.size] = w.tobytes()
            even[pi, l] = (np.isin(b, [6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17]) * q).sum(1) / 255
    surf = None
    for (bi, pi), R_ in D.rec.items():
        if D.parts[pi]['name'] not in ROBES: continue
        for l, (v, n) in enumerate(R_):
            v2, n2 = fall(v.astype(float), n.astype(float), D.parts[pi]['lods'][l]['t'], D.bodies[bi]['j'], even[pi, l]); o = S_[bi, pi, l]; raw[o:o + len(v) * 6] = np.round(v2 * 16000).astype('<i2').tobytes(); raw[o + len(v) * 6:o + len(v) * 9] = np.round(n2 * 127).astype('i1').tobytes()
            if bi == 0 and l == 0 and D.parts[pi]['name'] == 'thobe': surf = surface(v2 * M, rest[0], .03, rest[0][1] - .02); surf = surf[0], np.minimum(surf[1], np.array([.13, .15, .19, .20, .17, .12, .10, .12, .17, .20, .19, .15])[:, None])
    pi = D.pi['feet']   # shins are always under a robe: thinner, so a calf never cuts through the cloth behind
    for bi in {b for b, c in D.rec if c == pi}:
        J = D.bodies[bi]['j']
        for l, (v, n) in enumerate(D.rec[bi, pi]):
            v = v.astype(float); k_ = sm(J[20][1] + .03, J[20][1] + .13, v[:, 1]); side = v[:, 0] * J[18][0] > 0
            for q, a in ((side, 19), (~side, 23)): t = ((v[q, 1] - J[a + 1][1]) / (J[a][1] - J[a + 1][1]))[:, None]; ax = J[a + 1] * (1 - t) + J[a] * t; ax[:, 1] = v[q, 1]; v[q] = v[q] + (ax - v[q]) * (.5 * k_[q])[:, None]
            o = S_[bi, pi, l]; raw[o:o + len(v) * 6] = np.round(v * 16000).astype('<i2').tobytes()
    out = bytes(raw); clips = {}
    for name, (loop, fps, H, q) in D.clips.items():
        if name in STAY: continue
        L = mat((q * [1, -1, -1, 1]).astype(float)); W = np.zeros_like(L); Hm = H * M
        for i in range(N): W[:, i] = L[:, i] if PARENT[i] < 0 else W[:, PARENT[i]] @ L[:, i]
        W, th = drape(W, Hm, rest, leg, loop, *surf); L2 = L.copy()
        for i in range(26, N): L2[:, i] = np.transpose(W[:, PARENT[i]], (0, 2, 1)) @ W[:, i]
        q2 = quat(L2[:, 26:]); 
        for t in range(1, len(q2)): q2[t][(q2[t] * q2[t - 1]).sum(-1) < 0] *= -1
        Q = q.copy(); Q[:, 26:] = q2 * [1, -1, -1, 1]; head = bytes([len(name)]) + name.encode() + struct.pack('<BfH', loop, fps, len(H)); i = out.index(head) + len(head) + len(H) * 12; b = np.round(np.clip(Q, -1, 1) * 32767).astype('<i2').tobytes(); out = out[:i] + b + out[i + len(b):]; clips[name] = th.max((1)).round(0)
    print('front / left front / left back / back, hip and knee:', {k: v[:, :4].tolist() for k, v in clips.items() if k in ('idle', 'walk', 'run', 'work-hoe')}); open(OUT + '/people.bytes', 'wb').write(out)


if __name__ == '__main__': main(sys.argv[1] if len(sys.argv) > 1 else OUT + '/people.bytes')
