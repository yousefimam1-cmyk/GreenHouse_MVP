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
            if o.get('nameSa') and o.get('nameEg'): return            # three names in the file itself (sponsor_slots.json)
            for k, v in o.items():
                if k in EG_FIELDS: continue
                walk(v, f, k)
        elif isinstance(o, list):
            for v in o: walk(v, f, key)
        elif isinstance(o, str) and AR.search(o): add(o, f + ':' + key)
    for p in sorted(glob.glob(R + '/**/*.json', recursive=True)):
        if os.path.relpath(p, R).startswith('Voices'): continue      # spoken lines: the writing must be what is heard, recorded once per map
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

def english_only(root):
    """data texts with English and no Arabic next to it"""
    bad, R = [], os.path.join(root, 'Assets/Resources/Data')
    keys = {e.get('en') for p in glob.glob(R + '/Loc/*.json') for e in json.load(open(p, encoding='utf-8-sig')).get('entries', []) if e.get('ar')}
    def walk(o, f):
        if isinstance(o, dict):
            for k, v in o.items():
                if k == 'en' or (k.endswith('En') and len(k) > 2):
                    a = 'ar' if k == 'en' else 'nameSa' if k == 'nameEn' and o.get('nameSa') and o.get('nameEg') else k[:-2] + 'Ar'
                    if v and not o.get(a) and str(v) not in keys and not (k == 'en' and o.get('eg')): bad.append(f + ': ' + k + ' "' + str(v)[:60] + '"')
                    if isinstance(v, list) and len(o.get(a) or []) != len(v): bad.append(f + ': ' + a + ' has another length')
                walk(v, f)
        elif isinstance(o, list):
            for v in o: walk(v, f)
    for p in sorted(glob.glob(R + '/**/*.json', recursive=True)): walk(json.load(open(p, encoding='utf-8-sig')), os.path.relpath(p, R))
    return bad

# words that give a line away. Add one when you find it; a wrong hit goes to OK.
EGYPTIAN = set('مش مفيش دلوقتي النهارده إزاي ليه فين إيه كده دي ده دول بتاعك بتاعة بتاع كويس لسه عايز عايزة بقى_ بقت_ غيط غيطان الغيط الغيطان زريبة الزريبة صوبة الصوبة فراخ معندكش محدش ستك زي امبارح شكاير جردل تاني تانية تالت تلات اتنين حتة حتت كمان هيبقى ماتقدرش عشانك أوضة'.split())
SAUDI = set('مو وش ليش الحين للحين تبي يبي أبي تبيه وين لين زين زينه الموية موية وانيت الوانيت حقك_ حقت الحظيرة حظيرة سولف كفو كفرات مكينة المكينة دينمو شاهي أخوياك خويك شوي هذا هذي هذه كذا ثاني ثلاثة ثلاث مثل يدك كثير جوال شف حبحب عطه جب خذ دجاج عجاج اشتر اسق'.split())
WRITTEN = set('الآن يوجد توجد ليس ليست لن سوف يمكنك لديك لديه الذي التي حيث جداً جدا فقط يجب عندما بينما هؤلاء ذلك تلك اشترِ اسقِ ابنِ لا_ أيضاً لم_'.split())
LATIN_OK = re.compile(r'^(W|A|S|D|E|Q|R|F|G|H|I|J|K|L|M|N|O|P|T|U|V|X|Y|Z|B|C|WASD|Esc|Enter|Space|Tab|Shift|Ctrl|Delete|Backspace|Page|Up|Down|PgUp|PgDn|Plus|Minus|Slash|LB|RB|LT|RT|L3|R3|D|pad|right|down|F\d+|EC|pH|NPK|GPS|CVT|IP|LAN|UDP|VSync|Netcode|Documentation|txt|Kenney|kenney|nl|CC0|Quaternius|CDmir|opengameart|org|SIL|Unity|English|b|size|color|x)$')

def lint(root):
    t, _ = rows(root); bad = []
    used = {esc(k) for k in stored(root)}
    marks = lambda s: sorted(re.findall(r'\{\d\}|\[[^\]\u0600-\u06ff]*\]|\\n|\d[\d,.]*\d|\d', s.translate(str.maketrans('٠١٢٣٤٥٦٧٨٩', '0123456789'))))
    for k, (sa, eg) in t.items():
        if k not in used: continue
        for name, v, wrong in (('Saudi', sa, EGYPTIAN | WRITTEN), ('Egyptian', eg, SAUDI | WRITTEN)):
            hit = [w for w in re.findall('[\u0621-\u0652]+', v) if w in wrong]
            if hit: bad.append(name + ' "' + hit[0] + '": ' + v[:70])
            if marks(v) != marks(k): bad.append(name + ' other keys or numbers: ' + v[:70])
            lat = [w for w in re.findall(r'[A-Za-z][A-Za-z0-9]*', re.sub(r'\\n', ' ', v)) if not LATIN_OK.match(w)]
            if lat: bad.append(name + ' Latin "' + lat[0] + '": ' + v[:70])
            if re.search('[\u0660-\u0669]|[\u0621-\u064a][,?;]', v): bad.append(name + ' digits or marks: ' + v[:70])
    return bad

if __name__ == '__main__':
    root = sys.argv[1]; s = stored(root); t, bad = rows(root)
    for b in bad: print(b)
    miss = [k for k in s if esc(k) not in t]
    if len(sys.argv) > 2:
        for k in miss: print(s[k][0] + '\t' + esc(k))
    else: print(len(s), 'texts,', len(miss), 'without a row,', len(bad), 'bad rows')
