"""Draws the screens that MAZRAA_SHOTS=<dir> MAZRAA_ONLY=CleanUi wrote, to look at a layout without a Unity build.
python3 Tests/uiview.py <dir> [width] [name part ...]     (needs Pillow; writes <dir>/<screen>.png). Sizes of texts are close, not exact.
"""
import json, os, re, sys
from PIL import Image, ImageDraw, ImageFont
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources'); FONT = R + '/Fonts/Tajawal-Bold.ttf'
B = json.load(open(R + '/UI/kit_manifest.json'))['borders']; fonts = {}; pics = {}
def font(s): s = max(4, int(round(s * 1.0))); return fonts.setdefault(s, ImageFont.truetype(FONT, s, layout_engine=ImageFont.Layout.BASIC))
def pic(p):
    if p not in pics:
        f = next((R + '/' + p + e for e in ('.png', '.jpg') if os.path.exists(R + '/' + p + e)), None); pics[p] = Image.open(f).convert('RGBA') if f else None
    return pics[p]
def runs(t, col, size):
    """rich text -> lines of (text, colour, size, plate)"""
    lines = [[]]; cs = [col]; ss = [size]; mk = [None]
    for part in re.split(r'(<[^>]*>|\n)', t):
        if part == '\n': lines.append([])
        elif part.startswith('<') and part.endswith('>'):
            g = part[1:-1]
            if g.startswith('color='): h = g[6:].strip('"').lstrip('#'); cs.append(tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (int(h[6:8], 16) if len(h) > 7 else 255,))
            elif g == '/color' and len(cs) > 1: cs.pop()
            elif g.startswith('size='): v = g[5:]; ss.append(size * float(v[:-1]) / 100 if v.endswith('%') else float(v))
            elif g == '/size' and len(ss) > 1: ss.pop()
            elif g.startswith('mark='): mk.append(1)
            elif g == '/mark' and len(mk) > 1: mk.pop()
        elif part: lines[-1].append((part, cs[-1], ss[-1], mk[-1]))
    return lines
def width(l): return sum(font(s).getlength(t) for t, c, s, m in l)
def wrap(lines, w):
    out = []
    for l in lines:
        cur = []; cw = 0
        for t, c, s, m in l:
            for word in re.findall(r'\S+\s*|\s+', t):
                ww = font(s).getlength(word.rstrip()); 
                if cur and cw + ww > w: out.append(cur); cur = []; cw = 0
                cur.append((word, c, s, m)); cw += font(s).getlength(word)
        out.append(cur)
    return out
def text(n, w):
    fs = n['fs']; c = tuple(int(255 * max(0, min(1, x))) for x in n['fc'])
    while True:
        L = runs(n['txt'], c, fs)
        if n['w']: L = wrap(L, w) if w > 1 else L
        if n['fmin'] and fs > n['fmin'] and ((not n['w'] and max([width(l) for l in L] + [0]) > w) or (n['w'] and n.get('hh') and sum(lh(l, fs) for l in L) > n['hh'])): fs -= 1; continue
        return L, fs
def lh(l, fs): return max([s for t, c, s, m in l] + [fs * .6 if not l else 0]) * 1.2
def pref(n, w):
    """(width, height) a node asks for inside width w"""
    le = n.get('le'); pw = ph = 0
    if n.get('lay'):
        p = n['pad']; ks = [k for k in n['k'] if not (k.get('le') and k['le'][4])]; iw = w - p[0] - p[1]
        q = [pref(k, iw) for k in ks]
        if n['lay'] == 'V': pw = max([a for a, b in q] + [0]) + p[0] + p[1]; ph = sum(b for a, b in q) + n['gap'] * max(0, len(q) - 1) + p[2] + p[3]
        else: pw = sum(a for a, b in q) + n['gap'] * max(0, len(q) - 1) + p[0] + p[1]; ph = max([b for a, b in q] + [0]) + p[2] + p[3]
    elif 'txt' in n:
        L, fs = text(n, w - sum(n['mg'])); pw = max([width(l) for l in L] + [0]) + sum(n['mg']) + 1; ph = sum(lh(l, fs) for l in L)
    if le:
        if le[2] >= 0: pw = le[2]
        if le[3] >= 0: ph = le[3]
        pw = max(pw, le[0]); ph = max(ph, le[1])
    return pw, ph
