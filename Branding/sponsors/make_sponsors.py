"""Madarik placeholder brand: every sign, label, sack, badge and billboard of the sponsor slots, drawn as SVG and rendered to
Assets/Resources/Sponsors/*.png. All art is original. Run: python3 Branding/sponsors/make_sponsors.py   (needs rsvg-convert)
Texts are real SVG text in Tajawal (joined Arabic letters by Pango), so a sign is changed by editing its .svg or this file."""
import hashlib, os, subprocess, tempfile
from PIL import Image, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
SVG = os.path.join(HERE, 'svg'); OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Sponsors')
FONTS = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts')
CREAM, INK = '#F6F0E2', '#1D2329'

# line: Arabic, Latin, colour, letters on it, accent (the seed in the mark)
LINES = {
    'water': ('مدارك للمياه', 'MADARIK WATER', '#0F6FA8', '#FFFFFF', '#8FD8F2'),
    'cars': ('مدارك للسيارات', 'MADARIK CARS', '#22304F', '#FFFFFF', '#E0A84B'),
    'fuel': ('مدارك للوقود', 'MADARIK FUEL', '#D4541E', '#FFFFFF', '#FFD27A'),
    'seeds': ('مدارك للبذور', 'MADARIK SEEDS', '#3E8A3C', '#FFFFFF', '#D9EE8C'),
    'fertiliser': ('مدارك للأسمدة', 'MADARIK FERTILISER', '#7E5327', '#FFFFFF', '#BFD96B'),
    'machines': ('مدارك للمعدات', 'MADARIK MACHINES', '#E9A713', '#1D2329', '#B3401A'),
    'feed': ('مدارك للأعلاف', 'MADARIK FEED', '#8C7A1F', '#FFFFFF', '#F4DE7C'),
    'dairy': ('مدارك للألبان', 'MADARIK DAIRY', '#3D9CC9', '#FFFFFF', '#FFF3C9'),
    'telecom': ('مدارك للاتصالات', 'MADARIK TELECOM', '#5B3B93', '#FFFFFF', '#F0A6D0'),
    'bank': ('مدارك للتمويل', 'MADARIK FINANCE', '#0C5949', '#FFFFFF', '#DDB65A'),
    'market': ('مدارك ماركت', 'MADARIK MARKET', '#B8322F', '#FFFFFF', '#FFD98A'),
    'coffee': ('قهوة مدارك', 'MADARIK COFFEE', '#4B2D1C', '#FFFFFF', '#E3B27A'),
    'building': ('مدارك لمواد البناء', 'MADARIK BUILDING MATERIALS', '#5A6369', '#FFFFFF', '#F0B45A'),
}


def mark(x, y, s, col, seed=None):
    """The M: two field walls with sloping tops, a seed (the valley of the M) between them. 100 x 100 units, scaled to s."""
    return (f'<g transform="translate({x:.1f},{y:.1f}) scale({s / 100:.4f})"><path fill="{col}" d="M4 5 L24 21 V95 H4 Z M96 5 L76 21 V95 H96 Z"/>'
            f'<path fill="{seed or col}" d="M30 26 L50 42 L70 26 C74 53 64 71 50 84 C36 71 26 53 30 26 Z"/></g>')


def text(t, x, y, size, col, anchor='middle', sp=0, extra=''):
    return f'<text x="{x}" y="{y}" font-family="Tajawal" font-weight="bold" font-size="{size}" fill="{col}" text-anchor="{anchor}" letter-spacing="{sp}" {extra}>{t}</text>'


def fit(t, size, width, sp=0):
    """Largest font size (up to size) at which t, measured with the real letters, is not wider than width."""
    w = ImageFont.truetype(os.path.join(FONTS, 'Tajawal-Bold.ttf'), 200, layout_engine=ImageFont.Layout.RAQM).getlength(t) / 200
    return round(min(size, (width - sp * len(t)) / w), 1)


