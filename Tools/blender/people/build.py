"""Steps after the garments: parts with LODs, texture atlases, bodies and the binary file (see make.py)."""
import pickle, struct, os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree
import make as M, mh, rig, cloth, view, anim
from make import B, BONES, PARENT, WORK, OUT, AT, R, S, base, bi, norm, place, swatch

# triangles per LOD
LOD = dict(thobe=(2400, 640, 170), galabeya=(2400, 640, 170), abaya=(2400, 640, 170), bisht=(1900, 520, 150), scarf=(1700, 420, 110), agal=(960, 200, 40), turban=(1300, 320, 80), turbancap=(240, 70, 24), taqiyah=(400, 110, 32),
           hijab=(1300, 340, 90), tarha=(1300, 340, 90), collar=(168, 60, 0), head=(3300, 880, 200), hands=(1000, 280, 70), feet=(560, 160, 40), eyes=(400, 60, 16), suit01=(2600, 700, 190), suit03=(2600, 700, 190), shoes04=(760, 200, 48), shoes01=(760, 200, 48),
           short01=(1500, 420, 110), short04=(1500, 420, 110), braid01=(1700, 440, 110), lashes=(120, 0, 0), sandals=(500, 120, 0), beard0=(420, 0, 0), beard1=(420, 260, 60), beard2=(420, 0, 0), stache0=(120, 0, 0), stache1=(120, 60, 0), beardl0=(420, 0, 0), beardl1=(420, 260, 60), beardl2=(420, 260, 0))
HAIR = {'short01': (0, 0, 512, 512), 'short04': (512, 0, 512, 512), 'braid01': (1024, 0, 512, 512), 'lashes': (1536, 0, 256, 256), 'solid': (1800, 8, 64, 64), 'stash0': (0, 768, 512, 256), 'stash1': (512, 768, 512, 256), 'shell0': (0, 512, 512, 256), 'shell1': (512, 512, 512, 256), 'shell2': (1024, 512, 512, 256), 'shell3': (1536, 512, 512, 256)}
HW, HH = 2048, 1024


def hair_uv(name, uv): x, y, w, h = HAIR[name]; q = np.clip(uv, .001, .999); return np.stack([(x + q[..., 0] * w) / HW, 1 - (y + (1 - q[..., 1]) * h) / HH], -1)


# beard patch: this window of the MakeHuman head uv maps to one 512 x 256 tile, turned 90 degrees
BW = (.835, .30, .160, .375)   # u0, v0, du, dv


def beard_uv(uv): return np.stack([(uv[..., 1] - BW[1]) / BW[3], (uv[..., 0] - BW[0]) / BW[2]], -1)


def marks(vb):
    """Face landmarks (heights and depths) of a posed body from the profile line."""
    m = (abs(vb[:, 0]) < .003) & (M.W[:, 5] > .5) & (vb[:, 2] > np.median(vb[M.W[:, 5] > .9][:, 2])); p = vb[m]; nose = p[p[:, 2].argmax()]; low = p[p[:, 1] < nose[1] - .01]; o = np.argsort(-low[:, 1]); low = low[o]
    base_ = nose[1] - .012; chin = p[:, 1].min(); return dict(nose=nose, base=base_, chin=chin)


def density(P, N, k):
    """Beard density on the reference face: moustache, chin, jaw and sideburns with soft edges."""
    x, y, z = abs(P[..., 0]), P[..., 1], P[..., 2]; nose = k['nose']; h = nose[1] - k['chin']; mouth = nose[1] - h * .43; s = lambda a, b, v: np.clip((v - a) / (b - a), 0, 1) ** 1 * 1.0
    cheek = mouth + .012 + np.clip(x - .030, 0, 1) * .85                                  # cheek line rises to the ear
    jaw = 1 - s(-.004, .010, y - cheek); under = s(k['chin'] - .028, k['chin'] - .008, y); side = 1 - s(.058, .061, x) * s(nose[1] + .012, nose[1] + .030, y); lips = ((x / .029) ** 2 + ((y - mouth) / .0105) ** 2); lip = s(.8, 1.25, lips)
    back = s(nose[2] - .125, nose[2] - .108, z); full = jaw * under * lip * back * side
    st = (1 - s(.026, .034, x)) * s(mouth + .004, mouth + .009, y) * (1 - s(k['base'] - .001, k['base'] + .004, y)) * s(nose[2] - .05, nose[2] - .04, z); soul = 1
    return np.clip(full, 0, 1), np.clip(st, 0, 1)


# ---------------------------------------------------------------- parts
def parts():
    G, refs = pickle.load(open(WORK + '/garments.pkl', 'rb')); P = {}; vm, jm = refs['M']; vf, jf = refs['F']
    for n, g in G.items(): P[n] = dict(g)
    P.update(M.body_parts(refs))
    ast = lambda n, path, ref, img: P.__setitem__(n, dict(zip(('v', 't', 'luv'), M.asset(S + '/' + path, refs[ref][0])[:3]), ref=ref, img=img))
    ast('suit01', 'clothes/male_casualsuit01/male_casualsuit01.mhclo', 'M', 'suit01'); ast('suit03', 'clothes/male_casualsuit03/male_casualsuit03.mhclo', 'M', 'suit03'); ast('shoes04', 'clothes/shoes04/shoes04.mhclo', 'M', 'shoes04'); ast('shoes01', 'clothes/shoes01/shoes01.mhclo', 'M', 'shoes01')
    ast('short01', 'hair/short01/short01.mhclo', 'M', 'h:short01'); ast('short04', 'hair/short04/short04.mhclo', 'M', 'h:short04'); ast('braid01', 'hair/braid01/braid01.mhclo', 'F', 'h:braid01'); ast('lashes', 'eyelashes/eyelashes01/eyelashes01.mhclo', 'F', 'h:lashes'); ast('eyes', 'eyes/low-poly/low-poly.mhclo', 'M', 'eyes')
    # sandals: a sole following the foot outline and two straps
    vb = vm[bi]; V, Tt, U = [], [], []
    for side, sx in (('Left', 1), ('Right', -1)):
        k = (M.W[:, B[side + 'Foot']] + M.W[:, B[side + 'Toes']] > .5) & (vb[:, 1] < .035); f = vb[k]; zs = np.linspace(f[:, 2].min() - .008, f[:, 2].max() + .008, 14); lr = []
        for z in zs: q = f[abs(f[:, 2] - z) < .02]; lr.append((q[:, 0].min() - .005, q[:, 0].max() + .005))
        lr = np.array(lr); lr[1:-1] = lr[1:-1] * .5 + (lr[:-2] + lr[2:]) * .25; m = lr.mean(1); e = np.ones(14); e[0], e[-1] = .55, .55; e[1], e[-2] = .88, .88; lr = m[:, None] + (lr - m[:, None]) * e[:, None]
        pts = np.concatenate([np.stack([lr[:, 0], zs], 1), np.stack([lr[::-1, 1], zs[::-1]], 1)]); n = len(pts); o = sum(map(len, V)); lo = -.014; hi = .003
        for y in (hi, hi, lo): V.append(np.stack([pts[:, 0], np.full(n, y), pts[:, 1]], 1))
        for i in range(n): a = o + n + i; b = o + n + (i + 1) % n; q = [(a, b, a + n), (b, b + n, a + n)]; Tt += q if sx else q; U += [('sole', x) for x in q]
        for i in range(13): a, b, c, d = o + i, o + i + 1, o + 2 * 14 - 2 - i, o + 2 * 14 - 1 - i; q = [(a, b, c), (a, c, d)]; Tt += q; U += [('leather', x) for x in q]
        # straps: bands over the foot from the sole edge, following the instep
        sel = (M.W[:, B[side + 'Foot']] + M.W[:, B[side + 'Toes']] > .5); F = vb[sel]
        for zc, w in ((.72, .028), (.45, .022)):
            z = zs[0] + (zs[-1] - zs[0]) * zc; q = F[abs(F[:, 2] - z) < .012]; cx = (q[:, 0].min() + q[:, 0].max()) / 2; ang = np.linspace(np.pi * 1.02, -np.pi * .02, 13); rx = (q[:, 0].max() - q[:, 0].min()) / 2 + .004; o = sum(map(len, V)); top = []
            for a in ang: xx = cx + rx * np.cos(a); near_ = q[abs(q[:, 0] - xx) < .009]; top.append(((near_[:, 1].max() if len(near_) else 0) + .004) * max(0, np.sin(a)) ** .35)
            top = np.array(top); top[1:-1] = top[1:-1] * .5 + (top[:-2] + top[2:]) * .25
            for dz in (-w / 2, w / 2): V.append(np.stack([cx + rx * np.cos(ang), top, np.full(13, z + dz)], 1))
            for i in range(12): q_ = [(o + i, o + 13 + i, o + i + 1), (o + i + 1, o + 13 + i, o + 14 + i)]; Tt += q_; U += [('leather', x) for x in q_]
    V = np.concatenate(V); Tt = np.array(Tt, np.int32); luv = np.stack([swatch(n, V[list(q)][:, [0, 2]] * 6 % 1) for n, q in U]); P['sandals'] = dict(ref='M', v=V, t=Tt, luv=luv, img='raw', two=True)
    # beard: the face patch where the painted density is not zero, blown up in shells
    k = marks(vm[bi]); tn = view.vnormals(vm[bi], M.T); full, st = density(vm[bi], tn, k); hd = M.W[:, 5] > .5
    for name, d, th, offs in (('beard', full, .12, (.0025, .005, .0075)), ('stache', st, .05, (.0012, .0028)), ('beardl', full, .12, (.003, .009, .015))):
        sel = np.nonzero((d[M.T].max(1) > th) & hd[M.T].all(1) & (vm[bi][M.T][:, :, 2].mean(1) > 0))[0]; uvc = base.vt[M.Tuv[sel]]
        for i, o in enumerate(offs):
            vv = vm[bi] + tn * (o * np.clip(d * 1.5, 0, 1)[:, None]) + (np.array([0, -1.0, .25]) * (o * o * 45 if name == 'beardl' else 0) * np.clip(d * 1.5, 0, 1)[:, None])
            if name == 'beardl': vv = vv + np.array([0, -1.0, .15]) * (np.clip((k['nose'][1] - .055 - vm[bi][:, 1]) / .03, 0, 1) * np.clip(1 - abs(vm[bi][:, 0]) / .05, 0, 1) * o * 1.6 * d)[:, None]
            x, t, _ = cloth.clean(vv, M.T[sel], False); P[f'{name}{i}'] = dict(ref='M', v=x, t=t, luv=hair_uv(f'stash{i}' if name == 'stache' else f'shell{min(3, i + (1 if name == "beardl" else 0))}', beard_uv(uvc)), img='rawh', fixed=True)
    out = {}
    for n, p in P.items():
        if n in G or n == 'sandals':
            t2 = orient(p['v'], p['t'], n)
            if n == 'sandals': f = (t2 != p['t']).any(1); p['luv'] = np.where(f[:, None, None], p['luv'][:, ::-1], p['luv'])
            elif (t2 != p['t']).any(): p['luv'] = p['luv'][:, ::-1]; print('turned', n)
            p['t'] = t2
        img = p['img']; luv = p['luv']
        if img == 'skin' or img.startswith('raw'): a = luv
        elif img.startswith('sw:'): a = swatch(img[3:], luv)
        elif img.startswith('h:'): a = hair_uv(img[2:], luv)
        else: a = place(img, luv)
        lods = []
        for tri_ in LOD[n]:
            if not tri_: lods.append(None); continue
            v, t, u = M.decimate(p['v'], p['t'], a, tri_); vv, tt, uu, w = M.unweld(v, t, u); lods.append(dict(v=vv, t=tt, uv=uu, weld=w))
        out[n] = dict(ref=p['ref'], img=img, lods=lods, high=(p['v'], p['t'], a), rest=p.get('rest')); print(n, [None if l is None else (len(l['v']), len(l['t'])) for l in lods], flush=True)
    pickle.dump((out, refs), open(WORK + '/parts.pkl', 'wb'))


