"""Building surfaces: 2K tileable wall sets (Poly Haven CC0, graded so the game's tints still apply) and the one 2K atlas of the
building kit (doors, shutters, wood, iron...). Writes Resources/Look/Textures, the .mat files and metas.
Downloads go to SRC (argument) and are not committed."""
import os, re, sys, json, hashlib, urllib.request, shutil
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import patterns

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LOOK = os.path.join(ROOT, 'Assets/Resources/Look')
SRC = sys.argv[1] if len(sys.argv) > 1 else '/tmp/mz_buildtex'
UA = {'User-Agent': 'mazraa-assets/1.0'}
guid = lambda k: hashlib.md5(('mazraa-build:' + k).encode()).hexdigest()


def fetch(asset):
    os.makedirs(SRC, exist_ok=True)
    out = {}
    info = None
    for key, n in (('Diffuse', 'd'), ('nor_gl', 'n'), ('arm', 'arm')):
        p = os.path.join(SRC, asset + '_' + n + '.jpg')
        if not os.path.exists(p):
            info = info or json.load(urllib.request.urlopen(urllib.request.Request('https://api.polyhaven.com/files/' + asset, headers=UA)))
            with urllib.request.urlopen(urllib.request.Request(info[key]['2k']['jpg']['url'], headers=UA)) as r, open(p, 'wb') as f:
                shutil.copyfileobj(r, f)
        out[n] = Image.open(p).convert('RGB')
    return out