def svg(vw, vh, body, w, h):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {vw} {vh}" width="{w}" height="{h}">{body}</svg>'


def sign(k):
    ar, en, c, ink, seed = LINES[k]
    b = f'<rect width="1024" height="256" fill="{c}"/>' + mark(800, 38, 180, ink, seed)
    b += text(ar, 405, 142, fit(ar, 150, 680), ink) + text(en, 405, 214, fit(en, 56, 640, 5), ink, sp=5)
    return svg(1024, 256, b, 1024, 256)


def badge(face, rim, m, seed):
    b = (f'<defs><linearGradient id="r" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{rim[0]}"/><stop offset="1" stop-color="{rim[1]}"/></linearGradient></defs>'
         f'<rect width="256" height="256" fill="url(#r)"/><rect x="18" y="18" width="220" height="220" rx="44" fill="{face}"/>') + mark(46, 46, 164, m, seed)
    return svg(256, 256, b, 256, 256)


def bottle(x, y, h, c, ink, seed):
    """A water bottle, h high, its foot at y."""
    w = h * .30
    return (f'<g transform="translate({x},{y - h}) scale({h / 100})"><path d="M10 6 H20 V14 C27 20 30 24 30 32 V95 Q30 100 25 100 H5 Q0 100 0 95 V32 C0 24 3 20 10 14 Z" fill="#CFEFFA" opacity=".96"/>'
            f'<rect x="9" y="0" width="12" height="8" rx="1.6" fill="{c}"/><rect x="0" y="42" width="30" height="30" fill="{c}"/>'
            f'<path d="M4 34 V94" stroke="#fff" stroke-width="2.4" opacity=".8"/><path d="M0 80 H30 M0 87 H30" stroke="#9FD6EA" stroke-width="1.4"/>' + mark(6, 48, 18, ink, seed) + '</g>')


def leafy(x, y, s, col, col2):
    """A young plant standing at (x, y), s high."""
    return (f'<g transform="translate({x},{y}) scale({s / 100})"><path d="M-2.4 0 C-2 -30 -1 -50 0 -62 H2.4 C2 -40 2 -20 2.4 0 Z" fill="{col2}"/>'
            f'<path d="M0 -30 C-34 -34 -44 -58 -46 -74 C-20 -74 -2 -58 0 -30 Z" fill="{col}"/><path d="M1 -44 C34 -48 44 -72 46 -90 C18 -88 2 -72 1 -44 Z" fill="{col}"/></g>')


def ear(x, y, s, col):
    g = ''.join(f'<ellipse cx="{sx * 7}" cy="{-40 - i * 11}" rx="5" ry="8.5" transform="rotate({sx * 28} {sx * 7} {-40 - i * 11})"/>' for i in range(5) for sx in (-1, 1))
    return f'<g transform="translate({x},{y}) scale({s / 105})" fill="{col}"><rect x="-1.4" y="-92" width="2.8" height="92"/>{g}<ellipse cx="0" cy="-97" rx="4.6" ry="8.5"/></g>'


def block(x, y, w, h, c, hi):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="4" fill="{c}"/><rect x="{x}" y="{y}" width="{w}" height="{h * .16}" rx="4" fill="{hi}"/>'


def pic(k, x, y, s):
    """The little picture of a sack: what is in it."""
    a = LINES[k][4]
    if k == 'seeds': return leafy(x, y, s, '#5FAE4B', '#3E8A3C')
    if k == 'fertiliser': return leafy(x, y - s * .12, s * .88, '#6FA23C', '#4E7A2C') + f'<ellipse cx="{x}" cy="{y - s * .06}" rx="{s * .5}" ry="{s * .12}" fill="#5A3A1B"/>'
    if k == 'feed': return ear(x - s * .28, y, s * .86, '#C99A2A') + ear(x, y, s, '#DDB23B') + ear(x + s * .28, y, s * .86, '#C99A2A')
    return ''.join(block(x - s * .55 + i * s * .38 + (s * .19 if r % 2 else 0), y - (r + 1) * s * .24, s * .35, s * .21, '#8E979C', '#B8C0C4') for r in range(3) for i in range(3 if r % 2 == 0 else 2))