def orient(v, t, name=''):
    """Counter-clockwise seen from outside (right-handed), judged against the vertical axis of the piece it wraps."""
    if name == 'sandals':
        up = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); c = v[t].mean(1); side = np.sign(c[:, 0]); o = c - np.stack([side * .10, np.full(len(c), -.03), c[:, 2]], 1); f = (up * o).sum(1) < 0; t = t.copy(); t[f] = t[f][:, ::-1]; return t
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); c = v[t].mean(1); return t[:, ::-1].copy() if (n * (c - [0, c[:, 1].mean(), np.median(c[:, 2])])).sum() < 0 else t


# ---------------------------------------------------------------- textures
def noise(h, w, s, seed): n = gaussian_filter(np.random.default_rng(seed).normal(size=(h, w)), s, mode='wrap'); return n / n.std()


def bake(p, region, W_=AT, H_=AT, ao_blockers=(), nk=1.0):
    """AO, position and tangent normal of a part's detailed mesh over its LOD0, in the pixels of its atlas region."""
    a, x, y, w, h = region; v, t, uv = p['high']; q = uv.copy(); q[..., 0] = (uv[..., 0] * W_ - x) / w; q[..., 1] = 1 - ((1 - uv[..., 1]) * H_ - y) / h
    n = view.vnormals(v, t); oc = cloth.ao(v, t, n, ao_blockers); at = np.concatenate([n, oc[:, None], v], 1)[t]; im, mk = M.uvmap(t, q, at, w, h); l = p['lods'][0]; ln = view.vnormals(l['v'], l['t'], l['weld']); lu = l['uv'].copy(); lu[:, 0] = (lu[:, 0] * W_ - x) / w; lu[:, 1] = 1 - ((1 - lu[:, 1]) * H_ - y) / h
    tg, bt = tangents(l['v'], l['t'], l['uv'], ln); im2, mk2 = M.uvmap(l['t'], lu[l['t']], np.concatenate([ln, tg, bt], 1)[l['t']], w, h); nh = norm(im[..., :3]); a_, b_, c_ = (norm(im2[..., i:i + 3]) for i in (0, 3, 6)); tn = np.stack([(nh * b_).sum(-1), (nh * c_).sum(-1), (nh * a_).sum(-1)], -1); tn[..., 2] = np.clip(tn[..., 2], .2, 1); tn[..., :2] *= nk; ok = mk & mk2; tn = np.where(ok[..., None], norm(tn), [0, 0, 1.0])
    return M.spread(tn, ok), M.spread(im[..., 3], mk), M.spread(im[..., 4:7], mk), mk


def tangents(v, t, uv, n):
    e1, e2 = v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]; u1, u2 = uv[t[:, 1]] - uv[t[:, 0]], uv[t[:, 2]] - uv[t[:, 0]]; det = u1[:, 0] * u2[:, 1] - u2[:, 0] * u1[:, 1]; s = np.where(abs(det) < 1e-14, 0, 1 / np.where(abs(det) < 1e-14, 1, det))[:, None]
    tg = (e1 * u2[:, 1:] - e2 * u1[:, 1:]) * s; bt = (e2 * u1[:, :1] - e1 * u2[:, :1]) * s; T_, B_ = np.zeros_like(v), np.zeros_like(v); ar = np.linalg.norm(np.cross(e1, e2), axis=1)[:, None]
    for k in range(3): np.add.at(T_, t[:, k], norm(tg) * ar); np.add.at(B_, t[:, k], norm(bt) * ar)
    T_ = norm(T_ - n * (T_ * n).sum(1, keepdims=True)); sg = np.sign((np.cross(n, T_) * B_).sum(1, keepdims=True)); sg[sg == 0] = 1; return T_, np.cross(n, T_) * sg


def bump(h, k):
    """Height image -> tangent normal (v up)."""
    gy, gx = np.gradient(h); n = np.stack([-gx * k, gy * k, np.ones_like(h)], -1); return norm(n)


def mixn(a, b): return norm(np.stack([a[..., 0] + b[..., 0], a[..., 1] + b[..., 1], a[..., 2] * b[..., 2]], -1))


def line(d, w): return np.clip(1 - abs(d) / w, 0, 1)


