"""Jogging and sprinting for people in robes: upright, short low steps, feet that stand still on the ground (the library's jog threw the knees up and the
trunk forward, a long robe stood out like a table). Writes the clips 'run' and 'sprint' into people.bytes in place: python3 jog.py"""
import struct, sys
import numpy as np
from scipy.interpolate import PchipInterpolator
from anim import *
from sheet import Data, OUT


def jog(rest, T, v, stance, lean, swing, elbow, width, lift, bob, kick):
    n = int(round(T * 45)) + 1; leg = leg_len(rest); an = rest[B['LeftFoot']][1]; heel, ball = np.array([0, -an, -.055]), np.array([0, -an, .125])
    ph = [(0, 5), (.25 * stance, 0), (.55 * stance, 0), (stance, -40), (stance + .14, -kick), (.80, -8), (.94, 6), (1, 5)]; F = PchipInterpolator(*zip(*ph))
    def ground(t):
        f = float(F(t)); R = axis_angle([1, 0, 0], -f); p = heel if f > 0 else ball; return np.array([0, an, v * T * (stance / 2 - t) - .05]) + p - R @ p, f
    e = 1e-3; p1, p0 = ground(stance)[0], ground(0)[0]; d1 = (p1 - ground(stance - e)[0]) / e; d0 = (ground(e)[0] - p0) / e; w = 1 - stance
    def foot(t):
        t = t % 1
        if t <= stance: return ground(t)
        s = (t - stance) / w; h = np.array([2 * s**3 - 3 * s**2 + 1, s**3 - 2 * s**2 + s, -2 * s**3 + 3 * s**2, s**3 - s**2]); p = h[0] * p1 + h[1] * w * d1 * .55 + h[2] * p0 + h[3] * w * d0 * .55
        p[1] = max(p[1], an) + lift * np.sin(np.pi * s ** .8) ** 1.6; return p, float(F(t))
    la = np.linalg.norm(rest[B['LeftLowerLeg']] - rest[B['LeftUpperLeg']]) + np.linalg.norm(rest[B['LeftFoot']] - rest[B['LeftLowerLeg']]); drop = [0.]; Ws, Hs = [], []
    for final in (False, True):
        for i in range(n):
            t = i / (n - 1); W = np.stack([np.eye(3)] * N); yaw = -7 * np.cos(2 * np.pi * (t - .02)); roll = 2 * np.cos(2 * np.pi * (t - .1))
            hp = axis_angle([0, 1, 0], yaw) @ axis_angle([0, 0, 1], roll) @ axis_angle([1, 0, 0], lean * .5)
            H = np.array([.010 * np.cos(2 * np.pi * (t - stance / 2)), -bob * np.cos(4 * np.pi * (t - stance / 2)), 0.])
            if final: H[1] -= max(drop) + .012
            ch = torso(W, hp, lean, yaw * .8, roll, -lean * .5)
            for s, sx, o in (('Left', 1, 0), ('Right', -1, .5)): arm(W, rest, s, ch, swing=-swing * np.cos(2 * np.pi * (t + o)) - 8, elbow=elbow + 8 * -np.cos(2 * np.pi * (t + o)), out=12, turn=10)
            p = fk(rest, W, H)
            for s, sx, o in (('Left', 1, 0), ('Right', -1, .5)):
                u, l, a = (B[s + x] for x in ('UpperLeg', 'LowerLeg', 'Foot')); q, f = foot(t + o); q = q + [sx * width, 0, rest[a][2]]; D = q - p[u]; L = np.linalg.norm(D); lim = .992 * la
                if not final and (t + o) % 1 <= stance and L > lim: drop.append(-D[1] - np.sqrt(max(1e-6, lim * lim - D[0]**2 - D[2]**2)))
                ik(rest, W, p, u, l, a, q, (sx * .03, 0, 1)); W[a] = axis_angle([1, 0, 0], -f); W[B[s + 'Toes']] = axis_angle([1, 0, 0], -max(f, -8) if (t + o) % 1 < stance else -f * .6)
            if final: Ws.append(W); Hs.append(H / leg)
    Ws[-1] = Ws[0].copy(); Hs[-1] = Hs[0].copy(); print('hips down', round(max(drop), 3), 'frames', n); return np.stack(Ws), np.stack(Hs), T


def write(D, clips):
    b = open(OUT + '/people.bytes', 'rb').read(); p = len(b); out = b
    for name, (fps, H, q) in clips.items():
        loop, f0, H0, q0 = D.clips[name]; nm = bytes([len(name)]) + name.encode(); head = nm + struct.pack('<BfH', loop, f0, len(H0)); i = out.index(head); old = len(head) + len(H0) * 12 + q0.size * 2
        Q = np.round(np.clip(q, -1, 1) * 32767).astype('<i2'); out = out[:i] + nm + struct.pack('<BfH', 1, fps, len(H)) + H.astype('<f4').tobytes() + Q.tobytes() + out[i + old:]
    open(OUT + '/people.bytes', 'wb').write(out)


if __name__ == '__main__':
    D = Data(); rest = D.bodies[0]['j'] * [-1, 1, 1]; leg = leg_len(rest); clips = {}
    for name, a in dict(run=dict(T=.60, v=4.5, stance=.26, lean=5, swing=24, elbow=50, width=.06, lift=.08, bob=.026, kick=46), sprint=dict(T=.48, v=7.0, stance=.215, lean=9, swing=34, elbow=58, width=.05, lift=.13, bob=.03, kick=58)).items():
        W, H, T = jog(rest, **a); W = np.stack([curl(w.copy(), 35, 15, rest=rest) for w in W]); W = hoop(W, H, rest, leg, True); L = np.zeros_like(W)
        for i in range(N): L[:, i] = W[:, i] if PARENT[i] < 0 else np.transpose(W[:, PARENT[i]], (0, 2, 1)) @ W[:, i]
        q = quat(L)
        for t in range(1, len(q)): q[t][(q[t] * q[t - 1]).sum(-1) < 0] *= -1
        clips[name] = ((len(W) - 1) / T, H * [-1, 1, 1], q * [1, -1, -1, 1])   # to Unity
    write(D, clips); print({k: (round(v[1], 1), len(v[2])) for k, v in Data().clips.items() if k in clips})
