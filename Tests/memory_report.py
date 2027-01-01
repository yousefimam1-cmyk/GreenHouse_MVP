#!/usr/bin/env python3
"""Texture memory from the import settings, without Unity: python3 Tests/memory_report.py [top] (PC, estimated).
Everything under a Resources folder ships in the build; the rest only when a scene or prefab uses it.
Exit code 1 when a single texture or the whole Resources set is over budget."""
import os, re, struct, sys
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets')
BUDGET_ONE_MB, BUDGET_RES_MB = 22, 900

def size(p):
    with open(p, 'rb') as f:
        h = f.read(32)
        if h[:8] == b'\x89PNG\r\n\x1a\n': return struct.unpack('>II', h[16:24])
        if h[:2] == b'\xff\xd8':
            f.seek(2)
            while True:
                b = f.read(1)
                while b and b != b'\xff': b = f.read(1)
                while b == b'\xff': b = f.read(1)
                if not b: return None
                if b[0] in (0xC0, 0xC1, 0xC2): f.read(3); hh, ww = struct.unpack('>HH', f.read(4)); return ww, hh
                f.seek(struct.unpack('>H', f.read(2))[0] - 2, 1)
        if p.lower().endswith('.tga'): return struct.unpack('<HH', h[12:16])
        if p.lower().endswith('.hdr'):
            f.seek(0); m = re.search(rb'-Y (\d+) \+X (\d+)', f.read(4096)); return (int(m[2]), int(m[1])) if m else None
    return None

rows = []
for d, _, fs in os.walk(ROOT):
    for n in fs:
        p = os.path.join(d, n)
        if not re.search(r'\.(png|jpe?g|tga|hdr)$', n, re.I) or not os.path.exists(p + '.meta'): continue
        s = size(p)
        if not s: continue
        m = open(p + '.meta', encoding='utf-8', errors='replace').read()
        val = lambda k, dflt: int((re.search(r'\b' + k + r': (-?\d+)', m) or [0, dflt])[1])
        mx, comp = val('maxTextureSize', 2048), val('textureCompression', 1)
        k = min(1.0, mx / max(s)); w, h = max(1, int(s[0] * k)), max(1, int(s[1] * k))
        bits = 32 if comp == 0 else 8
        mb = w * h * bits / 8 / 1048576 * (1.333 if val('enableMipMap', 1) else 1) * (2 if val('isReadable', 0) else 1)
        if re.search(r'\btextureShape: 2', m): mb *= 1.5
        rows.append((mb, '/Resources/' in p.replace(os.sep, '/'), w, h, 'raw' if comp == 0 else 'bc', val('streamingMipmaps', 0), val('isReadable', 0), os.path.relpath(p, ROOT)))
rows.sort(reverse=True)
res = [r for r in rows if r[1]]
tot = sum(r[0] for r in res)
print(f'{len(rows)} textures, {sum(r[0] for r in rows):.0f} MB if all were loaded; {len(res)} in Resources folders (always in the build), {tot:.0f} MB')
print(f'uncompressed: {sum(r[0] for r in res if r[4] == "raw"):.0f} MB, readable: {sum(r[0] for r in res if r[6]):.0f} MB, no mip streaming: {sum(r[0] for r in res if not r[5]):.0f} MB')
dirs = {}
for r in res: k = '/'.join(r[7].split(os.sep)[:3]); dirs[k] = dirs.get(k, 0) + r[0]
for k, v in sorted(dirs.items(), key=lambda x: -x[1])[:12]: print(f'  {v:7.0f} MB  {k}')
print('biggest:')
for r in res[:int(sys.argv[1]) if len(sys.argv) > 1 else 15]: print(f'  {r[0]:6.1f} MB  {r[2]}x{r[3]} {r[4]}{" readable" if r[6] else ""}  {r[7]}')
over = [r for r in res if r[0] > BUDGET_ONE_MB]
for r in over: print('OVER BUDGET', r[7], f'{r[0]:.0f} MB')
if tot > BUDGET_RES_MB: print(f'OVER BUDGET: Resources textures {tot:.0f} of {BUDGET_RES_MB} MB')
sys.exit(1 if over or tot > BUDGET_RES_MB else 0)