def shemagh_pattern(w, h, wide, deep):
    """Red and white check in cloth space: small hooked squares, a lattice of heavier bars, border stripes along the two free edges."""
    yy, xx = np.mgrid[0:h, 0:w]; X = (xx + .5) / w * wide - wide / 2; Y = (yy + .5) / h * deep; u = (X + Y) / 2 ** .5; v = (X - Y) / 2 ** .5; c = .0155; fu, fv = (u / c) % 1, (v / c) % 1; iu, iv = np.floor(u / c), np.floor(v / c)
    sq = ((fu < .52) & (fv < .52)); arm = ((abs(fu - .76) < .10) & (fv < .72)) | ((abs(fv - .76) < .10) & (fu < .72)); r = (sq | arm).astype(float); big = ((iu % 8 == 0) & (fv < .62)) | ((iv % 8 == 0) & (fu < .62)); r = np.maximum(r, big * 1.0)
    e = np.minimum((wide / 2 - X - Y * wide / 2 / deep), (wide / 2 + X - Y * wide / 2 / deep)) * .7; b = ((e > .012) & (e < .020)) | ((e > .028) & (e < .046)) | ((e > .054) & (e < .060)); r = np.where(e < .066, b * 1.0, r); return gaussian_filter(r, .55)


def textures():
    P, refs = pickle.load(open(WORK + '/parts.pkl', 'rb')); vm, jm = refs['M']; vf, jf = refs['F']; os.makedirs(OUT, exist_ok=True)
    col = {k: np.full((AT, AT, 3), .5) for k in 'ab'}; nrm = {k: np.tile([0, 0, 1.0], (AT, AT, 1)) for k in 'ab'}
    def put(reg, c, n=None):
        a, x, y, w, h = reg; col[a][y:y + h, x:x + w] = c if np.ndim(c) == 3 else np.repeat(np.asarray(c)[..., None], 3, -1)
        if n is not None: nrm[a][y:y + h, x:x + w] = n
    weave = lambda w, h, sd: 1 + .012 * noise(h, w, .7, sd) + .012 * noise(h, w, 9, sd + 1)
    hd = {}
    for r, (v, j) in refs.items(): hd[r] = (v[bi], M.T)
    for n in ('thobe', 'galabeya', 'abaya', 'bisht', 'hijab', 'tarha'):
        p = P[n]; reg = R[n]; v, j = refs[p['ref']]; blk = [hd[p['ref']]]
        tn, oc, pos, mk = bake(p, reg, ao_blockers=blk, nk=1.35); v_, t_, uv_ = p['high']; q = uv_.copy(); q[..., 0] = (uv_[..., 0] * AT - reg[1]) / reg[3]; q[..., 1] = 1 - ((1 - uv_[..., 1]) * AT - reg[2]) / reg[4]; rp, _ = M.uvmap(t_, q, p['rest'][t_], reg[3], reg[4]); rp = M.spread(rp, mk)
        x, y, z = rp[..., 0], rp[..., 1], pos[..., 2]; front = np.zeros_like(x, bool); front[:, :reg[3] // 2] = True; c = np.clip(.30 + .78 * oc ** .8, 0, 1.03) * weave(reg[3], reg[4], 3); H = np.zeros_like(x); nk = j[B['Neck']][1]
        arm = lambda s: ((rp - j[B[s + 'LowerArm']]) @ norm(j[B[s + 'Hand']] - j[B[s + 'LowerArm']])) - np.linalg.norm(j[B[s + 'Hand']] - j[B[s + 'LowerArm']])
        if n == 'thobe':
            f = front & (y > nk - .33) & (y < nk); c *= 1 - .20 * line(abs(x) - .016, .0022) * f; H += np.clip(.016 - abs(x), 0, .003) / .003 * f * .7
            for i in range(5): d = np.hypot(x, y - (nk - .045 - i * .062)); b = np.clip((.0056 - d) / .0015, 0, 1) * front; c *= 1 - .22 * line(d - .0056, .0022) * front - .06 * b; H += b * .9
            px, py = abs(x - .105) - .048, abs(y - (nk - .215)) - .058; bx = np.maximum(px, py); c *= 1 - .17 * line(bx, .002) * front; H += (bx < 0) * front * .5
            for s in ('Left', 'Right'): e = arm(s); a = (abs(x) > .25) & (np.sign(x) == (1 if s == 'Left' else -1)); c *= 1 - .15 * line(e + .092, .0022) * a; H += (e > -.092) * a * .6
            c *= 1 - .10 * line(y - .058, .002)
        if n == 'galabeya':
            f = front; sl = np.maximum(abs(x) - .004, nk - .125 - y); d = np.minimum(np.hypot(np.clip(abs(x) - .016, 0, 1), np.clip(nk - .125 - y, 0, 1)), 9); tr = (d < .017) & f & (y > nk - .15); c = np.where(tr, c * (.74 + .14 * np.sign(np.sin(y * 900)) * (abs(d - .010) < .004)), c); H += tr * .5
            for a in (.155, -.155): c *= 1 - .10 * line(x - a, .002) * (y < nk - .1)
            for s in ('Left', 'Right'): e = arm(s); a = (abs(x) > .25) & (np.sign(x) == (1 if s == 'Left' else -1)); c *= 1 - .16 * line(e + .055, .003) * a
            c *= 1 - .12 * line(y - .070, .003)
        if n == 'abaya':
            for s in ('Left', 'Right'): e = arm(s); a = (abs(x) > .2) & (np.sign(x) == (1 if s == 'Left' else -1)) & (e > -.075) & (e < -.012); c = np.where(a, c * (1.0 + .28 * (np.sin(e * 420) * np.sin((x + y) * 420) > .15) + .35 * (abs(abs(e + .044) - .029) < .0022)), c)
            f = front; a = f & (abs(x) < .016) & (y < nk - .02); c = np.where(a, c * (1.0 + .22 * (np.sin(y * 420) * np.sin(x * 800) > .1)), c); c *= 1 - .22 * line(abs(x) - .016, .002) * f * (y < nk - .02); c *= 1 - .12 * line(y - .06, .003)
        if n == 'bisht':
            vv, tt, _ = p['high']; rs = p['rest']; be = np.unique(cloth.boundary(tt)); e = be[(rs[be, 1] > .10) & (abs(rs[be, 0]) < .30) & (rs[be, 2] > -.02) | (rs[be, 1] > nk - .06)]; d = cKDTree(rs[e]).query(rp.reshape(-1, 3))[0].reshape(x.shape); g = np.clip((.030 - d) / .003, 0, 1); br = .75 + .25 * np.sin(d * 1300) * (d < .03); pat = (np.sin(y * 560) > -.2) | (d < .012); cuff = 0
            for s in ('Left', 'Right'): ee = np.unique(be[(abs(rs[be, 0]) > .3)]); 
            dc = cKDTree(rs[ee]).query(rp.reshape(-1, 3))[0].reshape(x.shape); g = np.maximum(g, np.clip((.012 - dc) / .003, 0, 1)); gold = np.array([.80, .60, .27]); cc = c[..., None] * np.array([.33, .225, .15]); cc = cc * (1 - g[..., None]) + (gold * (br * np.where(pat, 1, .72) * np.clip(c, .5, 1))[..., None]) * g[..., None]; tn = mixn(tn, bump(g * .6, 1.0)); put(reg, np.clip(cc, 0, 1), tn); continue
        tn = mixn(tn, bump(gaussian_filter(H, .8), .9)); put(reg, np.clip(c * .93, 0, 1), tn)
    # collar and plain cloth
    a, x0, y0, w, h = R['collar']; yy, xx = np.mgrid[0:h, 0:w] / np.array([h, w]).reshape(2, 1, 1); c = .88 - .14 * line(yy - .14, .03) - .10 * line(yy - .88, .03) - .25 * line(xx - .5, .006); put(R['collar'], c * weave(w, h, 11)); put(R['plain'], np.full((64, 64), .9))
    # ghutra / shemagh share the folds of the draped scarf
    p = P['scarf']; tn, oc, pos, mk = bake(p, R['ghutra'], nk=1.3); w, h = 1024, 512; c = np.clip(.42 + .66 * oc ** .8, 0, 1.02); yy, xx = np.mgrid[0:h, 0:w]; put(R['ghutra'], np.clip(c * .95 * weave(w, h, 21), 0, 1), tn)
    r = shemagh_pattern(w, h, 1.32, .67)[..., None]; red, white = np.array([.66, .10, .11]), np.array([.93, .91, .88]); put(R['shemagh'], np.clip((white * (1 - r) + red * r) * c[..., None] * weave(w, h, 23)[..., None], 0, 1), mixn(tn, bump(r[..., 0], .25)))
    p = P['turban']; tn, oc, pos, mk = bake(p, R['turban'], ao_blockers=[hd['M']], nk=1.2); w, h = 1024, 320; yy, xx = np.mgrid[0:h, 0:w]; th = xx / w * 2 * np.pi; q = 1 - yy / h; ph = q * 4.6 + np.sin(th * 2 + .6) * .22 + np.sin(th + 2.) * .20; cre = np.sin(ph * 2 * np.pi * 3 + np.sin(th * 5) * .8) * .5 + noise(h, w, 5, 31) * .25; c = np.clip(.40 + .66 * oc ** .8, 0, 1) * (1 + .035 * cre) - .10 * line((ph % 1) - .5, .5) * 0
    tn2 = mixn(tn, bump(gaussian_filter(cre, 1.2) * 2.2, .5)); put(R['turban'], np.clip(c * .95 * weave(w, h, 33), 0, 1), tn2); s = 1.8; X = th * .10; Y = q * .30; cu, cv = ((X + Y) / .017) % 1, ((X - Y) / .017) % 1; r = gaussian_filter((((cu < .55) & (cv < .55)) | ((abs(cu - .78) < .1) & (cv < .7))) * 1.0, .6)[..., None]; put(R['wrap'], np.clip((white * (1 - r) + red * r) * c[..., None], 0, 1), tn2)
    p = P['taqiyah']; tn, oc, pos, mk = bake(p, R['taqiyah']); w = h = 400; yy, xx = np.mgrid[0:h, 0:w]; d = np.hypot(xx - w / 2, yy - h / 2) / w * .24; an = np.arctan2(yy - h / 2, xx - w / 2); hole = (np.sin(an * 36) > .2) & (np.sin(d * 900) > .1) & (d > .03); c = np.clip(.5 + .5 * oc, 0, 1) * (1 - .14 * hole - .12 * line(d - .098, .0016)); put(R['taqiyah'], np.clip(c * .96, 0, 1), mixn(tn, bump(gaussian_filter(hole * -1.0, .7), .5)))
    def used(n, w, h):
        a, x, y, _, _ = R[n]; v, t, uv = P[n]['high']; q = np.stack([(uv[..., 0] * AT - x) / w, 1 - ((1 - uv[..., 1]) * AT - y) / h], -1); return M.uvmap(t, q, np.zeros((len(t), 3, 1)), w, h)[1]
    rs = lambda f, w, h, mode='RGB': np.asarray(Image.open(S + '/' + f).convert(mode).resize((w, h), Image.LANCZOS), float) / 255
    def mhn(f, w, h, k=1.0): n = rs(f, w, h) * 2 - 1; n[..., :2] *= k; n[..., 2] = np.clip(n[..., 2], .2, 1); return norm(n)
    for n, d in (('suit01', 'male_casualsuit01'), ('suit03', 'male_casualsuit03')):
        a, x, y, w, h = R[n]; c = rs(f'clothes/{d}/{d}_diffuse.png', w, h); o = rs(f'clothes/{d}/{d}_ao.png', w, h, 'L')
        if n == 'suit01': c = c * 1.15 + .02
        put(R[n], M.spread(np.clip(c * (.35 + .65 * o)[..., None], 0, 1), used(n, w, h)), mhn(f'clothes/{d}/{d}_normal.png', w, h))
    dark = lambda c: np.where(c.mean(-1, keepdims=True) > .42, c * .10 + .02, c)   # white socks look odd under a gown
    for n in ('shoes04', 'shoes01'): a, x, y, w, h = R[n]; put(R[n], dark(rs(f'clothes/{n}/{n}_diffuse.png', w, h) * 1.25) if n == 'shoes04' else rs(f'clothes/{n}/{n}_diffuse.png', w, h) * .9, mhn(f'clothes/{n}/{n}_normal.png', w, h))
    e = rs('eyes/materials/brown_eye.png', 128, 128); yy, xx = np.mgrid[0:128, 0:128]
    dark = np.where((e[..., :1] - e[..., 2:] > .16), e * np.array([.55, .50, .55]), e * np.array([.90, .87, .84]))
    hl = np.zeros((128, 128))
    for cx, cy in ((.705, .30), (.29, .71)): hl = np.maximum(hl, np.clip(1.6 - np.hypot(xx - cx * 128 + 4, yy - cy * 128 + 4) / 2.0, 0, 1))
    put(R['eyes'], np.clip(dark * (1 - hl[..., None]) + hl[..., None], 0, 1)); put(R['eyes2'], np.clip(dark * [1.1, 1.05, .9], 0, 1))
    a, x, y, w, h = R['swatch']; sw = np.zeros((h, w, 3)); cs = dict(agal=(.045, .043, .045), leather=(.30, .185, .105), sole=(.12, .09, .07), wood=(.50, .35, .21), metal=(.42, .43, .45), cream=(.86, .82, .72), jute=(.62, .50, .32), plastic=(.13, .36, .60))
    for n, (cx, cy) in M.SW.items():
        yy, xx = np.mgrid[0:128, 0:128]; g = 1 + .06 * noise(128, 128, 1.2, cx + 9 * cy)
        if n == 'agal': g = 1 + .9 * (np.sin((xx + yy) * .8) > .2)
        if n == 'wood': g = 1 + .16 * noise(128, 128, (1, 14), 5)
        if n == 'jute': g = 1 + .20 * np.sin(xx * 1.1) * np.sin(yy * 1.1)
        sw[cy * 128:cy * 128 + 128, cx * 128:cx * 128 + 128] = np.array(cs[n]) * np.reshape(g, (128, 128, 1))
    put(R['swatch'], np.clip(sw, 0, 1))
    for k in 'ab': save(f'people_cloth_{k}', col[k]); save(f'people_cloth_{k}_n', nrm[k] * .5 + .5, normal=True)
    prints(col['a']); skins(refs); hair(refs)


def prints(a):
    """Atlas c: atlas a with woven stripes (thobe, galabeya), a flower print (gown) and printed scarves. Same normal map, same uv."""
    c = a.copy(); rng = np.random.default_rng(12); yy, xx = np.mgrid[0:682, 0:1365]
    def at(n): _, x, y, w, h = R[n]; return slice(y, y + h), slice(x, x + w)
    s_ = np.sin(xx * 2 * np.pi / 9.1); c[at('thobe')] *= (1 - .10 * (s_ > .75))[..., None]
    w9 = xx % 27.3; st = np.where(w9 < 3, .52, np.where(abs(w9 - 9) < 1.2, .74, np.where(abs(w9 - 18) < 1.2, .74, 1.0))); c[at('galabeya')] *= st[..., None]
    def flowers(h, w, n, r0, r1, cols):
        im = np.ones((h, w, 3)); Y, X = np.mgrid[0:h, 0:w]
        for i in range(n):
            cx, cy, r, t0 = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(r0, r1), rng.uniform(0, 6.3); y0, y1, x0, x1 = int(max(0, cy - 2 * r)), int(min(h, cy + 2 * r + 1)), int(max(0, cx - 2 * r)), int(min(w, cx + 2 * r + 1)); dx, dy = X[y0:y1, x0:x1] - cx, Y[y0:y1, x0:x1] - cy; d = np.hypot(dx, dy); an = np.arctan2(dy, dx) + t0; pet = d < r * (.62 + .38 * np.cos(an * 5)); lf = (d < r * 1.7) & (d > r * .8) & (np.cos(an * 2) > .93); q = im[y0:y1, x0:x1]; q[lf] = (.52, .68, .46); q[pet] = cols[i % len(cols)]; q[d < r * .26] = (1.0, .86, .45)
        return gaussian_filter(im, (.5, .5, 0))
    c[at('abaya')] *= flowers(682, 1365, 1500, 5, 11, [(1.0, .62, .62), (1.0, .93, .86), (.98, .78, .50), (.80, .70, 1.0)]); c[at('hijab')] *= flowers(480, 682, 320, 5, 9, [(.72, .56, .60), (.60, .66, .78)]); c[at('tarha')] *= flowers(620, 682, 420, 5, 9, [(.72, .56, .60), (.60, .66, .78)])
    save('people_cloth_c', c)


def save(n, a, normal=False):
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f'{OUT}/{n}.png')