def sack(k, kg_ar, kg_en, name_ar, name_en):
    ar, en, c, ink, seed = LINES[k]
    b = f'<rect width="640" height="1024" fill="{CREAM}"/><path d="M0 0 H640 V70 H0 Z M0 960 H640 V1024 H0 Z" fill="{c}"/><path d="M0 96 H640 M0 934 H640" stroke="{c}" stroke-width="8"/>'
    b += f'<rect x="60" y="140" width="520" height="330" rx="36" fill="{c}"/>' + mark(230, 160, 180, ink, seed)
    b += text(ar, 320, 432, fit(ar, 100, 460), ink) + text(en, 320, 526, fit(en, 40, 500, 3), c, sp=3)
    b += pic(k, 320, 772, 220) + text(name_ar, 320, 850, 74, INK) + text(f'{name_en}  ·  {kg_en}  ·  {kg_ar}', 320, 908, 36, c)
    return svg(640, 1024, b, 640, 1024)


def label():
    ar, en, c, ink, seed = LINES['water']; b = f'<rect width="512" height="256" fill="{c}"/><path d="M0 214 q32 -22 64 0 t64 0 t64 0 t64 0 t64 0 t64 0 t64 0 t64 0 V256 H0 Z" fill="{seed}"/>'
    for x in (128, 384): b += mark(x - 42, 14, 84, ink, seed) + text('مدارك', x, 160, 66, ink) + text('MADARIK', x, 196, 26, ink, sp=3)
    return svg(512, 256, b, 512, 256)


def cooler():
    ar, en, c, ink, seed = LINES['water']
    b = f'<defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{c}"/><stop offset="1" stop-color="#0A4C78"/></linearGradient></defs><rect width="512" height="1024" fill="url(#g)"/>'
    b += mark(146, 60, 220, ink, seed) + text(ar, 256, 386, fit(ar, 100, 430), ink) + text(en, 256, 440, 40, seed, sp=3) + bottle(178, 960, 460, '#0A4C78', ink, seed)
    return svg(512, 1024, b, 512, 1024)


def crate():
    ar, en, c, ink, seed = LINES['dairy']
    b = f'<rect width="512" height="256" fill="{c}"/>' + mark(382, 60, 104, ink, seed) + text(ar, 200, 138, fit(ar, 90, 310), ink) + text(en, 200, 186, 34, ink, sp=2)
    for x in range(40, 480, 48): b += f'<rect x="{x}" y="222" width="28" height="16" rx="6" fill="#256F93"/><rect x="{x}" y="16" width="28" height="16" rx="6" fill="#256F93"/>'
    return svg(512, 256, b, 512, 256)


def pole():
    ar, en, c, ink, seed = LINES['fuel']
    b = f'<rect width="512" height="1024" fill="{c}"/>' + mark(116, 60, 280, ink, seed) + text('مدارك', 256, 470, 160, ink) + text('MADARIK', 256, 546, 66, ink, sp=6)
    for i, (a, e) in enumerate((('بنزين', 'PETROL'), ('ديزل', 'DIESEL'), ('مياه وهواء', 'WATER, AIR'))):
        y = 620 + i * 128; b += f'<rect x="40" y="{y}" width="432" height="104" rx="16" fill="{CREAM}"/>' + text(a, 446, y + 70, fit(a, 60, 200), INK, 'end') + text(e, 62, y + 65, 30, c, 'start')
    return svg(512, 1024, b, 512, 1024)


def pump():
    ar, en, c, ink, seed = LINES['fuel']
    return svg(512, 512, f'<rect width="512" height="512" fill="{c}"/>' + mark(136, 50, 240, ink, seed) + text('مدارك', 256, 412, 140, ink) + text('MADARIK', 256, 468, 48, ink, sp=5), 512, 512)


