"""One line per step from a results.json, then the issues grouped by kind. Usage: summary.py results.json [max issues per kind] [--strict]
--strict: exit code 1 when a step failed, a clip is wrong (motion.json) or Player.log has an exception. HELPED = worked only because the
robot helped itself (teleport, goods by script): no proof that a player can do it."""
import collections, gzip, json, os, re, sys
args = [a for a in sys.argv[1:] if a != '--strict']; strict = '--strict' in sys.argv
if not os.path.exists(args[0]): print('no results.json: the game did not start or crashed at once'); sys.exit(1)
r = json.load(open(args[0], encoding='utf-8')); here = os.path.dirname(args[0]) or '.'
top = int(args[1]) if len(args) > 1 else 4
ok = sum(s['status'] == 'pass' for s in r['steps']); helped = sum(s['status'] == 'helped' for s in r['steps'])
bad = [s for s in r['steps'] if s['status'] not in ('pass', 'helped')]
clips = json.load(open(os.path.join(here, 'motion.json'))) if os.path.exists(os.path.join(here, 'motion.json')) else {}
log = os.path.join(here, 'Player.log.gz'); text = gzip.open(log, 'rt', errors='replace').read() if os.path.exists(log) else ''
exc = collections.Counter(re.findall(r'^(\w*(?:Exception|Error): .{0,140}|Shader error.{0,140}|Crash!!!.*|.*Out of memory.*)', text, re.M))
print(f"## {r['scenario']} ({r['language']}): {ok} pass, {helped} helped, {len(bad)} fail of {len(r['steps'])}, {r['seconds']:.0f} s, finished: {r['finished']}\n")
for s in r['steps']:
    m = s.get('smooth') or {}
    cpu = f" | cpu {m['cpuMsAvg']} ms, worst {m['cpuMsWorst']}, gc {m['gcBytesPerFrame']:.0f} B/frame, hitches {m['hitchesOver50ms']}" if m else ''
    print(f"- {s['status'].upper():7} {s['step']} ({s['seconds']:.0f} s){cpu}" + (f" -> {s['error'][:700]}" if s['error'] else ''))
for n, c in clips.items():
    w = c.get('wrong', []) if isinstance(c, dict) else [c]
    print(f"- CLIP {n}: " + ('; '.join(w) if w else 'smooth')); bad += w
for e, n in exc.most_common(8): print(f"- LOG x{n} {e}")
kinds = collections.defaultdict(list)
for i in r['issues']: kinds[i['kind']].append(i)
for k, l in sorted(kinds.items(), key=lambda x: -len(x[1])):
    print(f"\n**{k}** {len(l)}")
    for i in l[:top]: print(f"  - x{i['count']} [{i['step']}] {i['detail'][:220]} ({i['shot']})")
if strict and (bad or exc or not r['finished']): sys.exit(1)