# tile: sources (file, weight), tone multiplier, stubble, stubble colour, grey brows, eyebrow asset
SK = 'skins/%s/%s_diffuse%s.png'
SKINS = [([('young_caucasian_male', 'young_lightskinned_male', '', .62), ('young_african_male', 'young_darkskinned_male', '', .38)], .22, 'eyebrow010', 0, 'M'),
         ([('middleage_caucasian_male', 'middleage_lightskinned_male', '', .66), ('middleage_african_male', 'middleage_darkskinned_male', '', .34)], .30, 'eyebrow012', 0, 'M'),
         ([('middleage_caucasian_male', 'middleage_lightskinned_male', '', .42), ('middleage_african_male', 'middleage_darkskinned_male', '', .58)], .26, 'eyebrow008', 0, 'M'),
         ([('old_caucasian_male', 'old_lightskinned_male', '', .62), ('old_african_male', 'old_darkskinned_male', '', .38)], .20, 'eyebrow012', .75, 'M'),
         ([('young_caucasian_female', 'young_lightskinned_female', '', .70), ('young_african_female', 'young_darkskinned_female', '', .30)], 0, 'eyebrow003', 0, 'F'),
         ([('middleage_caucasian_female', 'middleage_lightskinned_female', '', .58), ('middleage_african_female', 'middleage_darkskinned_female', '', .42)], 0, 'eyebrow001', 0, 'F'),
         ([('old_caucasian_female', 'old_lightskinned_female', '', .62), ('old_african_female', 'old_darkskinned_female', '', .38)], 0, 'eyebrow004', .7, 'F'),
         ([('young_caucasian_female', 'young_lightskinned_female', '', .68), ('young_african_male', 'young_darkskinned_male', '', .32)], 0, 'eyebrow009', 0, 'C')]


