"""One line per step from a results.json, then the issues grouped by kind. Usage: summary.py results.json [max issues per kind]"""
import collections, json, sys
r = json.load(open(sys.argv[1], encoding='utf-8'))
top = int(sys.argv[2]) if len(sys.argv) > 2 else 4
ok = sum(s['status'] == 'pass' for s in r['steps'])
print(f"## {r['scenario']} ({r['language']}): {ok}/{len(r['steps'])} steps pass, {r['seconds']:.0f} s, finished: {r['finished']}, {r['gpu']}\n")
for s in r['steps']:
    m = s.get('smooth') or {}
    cpu = f" | cpu {m['cpuMsAvg']} ms, worst {m['cpuMsWorst']}, gc {m['gcBytesPerFrame']:.0f} B/frame, hitches {m['hitchesOver50ms']}" if m else ''
    print(f"- {s['status'].upper():7} {s['step']} ({s['seconds']:.0f} s, {s['fps']} fps drawn){cpu}" + (f" -> {s['error'][:300]}" if s['error'] else ''))
kinds = collections.defaultdict(list)
for i in r['issues']: kinds[i['kind']].append(i)
for k, l in sorted(kinds.items(), key=lambda x: -len(x[1])):
    print(f"\n**{k}** {len(l)}")
    for i in l[:top]: print(f"  - x{i['count']} [{i['step']}] {i['detail'][:220]}")
