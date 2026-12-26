"""Adds up what plays at the same time, with the gains of MachineAudio / AmbientAudio at full sliders and no distance loss, and
measures the sum.  python3 mix_check.py SOUND_DIR MUSIC_DIR    Exit 1 when a scene goes over -1 dBFS or is out of its loudness range."""
import sys, os, re, subprocess
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
from verify_sfx import load, SR
S, M = sys.argv[1:3]; D = 24; cache = {}
def L(n, g=1., pitch=1., cut=0):
    if n not in cache: cache[n] = load(f'{M if n.startswith("m:") else S}/{n[2:] if n.startswith("m:") else n}.ogg')
    y = cache[n]; i = (np.arange(D * SR) * pitch) % len(y); x = np.interp(i, np.arange(len(y)), y) * g
    return sosfilt(butter(2, cut, 'lp', fs=SR, output='sos'), x) if cut else x
def once(n, g, at): y = load(f'{S}/{n}.ogg'); x = np.zeros(D * SR); a = int(at * SR); x[a:a + len(y)] = y[:D * SR - a] * g; return x
def lufs(x):
    wavfile.write('/tmp/_mix.wav', SR, np.stack([x, x], 1).astype(np.float32) / 2 ** .5)
    e = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-i', '/tmp/_mix.wav', '-af', 'ebur128', '-f', 'null', '-'], capture_output=True, text=True).stderr.split('Summary:')[-1]
    return float(re.search(r'I:\s*(-?[\d.]+)', e).group(1))
VOL = dict(tractor=1, pickup=.85, petrol=.7, truck=1, small=.8, bike=.8, combine=.85); WH = dict(tractor=.3, pickup=.1, petrol=.06, truck=.28, combine=.2); FAN = dict(tractor=.35, pickup=.12, petrol=.06, truck=.35, combine=.4)
def drive(c, load, top, kmh, tyre, work=None, cab=False):
    e = f'eng_{c}_' + ('high' if top else 'low') + ('_on' if load else '_off'); r = min(1, kmh / 45); o = .4 if cab else 1; k = 1800 if cab else 0
    x = L(e, VOL[c] * o, 1, k) + L('gear_whine', WH.get(c, 0) * min(1, kmh / 12) * o, 1, k) + L('cooling_fan', FAN.get(c, 0) * (.8 + .3 * load) * o, 1, k)
    x += L(tyre, (.35 if tyre == 'tyre_asphalt' else .5) * r ** .5 * o, .75 + .5 * r, k) + L('wind_rush', max(0, min(1, (kmh - 40) / 90)) * .5 * o, 1, k)
    if cab: x += L('cab_hum', .5) + L('cab_rattle', .4 * min(1, kmh / 30))
    if work: x += L(work, .7 * o, 1, k) + (L('grain_flow', .3 * o, 1, k) if work == 'work_thresh' else 0)
    return x * .8 + L('wind', .1)
storm = L('wind', .55) + L('storm_wind', .7) + L('sand_hiss', .5) + L('palms', .67)
rain = L('wind', .3) + L('rain_loop', .6) + L('palms', .3) + once('thunder0', .9, 2) + once('thunder2', .7, 12)
walk = L('wind', .12) + L('palms', .2) + sum(once(f'step_sand{i % 4}', .35, 1 + i * .5) for i in range(40)) + once('bird_dove', .4, 3) + once('camel', .7, 9) + once('sheep', .7, 15)
scenes = {   # name: (signal, quietest, loudest LUFS)
 'walk on sand': (walk, -40, -22), 'rain and thunder': (rain, -28, -14), 'sand storm on foot': (storm, -26, -13), 'music by day': (L('m:najd_day', .68) + walk, -32, -19),
 'tractor idle': (L('eng_tractor_idle') + L('cooling_fan', .16), -26, -17), 'tractor ploughing': (drive('tractor', 1, 1, 9, 'tyre_soil', 'work_soil'), -22, -12), 'same from the cab': (drive('tractor', 1, 1, 9, 'tyre_soil', 'work_soil', True), -28, -17),
 'combine harvesting': (drive('combine', 1, 1, 6, 'tyre_soil', 'work_thresh'), -22, -11), 'combine in a storm': (drive('combine', 1, 1, 6, 'tyre_soil', 'work_thresh') + storm * .6, -20, -9), 'truck motorway': (drive('truck', 1, 1, 90, 'tyre_asphalt'), -22, -11),
 'car motorway': (drive('petrol', 0, 1, 120, 'tyre_asphalt'), -28, -14), 'pickup on sand': (drive('pickup', 1, 1, 50, 'tyre_sand'), -24, -12), 'tuk-tuk': (drive('small', 1, 1, 45, 'tyre_asphalt') + L('panel_rattle', .3), -24, -12)}
bad = 0
for n, (x, lo, hi) in scenes.items():
    pk = 20 * np.log10(abs(x).max()); i = lufs(x); ok = pk < -1 and lo <= i <= hi; bad += not ok; print('ok ' if ok else 'BAD', f'{n:22} {i:6.1f} LUFS  peak {pk:5.1f} dBFS')
sys.exit(bad > 0)