def skins(refs):
    A = np.zeros((AT, AT, 3)); Nn = np.tile([0, 0, 1.0], (AT, AT, 1)); vm = refs['M'][0]; k = marks(vm[bi]); n = view.vnormals(vm[bi], M.T); full, st = density(vm[bi], n, k); hf = np.nonzero(M.W[M.T][:, :, 5].min(1) > .3)[0]
    u0, v0, du, dv = M.SKIN_HEAD; hx, hy, hw, hh = M.HEAD_PX; luv = base.vt[M.Tuv[hf]]; q = np.stack([(luv[..., 0] - u0) / du, (luv[..., 1] - v0) / dv], -1); inside = ((q > -.02) & (q < 1.02)).all((1, 2)); hf = hf[inside]; q = q[inside]
    hu = base.vt[M.Tuv]; r_ = M.SKIN_HF; hfq = np.stack([(hu[..., 0] - r_[0]) / r_[2], (hu[..., 1] - r_[1]) / r_[3]], -1); hfs = np.nonzero(((hfq > 0) & (hfq < 1)).all((1, 2)) & (M.W[M.T][:, :, [9, 10, 11, 15, 16, 17, 20, 21, 24, 25, 8, 14, 19, 23]].sum(2).min(1) > .5))[0]; hfq = hfq[hfs]
    for i, (src, stub, brow, grey, kind) in enumerate(SKINS):
        im = 0
        for d, f, s, w in src: im = im + w * np.asarray(Image.open(S + '/' + SK % (d, f, s)).convert('RGB').resize((2048, 2048)), float) / 255
        # towards olive: a little less red, and even out the two sources
        im = np.clip(im * np.array([.97, 1.02, 1.02]) * (1.10 if kind != 'C' else 1.14), 0, 1); crop = lambda r, p: np.asarray(Image.fromarray((im * 255).astype(np.uint8)).resize((p[2], p[3]), Image.LANCZOS, box=(r[0] * 2048, (1 - r[1] - r[3]) * 2048, (r[0] + r[2]) * 2048, (1 - r[1]) * 2048)), float) / 255
        hd = crop(M.SKIN_HEAD, M.HEAD_PX); hn = crop(M.SKIN_HF, M.HF_PX); ref = refs['F' if kind == 'F' else 'M']; vb = ref[0][bi]; at = np.concatenate([vb, view.vnormals(vb, M.T), full[:, None], st[:, None]], 1)
        pm, mk = M.uvmap(M.T[hf], q, at[M.T[hf]], hw, hh); pm = M.spread(pm, mk); rng = noise(hh, hw, .75, i)
        if kind == 'F':   # clean hairline: the scalp of the female skins is bare, a dark scalp under the veil or the braid
            pass
        # eyebrows: the asset's card projected from the front
        bp, bt_, buv, _, _ = M.asset(f'{S}/eyebrows/{brow}/{brow}.mhclo', ref[0]); lo = bp[:, :2].min(0) - .002; sz = np.ptp(bp[:, :2], axis=0) + .004; bw, bh = 720, int(720 * sz[1] / sz[0]); g = (bp[:, :2] - lo) / sz; bi_, bm = M.uvmap(bt_, np.stack([g[:, 0], g[:, 1]], 1)[bt_], buv, bw, bh); ti = np.asarray(Image.open(f'{S}/eyebrows/{brow}/{brow}.png').convert('RGBA'), float) / 255; al = view.fetch(ti, bi_[..., :2].reshape(-1, 2))[:, 3].reshape(bh, bw) * bm
        X = (pm[..., 0] - lo[0]) / sz[0] * bw; Y = (1 - (pm[..., 1] - lo[1]) / sz[1]) * bh; ok = (X > 0) & (X < bw - 1) & (Y > 0) & (Y < bh - 1) & (pm[..., 5] > .1); a = np.zeros_like(X); a[ok] = gaussian_filter(al, .8)[Y[ok].astype(int), X[ok].astype(int)]; a = np.clip(a * (1.15 if kind == 'M' else .85 if kind == 'F' else .7), 0, .96)
        bc = np.array([.085, .06, .05]) * (1 - grey) + np.array([.55, .53, .50]) * grey; hd = hd * (1 - a[..., None]) + bc * a[..., None]
        if stub:
            d = np.clip(gaussian_filter(np.maximum(pm[..., 6], pm[..., 7]), 2.0), 0, 1); dots = np.clip(.62 + .38 * rng, 0, 1.3); s_ = np.clip(d * dots * stub, 0, .85)[..., None]; sc = np.array([.11, .09, .085]) * (1 - grey) + np.array([.60, .58, .56]) * grey; hd = hd * (1 - s_) + sc * s_
        # lips a touch darker, cheeks warmer
        ox, oy = (i % 4) * 512, (i // 4) * 1024; hd = M.spread(hd, mk); hmk = M.uvmap(M.T[hfs], hfq, np.zeros((len(hfs), 3, 1)), M.HF_PX[2], M.HF_PX[3])[1]; hn = M.spread(hn, hmk); tile = np.tile(np.median(hn.reshape(-1, 3), 0), (1024, 512, 1)); tile[hy:hy + hh, hx:hx + hw] = hd; tile[M.HF_PX[1]:M.HF_PX[1] + M.HF_PX[3], :512] = hn; A[oy:oy + 1024, ox:ox + 512] = tile
        g = tile.mean(-1); hp = gaussian_filter(g, .8) - gaussian_filter(g, 6); Nn[oy:oy + 1024, ox:ox + 512] = bump(np.clip(hp, -.06, .06), 7.0 if grey else 4.5)
    save('people_skin', A); save('people_skin_n', Nn * .5 + .5, True)


def tex2():
    P, refs = pickle.load(open(WORK + '/parts.pkl', 'rb')); skins(refs); hair(refs)


def hair(refs):
    A = np.zeros((HH, HW, 4)); 
    for n, f in (('short01', 'hair/short01/short01_diffuse.png'), ('short04', 'hair/short04/short04_diffuse.png'), ('braid01', 'hair/braid01/braid01_diffuse.png'), ('lashes', 'eyelashes/eyelashes01/eyelashes01.png')):
        x, y, w, h = HAIR[n]; im = Image.open(S + '/' + f).convert('RGBA'); a = np.asarray(im, float) / 255; m = a[..., 3] > .1
        if n != 'lashes': g = a[..., :3].mean(-1); g = np.clip(.46 + (g - np.median(g[m])) / max(1e-3, np.percentile(g[m], 95) - np.percentile(g[m], 5)) * .34, .15, .9); a = np.concatenate([np.repeat(g[..., None], 3, -1), a[..., 3:]], -1)
        else: a = np.concatenate([np.full(a.shape[:2] + (3,), .12), a[..., 3:]], -1)
        a[..., :3] = M.spread(a[..., :3], m); q = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((w, h), Image.BOX), float) / 255; q[..., 3] = np.clip(q[..., 3] * 1.25, 0, 1); A[y:y + h, x:x + w] = q
    x, y, w, h = HAIR['solid']; A[y - 8:y + h + 8, x - 8:x + w + 8] = [.45, .45, .45, 1]
    # beard shells: strands that thin out from the skin to the tips, density painted in the head uv
    vm = refs['M'][0]; vb = vm[bi]; k = marks(vb); full, st = density(vb, None, k); d = np.maximum(full, st); hf = np.nonzero(M.W[M.T][:, :, 5].min(1) > .3)[0]; q = beard_uv(base.vt[M.Tuv[hf]]); s = ((q > -.05) & (q < 1.05)).all((1, 2)); im, mk = M.uvmap(M.T[hf][s], q[s], d[M.T[hf][s]][..., None], 512, 256); den = gaussian_filter(M.spread(im[..., 0], mk), 1.5)
    st1 = noise(256, 512, (2.6, .75), 41); st2 = noise(256, 512, (1.8, .7), 42); sn = (st1 + st2 * .7) / 1.25
    for i, th in enumerate((-1.6, -.9, -.3, .4)):
        x, y, w, h = HAIR[f'shell{i}']; al = np.clip((sn - th - (1 - den) * 2.6) * .8 + .5, 0, 1) * (den > .03); sh = np.clip(.34 + .11 * i + .10 * st1, .1, .95); A[y:y + h, x:x + w, :3] = sh[..., None]; A[y:y + h, x:x + w, 3] = al
    ds = st / max(1e-6, st.max()); im, mk = M.uvmap(M.T[hf][s], q[s], ds[M.T[hf][s]][..., None], 512, 256); den = gaussian_filter(M.spread(im[..., 0], mk), 1.2)
    for i, (lo, no) in enumerate(((.40, .06), (.56, .14))):   # moustache: a full, trimmed shape with a soft edge
        x, y, w, h = HAIR[f'stash{i}']; al = np.clip((den + sn * no - lo) * 7 + .5, 0, 1); A[y:y + h, x:x + w, :3] = np.clip(.46 + .16 * i + .16 * st1, .2, 1)[..., None]; A[y:y + h, x:x + w, 3] = al
    save('people_hair', A)


