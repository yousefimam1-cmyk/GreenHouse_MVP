"""Measures the score, because nobody listened while it was made.  python3 verify.py NOTES_DIR [SOUND_DIR] [-v]
  1 every distinct note of every instrument is rendered alone and its pitch measured against the maqam table
  2 every sounding pitch belongs to the piece's maqam   3 long melody notes against the pad (semitone / quarter-tone rubs)
  4 loudness (EBU R128), true peak, clipping, DC, clicks, silence at both ends, spectral balance, longest dead gap"""
import sys, json, glob, os, re, subprocess
import numpy as np
from scipy.signal import fftconvolve
import synth as S, score
SR = S.SR

def pitch(y, f):
    """Mean frequency near f from the phase of the demodulated fundamental."""
    n = len(y); t = np.arange(n) / SR; z = y * np.exp(-2j * np.pi * f * t); k = np.hanning(int(SR * max(.05, 6 / f))); z = fftconvolve(z, k / k.sum(), 'same')
    a, b = int(.12 * n) + int(.05 * SR), int(.55 * n); w = np.abs(z[a:b]) ** 2; dph = np.angle(z[a + 1:b + 1] * np.conj(z[a:b]))
    return f + (dph * w).sum() / w.sum() * SR / 2 / np.pi

def tuning(notes):
    n = 0; bad = []; per = {}
    for inst, f in sorted({(x['i'], x['f']) for x in notes}):
        S.seed(5)
        if inst in ('ney', 'rababa'): y = getattr(S, inst)([(0, f, 2.0)], .5)
        elif inst == 'pad': y = S.pad([f], 3, .5, .3, .5).mean(1)
        else: y = getattr(S, inst)(f, .6, .5)
        c = 1200 * np.log2(pitch(y, f) / f); n += 1; per[inst] = max(per.get(inst, 0), abs(c))
        if abs(c) > 5: bad.append((inst, f, round(c, 1)))
    return n, max(per.values()), bad, per

def off_maqam(d):
    bad = 0
    for x in d['notes']:
        c = (1200 * np.log2(x['f'] / 440) + 6900 - d['tonic'] * 100) % 1200; q = score.MAQAM[x['m']]
        bad += min(min(abs(c - k), 1200 - abs(c - k)) for k in q) > 1.5
    return bad

def rubs(d):
    pads = [x for x in d['notes'] if x['i'] == 'pad']; tot = 0; ex = []
    for x in d['notes']:
        if x['i'] == 'pad' or x['d'] < 1.1: continue
        tot += 1
        for p in pads:
            if min(x['t'] + x['d'], p['t'] + p['d']) - max(x['t'], p['t']) < .8: continue
            c = abs(1200 * np.log2(x['f'] / p['f'])) % 1200; c = min(c, 1200 - c)
            if 40 < c < 160: ex.append((round(x['t'], 1), x['i'], round(x['f']), round(p['f']), round(c))); break
    return len(ex), tot, ex

def level(path):
    e = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-i', path, '-af', 'ebur128=peak=true', '-f', 'null', '-'], capture_output=True, text=True).stderr.split('Summary:')[-1]
    g = lambda k: float(re.search(k + r':\s*(-?[\d.]+|-inf)', e).group(1)); return g('I'), g('LRA'), g('Peak')

def load(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '2', '-ar', str(SR), '-'], capture_output=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2)

def signal(y):
    m = y.mean(1); r = dict(clip=int((np.abs(y) >= .999).sum()), dc=float(abs(m.mean())), start=float(np.abs(y[:20]).max()), end=float(np.abs(y[-200:]).max()))
    h = np.abs(S.hp(m, 9000)); k = 441; b = h[:len(h) // k * k].reshape(-1, k); r['click'] = round(float((b.max(1) / (np.sqrt((b ** 2).mean(1)) + 2e-4)).max()), 1)   # > ~18 = a single-sample spike
    s = np.abs(np.fft.rfft(m * np.hanning(len(m)))) ** 2; f = np.fft.rfftfreq(len(m), 1 / SR); tot = s.sum()
    r['bands'] = [round(float(100 * s[(f >= a) & (f < c)].sum() / tot), 1) for a, c in ((20, 120), (120, 500), (500, 2000), (2000, 6000), (6000, 20000))]
    e = np.sqrt((m[:len(m) // 2205 * 2205].reshape(-1, 2205) ** 2).mean(1)); best = cur = 0
    q = e < 10 ** (-52 / 20); q = q[20:np.nonzero(~q)[0][-1]]   # the ring-out at the end does not count
    for v in q: cur = cur + 1 if v else 0; best = max(best, cur)
    r['gap'] = best / 20; r['corr'] = round(float(np.corrcoef(y[:, 0], y[:, 1])[0, 1]), 2)
    return r

if __name__ == '__main__':
    a = [x for x in sys.argv[1:] if x[0] != '-']; d = a[0]; snd = a[1] if len(a) > 1 else d; fails = 0; notes = []; rep = {}; final = snd != d
    for j in sorted(glob.glob(d + '/*.notes.json')):
        D = json.load(open(j)); notes += D['notes']; name = D['name']; p = f'{snd}/{name}.ogg' if final else f'{d}/{name}.wav'
        I, LRA, pk = level(p); r = signal(load(p)); off = off_maqam(D); rb, tot, ex = rubs(D)
        ok = off == 0 and r['clip'] == 0 and r['end'] < .003 and r['start'] < .003 and r['dc'] < .002 and rb <= .12 * tot + 1 and r['click'] < 18 and r['gap'] < 4 and (not final or (pk <= -1 and (name[:5] == 'sting' or abs(I + 20) < .8)))
        fails += not ok; rep[name] = dict(seconds=D['seconds'], lufs=I, lra=LRA, peak_dbtp=pk, off_maqam=int(off), rubs=f'{rb}/{tot}', **r)
        print(f"{'ok ' if ok else 'BAD'} {name:13} {D['seconds']:6}s {I:6.1f} LUFS LRA {LRA:4.1f} peak {pk:5.1f} off {off} rubs {rb}/{tot} click {r['click']} gap {r['gap']:.1f}s bands {r['bands']} corr {r['corr']}", flush=True)
        if '-v' in sys.argv and ex: print('     ', ex[:14])
    n, w, bad, per = tuning(notes); print(f'tuning: {n} distinct notes, worst {w:.2f} cents', {k: round(float(v), 2) for k, v in per.items()}, 'BAD' if bad else 'ok', bad[:8]); fails += bool(bad)
    if final: json.dump(dict(tuning=dict(notes=n, worst_cents=round(float(w), 2)), pieces=rep), open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'measured.json'), 'w'), indent=1)
    sys.exit(fails > 0)
