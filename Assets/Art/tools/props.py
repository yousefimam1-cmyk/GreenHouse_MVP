"""After props.mjs: *.src -> *_c (colour, alpha kept), *_n, *_m (R metal, G AO, A smoothness). usage: props.py [oak jpg folder]"""
import glob, os, sys
import numpy as np
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__)); P = os.path.join(here, '..', 'Props')
def mask(src, dst):
    ao, rough, metal = Image.open(src).convert('RGB').split()
    Image.merge('RGBA', (metal, ao, Image.new('L', ao.size, 0), rough.point(lambda v: 255 - v))).save(dst, optimize=True)
for f in glob.glob(P + '/*.src'):
    out = f[:-4]
    if out.endswith('_arm'): mask(f, out[:-4] + '_m.png')
    else:
        im = Image.open(f); a = im.mode in ('RGBA', 'LA') and im.getchannel('A').getextrema()[0] < 250
        if a: im.save(out + '.png', optimize=True)
        else: im.convert('RGB').save(out + '.jpg', quality=92)
    os.remove(f)
# leaf sheets stand on black: cut them out, and fill the gaps with leaf colour so no dark rim shows
for n in ('plantlow1', 'planttall1'):
    f = f'{P}/{n}_c.jpg'
    if not os.path.exists(f): continue
    im = Image.open(f).convert('RGB'); a = np.asarray(im).astype(float); m = a.max(2) > 30
    a[~m] = a[m].mean(0); Image.fromarray(np.dstack([a, m * 255]).astype('uint8'), 'RGBA').save(f'{P}/{n}_c.png', optimize=True); os.remove(f)
if len(sys.argv) > 1:
    T = os.path.join(here, '..', 'Textures', 'veneer'); s = sys.argv[1]
    Image.open(s + '/oak_c.jpg').convert('RGB').save(T + '_c.jpg', quality=92)
    Image.open(s + '/oak_n.jpg').convert('RGB').save(T + '_n.jpg', quality=94)
    mask(s + '/oak_arm.jpg', T + '_m.png')
    Image.open(T + '_m.png').resize((1024, 1024)).save(T + '_m.png', optimize=True)