# ---------------------------------------------------------------- bodies and the binary file
ATLAS = {'skin': 0, 'a': 1, 'b': 2, 'h': 3}
CH = dict(skin=0, main=1, head=2, none=3, hair=4)
KID = .52
_f = lambda **k: {('nose/' + n.replace('_', '-') if n.startswith('nose') else {'cheek': 'cheek/*-', 'chin': 'chin/', 'eyes': 'eyes/*-', 'brow': 'eyebrows/', 'head': 'head/', 'mouth': 'mouth/', 'belly': 'stomach/'}[n.split('_')[0]] + n.replace('_', '-').replace('eyes-', '', 1).replace('brow-', 'eyebrows-', 1).replace('belly-', 'stomach-', 1)): v for n, v in k.items()}
# a relaxed, friendly resting face instead of the scan's stern one
EASE = {f'expression/units/caucasian/{k}': v for k, v in {'mouth-corner-puller': .22, 'eyebrows-left-inner-up': .10, 'eyebrows-right-inner-up': .10, 'eyebrows-left-down': -.12, 'eyebrows-right-down': -.12}.items()}
# shapes the game blends on faces near the camera
MORPHS = {'blink': {'eye-left-closure': 1, 'eye-right-closure': 1}, 'smile': {'mouth-corner-puller': .75, 'eye-left-slit': .25, 'eye-right-slit': .25, 'eyebrows-left-up': .12, 'eyebrows-right-up': .12}, 'talk': {'mouth-open': .15, 'mouth-part-later': .25}, 'brow': {'eyebrows-left-up': .8, 'eyebrows-right-up': .8, 'eyebrows-left-inner-up': .4, 'eyebrows-right-inner-up': .4}}
FACE = ('head', 'lashes', 'beard0', 'beard1', 'beard2', 'beardl0', 'beardl1', 'beardl2', 'stache0', 'stache1')
# name, sex (0 man, 1 woman, 2 boy, 3 girl), skin tile, morph
BODIES = [
    ('man_young', 0, 0, dict(sex='male', age=.10, weight=-.15, eth=(.66, .24, .10), extra=_f(nose_hump_incr=.35, nose_scale_depth_incr=.25, brow_trans_down=0.10, cheek_bones_incr=.3, chin_width_decr=.2))),
    ('man_broad', 0, 1, dict(sex='male', age=.28, weight=.30, muscle=.25, eth=(.70, .22, .08), extra=_f(nose_hump_incr=.45, nose_scale_horiz_incr=.25, brow_trans_down=0.14, head_square=.4, chin_width_incr=.3))),
    ('man_lean', 0, 2, dict(sex='male', age=.34, weight=-.35, height=.12, eth=(.52, .42, .06), extra=_f(nose_scale_vert_incr=.25, nose_hump_incr=.3, cheek_inner_decr=.3, brow_trans_down=0.08, head_rectangular=.3, mouth_scale_horiz_incr=.2))),
    ('man_stout', 0, 1, dict(sex='male', age=.45, weight=.75, muscle=-.1, height=-.1, eth=(.62, .32, .06), extra=_f(nose_volume_incr=.35, nose_scale_horiz_incr=.3, head_round=.45, head_fat_incr=.3, brow_trans_down=0.08))),
    ('man_old', 0, 3, dict(sex='male', age=.80, weight=-.15, muscle=-.25, eth=(.66, .28, .06), extra=_f(nose_hump_incr=.55, nose_scale_vert_incr=.35, nose_scale_depth_incr=.3, brow_trans_down=0.12, eyes_eye_bag_incr=.3))),
    ('man_old_tan', 0, 3, dict(sex='male', age=.68, weight=.30, height=-.12, eth=(.50, .44, .06), extra=_f(nose_volume_incr=.4, head_oval=.4, brow_trans_down=0.10, mouth_scale_horiz_incr=.2))),
    ('man_slim', 0, 2, dict(sex='male', age=.22, weight=-.3, height=-.05, eth=(.58, .36, .06), extra=_f(nose_scale_depth_incr=.35, nose_point_down=.3, head_oval=.45, brow_trans_down=0.08, chin_prominent_incr=.25))),
    ('man_round', 0, 0, dict(sex='male', age=.32, weight=.45, height=-.15, eth=(.62, .28, .10), extra=_f(head_round=.5, nose_scale_horiz_incr=.35, nose_scale_vert_decr=.2, brow_trans_down=0.06, mouth_scale_horiz_incr=.25))),
    ('man_tall', 0, 1, dict(sex='male', age=.40, weight=-.05, muscle=.2, height=.20, eth=(.70, .24, .06), extra=_f(head_rectangular=.45, nose_hump_incr=.55, chin_height_incr=.3, brow_trans_down=0.14, cheek_bones_incr=.35))),
    ('youth', 0, 0, dict(sex='male', age=.0, child=.30, weight=-.2, eth=(.60, .32, .08), extra=_f(nose_hump_incr=.15, head_oval=.3))),
    ('woman_young', 1, 4, dict(sex='female', age=.08, eth=(.68, .22, .10), extra=_f(nose_hump_incr=.2, nose_scale_depth_incr=.1, eyes_eye_scale_incr=.25, head_oval=.3))),
    ('woman_mid', 1, 5, dict(sex='female', age=.38, weight=.30, eth=(.60, .34, .06), extra=_f(nose_hump_incr=.3, nose_scale_horiz_incr=.15, head_round=.3, eyes_eye_scale_incr=.15))),
    ('woman_strong', 1, 5, dict(sex='female', age=.28, weight=.10, height=.15, muscle=.15, eth=(.52, .42, .06), extra=_f(nose_scale_vert_incr=.2, head_rectangular=.25, cheek_bones_incr=.3, eyes_eye_scale_incr=.2))),
    ('woman_slim', 1, 4, dict(sex='female', age=.20, weight=-.25, eth=(.58, .34, .08), extra=_f(nose_scale_vert_incr=.2, head_oval=.45, cheek_bones_incr=.35, eyes_eye_scale_incr=.2, chin_width_decr=.2))),
    ('woman_round', 1, 5, dict(sex='female', age=.42, weight=.70, height=-.12, eth=(.54, .40, .06), extra=_f(head_round=.5, nose_volume_incr=.25, mouth_scale_horiz_incr=.2, eyes_eye_scale_incr=.15))),
    ('woman_old', 1, 6, dict(sex='female', age=.80, weight=.25, height=-.15, eth=(.64, .30, .06), extra=_f(nose_hump_incr=.4, nose_volume_incr=.25, head_round=.2, eyes_eye_bag_incr=.25))),
    ('boy', 2, 7, dict(sex='male', age=0, child=.80, eth=(.60, .32, .08), extra=_f(head_round=.2))),
    ('girl', 3, 7, dict(sex='female', age=0, child=.85, eth=(.64, .27, .09), extra=_f(eyes_eye_scale_incr=.2)))]