def draw(n, x, y, w, h, im, S, over=None):
    d = ImageDraw.Draw(im)
    if over: X, Y, W, H = over
    else:
        a0, a1, pv, ap, sd = n['a']; W = (a1[0] - a0[0]) * w + sd[0]; H = (a1[1] - a0[1]) * h + sd[1]
        fit = n.get('fit')
        if fit:
            if fit[0]: W = pref(n, 1e5)[0]
            if fit[1]: H = pref(n, W)[1]
        cx = x + (a0[0] + (a1[0] - a0[0]) * pv[0]) * w + ap[0]; cy = y + h - ((a0[1] + (a1[1] - a0[1]) * pv[1]) * h + ap[1])
        X = cx - W * pv[0]; Y = cy - H * (1 - pv[1])
    n['r'] = (X, Y, W, H); box = [int(round(v * S)) for v in (X, Y, X + W, Y + H)]; bw, bh = box[2] - box[0], box[3] - box[1]
    if 'img' in n and bw > 0 and bh > 0:
        c = [max(0, min(1, v)) for v in n['c']]; p = pic(n['img']) if n['img'] else None
        if p is None: lay = Image.new('RGBA', (bw, bh), tuple(int(255 * v) for v in c)) if c[3] > .004 and not n['img'] else None
        else:
            if n['t'] == 'Sliced':
                b = B.get(n['img'].split('/')[-1], [0, 0, 0, 0]); k = S / max(.01, n['m']); l, bt, r, tp = b; k = min(k, bw / max(1, l + r), bh / max(1, bt + tp)); lay = Image.new('RGBA', (bw, bh))
                xs = [0, l, p.width - r, p.width]; ys = [0, tp, p.height - bt, p.height]; XS = [0, int(l * k), bw - int(r * k), bw]; YS = [0, int(tp * k), bh - int(bt * k), bh]
                for i in range(3):
                    for j in range(3):
                        if XS[i + 1] > XS[i] and YS[j + 1] > YS[j] and xs[i + 1] > xs[i] and ys[j + 1] > ys[j]: lay.paste(p.crop((xs[i], ys[j], xs[i + 1], ys[j + 1])).resize((XS[i + 1] - XS[i], YS[j + 1] - YS[j])), (XS[i], YS[j]))
            else:
                q = min(bw / p.width, bh / p.height) if n['p'] else 0; z = (max(1, int(p.width * q)), max(1, int(p.height * q))) if q else (bw, bh); lay = Image.new('RGBA', (bw, bh)); s = p.resize(z)
                lay.paste(s, ((bw - z[0]) // 2, (bh - z[1]) // 2))
                if n['t'] == 'Filled': m = Image.new('L', (bw, bh)); ImageDraw.Draw(m).pieslice((-bw, -bh, 2 * bw, 2 * bh), 135, 135 + 360 * n['f'], fill=255); lay = Image.composite(lay, Image.new('RGBA', (bw, bh)), m)
            lay = Image.merge('RGBA', [ch.point(lambda v, f=c[i]: int(v * f)) for i, ch in enumerate(lay.split())])
        if lay: t = Image.new('RGBA', im.size); t.paste(lay, box[:2]); im.alpha_composite(t)
    if n.get('raw') and bw > 0 and bh > 0 and pic('UI/Maps/' + n['raw'].split('/')[-1]):
        p = pic('UI/Maps/' + n['raw'].split('/')[-1]); q = max(bw / p.width, bh / p.height); s = p.resize((max(1, int(p.width * q)), max(1, int(p.height * q)))); im.paste(s.crop(((s.width - bw) // 2, (s.height - bh) // 2, (s.width - bw) // 2 + bw, (s.height - bh) // 2 + bh)).convert('RGB'), box[:2])
    if 'txt' in n and n['txt']:
        d = ImageDraw.Draw(im); ml, mr = n['mg']; n['hh'] = H; L, fs = text(n, W - ml - mr); al = n['al']; th = sum(lh(l, fs) for l in L)
        yy = Y if al.startswith('Top') else Y + H - th if al.startswith('Bottom') else Y + (H - th) / 2
        for l in L:
            lw = width(l); hh = lh(l, fs); xx = X + ml if al.endswith('Left') else X + W - mr - lw if al.endswith('Right') else X + (W - lw) / 2
            for t, c, s, m in l:
                f = font(s * S); tw = font(s).getlength(t)
                if m: d.rectangle([xx * S, (yy + hh * .1) * S, (xx + tw) * S, (yy + hh * .92) * S], fill=(110, 95, 75, 255))
                d.text((xx * S, (yy + hh * .5 + s * .06) * S), t, font=f, fill=tuple(c), anchor='lm'); xx += tw
            yy += hh
    if n.get('lay'):
        p = n['pad']; ks = [k for k in n['k'] if not (k.get('le') and k['le'][4])]; iw = W - p[0] - p[1]; ih = H - p[2] - p[3]
        if n['lay'] == 'V':
            yy = Y + p[2]
            for k in ks:
                a, b = pref(k, iw); kw = iw if n['exp'] else min(a, iw); draw(k, X, Y, W, H, im, S, (X + p[0], yy, kw, b)); yy += b + n['gap']
        else:
            q = [pref(k, iw) for k in ks]; tot = sum(a for a, b in q) + n['gap'] * max(0, len(q) - 1); xx = X + p[0] + (0 if n['ca'].endswith('Left') else iw - tot if n['ca'].endswith('Right') else (iw - tot) / 2)
            if n['exp']: xx = X + p[0]
            for k, (a, b) in zip(ks, q):
                a = a + max(0, iw - tot) / len(ks) if n['exp'] else a; b = ih if n['exp'] else b; draw(k, X, Y, W, H, im, S, (xx, Y + p[2] + (ih - b) / 2, a, b)); xx += a + n['gap']
        ks = [k for k in n['k'] if k.get('le') and k['le'][4]]
    else: ks = n['k']
    for k in ks: draw(k, X, Y, W, H, im, S)
if __name__ == '__main__':
    d = sys.argv[1]; WW = int(sys.argv[2]) if len(sys.argv) > 2 else 1280; want = sys.argv[3:]
    for f in sorted(os.listdir(d)):
        if not f.endswith('.json') or (want and not any(w in f for w in want)): continue
        cs = json.load(open(os.path.join(d, f))); r0 = cs[0]['ref'] if cs else [1920, 1080]; im = Image.new('RGBA', (WW, int(WW * r0[1] / r0[0])), (126, 140, 118, 255))
        for c in cs: rw = c['ref'][0] or 1920; draw(c['root'], 0, 0, rw, c['ref'][1] or 1080, im, WW / rw, (0, 0, rw, c['ref'][1] or 1080))
        im.convert('RGB').save(os.path.join(d, f[:-5] + '.png'))