def pickup(x, y, s, c):
    """A plain farm pickup from the side, our own shape."""
    w = lambda cx: f'<circle cx="{cx}" cy="-9" r="9.5" fill="#20242A"/><circle cx="{cx}" cy="-9" r="4.6" fill="#C9CDD0"/>'
    return (f'<g transform="translate({x},{y}) scale({s / 120})"><path d="M2 -12 V-29 H52 V-46 Q53 -50 57 -50 H76 Q80 -50 83 -46 L92 -31 L113 -28 Q118 -27 118 -21 V-12 Z" fill="{c}"/>'
            f'<path d="M57 -46 H66 V-31 H57 Z M69 -46 H76 Q79 -46 81 -43 L88 -31 H69 Z" fill="#7FA6B8"/><path d="M2 -20 H118" stroke="#00000033" stroke-width="1.6"/>{w(24)}{w(96)}</g>')


def tractor(x, y, s, c):
    return (f'<g transform="translate({x},{y}) scale({s / 120})"><path d="M44 -26 V-46 H104 Q110 -46 110 -40 V-22 H44 Z" fill="{c}"/><path d="M22 -44 Q34 -62 56 -44 L60 -24 H30 Z" fill="{c}"/>'
            f'<path d="M30 -82 H72 V-77 H30 Z M34 -78 H37 V-50 H34 Z M64 -78 H67 V-46 H64 Z" fill="#2B2F33"/><rect x="92" y="-66" width="4" height="22" fill="#2B2F33"/>'
            f'<circle cx="34" cy="-25" r="25" fill="#20242A"/><circle cx="34" cy="-25" r="13" fill="#EFE7D2"/><circle cx="98" cy="-14" r="14" fill="#20242A"/><circle cx="98" cy="-14" r="7" fill="#EFE7D2"/></g>')


def cup(x, y, s, c):
    return (f'<g transform="translate({x},{y}) scale({s / 100})"><ellipse cx="0" cy="-4" rx="52" ry="7" fill="#E9DEC6"/><path d="M-34 -58 H34 C34 -26 22 -8 0 -8 C-22 -8 -34 -26 -34 -58 Z" fill="{CREAM}"/>'
            f'<path d="M33 -48 C54 -50 54 -22 27 -24" fill="none" stroke="{CREAM}" stroke-width="6"/><ellipse cx="0" cy="-58" rx="34" ry="7" fill="{c}"/>'
            f'<path d="M-12 -72 C-20 -84 -4 -88 -12 -102 M10 -72 C2 -84 18 -88 10 -102" fill="none" stroke="#fff" stroke-width="4" opacity=".6" stroke-linecap="round"/></g>')


def board(k, line_ar, line_en, art, ground):
    """Roadside board 2:1: the line's picture on the left, the promise and the name on the right, big enough at 60 m."""
    ar, en, c, ink, seed = LINES[k]
    b = f'<rect width="1024" height="512" fill="{c}"/><path d="M0 420 C220 370 420 440 1024 384 V512 H0 Z" fill="{ground}"/>' + art + mark(838, 34, 140, ink, seed)
    b += text(ar, 800, 124, fit(ar, 92, 400), ink, 'end') + text(line_ar, 716, 268, fit(line_ar, 92, 560), ink) + text(line_en, 716, 336, fit(line_en, 42, 540), seed)
    b += text(en, 716, 476, 36, ink, sp=4)
    return svg(1024, 512, b, 1024, 512)


