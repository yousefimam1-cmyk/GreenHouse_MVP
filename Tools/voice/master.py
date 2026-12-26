#!/usr/bin/env python3
"""Chooses the best take of every line and writes the game's clips.  master.py 'scores_*.json' WAVDIR [--max 0.12] [--report r.json]
A take passes when the machine wrote back (almost) the same words, at a human pace, without a long hole, in the map's accent.
A line with no passing take gets no clip: the game shows its text."""
import argparse, glob, json, os, re, subprocess
import lines
ap = argparse.ArgumentParser(); ap.add_argument('scores'); ap.add_argument('wavs'); ap.add_argument('--max', type=float, default=0.12); ap.add_argument('--accent', type=float, default=0.3)
ap.add_argument('--keep', action='store_true', help='add to the clips that are there')
ap.add_argument('--report', default='report.json'); ap.add_argument('--out', default=os.path.join(lines.GAME, 'Voices')); a = ap.parse_args()
best, rep = {}, []
for r in sum((json.load(open(f, encoding='utf-8')) for f in glob.glob(a.scores)), []):
    line, seed = r['id'].rsplit('_s', 1)
    acc = r['dialect'].get('Egyptian' if line.startswith('eg') else 'Gulf', 0)
    ok = r['cer'] <= a.max and 5 <= r['cps'] <= 22 and acc >= a.accent and r['dialect'].get('MSA', 0) < 0.5
    ok = ok and not (line.startswith('eg') and 'dʒ' in r['phones'])   # Cairo says g for jim
    k = (ok, round(acc - 4 * r['cer'] - .02 * abs(r['cps'] - 12), 3))
    if line not in best or k > best[line][0]: best[line] = (k, r, acc)
os.makedirs(a.out, exist_ok=True)
for f in os.listdir(a.out):
    if f.endswith('.ogg') and not a.keep: os.remove(os.path.join(a.out, f))
for line, (k, r, acc) in sorted(best.items()):
    rep.append(dict(line=line, ok=k[0], take=r['id'], dir=r['dir'], cer=r['cer'], accent=acc, sec=r['sec'], want=r['want'], heard=r['heard']))
    if not k[0]: print('no clip:', line, r['cer'], acc, '|', r['want'], '|', r['heard']); continue
    cut = 'silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.03'
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', os.path.join(a.wavs, r['dir'], r['id'] + '.wav'), '-af',
        f'{cut},areverse,{cut},afade=t=in:d=0.05,areverse,highpass=f=70,loudnorm=I=-18:TP=-2:LRA=9', '-ac', '1', '-ar', '32000', '-c:a', 'libvorbis', '-q:a', '2', os.path.join(a.out, line + '.ogg')], check=True)
json.dump(rep, open(a.report, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
good = [x for x in rep if x['ok']]
print(len(good), 'of', len(rep), 'lines have a clip; words right (mean character error)', round(sum(x['cer'] for x in good) / max(1, len(good)), 3))
