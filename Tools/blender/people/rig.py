"""Common rest pose, linear blend skinning and quaternion helpers. World space = MakeHuman (y up, z front, +x = the person's left), metres."""
import numpy as np
from mh import BONES, PARENT, B

N = len(BONES)


def norm(a): return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def axis_angle(ax, deg):
    ax = norm(np.array(ax, float)); a = np.radians(deg); K = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def between(a, b):
    """Smallest rotation taking direction a to b."""
    a, b = norm(np.array(a, float)), norm(np.array(b, float)); v = np.cross(a, b); c = float(a @ b)
    if c < -0.9999: return axis_angle([0, 1, 0], 180)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


def frame(d, s):
    """Rotation whose columns are direction d, side s (made square to d), and their cross product."""
    d = norm(np.array(d, float)); s = np.array(s, float); s = norm(s - d * (s @ d)); return np.stack([d, s, np.cross(d, s)], 1)


def quat(R):
    """Matrices (...,3,3) -> quaternions xyzw."""
    R = np.asarray(R); out = np.zeros(R.shape[:-2] + (4,)); it = np.ndindex(R.shape[:-2])
    for i in it:
        m = R[i]; t = np.trace(m)
        if t > 0: s = np.sqrt(t + 1) * 2; q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4]
        else:
            k = int(np.argmax(np.diag(m))); a, b = (k + 1) % 3, (k + 2) % 3
            s = np.sqrt(max(1e-12, 1 + m[k, k] - m[a, a] - m[b, b])) * 2; q = [0, 0, 0, 0]
            q[k] = s / 4; q[a] = (m[a, k] + m[k, a]) / s; q[b] = (m[b, k] + m[k, b]) / s; q[3] = (m[b, a] - m[a, b]) / s
        out[i] = q
    return out / np.linalg.norm(out, axis=-1, keepdims=True)


def mat(q):
    x, y, z, w = np.moveaxis(np.asarray(q, float), -1, 0)
    return np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], -1),
                     np.stack([2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], -1),
                     np.stack([2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1)], -2)


def fk(rest, W, hips=np.zeros(3)):
    """Joint positions for world rotation deltas W (N,3,3) from the rest pose."""
    p = np.zeros((N, 3)); p[0] = rest[0] + hips
    for i in range(1, N): p[i] = p[PARENT[i]] + W[PARENT[i]] @ (rest[i] - rest[PARENT[i]])
    return p


def skin(v, w, rest, W, hips=np.zeros(3)):
    p = fk(rest, W, hips); out = np.zeros_like(v)
    for i in range(N):
        k = w[:, i] > 0
        if k.any(): out[k] += w[k, i][:, None] * ((v[k] - rest[i]) @ W[i].T + p[i])
    return out


# directions of the shared rest pose: arms 60 degrees down in the frontal plane (close to how people stand, so sleeves hang right), straight legs
ARM = np.array([0.52, -0.853, 0.04])


def to_rest(v, w, j):
    """Pose a MakeHuman body (metres, any proportions) into the shared rest pose so every body can share clips and clothes."""
    W = np.stack([np.eye(3)] * N)
    for s, sx in (('Left', 1), ('Right', -1)):
        d = ARM * [sx, 1, 1]
        u, l, h, f, t = (B[s + n] for n in ('UpperArm', 'LowerArm', 'Hand', 'Fingers', 'Thumb'))
        W[u] = between(j[l] - j[u], d); W[l] = between(j[h] - j[l], norm(d + [0, 0, 0.10]))
        src = frame(j[f] - j[h], j[t] - j[h]); dst = frame(norm(d + [0, 0, 0.06]), [0, -0.15, 1])
        W[h] = W[f] = W[t] = dst @ src.T
        u, l, h, f = (B[s + n] for n in ('UpperLeg', 'LowerLeg', 'Foot', 'Toes'))
        W[u] = between(j[l] - j[u], [sx * 0.035, -1, 0.02]); W[l] = between(j[h] - j[l], [sx * 0.02, -1, -0.03])
        W[h] = W[f] = between(norm((j[f] - j[h]) * [1, 0, 1]), [sx * 0.09, 0, 1])
    nv = skin(v, w, j, W); nj = fk(j, W)
    return nv, nj