MEN, WOMEN, ALL = {0, 2}, {1, 3}, {0, 1, 2, 3}
# part: (geometry, channel, who wears it, cloth kind for the weights, image override)
PARTS = [('head', 'head', 'skin', ALL, 'body', None), ('hands', 'hands', 'skin', ALL, 'body', None), ('feet', 'feet', 'skin', ALL, 'body', None), ('eyes', 'eyes', 'none', ALL, 'head', None), ('lashes', 'lashes', 'hair', {1, 3}, 'head', None),
         ('thobe', 'thobe', 'main', {0, 2}, 'robe', None), ('collar', 'collar', 'main', {0, 2}, 'robe', None), ('galabeya', 'galabeya', 'main', {0, 2}, 'robe', None), ('abaya', 'abaya', 'main', {1, 3}, 'robe', None), ('bisht', 'bisht', 'none', {0}, 'robe', None),
         ('ghutra', 'scarf', 'head', {0, 2}, 'scarf', None), ('shemagh', 'scarf', 'none', {0, 2}, 'scarf', 'shemagh'), ('agal', 'agal', 'none', {0, 2}, 'head', None), ('emma', 'turban', 'head', {0}, 'head', None), ('emmacap', 'turbancap', 'head', {0}, 'head', None), ('wrap', 'turban', 'none', {0}, 'head', 'wrap'), ('taqiyah', 'taqiyah', 'head', {0, 2}, 'head', None),
         ('hijab', 'hijab', 'head', {1, 3}, 'scarf', None), ('tarha', 'tarha', 'head', {1}, 'scarf', None), ('suit01', 'suit01', 'none', {0, 2}, 'suit', None), ('suit03', 'suit03', 'none', {0, 2}, 'suit', None), ('shoes04', 'shoes04', 'none', {0, 1}, 'shoe', None), ('shoes01', 'shoes01', 'none', ALL, 'shoe', None), ('sandals', 'sandals', 'none', ALL, 'shoe', None),
         ('short01', 'short01', 'hair', {0, 2}, 'head', None), ('short04', 'short04', 'hair', {0, 2}, 'head', None), ('braid01', 'braid01', 'hair', {1, 3}, 'braid', None)] + \
        [(f'{n}{i}', f'{n}{i}', 'hair', {0}, 'head', None) for n, c in (('beard', 3), ('beardl', 3), ('stache', 2)) for i in range(c)]


def part_weights(kind, l, ref, rest, loose=False):
    v, j = ref; vb = v[bi]; w = M.W; src = cKDTree(vb); x = l['v']
    if kind == 'head': o = np.zeros((len(x), len(BONES))); o[:, B['Head']] = 1; return o
    if kind == 'body': i, a = M.near(x, 4, src, .001); return (w[i] * a[..., None]).sum(1)
    if kind in ('shoe', 'suit'):
        i, a = M.near(x, 8, src, .008); o = (w[i] * a[..., None]).sum(1)
        if kind == 'shoe':
            keep = np.zeros(len(BONES)); keep[[B[s + b] for s in ('Left', 'Right') for b in ('LowerLeg', 'Foot', 'Toes')]] = 1; o *= keep
            side = np.where(x[:, :1] > 0, 1, 0); 
            for s, k in (('Right', side), ('Left', 1 - side)):
                for b in ('LowerLeg', 'Foot', 'Toes'): o[:, B[s + b]] *= 1 - k[:, 0]
        else: o[:, B['Head']] = 0; o[:, B['Neck']] *= .5
        return o / np.maximum(o.sum(1, keepdims=True), 1e-9)
    hip = j[0][1]
    if kind == 'robe':
        q = rest; ok = np.nonzero(w[:, [4, 5, 9, 10, 11, 15, 16, 17, 20, 21, 24, 25]].sum(1) < .3)[0]; s2 = cKDTree(vb[ok]); i, a = M.near(q, 24, s2, .03); o = (w[ok][i] * a[..., None]).sum(1); o[:, [B['Neck'], B['Head']]] = 0
        o /= np.maximum(o.sum(1, keepdims=True), 1e-9)
        # sleeves: split from the body along the line half way between the trunk and the arm, whatever hangs under the arm goes with it
        sh, el, wr = (j[B['Left' + b]] for b in ('UpperArm', 'LowerArm', 'Hand')); ax = norm(wr - sh); L = np.linalg.norm(wr - sh); x_ = abs(q[:, 0]); xa = sh[0] + (sh[1] - q[:, 1]) * ax[0] / -ax[1]
        trunk = .150 + .06 * np.clip((sh[1] - .15 - q[:, 1]) / .5, 0, 1); xb = trunk * .55 + xa * .45 - .01; sl = np.clip((x_ - xb - (.03 if loose else 0)) / (.13 if loose else .05) + .5, 0, 1); low_ = np.clip((sh[1] - .06 - q[:, 1]) / .10, 0, 1); sl = sl * sl * (3 - 2 * sl)
        al = ((np.stack([x_, q[:, 1], q[:, 2]], 1) - sh) @ ax) / L; fo = np.clip((al - .43) / .16, 0, 1); fo = fo * fo * (3 - 2 * fo); armw = np.zeros_like(o)
        for s, k in (('Left', q[:, 0] > 0), ('Right', q[:, 0] <= 0)): armw[:, B[s + 'UpperArm']] = (1 - fo) * k; armw[:, B[s + 'LowerArm']] = fo * k
        bodyw = o.copy()
        for s in ('Left', 'Right'):
            for b_ in ('UpperArm', 'LowerArm'): bodyw[:, B['UpperChest']] += bodyw[:, B[s + b_]]; bodyw[:, B[s + b_]] = 0
        mix = armw * sl[:, None] + bodyw * (1 - sl[:, None]); o = o * (1 - low_[:, None]) + mix * low_[:, None]; arm = sl * low_
        kn = j[B['LeftLowerLeg']][1]; top = hip + .06; t = np.clip((top - q[:, 1]) / .34, 0, 1); t = t * t * (3 - 2 * t); side = np.clip(q[:, 0] / .13 * .5 + .5, 0, 1); side = side * side * (3 - 2 * side); low = np.clip((kn + .10 - q[:, 1]) / .34, 0, 1) * .94; body_ = 1 - arm
        leg = np.zeros_like(o); K = mh.SKIRT; th = np.arctan2(q[:, 0] / .19, (q[:, 2] - j[0][2]) / .16) / (2 * np.pi) * K % K; k0 = np.floor(th).astype(int) % K; fr = th - np.floor(th); fr = fr * fr * (3 - 2 * fr); low = np.clip((kn + .10 - q[:, 1]) / .22, 0, 1); low = low * low * (3 - 2 * low); row = np.arange(len(q))
        for kk, wk in ((k0, 1 - fr), ((k0 + 1) % K, fr)): leg[row, 26 + 2 * kk] += wk * (1 - low); leg[row, 27 + 2 * kk] += wk * low
        m = (t * body_)[:, None]; base_ = o.copy()
        for s in ('Left', 'Right'): base_[:, 0] += base_[:, B[s + 'UpperLeg']] + base_[:, B[s + 'LowerLeg']]; base_[:, B[s + 'UpperLeg']] = base_[:, B[s + 'LowerLeg']] = 0
        return base_ * (1 - m) + leg * m
    # scarves and the braid: head on top, shoulders and chest below
    nk = j[B['Neck']][1]; hd = j[B['Head']][1]; t = np.clip((x[:, 1] - (nk - .035)) / (hd + .02 - nk + .035), 0, 1); t = t * t * (3 - 2 * t); o = np.zeros((len(x), len(BONES))); o[:, B['Head']] = t
    r = np.hypot(x[:, 0], x[:, 2] - j[B['Neck']][2]); sh = np.clip((abs(x[:, 0]) - .10) / .12, 0, 1) * .55
    if kind == 'braid': sh = sh * 0
    o[:, B['UpperChest']] = (1 - t) * (1 - sh)
    for s, k in (('Left', x[:, 0] > 0), ('Right', x[:, 0] <= 0)): o[:, B[s + 'Shoulder']] = (1 - t) * sh * k
    return o


