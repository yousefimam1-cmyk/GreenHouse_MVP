"""Every Arabic text a player can see, and whether it has a Saudi and an Egyptian wording.
Usage: python3 -I arabic_text.py <repo root> [dump]      (static_tests.py runs it too)
A text is covered by a row in Resources/Data/Dialect/*.txt:  stored <TAB> Saudi <TAB> Egyptian   ("=" : the stored text is right as it is)
or by a Loc entry that has both "ar" and "eg"."""
import json, os, re, sys, glob

AR = re.compile('[\u0600-\u06ff]')
EG_FIELDS = {'eg', 'nameEg', 'nameArEgypt', 'notes', 'note', 'comment', 'descEg', 'unitEg'}
SKIP_CS = ('Localization/ArabicShaper.cs', 'Localization/ArabicCount.cs', 'Localization/ArabicLayout.cs', 'Localization/ArabicWrapText.cs', 'Multiplayer/ChatSafety.cs')
LIT = re.compile(r'"((?:[^"\\\n]|\\.)*)"')

def esc(s): return s.replace('\\', '\\\\').replace('\n', '\\n').replace('\t', '\\t')
def unesc_cs(s): return s.replace('\\n', '\n').replace('\\"', '"').replace('\\t', '\t').replace('\\\\', '\\')

def stored(root):
    """text -> list of places"""
    out = {}
    R = os.path.join(root, 'Assets/Resources/Data')
    def add(s, where): out.setdefault(s, []).append(where)
    def walk(o, f, key):
        if isinstance(o, dict):
            if 'en' in o and o.get('eg') and o.get('ar'): return      # a table entry with both dialects
            for k, v in o.items():
                if k in EG_FIELDS: continue
                walk(v, f, k)
        elif isinstance(o, list):
            for v in o: walk(v, f, key)
        elif isinstance(o, str) and AR.search(o): add(o, f + ':' + key)
    for p in sorted(glob.glob(R + '/**/*.json', recursive=True)):
        walk(json.load(open(p, encoding='utf-8-sig')), os.path.relpath(p, R), '')
    S = os.path.join(root, 'Assets/Scripts')
    for p in sorted(glob.glob(S + '/**/*.cs', recursive=True)):
        rel = os.path.relpath(p, S)
        if rel in SKIP_CS or rel.startswith('Testing'): continue
        for line in open(p, encoding='utf-8-sig'):
            if not AR.search(line): continue
            code = re.sub(r'(?<![:"])//.*$', '', line)
            for m in LIT.finditer(code):
                if AR.search(m.group(1)): add(unesc_cs(m.group(1)), rel)
    return out

def rows(root):
    """stored -> (saudi, egyptian), problems"""
    t, bad = {}, []
    for p in sorted(glob.glob(os.path.join(root, 'Assets/Resources/Data/Dialect/*.txt'))):
        for n, line in enumerate(open(p, encoding='utf-8-sig'), 1):
            line = line.rstrip('\n')
            if not line or line.startswith('#'): continue
            c = line.split('\t')
            if len(c) != 3 or not all(c): bad.append('%s:%d has %d columns' % (os.path.basename(p), n, len(c))); continue
            if c[0] in t: bad.append('%s:%d twice: %s' % (os.path.basename(p), n, c[0][:50]))
            t[c[0]] = (c[0] if c[1] == '=' else c[1], c[0] if c[2] == '=' else c[2])
    return t, bad

if __name__ == '__main__':
    root = sys.argv[1]; s = stored(root); t, bad = rows(root)
    for b in bad: print(b)
    miss = [k for k in s if esc(k) not in t]
    if len(sys.argv) > 2:
        for k in miss: print(s[k][0] + '\t' + esc(k))
    else: print(len(s), 'texts,', len(miss), 'without a row,', len(bad), 'bad rows')