def art():
    a = {'sign_' + k: sign(k) for k in LINES}
    a['badge_cars'] = badge('#1B2434', ('#F2F4F5', '#8F969B'), '#E8ECEE', '#E8ECEE')
    a['badge_machines'] = badge('#E9A713', ('#F2F4F5', '#8F969B'), '#1D2329', '#1D2329')
    a['sack_seeds'] = sack('seeds', '٢٥ كجم', '25 kg', 'قمح', 'Wheat seed')
    a['sack_fertiliser'] = sack('fertiliser', '٥٠ كجم', '50 kg', 'سماد', 'Fertiliser')
    a['sack_feed'] = sack('feed', '٤٠ كجم', '40 kg', 'علف', 'Animal feed')
    a['sack_cement'] = sack('building', '٥٠ كجم', '50 kg', 'أسمنت', 'Cement')
    a.update(label_bottle=label(), cooler_side=cooler(), crate_dairy=crate(), pole_fuel=pole(), pump_fuel=pump())
    L = lambda k: LINES[k]
    a['board_najd_water'] = board('water', 'موية باردة وين ما كنت', 'Cold water wherever you are', bottle(110, 480, 420, '#0A4C78', '#fff', L('water')[4]) + bottle(262, 490, 320, '#0A4C78', '#fff', L('water')[4]), '#0A4C78')
    a['board_najd_cars'] = board('cars', 'تشيل حمولتك وتطوي الدرب', 'Carries the load, takes the road', pickup(24, 452, 400, '#EDE6D6'), '#C79A5C')
    a['board_najd_feed'] = board('feed', 'حلالك يستاهل علف زين', 'Your herd deserves good feed', ear(90, 480, 330, '#F4DE7C') + ear(200, 490, 410, '#FFE99A') + ear(310, 480, 330, '#F4DE7C'), '#5E5113')
    a['board_delta_seeds'] = board('seeds', 'تقاوي تملا الغيط خير', 'Seeds that fill the field', leafy(120, 476, 280, '#A9D65C', '#D9EE8C') + leafy(290, 486, 360, '#BFE56E', '#D9EE8C'), '#2B5E29')
    a['board_delta_machines'] = board('machines', 'شغل الغيط بقى أسهل', 'Field work made easier', tractor(30, 462, 390, '#B3401A'), '#8A5E10')
    a['board_delta_coffee'] = board('coffee', 'فنجان يظبط الدماغ', 'The cup that sets you right', cup(220, 470, 330, '#2A160B'), '#2F1A0F')
    return a


META = """fileFormatVersion: 2
guid: {g}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
  isReadable: 0
  streamingMipmaps: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 1
  alphaUsage: 0
  textureType: 0
  textureShape: 1
  textureCompression: 2
  compressionQuality: 50
"""


def guid(s): return hashlib.md5(('mazraa-sponsor-' + s).encode()).hexdigest()


def main():
    os.makedirs(SVG, exist_ok=True); os.makedirs(OUT, exist_ok=True)
    d = os.path.join(ROOT, 'Assets', 'Resources', 'Sponsors.meta')
    if not os.path.exists(d): open(d, 'w').write(f'fileFormatVersion: 2\nguid: {guid("folder")}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n')
    with tempfile.TemporaryDirectory() as t:
        conf = os.path.join(t, 'fonts.conf'); open(conf, 'w').write(f'<?xml version="1.0"?><!DOCTYPE fontconfig SYSTEM "fonts.dtd"><fontconfig><dir>{FONTS}</dir><cachedir>{t}</cachedir></fontconfig>')
        env = dict(os.environ, FONTCONFIG_FILE=conf)
        for name, s in art().items():
            p = os.path.join(SVG, name + '.svg'); open(p, 'w', encoding='utf-8').write(s)
            o = os.path.join(OUT, name + '.png'); subprocess.run(['rsvg-convert', p, '-o', o], check=True, env=env)
            im = Image.open(o).convert('RGB'); im = im.resize((512, 1024), Image.LANCZOS) if im.width == 640 else im; im.save(o)   # sizes are powers of two: mipmaps, block compression
            if not os.path.exists(o + '.meta'): open(o + '.meta', 'w').write(META.format(g=guid(name)))


if __name__ == '__main__': main()
