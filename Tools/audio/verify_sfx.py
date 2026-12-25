"""Measures every world sound: loudness, true peak, clipping, DC, and for loops the seam (jump at the wrap against the
usual step between samples).  python3 verify_sfx.py SOUND_DIR [OUT.json]   Exit 1 when something is out of range."""
import sys, json, glob, os, re, subprocess
import numpy as np
SR = 48000
LOOPS = r'^(eng_.*|gear_whine|cooling_fan|tyre_.*|wind.*|storm_wind|sand_hiss|cab_.*|panel_rattle|work_.*|grain_flow|pump|rain|water|frogs|crickets|palms|murmur|reverse_beep)$'
def load(p):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'], capture_output=True).stdout
    return np.frombuffer(r, np.float32).astype(float)
def tp(p):
    e = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-stream_loop', '3', '-i', p, '-af', 'ebur128=peak=true', '-f', 'null', '-'], capture_output=True, text=True).stderr.split('Summary:')[-1]
    g = lambda k: float(re.search(k + r':\s*(-?[\d.]+|-inf)', e).group(1)); return g('I'), g('Peak')
if __name__ == '__main__':
    out = {}; bad = []
    for p in sorted(glob.glob(sys.argv[1] + '/*.ogg')):
        n = os.path.basename(p)[:-4]; y = load(p); i, pk = tp(p); loop = bool(re.match(LOOPS, n))
        r = dict(seconds=round(len(y) / SR, 2), lufs=i, peak_dbtp=pk, clip=int((abs(y) >= .999).sum()), dc=round(abs(float(y.mean())), 5), loop=loop)
        if loop:
            step = np.percentile(abs(np.diff(y)), 99.5) + 1e-6; r['seam'] = round(abs(float(y[0] - y[-1])) / step, 2)
            a = np.sqrt((y[:2400] ** 2).mean()); b = np.sqrt((y[-2400:] ** 2).mean()); r['level_jump_db'] = round(abs(20 * np.log10((a + 1e-6) / (b + 1e-6))), 1)
        else: r['start'] = round(float(abs(y[:8]).max()), 4); r['end'] = round(float(abs(y[-96:]).max()), 4)
        out[n] = r; why = []
        if pk > -0.5: why.append('peak')
        if r['clip']: why.append('clip')
        if r['dc'] > .004: why.append('dc')
        if loop and r['seam'] > 3: why.append('seam')
        if not loop and (r['start'] > .1 or r['end'] > .02): why.append('edge')
        if why: bad.append((n, why, r))
    print(len(out), 'sounds,', len(bad), 'out of range')
    for b in bad: print(' ', b)
    if len(sys.argv) > 2: json.dump(out, open(sys.argv[2], 'w'), indent=0, sort_keys=True)
    sys.exit(bool(bad))