def refit(name, kind, l, ref, dst, sc, rest):
    """Move a part from the reference body to another one: follow the nearest body points, keep the distance to the skin."""
    (rv, rj), (dv, dj) = ref, dst; x = l['v']
    if name == 'eyes':
        g = [i for i, g_ in enumerate(base.grp) if g_ in ('helper-l-eye', 'helper-r-eye')]; ids = np.array(sorted({i for f in g for i in base.f[f]})); out = np.zeros_like(x)
        for s in (1, -1):
            k = ids[rv[ids][:, 0] * s > 0]; m = x[:, 0] * s > 0; a, b = rv[k], dv[k]; f = np.ptp(b, axis=0).mean() / np.ptp(a, axis=0).mean(); ca, cb = (a.max(0) + a.min(0)) / 2, (b.max(0) + b.min(0)) / 2; out[m] = (x[m] - ca) * f + cb
        return out
    A, D = rv[bi], dv[bi]
    if kind == 'body': k, soft, q = 3, .0004, x
    elif kind in ('head', 'braid'): k, soft, q = 24, .012, x
    elif kind in ('suit', 'shoe'): k, soft, q = 10, .008, x
    elif kind == 'robe': k, soft, q = 40, .04, rest
    else: k, soft, q = 40, .03, x
    use = np.arange(len(bi))
    if kind in ('robe', 'scarf'): use = np.nonzero(M.W[:, [9, 10, 11, 15, 16, 17]].sum(1) < .3)[0]
    if kind == 'head': use = np.nonzero(M.W[:, 5] > .5)[0]
    i, a = M.near(q, k, cKDTree(A[use]), soft); i = use[i]; pa = (A[i] * a[..., None]).sum(1); pd = (D[i] * a[..., None]).sum(1); y = pd + (x - pa) * sc
    if kind in ('robe', 'scarf'):
        # smooth the change over the cloth so no single body point pulls a crease
        d = y - x * sc; w = l['weld']; n = w.max() + 1; dd = np.zeros((n, 3)); dd[w] = d; tt = w[l['t']]; dd = M.smooth_vals(dd, tt, 6, .5); y = x * sc + dd[w]
    if kind == 'robe': y[:, 1] = np.maximum(y[:, 1], .012)
    return y


def u(p): return p * np.array([-1, 1, 1])   # to Unity: left handed, +x is the person's right


def rest_of(P, geo, l):
    """Pre-drape position of the thinned vertices (nearest point of the detailed mesh)."""
    g = P[geo]
    if g['rest'] is None: return l['v']
    return g['rest'][cKDTree(g['high'][0]).query(l['v'])[1]]


def write():
    P, refs = pickle.load(open(WORK + '/parts.pkl', 'rb')); o = bytearray(); st = lambda s: struct.pack('<B', len(s)) + s.encode(); o += b'MZPL' + struct.pack('<BB', 2, len(BONES)) + struct.pack(f'<{len(BONES)}b', *PARENT)
    for n in BONES: o += st(n)
    for *_, k in BODIES: k['extra'] = {**k['extra'], **EASE}
    bodies = [(n, s, sk, M.body(**k)) for n, s, sk, k in BODIES]; o += struct.pack('<B', len(bodies)); hm = refs['M'][0][bi][:, 1].max(); hf = refs['F'][0][bi][:, 1].max()
    for n, s, sk, (v, j) in bodies: h = v[bi][:, 1].max(); print(n, round(h, 3)); o += st(n) + struct.pack('<BBf', s, sk, h) + u(j).astype('<f4').tobytes()
    recs = []; stats = {}; o += struct.pack('<B', len(PARTS))
    for name, geo, ch, who, kind, img in PARTS:
        p = P[geo]; im = img or p['img']; at = 0 if im == 'skin' else 3 if im.startswith('h:') or im == 'rawh' else 1 if im in R and R[im][0] == 'a' else 2
        o += st(name) + struct.pack('<BBB', CH[ch], at, 1 if kind in ('scarf',) or geo in ('scarf', 'bisht', 'thobe', 'galabeya', 'abaya', 'hijab', 'tarha') else 0); lods = p['lods']; o += struct.pack('<B', sum(l is not None for l in lods))
        for l in lods:
            if l is None: continue
            uv = l['uv']
            if img: (_, x0, y0, w0, h0), (_, x1, y1, w1, h1) = R[p['img']], R[img]; uv = np.stack([(x1 + (uv[:, 0] * AT - x0) / w0 * w1) / AT, 1 - (y1 + ((1 - uv[:, 1]) * AT - y0) / h0 * h1) / AT], 1)
            l['rest'] = rest_of(P, geo, l); w = part_weights(kind, l, refs[p['ref']], l['rest'], geo == 'bisht'); ix = np.argsort(-w, 1)[:, :4]; ww = np.take_along_axis(w, ix, 1); ww /= ww.sum(1, keepdims=True); q = np.round(ww * 255).astype(int); q[:, 0] += 255 - q.sum(1)
            o += struct.pack('<HH', len(uv), len(l['t'])) + np.round(np.clip(uv, 0, 1) * 65535).astype('<u2').tobytes() + np.concatenate([ix, q], 1).astype('u1').tobytes() + l['t'].astype('<u2').tobytes()
    for bi_, (bn, s, sk, dst) in enumerate(bodies):
        for pi, (name, geo, ch, who, kind, img) in enumerate(PARTS):
            if s not in who: continue
            if s in (2, 3) and name in ('agal', 'tarha'): continue
            p = P[geo]; ref = refs[p['ref']]; sc = dst[0][bi][:, 1].max() / (hm if p['ref'] == 'M' else hf); sc = 1 + (sc - 1) * (1 if kind not in ('head', 'braid') else .55); d = b''
            for l in p['lods']:
                if l is None: continue
                y = refit(geo, kind, l, ref, dst, sc, l['rest'])
                if kind == 'body': pass
                n = view.vnormals(y, l['t'], l['weld'])
                if geo in ('beard0', 'beard1', 'beard2', 'stache0', 'stache1', 'beardl0', 'beardl1', 'beardl2', 'short01', 'short04', 'braid01'):   # hair is lit like the head under it, not card by card
                    c = dst[1][B['Head']] + [0, .075, .035]; n = norm(n * .35 + norm(y - c) * .65)
                d += np.round(np.clip(u(y), -2, 2) * 16000).astype('<i2').tobytes() + np.round(u(n) * 127).astype('i1').tobytes()
            recs.append(struct.pack('<BB', bi_, pi) + d)
    o += struct.pack('<H', len(recs)); o += b''.join(recs)
    clips, _ = anim.build(refs['M'][1]); o += struct.pack('<B', len(clips))
    for n, fps, loop, H, q in clips: qq = q * np.array([1, -1, -1, 1]); o += st(n) + struct.pack('<BfH', int(loop), fps, len(q)) + (H * [-1, 1, 1]).astype('<f4').tobytes() + np.round(qq * 32767).astype('<i2').tobytes()
    A = refs['M'][0][bi]; tree = cKDTree(A); o += struct.pack('<B', len(MORPHS))
    for mn, tg in MORPHS.items():
        dv = np.zeros((len(base.v), 3))
        for f, k in tg.items(): i, d = base.target('expression/units/caucasian/' + f); dv[i] += d * k / 10
        o += st(mn) + struct.pack('<B', len(FACE)); dv = dv[bi]
        for f in FACE:
            pi = [p[0] for p in PARTS].index(f); x = P[f]['lods'][0]['v']; i, a = M.near(x, 3, tree, .0004 if f == 'head' else .002); y = u((dv[i] * a[..., None]).sum(1)); k = np.nonzero(np.linalg.norm(y, axis=1) > 1e-4)[0]
            o += struct.pack('<BH', pi, len(k)) + k.astype('<u2').tobytes() + np.round(y[k] * 16000).astype('<i2').tobytes()
    print(anim.GAIT, 'leg', anim.leg_len(refs['M'][1])); open(OUT + '/people.bytes', 'wb').write(o); print('people.bytes', len(o), 'parts', len(PARTS), 'records', len(recs))