def noise(size, cells, seed):
    """Tileable value noise 0..1."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((size, size)))
    k = np.hypot(*np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size))
    a = np.real(np.fft.ifft2(f * np.exp(-(k / cells) ** 2)))
    return (a - a.min()) / (a.max() - a.min())


def grade(im, mean, keep, seed, stain=0.16):
    """Colour kept by `keep`, brightness moved to `mean`, soft stains and patches so big walls are not one flat tone."""
    a = np.asarray(im, float)
    lum = a @ [0.3, 0.59, 0.11]
    a = lum[..., None] + (a - lum[..., None]) * keep
    a *= mean / (a @ [0.3, 0.59, 0.11]).mean()
    big, small = noise(a.shape[0], 5, seed), noise(a.shape[0], 22, seed + 1)
    a *= (1 + stain * (big - 0.5) + stain * 0.6 * (small - 0.5))[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def mask(arm):
    a = np.asarray(arm.resize((1024, 1024)), np.uint8)
    o = np.full((1024, 1024, 4), 255, np.uint8)
    o[..., 0] = 0                       # metal
    o[..., 1] = a[..., 0]               # occlusion
    o[..., 2] = 0
    o[..., 3] = ((255 - a[..., 1].astype(int)) // 2).astype(np.uint8)   # smoothness
    return Image.fromarray(o, 'RGBA')


def meta(tpl, path, key, size, phone):
    t = open(os.path.join(LOOK, 'Textures', tpl + '.meta')).read()
    t = re.sub(r'guid: \w+', 'guid: ' + guid(key), t)
    t = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: %d' % size, t)
    head, sep, tail = t.partition('platformSettings:\n')
    first = tail[:tail.index('\n  - serializedVersion', 4)] if '\n  - serializedVersion' in tail[4:] else tail
    droid = re.sub(r'buildTarget: \w+', 'buildTarget: Android', first.rstrip('\n'))
    droid = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: %d' % phone, droid).replace('overridden: 0', 'overridden: 1')
    if 'buildTarget: Android' not in tail:
        tail = droid + '\n' + tail
    else:
        parts = re.split(r'(?=  - serializedVersion)', tail)
        parts = [re.sub(r'maxTextureSize: \d+', 'maxTextureSize: %d' % phone, p).replace('overridden: 0', 'overridden: 1') if 'buildTarget: Android' in p else p for p in parts]
        tail = ''.join(parts)
    open(path + '.meta', 'w', newline='\n').write(head + sep + tail)


def write(name, d, n, m):
    """One material: Look/Materials/<name>.mat with <name lower>_d/_n/_m."""
    low = name.lower()
    mat = open(os.path.join(LOOK, 'Materials/Plaster.mat')).read()
    mat = mat.replace('m_Name: Plaster', 'm_Name: ' + name)
    for im, suf, tpl, ext, size, phone in ((d, 'd', 'plaster_d.jpg', 'jpg', 2048, 1024), (n, 'n', 'plaster_n.jpg', 'jpg', 2048, 512), (m, 'm', 'plaster_m.png', 'png', 1024, 512)):
        p = os.path.join(LOOK, 'Textures', '%s_%s.%s' % (low, suf, ext))
        im.save(p, quality=88) if ext == 'jpg' else im.save(p, optimize=True)
        old = re.search(r'guid: (\w+)', open(os.path.join(LOOK, 'Textures', tpl + '.meta')).read()).group(1)
        meta(tpl, p, low + suf, size, phone)
        mat = mat.replace(old, guid(low + suf))
    open(os.path.join(LOOK, 'Materials', name + '.mat'), 'w', newline='\n').write(mat)
    mm = open(os.path.join(LOOK, 'Materials/Plaster.mat.meta')).read()
    open(os.path.join(LOOK, 'Materials', name + '.mat.meta'), 'w', newline='\n').write(re.sub(r'guid: \w+', 'guid: ' + guid(name + 'mat'), mm))


# ------------------------------------------------------------------ walls
for name, asset, mean, keep, stain, seed in (('BuildMud', 'clay_plaster', 212, 0.35, 0.22, 3), ('BuildPlaster', 'painted_plaster_wall', 222, 0.5, 0.11, 7), ('BuildBrick', 'brick_wall_006', 150, 0.95, 0.14, 11)):
    s = fetch(asset)
    write(name, grade(s['d'], mean, keep, seed, stain), s['n'], mask(s['arm']))

# ------------------------------------------------------------------ kit atlas (pixels, top-left origin; REGIONS is read by build_buildkit.py)
from kitregions import REGIONS, SIZE
wood = fetch('worn_planks')
atlas = Image.new('RGB', (SIZE, SIZE), (128, 128, 128))
smooth = Image.new('L', (SIZE, SIZE), 50)
metal = Image.new('L', (SIZE, SIZE), 0)


def put(key, im, s=50, met=0):
    x0, y0, x1, y1 = REGIONS[key]
    atlas.paste(im.convert('RGB').resize((x1 - x0, y1 - y0)), (x0, y0))
    smooth.paste(s, (x0, y0, x1, y1)); metal.paste(met, (x0, y0, x1, y1))


def flat(col, seed, amt=0.18):
    a = np.array(col, float) * (1 + amt * (noise(256, 12, seed) - 0.5) + amt * (noise(256, 60, seed + 1) - 0.5))[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def aged(im, seed):
    """Sun-faded paint, dust climbing from the bottom."""
    a = np.asarray(im.convert('RGB'), float)
    h, w = a.shape[:2]
    n = np.asarray(Image.fromarray((noise(256, 16, seed) * 255).astype(np.uint8)).resize((w, h)), float) / 255
    a *= (0.86 + 0.28 * n)[..., None]
    y = np.clip((np.linspace(0, 1, h)[:, None] - 0.62) / 0.38, 0, 1) * (0.35 + 0.65 * n)
    a = a * (1 - 0.65 * y[..., None]) + np.array([150, 122, 92]) * 0.65 * y[..., None]
    g = np.asarray(wood['d'].resize((w, h)), float) @ [0.3, 0.59, 0.11]
    a *= (0.6 + 0.4 * g / g.mean())[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


put('wood', grade(wood['d'], 98, 0.9, 21), 60)
put('ndoor', aged(Image.open(patterns.najdi_door('kit_nd', w=512, h=1024)), 31), 80)
put('ddoor', aged(Image.open(patterns.delta_door('kit_dd', w=512, h=1024)), 32), 100)
put('ddoor2', aged(Image.open(patterns.delta_door('kit_dd2', w=512, h=1024, seed=11, col=(64, 122, 84))), 33), 100)
put('dshut', aged(Image.open(patterns.delta_shutter('kit_ds', w=384, h=512)), 34), 90)
put('dshut2', aged(Image.open(patterns.delta_shutter('kit_ds2', w=384, h=512, seed=8, col=(70, 110, 150))), 35), 90)
put('nshut', aged(Image.open(patterns.najdi_shutter('kit_ns', w=384, h=384)), 36), 80)
put('gypsum', flat((226, 218, 200), 41), 30)
put('glass', flat((30, 38, 44), 42, 0.3), 215)
put('iron', flat((62, 52, 46), 43, 0.5), 110, 120)
put('white', flat((214, 214, 206), 44, 0.14), 110)
put('black', flat((34, 34, 36), 45, 0.4), 120)
put('concrete', flat((158, 150, 138), 46, 0.3), 40)
grille = np.asarray(flat((206, 206, 200), 47, 0.1)).copy()
for y in range(24, 232, 16):
    grille[y:y + 7, 24:232] = (52, 52, 54)
put('grille', Image.fromarray(grille), 100)
cloth = np.asarray(flat((232, 224, 204), 48, 0.16)).copy()
for x in range(0, 256, 64):
    cloth[:, x:x + 32] = (cloth[:, x:x + 32] * np.array([0.8, 0.28, 0.22])).astype(np.uint8)
put('cloth', Image.fromarray(cloth), 20)
# normals from the painted relief
h = np.asarray(atlas.convert('L').filter(__import__('PIL.ImageFilter', fromlist=['x']).GaussianBlur(1.2)), float) / 255
dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 3.5, (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 3.5
nz = 1 / np.sqrt(dx * dx + dy * dy + 1)
nrm = Image.fromarray(((np.stack([-dx * nz, -dy * nz, nz], -1) * 0.5 + 0.5) * 255).astype(np.uint8))
m = Image.merge('RGBA', (metal.resize((1024, 1024)), Image.new('L', (1024, 1024), 255), Image.new('L', (1024, 1024), 0), smooth.resize((1024, 1024))))
write('BuildKit', atlas, nrm, m)
