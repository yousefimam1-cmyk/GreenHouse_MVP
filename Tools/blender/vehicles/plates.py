"""Invented number plates (not a real format of any country): palm mark, 'LL NNN L', small Arabic line above."""
import os, sys, uuid
from PIL import Image, ImageDraw, ImageFont
out = sys.argv[1]
F = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
AR = {'A': 'ا', 'B': 'ب', 'D': 'د', 'H': 'ح', 'K': 'ك', 'L': 'ل', 'M': 'م', 'N': 'ن', 'R': 'ر', 'S': 'س', 'T': 'ط', 'Z': 'ز'}
ARD = '٠١٢٣٤٥٦٧٨٩'
def palm(d, cx, cy, s, col):
    d.rectangle([cx - s * 0.06, cy - s * 0.1, cx + s * 0.06, cy + s * 0.5], fill=col)
    for dx, dy in ((-0.45, 0.05), (-0.38, -0.3), (-0.12, -0.48), (0.12, -0.48), (0.38, -0.3), (0.45, 0.05)):
        d.line([cx, cy - s * 0.1, cx + dx * s, cy + dy * s], fill=col, width=max(2, int(s * 0.09)))
def make(name, band, edge, text):
    W, H = 720, 320; im = Image.new('RGB', (W, H), (226, 220, 196)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([6, 6, W - 7, H - 7], 26, outline=(30, 30, 30), width=9)
    if edge == 'left': d.rounded_rectangle([14, 14, 120, H - 15], 18, fill=band)
    else: d.rounded_rectangle([14, H - 62, W - 15, H - 15], 14, fill=band)
    palm(d, 67 if edge == 'left' else 80, 150 if edge == 'left' else 120, 80, (30, 30, 30) if edge == 'left' else (40, 60, 40))
    x0 = 150
    big = ImageFont.truetype(F, 104); sm = ImageFont.truetype(F, 58)
    lat = f'{text[0]} {text[1]} {text[2]}'
    d.text((x0, 130 if edge == 'left' else 100), lat, font=big, fill=(25, 25, 25))
    ar = ' '.join(AR[c] for c in text[0]) + '   ' + ''.join(ARD[int(c)] for c in text[1]) + '   ' + ' '.join(AR[c] for c in text[2])
    d.text((W - 40, 36 if edge == 'left' else 22), ar, font=sm, fill=(25, 25, 25), anchor='ra', direction='rtl')
    p = os.path.join(out, name + '.png'); im.save(p)
    open(p + '.meta', 'w').write('fileFormatVersion: 2\nguid: %s\n' % uuid.uuid5(uuid.NAMESPACE_URL, 'mazraa-vehicles/Plates/' + name).hex)
make('Plate_Najd', (205, 170, 105), 'left', ('NK', '482', 'D'))
make('Plate_Delta', (60, 130, 75), 'bottom', ('MZ', '715', 'B'))
make('Plate_Farm', (215, 120, 40), 'left', ('ZR', '306', 'M'))
