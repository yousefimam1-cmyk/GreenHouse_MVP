"""Mazraa v2 mockups: title (EN / AR, desktop and phone), loading, icon, brand sheet. Pictures only, for review."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_logo_v2 import *
import numpy as np

KEY = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/plan/mazraa-aaa/brand_v2'
OUT = sys.argv[2] if len(sys.argv) > 2 else '/mnt/user-data/outputs/Mazraa new look'
F = lambda px: ImageFont.truetype(TAJ, px, layout_engine=ImageFont.Layout.RAQM)

def text(dr, xy, s, px, fill, rtl=False, anchor=None, track=0):
    if rtl: dr.text(xy, s, font=F(px), fill=fill, direction='rtl', language='ar', anchor=anchor or 'ra')
    elif track:
        x, y = xy
        for ch in s: dr.text((x, y), ch, font=F(px), fill=fill, anchor='la'); x += dr.textlength(ch, font=F(px)) + track
    else: dr.text(xy, s, font=F(px), fill=fill, anchor=anchor or 'la')

def cover(img, W, H, ax=0.5, ay=0.5):
    k = max(W / img.width, H / img.height); im = img.resize((int(img.width * k + 0.5), int(img.height * k + 0.5)), Image.LANCZOS)
    x = int((im.width - W) * ax); y = int((im.height - H) * ay); return im.crop((x, y, x + W, y + H))

def side_scrim(im, rtl, width=0.56, strength=0.86, bottom=0.55):
    W, H = im.size; a = np.asarray(im.convert('RGB')).astype(np.float32)
    x = np.linspace(0, 1, W, dtype=np.float32); x = x[::-1] if rtl else x
    sx = np.clip(1 - x / width, 0, 1) ** 1.6 * strength
    y = np.linspace(0, 1, H, dtype=np.float32); sy = np.clip((y - 0.72) / 0.28, 0, 1) ** 1.5 * bottom
    s = 1 - (1 - sx[None, :]) * (1 - sy[:, None])
    a = a * (1 - s[..., None]) + np.array(INK, np.float32) * s[..., None]
    return Image.fromarray(a.astype(np.uint8)).convert('RGBA')

MENU = {'en': ['Continue', 'New farm', 'Multiplayer', 'Settings', 'Quit'], 'ar': ['متابعة', 'مزرعة جديدة', 'لعب جماعي', 'الإعدادات', 'خروج']}
SUB = {'en': 'Al Kharj farm  ·  Day 12  ·  Najd', 'ar': 'مزرعة الخرج  ·  اليوم 12  ·  نجد'}
TAG = {'en': 'Grow, trade and build your farm', 'ar': 'ازرع وتاجر وابنِ مزرعتك'}
HINT = {'en': [('Enter', 'Select'), ('Esc', 'Back')], 'ar': [('Enter', 'اختيار'), ('Esc', 'رجوع')]}
STUDIO = {'en': 'Almadarek Games  ·  Early access  ·  v0.9.0', 'ar': 'المدارك للألعاب  ·  وصول مبكر  ·  v0.9.0'}

def title(lang, W, H, margin, out):
    rtl = lang == 'ar'
    key = Image.open(KEY + '/key_najd.jpg')
    if rtl: key = key.transpose(Image.FLIP_LEFT_RIGHT)
    im = side_scrim(cover(key, W, H, 0.0 if not rtl else 1.0, 0.45), rtl); dr = ImageDraw.Draw(im)
    X = W - margin if rtl else margin
    lg = lockup(lang, 470 if rtl else 520)
    im.alpha_composite(lg, (X - lg.width if rtl else X, 84))
    y = 84 + lg.height + 34
    text(dr, (X, y), TAG[lang], 26, DIM, rtl)
    y0 = 500
    for i, lab in enumerate(MENU[lang]):
        yy = y0 + i * 72; foc = i == 0
        if foc:
            dr.rectangle([X - 4, yy + 8, X, yy + 52] if rtl else [X, yy + 8, X + 4, yy + 52], fill=GOLD)
        xx = X + (-24 if rtl else 24) * (1 if foc else 0)
        text(dr, (xx, yy + (0 if rtl else 2)), lab, 46, BONE if foc else DIM, rtl)
        if foc: 
            tw = dr.textlength(lab, font=F(46), **({'direction': 'rtl', 'language': 'ar'} if rtl else {}))
            text(dr, (xx + (-(tw + 28) if rtl else tw + 28), yy + 24), SUB[lang], 22, MUTED, rtl)
    # hints and studio line
    yb = H - 64
    x = X
    for k_, lab in HINT[lang]:
        kw = int(dr.textlength(k_, font=F(20))) + 20
        box_ = [x - kw, yb - 4, x, yb + 28] if rtl else [x, yb - 4, x + kw, yb + 28]
        ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); ImageDraw.Draw(ov).rounded_rectangle(box_, 4, fill=BONE + (46,)); im.alpha_composite(ov); dr = ImageDraw.Draw(im)
        dr.text(((box_[0] + box_[2]) / 2, yb + 12), k_, font=F(20), fill=BONE, anchor='mm')
        lw = int(dr.textlength(lab, font=F(22), **({'direction': 'rtl', 'language': 'ar'} if rtl else {})))
        if rtl: text(dr, (x - kw - 10, yb - 1), lab, 22, MUTED, True); x -= kw + 10 + lw + 32
        else: text(dr, (x + kw + 10, yb - 1), lab, 22, MUTED); x += kw + 10 + lw + 32
    if rtl: text(dr, (margin, yb), STUDIO[lang], 20, MUTED, False)
    else: text(dr, (W - margin, yb), STUDIO[lang], 20, MUTED, anchor='ra')
    im.convert('RGB').save(out)

def loading(W, H, out, lang='en'):
    key = Image.open(KEY + '/key_ezba_towers.jpg'); im = side_scrim(cover(key, W, H, 0.5, 0.3), False, width=0.5, strength=0.55, bottom=0.92); dr = ImageDraw.Draw(im)
    m = 96
    lg = wordmark('en', width=250); im.alpha_composite(lg, (m, 72))
    text(dr, (m, H - 330), 'EGYPT', 22, GOLD, track=3)
    text(dr, (m, H - 300), 'Nile Delta', 96, BONE)
    text(dr, (m, H - 176), 'Rice and berseem need standing water: open the canal gate before you sow', 28, DIM)
    # progress: one thin line across the bottom
    dr.rectangle([m, H - 96, W - m, H - 92], fill=(70, 74, 70)); dr.rectangle([m, H - 96, m + int((W - 2 * m) * 0.64), H - 92], fill=GOLD)
    text(dr, (m, H - 76), 'Planting the fields', 22, MUTED); text(dr, (W - m, H - 76), '64%', 22, BONE, anchor='ra')
    im.convert('RGB').save(out)

def brand(out):
    W, H = 1920, 1500; im = Image.new('RGBA', (W, H), INK + (255,)); dr = ImageDraw.Draw(im); m = 96
    lg = lockup('ar', 330); im.alpha_composite(lg, (W - m - lg.width, 70)); lg2 = wordmark('en', width=420); im.alpha_composite(lg2, (m, 96))
    ic = icon(480, round_=0.22).resize((120, 120), Image.LANCZOS); im.alpha_composite(ic, (m + 470, 70))
    text(dr, (m, 190), 'Brand sheet v2  ·  night-palm ink, bone type, one sun-gold accent', 24, MUTED)
    y = 290; text(dr, (m, y), 'COLOUR', 22, GOLD, track=3); y += 44
    sw = [('Ink', '#0E1412', INK, 'background'), ('Ink 2', '#18201C', INK2, 'panels'), ('Ink 3', '#232D28', INK3, 'raised row'), ('Bone', '#F4EFE4', BONE, 'text 16.2:1'), ('Bone dim', '#C9C4B6', DIM, 'secondary 10.7:1'), ('Muted', '#948F82', MUTED, 'captions 5.8:1'), ('Sun gold', '#F6B93B', GOLD, 'accent, focus 10.6:1'), ('Good', '#7CCB6B', (124, 203, 107), 'status 9.4:1'), ('Bad', '#EF6F52', (239, 111, 82), 'danger 6.3:1'), ('Info', '#7FB8E6', (127, 184, 230), 'water 8.8:1')]
    cw = (W - 2 * m - 9 * 16) // 10
    for i, (n, hx, c, use) in enumerate(sw):
        x = m + i * (cw + 16); dr.rounded_rectangle([x, y, x + cw, y + 120], 4, fill=c, outline=INK3 if i < 3 else None)
        text(dr, (x, y + 132), n, 24, BONE); text(dr, (x, y + 162), hx, 20, DIM); text(dr, (x, y + 188), use, 18, MUTED)
    y += 260; text(dr, (m, y), 'TYPE', 22, GOLD, track=3); y += 40
    text(dr, (m, y), 'Tajawal Bold', 96, BONE); text(dr, (W - m, y), 'تجوال عريض', 96, BONE, True)
    y += 124; text(dr, (m, y), 'One family for Arabic and Latin, SIL OFL 1.1', 25, DIM); text(dr, (W - m, y), 'خط واحد للعربية واللاتينية', 25, DIM, True)
    y += 50
    for nm, px in (('Hero 96', 0), ('Title menu 46', 46), ('Display 44', 44), ('Heading 34', 34), ('Lead 28', 28), ('Body 25', 25), ('Small 22', 22), ('Caption 20', 20)):
        if px == 0: continue
        text(dr, (m, y), nm, px, BONE if px > 28 else DIM); m2 = m + 420
        y += int(px * 1.35)
    yt = y - 300
    # components on the right
    x = 760; y2 = yt + 24; text(dr, (x, y2), 'MENU ENTRY', 22, GOLD, track=3); y2 += 44
    dr.rectangle([x, y2 + 8, x + 4, y2 + 52], fill=GOLD); text(dr, (x + 24, y2 + 2), 'Continue', 46, BONE); text(dr, (x, y2 + 74), 'New farm', 46, DIM); text(dr, (x, y2 + 146), 'Settings', 46, DIM)
    text(dr, (x, y2 + 222), 'text only, 68 high, focus = 4 px gold bar + 20 px inset', 20, MUTED)
    x = 1300; y2 = yt + 24; text(dr, (x, y2), 'BUTTONS AND ROWS', 22, GOLD, track=3); y2 += 44
    dr.rounded_rectangle([x, y2, x + 240, y2 + 60], 4, fill=GOLD); dr.text((x + 120, y2 + 31), 'Start farm', font=F(25), fill=INK, anchor='mm')
    ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); od = ImageDraw.Draw(ov); od.rounded_rectangle([x + 260, y2, x + 500, y2 + 60], 4, fill=BONE + (20,)); im.alpha_composite(ov); dr = ImageDraw.Draw(im)
    dr.text((x + 380, y2 + 31), 'Back', font=F(25), fill=BONE, anchor='mm')
    y2 += 84
    for i, (lab, val) in enumerate((('Language', 'العربية'), ('Graphics', 'High'), ('Sound', '80%'))):
        yy = y2 + i * 64; dr.rounded_rectangle([x, yy, x + 500, yy + 60], 4, fill=INK3 if i == 0 else (26, 34, 30))
        if i == 0: dr.rectangle([x, yy, x + 4, yy + 60], fill=GOLD)
        text(dr, (x + 24, yy + 14), lab, 25, BONE if i == 0 else DIM); dr.text((x + 476, yy + 31), val, font=F(25), fill=BONE if i == 0 else DIM, anchor='rm')
    y2 += 210; text(dr, (x, y2), 'radius 4  ·  hairline 1 px bone 14%  ·  4 px grid  ·  margin 96', 20, MUTED)
    # logo rules
    y = H - 250; dr.line([(m, y - 30), (W - m, y - 30)], fill=INK3, width=1); text(dr, (m, y), 'LOGO', 22, GOLD, track=3)
    lb = Image.new('RGBA', (420, 150), BONE + (255,)); w1 = wordmark('ar', height=96, fg=INK, acc=INK); lb.alpha_composite(w1, ((420 - w1.width) // 2, 27)); im.alpha_composite(lb, (m, y + 44))
    gb = Image.new('RGBA', (420, 150), GOLD + (255,)); w2 = wordmark('en', width=300, fg=INK, acc=INK); gb.alpha_composite(w2, (60, (150 - w2.height) // 2)); im.alpha_composite(gb, (m + 440, y + 44))
    xs = m + 900
    for sz in (128, 64, 32, 16):
        t_ = icon(sz * 4 if sz < 128 else 512, round_=0.22).resize((sz, sz), Image.LANCZOS); im.alpha_composite(t_, (xs, y + 44 + (150 - sz) // 2)); xs += sz + 28
    text(dr, (xs + 20, y + 50), 'Custom lettering, never typed', 22, DIM); text(dr, (xs + 20, y + 84), 'Clear space = height of the alif', 22, DIM); text(dr, (xs + 20, y + 118), 'Bone or ink, sun in gold; one colour allowed', 22, DIM); text(dr, (xs + 20, y + 152), 'No outline, shadow, gradient or badge', 22, DIM)
    im.convert('RGB').save(out)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    title('en', 1920, 1080, 96, OUT + '/title_en.png'); title('ar', 1920, 1080, 96, OUT + '/title_ar.png')
    title('en', 2340, 1080, 120, OUT + '/title_en_phone.png'); title('ar', 2340, 1080, 120, OUT + '/title_ar_phone.png')
    loading(1920, 1080, OUT + '/loading.png'); loading(2340, 1080, OUT + '/loading_phone.png')
    icon(1024).save(OUT + '/icon.png'); brand(OUT + '/brand.png')
