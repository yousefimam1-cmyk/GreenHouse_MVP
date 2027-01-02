"""LOOK 8 houses: geometry and materials. One closed hand-plastered shell per mass (rounded corners, batter, lumps, roof pocket),
openings cut with real depth, every part modelled, everything baked to one 4K sheet per house. Used by build_houses8.py.
Metres, origin on the ground in the middle of the footprint, front faces -Y."""
import os, math, random
import bpy, bmesh, numpy as np
from mathutils import Vector, noise, Matrix, Euler
from mzlib import (box, cyl, lathe, tube, raw, prism, join, dup, sel, tag, m_image, uv_planar, _nodes, _noise, _math, _mixc, _ramp, hexc, _rgb)
import patterns

SRC = os.environ.get('H8SRC', '/tmp/h8/src')
R = math.radians


# ------------------------------------------------------------------------------------------------------------- materials
def tex(nt, name, kind, size, off=(0, 0, 0), turn=None):
    """Box-projected photo texture, `size` metres per repeat."""
    tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (1 / size,) * 3; mp.inputs['Location'].default_value = off
    if turn: mp.inputs['Rotation'].default_value = turn
    nt.links.new(tc.outputs['Object'], mp.inputs[0])
    im = nt.nodes.new('ShaderNodeTexImage'); im.projection = 'BOX'; im.projection_blend = 0.25
    im.image = bpy.data.images.load(os.path.join(SRC, name + '_' + kind + '.jpg'), check_existing=True)
    if kind != 'd': im.image.colorspace_settings.name = 'Non-Color'
    nt.links.new(mp.outputs[0], im.inputs[0])
    return im.outputs[0]


def mean_of(name):
    im = bpy.data.images.load(os.path.join(SRC, name + '_d.jpg'), check_existing=True)
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
    a = a.reshape(-1, 4)[::97, :3]
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4).mean(0)


def graded(nt, name, size, col, keep=0.6, off=(0, 0, 0), turn=None, gain=1.0):
    """Photo texture moved to an average colour: detail stays, hue comes from us."""
    t = tex(nt, name, 'd', size, off, turn); m = mean_of(name); lum = float(m @ [0.3, 0.59, 0.11])
    bw = nt.nodes.new('ShaderNodeHueSaturation'); bw.inputs['Saturation'].default_value = keep; nt.links.new(t, bw.inputs['Color'])
    mm = lum + (m - lum) * keep
    return _mixc(nt, 1.0, bw.outputs[0], [c / max(0.02, v) * gain for c, v in zip(_rgb(hexc(col) if isinstance(col, str) else col)[:3], mm)], 'MULTIPLY')


def xyz(nt):
    tc = nt.nodes.new('ShaderNodeTexCoord'); s = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], s.inputs[0])
    return tc.outputs['Object'], s.outputs


def stretch(nt, sx, sy, sz):
    tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (sx, sy, sz)
    nt.links.new(tc.outputs['Object'], mp.inputs[0]); return mp.outputs[0]


def up_mask(nt, a=0.5, b=0.9):
    g = nt.nodes.new('ShaderNodeNewGeometry'); s = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(g.outputs['Normal'], s.inputs[0])
    return _ramp(nt, s.outputs[2], [(a, 0.0), (b, 1.0)])


def finish(nt, p, col, rough, h=None, dist=0.02, bevel=0.0, metal=0.0):
    nt.links.new(col, p.inputs['Base Color']) if hasattr(col, 'links') else setattr(p.inputs['Base Color'], 'default_value', _rgb(col))
    if hasattr(rough, 'links'): nt.links.new(rough, p.inputs['Roughness'])
    else: p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    n = None
    if bevel:
        bv = nt.nodes.new('ShaderNodeBevel'); bv.samples = 6; bv.inputs['Radius'].default_value = bevel; n = bv.outputs[0]
    if h is not None:
        b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = 1.0; b.inputs['Distance'].default_value = dist
        nt.links.new(h, b.inputs['Height'])
        if n: nt.links.new(n, b.inputs['Normal'])
        n = b.outputs[0]
    if n: nt.links.new(n, p.inputs['Normal'])


def gt(nt, v, a, b):
    return _ramp(nt, v, [(a, 0.0), (b, 1.0)])


def drips(nt, s, spots, width=0.13, length=1.9):
    """Stains under spouts and sills: list of (axis 'x'|'y', centre, top z)."""
    f = None
    for ax, c, z in spots:
        wob = _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', _noise(nt, stretch(nt, 2, 2, 1.2), 1.5, 2.0), 0.5), 0.35)
        d = _math(nt, 'DIVIDE', _math(nt, 'ADD', _math(nt, 'SUBTRACT', s[0 if ax == 'x' else 1], c), wob), width)
        g = _math(nt, 'EXPONENT', _math(nt, 'MULTIPLY', -1.0, _math(nt, 'MULTIPLY', d, d)))
        k = _math(nt, 'DIVIDE', _math(nt, 'SUBTRACT', z, s[2]), length)
        k = _ramp(nt, k, [(0.0, 0.0), (0.03, 1.0), (1.0, 0.0)])
        g = _math(nt, 'MULTIPLY', g, k); f = g if f is None else _math(nt, 'MAXIMUM', f, g)
    return f


def mud(name='mud', col='b98a5e', dark='7d573a', light='cda87c', top=4.0, seed=0.0, crumble=0.5, spots=(), base=0.55):
    m, nt, p = _nodes(name); P, s = xyz(nt); off = (seed, seed * 1.7, seed * 0.6)
    a = graded(nt, 'clay_plaster', 2.3, col, 0.55, off); b = graded(nt, 'clay_plaster', 1.37, light, 0.55, (seed + .4, .2, .7), (0.3, 0.2, 0.9))
    big = _noise(nt, P, 0.55 + seed * 0.01, 3.0, 0.6); mid = _noise(nt, P, 2.1, 4.0, 0.6)
    c = _mixc(nt, gt(nt, big, 0.38, 0.66), a, b)
    # hand plastering goes up in lifts: every 70 cm the batch differs a little
    lift = _noise(nt, stretch(nt, 0.25, 0.25, 1.45), 1.0, 1.0)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, lift, 0.45, 0.6), 0.35), c, [v * 1.22 for v in _rgb(hexc(col))[:3]])
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, mid, 0.46, 0.72), 0.5), c, hexc(dark))
    grit = _noise(nt, P, 26.0, 4.0, 0.7); c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, grit, 0.5, 0.72), 0.45), c, [v * 0.62 for v in _rgb(hexc(col))[:3]])
    fl = _ramp(nt, _noise(nt, stretch(nt, 11, 11, 60), 2.0, 2.0), [(0.70, 0.0), (0.73, 1.0)]); c = _mixc(nt, _math(nt, 'MULTIPLY', fl, 0.55), c, hexc('dcc590'))      # chopped straw
    # rain: long soft runs from the top
    run = _noise(nt, stretch(nt, 3.2, 3.2, 0.22), 1.6, 3.0, 0.6)
    run = _math(nt, 'MULTIPLY', gt(nt, run, 0.5, 0.7), gt(nt, _math(nt, 'DIVIDE', s[2], top), 0.45, 1.0))
    c = _mixc(nt, _math(nt, 'MULTIPLY', run, 0.5), c, hexc(dark))
    hp = tex(nt, 'clay_plaster', 'h', 2.3, off)
    # the skin comes off: coarse straw mud and mud brick below, most at the foot
    n1 = _noise(nt, P, 0.85, 6.0, 0.62, 0.3); foot = _ramp(nt, _math(nt, 'DIVIDE', s[2], base * 2.2), [(0.0, 0.17), (0.5, 0.08), (1.0, 0.0)])
    e = _math(nt, 'ADD', n1, foot); t0 = 0.72 - 0.09 * crumble
    off_ = gt(nt, e, t0, t0 + 0.012); rim = _ramp(nt, e, [(t0 - 0.05, 0.0), (t0 - 0.002, 1.0), (t0 + 0.03, 0.0)])
    under = _mixc(nt, gt(nt, _noise(nt, P, 1.9, 2.0), 0.45, 0.5), graded(nt, 'coral_mud_01', 1.5, [v * 0.8 for v in _rgb(hexc(col))[:3]], 0.7), graded(nt, 'clay_block_wall', 1.7, [v * 0.74 for v in _rgb(hexc(col))[:3]], 0.7))
    c = _mixc(nt, _math(nt, 'MULTIPLY', rim, 0.5), c, hexc(light)); c = _mixc(nt, off_, c, under)
    # shrinkage cracks, only in places
    v = nt.nodes.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value = 1.5
    wv = nt.nodes.new('ShaderNodeVectorMath'); wv.operation = 'ADD'; nn = nt.nodes.new('ShaderNodeTexNoise'); nn.inputs['Scale'].default_value = 3.5; nn.inputs['Detail'].default_value = 5
    sc = nt.nodes.new('ShaderNodeVectorMath'); sc.operation = 'SCALE'; sc.inputs['Scale'].default_value = 0.42
    nt.links.new(P, nn.inputs['Vector']); nt.links.new(nn.outputs[1], sc.inputs[0]); nt.links.new(P, wv.inputs[0]); nt.links.new(sc.outputs[0], wv.inputs[1]); nt.links.new(wv.outputs[0], v.inputs['Vector'])
    cr = _math(nt, 'MULTIPLY', _ramp(nt, v.outputs[0], [(0.0, 1.0), (0.006, 0.0)]), gt(nt, _noise(nt, P, 0.7, 2.0), 0.56, 0.68))
    c = _mixc(nt, _math(nt, 'MULTIPLY', cr, 0.7), c, [x * 0.45 for x in _rgb(hexc(dark))[:3]])
    if spots: c = _mixc(nt, _math(nt, 'MULTIPLY', drips(nt, s, spots), 0.62), c, [x * 0.6 for x in _rgb(hexc(dark))[:3]])
    # splash and damp at the foot, blown sand on ledges
    w = _math(nt, 'ADD', s[2], _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', _noise(nt, P, 2.6, 4.0), 0.5), 0.5))
    c = _mixc(nt, _ramp(nt, w, [(0.0, 0.62), (base, 0.0)]), c, hexc(dark))
    c = _mixc(nt, _ramp(nt, w, [(base * 0.7, 0.0), (base * 1.05, 0.3), (base * 1.7, 0.0)]), c, hexc('dcc39a'))
    c = _mixc(nt, _math(nt, 'MULTIPLY', up_mask(nt), 0.45), c, hexc('cfb083'))
    h = _math(nt, 'ADD', _math(nt, 'MULTIPLY', hp, 0.5), _math(nt, 'ADD', _math(nt, 'MULTIPLY', mid, 0.4), _math(nt, 'MULTIPLY', grit, 0.07)))
    hu = _math(nt, 'SUBTRACT', _math(nt, 'MULTIPLY', tex(nt, 'clay_block_wall', 'h', 1.7), 0.8), 0.9)
    h = _mixc(nt, off_, h, hu); h = _math(nt, 'SUBTRACT', h, _math(nt, 'MULTIPLY', cr, 0.4))
    finish(nt, p, c, 0.93, h, 0.045, 0.035)
    m['det'] = 1
    return m


def gypsum(name='gyp', col='e6dcc6', under='b08358'):
    m, nt, p = _nodes(name); P, s = xyz(nt)
    c = graded(nt, 'white_plaster_02', 1.6, col, 0.5); n = _noise(nt, P, 3.2, 6.0, 0.65)
    worn = gt(nt, n, 0.6, 0.625)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, _noise(nt, stretch(nt, 5, 5, .7), 1.4, 3.), 0.48, 0.7), 0.45), c, hexc('a5835c'))
    c = _mixc(nt, worn, c, graded(nt, 'clay_plaster', 1.3, under, 0.5))
    c = _mixc(nt, _ramp(nt, s[2], [(0.0, 0.7), (0.5, 0.0)]), c, hexc('8d6a48'))
    finish(nt, p, c, 0.88, _math(nt, 'SUBTRACT', _math(nt, 'MULTIPLY', tex(nt, 'white_plaster_02', 'h', 1.6), 0.5), worn), 0.012, 0.02)
    return m


def wood(name, col, size=1.1, rot=None, paint=None, worn=0.5, dirt='5a4330', src='weathered_planks', keep=0.6, bump=0.008, off=(0, 0, 0)):
    """Old timber, or timber under flaking paint."""
    m, nt, p = _nodes(name); P, s = xyz(nt); c = graded(nt, src, size, col, keep, off, rot); h = tex(nt, src, 'h', size, off, rot); ro = 0.82
    if paint:
        n = _noise(nt, stretch(nt, 5, 5, 1.3) if not rot else P, 2.4, 7.0, 0.68); f = gt(nt, n, 0.56 - 0.1 * (worn - .5), 0.585 - 0.1 * (worn - .5))
        pc = _mixc(nt, _noise(nt, P, 4.0, 3.0), [v * 0.8 for v in _rgb(hexc(paint))[:3]], [min(1, v * 1.25) for v in _rgb(hexc(paint))[:3]])
        pc = _mixc(nt, 0.45, pc, graded(nt, 'blue_painted_planks', size, paint, 0.35, off, rot))
        c = _mixc(nt, f, pc, c); h = _math(nt, 'SUBTRACT', h, _math(nt, 'MULTIPLY', f, 0.35)); ro = _mixc(nt, f, (0.55,) * 3, (0.85,) * 3)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, _noise(nt, P, 1.7, 4.0), 0.5, 0.75), 0.4), c, hexc(dirt))
    c = _mixc(nt, _ramp(nt, s[2], [(0.05, 0.55), (0.5, 0.0)]), c, hexc('8b6d4c'))
    finish(nt, p, c, ro, h, bump, 0.006)
    return m


def plaster(name, col, dado, line, top=3.4, dz=1.15, seed=0.0, worn=0.5, spots=(), brick='96482f', floors=()):
    """Painted Delta wall: faded colour, darker dado, paint and plaster off in places with the red brick below."""
    m, nt, p = _nodes(name); P, s = xyz(nt); off = (seed, seed * .7, seed * .3)
    big = _noise(nt, P, 0.5, 3.0, 0.6); mid = _noise(nt, P, 2.0, 5.0, 0.62)
    c = graded(nt, 'white_plaster_02', 2.4, col, 0.25, off)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, big, 0.4, 0.68), 0.45), c, [min(1, v * 1.28 + .03) for v in _rgb(hexc(col))[:3]])
    wz = _math(nt, 'ADD', s[2], _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', _noise(nt, P, 5.0, 2.0), 0.5), 0.022))
    dd = graded(nt, 'white_plaster_02', 1.9, dado, 0.25, (seed + .3, 0, .4))
    c = _mixc(nt, gt(nt, _math(nt, 'DIVIDE', wz, 4.0), dz / 4, dz / 4 + 0.001), dd, c)
    c = _mixc(nt, _ramp(nt, _math(nt, 'DIVIDE', wz, 4.0), [(dz / 4, 0.0), (dz / 4 + 0.001, 0.85), (dz / 4 + 0.0135, 0.85), (dz / 4 + 0.0145, 0.0)]), c, hexc(line))
    # older coats show where the paint went
    coat = gt(nt, _noise(nt, P, 1.3, 7.0, 0.68, 0.2), 0.575, 0.585)
    c = _mixc(nt, _math(nt, 'MULTIPLY', coat, 0.8), c, graded(nt, 'white_plaster_02', 2.0, 'cbc3b0', 0.5, off))
    run = _noise(nt, stretch(nt, 4, 4, 0.25), 1.6, 3.0, 0.6)
    run = _math(nt, 'MULTIPLY', gt(nt, run, 0.5, 0.68), gt(nt, _math(nt, 'DIVIDE', s[2], top), 0.3, 1.0))
    c = _mixc(nt, _math(nt, 'MULTIPLY', run, 0.5), c, hexc('6b5a48'))
    if spots: c = _mixc(nt, _math(nt, 'MULTIPLY', drips(nt, s, spots, 0.09, 1.3), 0.6), c, hexc('5a4636'))
    e = _math(nt, 'ADD', _noise(nt, P, 0.8, 6.0, 0.6, 0.25), _ramp(nt, s[2], [(0.0, 0.15), (0.45, 0.07), (1.0, 0.0)])); t0 = 0.735 - 0.09 * worn
    br = gt(nt, e, t0 + .02, t0 + 0.03); base = gt(nt, e, t0 - 0.012, t0 - 0.006)
    c = _mixc(nt, base, c, graded(nt, 'rough_plaster_broken', 1.5, 'a8977e', 0.4))
    c = _mixc(nt, br, c, graded(nt, 'large_red_bricks', 1.5, brick, 0.8))
    w = _math(nt, 'ADD', s[2], _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', mid, 0.5), 0.55))
    c = _mixc(nt, _ramp(nt, w, [(0.0, 0.75), (0.2, 0.42), (0.62, 0.0)]), c, hexc('5d4733'))
    c = _mixc(nt, _ramp(nt, w, [(0.4, 0.0), (0.6, 0.3), (0.95, 0.0)]), c, hexc('d3cab6'))     # salt line
    c = _mixc(nt, _math(nt, 'MULTIPLY', up_mask(nt), 0.5), c, hexc('a08c70'))
    hb = _math(nt, 'SUBTRACT', _math(nt, 'MULTIPLY', tex(nt, 'large_red_bricks', 'h', 1.5), 0.55), 1.15)
    h = _math(nt, 'ADD', _math(nt, 'MULTIPLY', tex(nt, 'white_plaster_02', 'h', 2.4, off), 0.22), _math(nt, 'MULTIPLY', mid, 0.28))
    h = _math(nt, 'SUBTRACT', h, _math(nt, 'MULTIPLY', coat, 0.05)); h = _mixc(nt, base, h, _math(nt, 'SUBTRACT', h, 0.3)); h = _mixc(nt, br, h, hb)
    finish(nt, p, c, _mixc(nt, br, (0.78,) * 3, (0.92,) * 3), h, 0.03, 0.02)
    m['det'] = 1
    return m


def ablaq(name, a='ddd2bb', b='a5765a', course=.36, top=7.0, seed=0.0, dirt=.5):
    """Courses of dressed stone in two colours, soft with age."""
    m, nt, p = _nodes(name); P, s = xyz(nt); off = (seed, seed * .4, seed * .8)
    k = _math(nt, 'FRACT', _math(nt, 'DIVIDE', _math(nt, 'ADD', s[2], 10.0), course * 2)); f = _ramp(nt, k, [(0, 0), (.492, 0), (.5, 1), (.992, 1)])
    c = _mixc(nt, f, graded(nt, 'white_plaster_02', 2.1, a, .35, off), graded(nt, 'white_plaster_02', 1.7, b, .35, off)); n = _noise(nt, P, 1.6, 5.0, .62)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, n, .45, .75), .35), c, [v * .6 for v in _rgb(hexc(a))[:3]])
    run = _math(nt, 'MULTIPLY', gt(nt, _noise(nt, stretch(nt, 4, 4, .25), 1.6, 3.0, .6), .5, .7), dirt); c = _mixc(nt, run, c, hexc('7d6a55'))
    br = nt.nodes.new('ShaderNodeTexBrick'); br.inputs['Scale'].default_value = 1.0; br.inputs['Brick Width'].default_value = .8; br.inputs['Row Height'].default_value = course; br.inputs['Mortar Size'].default_value = .007
    v = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(_math(nt, 'ADD', s[0], s[1]), v.inputs[0]); nt.links.new(_math(nt, 'ADD', s[2], 10.08), v.inputs[1]); nt.links.new(v.outputs[0], br.inputs['Vector'])
    j = br.outputs['Fac']; c = _mixc(nt, _math(nt, 'MULTIPLY', j, .55), c, hexc('6d5c48'))
    c = _mixc(nt, _ramp(nt, s[2], [(0, .6), (.7, 0)]), c, hexc('8a7256')); c = _mixc(nt, _math(nt, 'MULTIPLY', up_mask(nt), .4), c, hexc('b8a482'))
    h = _math(nt, 'SUBTRACT', _math(nt, 'MULTIPLY', tex(nt, 'white_plaster_02', 'h', 2.1, off), .4), _math(nt, 'MULTIPLY', j, .5)); finish(nt, p, c, .85, h, .02, .02); m['det'] = 1; return m


def sheet_metal(name, col='9aa0a0', rust=.5, pitch=.09, seed=0.0):
    """Corrugated sheets, lapped, rust running down from the laps and the screws."""
    m, nt, p = _nodes(name); P, s = xyz(nt); w = _math(nt, 'SINE', _math(nt, 'MULTIPLY', _math(nt, 'ADD', s[0], s[1]), 6.2832 / pitch)); c = graded(nt, 'rough_concrete', 2.3, col, .25, (seed, 0, seed))
    lap = _ramp(nt, _math(nt, 'FRACT', _math(nt, 'DIVIDE', _math(nt, 'ADD', s[2], 9.4), 2.2)), [(0, 1), (.012, .3), (.3, 0), (.99, 0), (1, 1)])
    e = _math(nt, 'ADD', _noise(nt, stretch(nt, 2.5, 2.5, .5), 2.0, 6.0, .68), _math(nt, 'MULTIPLY', lap, .16)); e = _math(nt, 'ADD', e, _ramp(nt, s[2], [(0, .14), (1, 0)])); f = gt(nt, e, .68 - .12 * rust, .76 - .12 * rust)
    c = _mixc(nt, f, c, _mixc(nt, _noise(nt, P, 9, 5), hexc('5f3320'), hexc('99562f'))); c = _mixc(nt, _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', .5, _math(nt, 'MULTIPLY', w, .5)), .3), c, hexc('2e2a26'))
    c = _mixc(nt, _ramp(nt, s[2], [(0, .6), (.6, 0)]), c, hexc('8a7256')); finish(nt, p, c, _mixc(nt, f, (.42,) * 3, (.9,) * 3), _math(nt, 'ADD', w, _math(nt, 'MULTIPLY', lap, .5)), .016); return m


def brick(name, col='8f4630', size=1.5, seed=0.0, mortar=0.0, src='large_red_bricks', spots=()):
    m, nt, p = _nodes(name); P, s = xyz(nt); off = (seed, seed, seed * .5)
    c = graded(nt, src, size, col, 0.85, off); n = _noise(nt, P, 0.7, 4.0, 0.6)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, n, 0.42, 0.7), 0.45), c, [v * 0.55 for v in _rgb(hexc(col))[:3]])
    sm = gt(nt, _noise(nt, P, 1.1, 7.0, 0.65), 0.6 - mortar, 0.64 - mortar)            # slurry smeared over the joints
    c = _mixc(nt, _math(nt, 'MULTIPLY', sm, 0.75), c, graded(nt, 'rough_concrete', 1.6, '9b9081', 0.5))
    if spots: c = _mixc(nt, _math(nt, 'MULTIPLY', drips(nt, s, spots, 0.1, 1.5), 0.6), c, hexc('4a382b'))
    w = _math(nt, 'ADD', s[2], _math(nt, 'MULTIPLY', _math(nt, 'SUBTRACT', _noise(nt, P, 2.4, 4.0), 0.5), 0.5))
    c = _mixc(nt, _ramp(nt, w, [(0.0, 0.75), (0.55, 0.0)]), c, hexc('5d4733')); c = _mixc(nt, _ramp(nt, w, [(0.3, 0.0), (0.55, 0.35), (0.9, 0.0)]), c, hexc('cfc5b2'))
    finish(nt, p, c, 0.92, _mixc(nt, _math(nt, 'MULTIPLY', sm, 0.6), tex(nt, src, 'h', size, off), (0.8,) * 3), 0.022, 0.01)
    m['det'] = 1
    return m


def stuff(name, src, size, col, rough=0.9, bump=0.01, keep=0.6, rot=None, dirt=0.35, bevel=0.01, metal=0.0, dark='4d3b2c'):
    m, nt, p = _nodes(name); P, s = xyz(nt); c = graded(nt, src, size, col, keep, (0, 0, 0), rot)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, _noise(nt, P, 2.3, 5.0), 0.45, 0.75), dirt), c, hexc(dark))
    finish(nt, p, c, rough, tex(nt, src, 'h', size, (0, 0, 0), rot), bump, bevel, metal)
    return m


def iron(name='iron', col='3a3430', rust='7c4526'):
    m, nt, p = _nodes(name); P, s = xyz(nt); f = gt(nt, _noise(nt, P, 7.0, 6.0, 0.7), 0.48, 0.6)
    finish(nt, p, _mixc(nt, f, hexc(col), hexc(rust)), _mixc(nt, f, (0.45,) * 3, (0.85,) * 3), None, 0.0, 0.004, 0.0)
    return m


def cloth(name, cols, step=0.09, axis=0, fold=26.0):
    """Woven stripes with soft folds."""
    m, nt, p = _nodes(name); P, s = xyz(nt)
    k = _math(nt, 'FRACT', _math(nt, 'DIVIDE', _math(nt, 'ADD', s[axis], 50.0), step * len(cols)))
    st = [(i / len(cols), _rgb(hexc(x))[:3]) for i, x in enumerate(cols)]
    r = nt.nodes.new('ShaderNodeValToRGB'); r.color_ramp.interpolation = 'CONSTANT'; el = r.color_ramp.elements
    while len(el) < len(st): el.new(0.5)
    for e, (a, v) in zip(el, st): e.position = a; e.color = (*v, 1)
    nt.links.new(k, r.inputs[0])
    w = _math(nt, 'SINE', _math(nt, 'ADD', _math(nt, 'MULTIPLY', s[0], fold), _math(nt, 'MULTIPLY', _noise(nt, P, 2.0, 2.0), 6.0)))
    c = _mixc(nt, _math(nt, 'MULTIPLY', _math(nt, 'ADD', w, 1.0), 0.2), r.outputs[0], (0.03, 0.02, 0.02))
    finish(nt, p, c, 0.95, w, 0.008); return m


def room(name='room', warm='6b4a30', z=None, curtain=None):
    """What you see behind an old window: a dim room, a hanging cloth on one side, dust on the glass."""
    m, nt, p = _nodes(name); P, s = xyz(nt)
    c = _mixc(nt, _noise(nt, P, 1.6, 2.0), (0.012, 0.010, 0.009), [v * 0.32 for v in _rgb(hexc(warm))[:3]])
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, _noise(nt, P, 9.0, 5.0, 0.7), 0.45, 0.75), 0.10), c, hexc('b5a58c'))
    finish(nt, p, c, _ramp(nt, _noise(nt, P, 6.0, 5.0), [(0.3, 0.10), (0.75, 0.42)]), None); return m


def flat(name, col, rough=0.7, vary=0.3, metal=0.0, scale=5.0):
    m, nt, p = _nodes(name); P, s = xyz(nt); c = _rgb(hexc(col))[:3]
    f = _mixc(nt, _noise(nt, P, scale, 5.0, 0.65), [v * (1 - vary) for v in c], [min(1, v * (1 + vary)) for v in c])
    finish(nt, p, f, rough, None, 0, 0.006, metal); return m


# ------------------------------------------------------------------------------------------------------------- geometry
def lump(v, amp, seed=0.0):
    """One field for everything made by hand, so parts that touch stay together."""
    q = Vector((v.x + seed * 7.3, v.y - seed * 3.1, v.z * 1.15))
    a = noise.noise_vector(q * 0.42) * 1.0 + noise.noise_vector(q * 1.3 + Vector((9, 2, 5))) * 0.45 + noise.noise_vector(q * 3.4) * 0.13
    return Vector((a.x, a.y, a.z * 0.55)) * amp


def rough(ob, amp, seed=0.0, lean=(0, 0)):
    for v in ob.data.vertices:
        d = lump(v.co, amp, seed); f = min(1.0, max(0.0, v.co.z * 2.5)) if v.co.z < 0.4 else 1.0
        v.co += Vector((d.x + lean[0] * v.co.z, d.y + lean[1] * v.co.z, d.z * f))
    return ob


def plan(w, d, r, ns, nd):
    """Rounded rectangle, counter-clockwise from the front left, always the same number of points."""
    w, d = max(w, 0.1), max(d, 0.1); r = max(0.012, min(r, w / 2 - 0.02, d / 2 - 0.02)); P = []
    for (cx, cy, a0), (n, dx, dy, ln) in zip(((w / 2 - r, -d / 2 + r, -90), (w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180)),
                                             ((ns, 1, 0, w - 2 * r), (nd, 0, 1, d - 2 * r), (ns, -1, 0, w - 2 * r), (nd, 0, -1, d - 2 * r))):
        ex, ey = cx + r * math.cos(R(a0)), cy + r * math.sin(R(a0))
        for i in range(n): P.append((ex - dx * ln * (1 - i / n), ey - dy * ln * (1 - i / n)))
        for k in range(4): a = R(a0 + 90 * k / 4); P.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return P


def shell(name, mat, cx, cy, w, d, h, batter=0.05, r=0.16, parapet=0.5, thick=0.34, cell=0.36, foot=0.10, topmat=None, soft=0.07):
    """One closed mass: battered walls swelling at the foot, round parapet, roof pocket. h = roof height."""
    ns, nd = max(3, round(w / cell)), max(3, round(d / cell)); H = h + parapet; bm = bmesh.new(); rings = []
    prof = [(-0.3, -foot), (0.0, -foot)]
    n = max(3, round(H / cell))
    for i in range(1, n + 1): z = (H - soft) * i / n; prof.append((z, batter * z - foot * math.exp(-z * 3.2)))
    b = batter * H
    prof += [(H - soft * 0.3, b + soft * 0.3), (H, b + soft), (H, b + thick - soft), (H - soft * 0.3, b + thick - soft * 0.3), (H - soft, b + thick), (h + 0.02, b + thick + 0.02)]
    for z, ins in prof: rings.append([bm.verts.new((cx + x, cy + y, z)) for x, y in plan(w - 2 * ins, d - 2 * ins, r - ins * 0.5 if ins < thick * .6 else 0.05, ns, nd)])
    k = len(rings[0])
    for a, c in zip(rings, rings[1:]):
        for i in range(k): bm.faces.new((a[i], a[(i + 1) % k], c[(i + 1) % k], c[i]))
    bm.faces.new(rings[0][::-1]); t = bm.faces.new(rings[-1]); t.material_index = 1 if topmat else 0
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    me.materials.append(mat)
    if topmat: me.materials.append(topmat)
    return ob


def boolean(ob, others, op='DIFFERENCE'):
    c = join(others, 'cut') if len(others) > 1 else others[0]
    for o in (ob, c):
        if not o.data.materials: o.data.materials.append(ob.data.materials[0])
    sel([ob]); m = ob.modifiers.new('b', 'BOOLEAN'); m.object = c; m.operation = op; m.solver = 'EXACT'
    if op == 'UNION' or len(others) > 1: m.use_self = True
    bpy.ops.object.modifier_apply(modifier=m.name); bpy.data.objects.remove(c, do_unlink=True)
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.004); bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.003)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bm.to_mesh(ob.data); bm.free(); return ob


class Face:
    """One side of a mass. u = metres to the right of its middle seen from outside, v = height, out = metres in front of the wall."""
    def __init__(s, cx, cy, w, d, side, batter=0.05):
        s.a = {'S': 0, 'E': 90, 'N': 180, 'W': 270}[side]; s.half = (d if side in 'SN' else w) / 2; s.c = Vector((cx, cy, 0)); s.b = batter; s.rot = (0, 0, R(s.a)); s.side = side
        s.len = w if side in 'SN' else d
    def at(s, u, v, out=0.0): return s.c + Matrix.Rotation(R(s.a), 3, 'Z') @ Vector((u, -(s.half - s.b * v + out), v))
    def put(s, ob, u, v, out=0.0):
        """Move a part built around the origin (front to -Y) onto the wall."""
        M = Matrix.Translation(s.at(u, v, out)) @ Matrix.Rotation(R(s.a), 4, 'Z'); ob.data.transform(M @ ob.matrix_world.copy()); ob.matrix_world = Matrix(); return ob
    def pocket(s, u, v, w, h, depth=0.3, flare=0.04):
        """Cutter of an opening: mouth a little wider than the inside, so its edge reads round."""
        pts = lambda k, y: [(-w / 2 - k, y, -k), (w / 2 + k, y, -k), (w / 2 + k, y, h + k), (-w / 2 - k, y, h + k)]
        V = pts(flare + .03, -0.35) + pts(flare, -0.02) + pts(flare * .3, 0.03) + pts(0, 0.08) + pts(0, depth); F = []
        for r in range(4):
            for i in range(4): j = (i + 1) % 4; F.append((r * 4 + i, r * 4 + 4 + i, r * 4 + 4 + j, r * 4 + j))
        F += [(0, 1, 2, 3), (19, 18, 17, 16)]
        return s.put(fix(raw('cut', V, F, None, smooth=False)), u, v)
    def arch(s, u, v, w, h, depth=.4, kind='round', flare=.03):
        """Arched opening: h = height of its top. round, point (keel-less pointed), tri (Najdi: two slabs leaning together)."""
        t = {'round': w / 2, 'point': w * .72, 'tri': w * .95}[kind]; a = [(-w / 2, 0), (w / 2, 0), (w / 2, h - t)]; n = 9
        if kind == 'round': a += [(w / 2 * math.cos(math.pi * i / n), h - t + w / 2 * math.sin(math.pi * i / n)) for i in range(1, n)]
        elif kind == 'point':
            q = [(w / 2 * math.cos(math.pi / 2 * i / 5) ** .9, h - t + t * (i / 5) ** .78 if i else h - t) for i in range(1, 5)]; a += q + [(0, h)] + [(-x, z) for x, z in q[::-1]]
        else: a += [(0, h)]
        a += [(-w / 2, h - t)]; m = len(a); c = h * .5; V = []
        for k, y in ((flare + .02, -.35), (flare, -.01), (flare * .3, .03), (0, .07), (0, depth)): V += [(x * (1 + 2 * k / w), y, c + (z - c) * (1 + 2 * k / h)) for x, z in a]
        F = [(r * m + i, r * m + m + i, r * m + m + (i + 1) % m, r * m + (i + 1) % m) for r in range(4) for i in range(m)] + [tuple(range(m)), tuple(range(5 * m - 1, 4 * m - 1, -1))]
        return s.put(fix(raw('cut', V, F, None, smooth=False)), u, v)
    def vent(s, u, v, w=0.3, h=0.34, depth=0.22):
        V = []
        for k, y in ((0.05, -0.3), (0.03, -0.01), (0, 0.04), (-0.02, depth)): V += [(-w / 2 - k, y, -k * .6), (w / 2 + k, y, -k * .6), (0, y, h + k * 1.5)]
        F = [(r * 3 + i, r * 3 + 3 + i, r * 3 + 3 + (i + 1) % 3, r * 3 + (i + 1) % 3) for r in range(3) for i in range(3)] + [(0, 1, 2), (11, 10, 9)]
        return s.put(fix(raw('hole', V, F, None, smooth=False)), u, v)


def fix(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free(); return ob


def soft_box(name, size, loc=(0, 0, 0), mat=None, bevel=0.02, rot=(0, 0, 0), cuts=0):
    o = box(name, size, loc, mat, bevel=bevel, rot=rot, seg=2 if bevel > 0.025 else 1)
    if cuts:
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > 0.5], cuts=cuts, use_grid_fill=True); bm.to_mesh(o.data); bm.free()
    return o


def two(name, V, F, mat, loc=(0, 0, 0), gap=.004, smooth=True):
    """Thin cloth or leaves seen from both sides (the game draws only fronts)."""
    me = bpy.data.meshes.new(name); n = len(V); me.from_pydata([tuple(v) for v in V] + [tuple(v) for v in V], [], [tuple(f) for f in F] + [tuple(n + i for i in reversed(f)) for f in F]); me.update(); me.materials.append(mat)
    nn = [v.normal.copy() for v in me.vertices]
    for v, q in zip(me.vertices, nn): v.co += q * (gap / 2) + Vector(loc)
    for q in me.polygons: q.use_smooth = smooth
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob


def leaves(name, mat, pts, size, seed=1, n=3, tri=False):
    """Loose leaves (two triangles each, both sides) around points."""
    r = random.Random(seed); V = []; F = []
    for c, rad in pts:
        for _ in range(n):
            p = Vector(c) + Vector((r.gauss(0, rad), r.gauss(0, rad), r.gauss(0, rad))); q = Euler((r.uniform(-1.1, 1.1), r.uniform(-1.1, 1.1), r.uniform(0, 6.3))).to_matrix(); k = size * r.uniform(.6, 1.25); i = len(V)
            V += [p + q @ Vector(x) * k for x in ((0, -.55, 0), (.34, 0, .1), (0, .6, -.05), (-.34, 0, .1))]
            F += [(i, i + 1, i + 2), (i, i + 2, i + 3)]
    return two(name, V, F, mat, gap=.002, smooth=False)


def painted(name, path, wood_col='6b4d34', worn=0.5, uv="src"):
    """A painted picture on old boards: sun-faded, rubbed off along the grain, dusty at the bottom."""
    m, nt, p = _nodes(name); P, s = xyz(nt); uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = uv; t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path); nt.links.new(uvn.outputs[0], t.inputs[0])
    h = nt.nodes.new('ShaderNodeHueSaturation'); h.inputs['Saturation'].default_value = .68; h.inputs['Value'].default_value = .82; nt.links.new(t.outputs[0], h.inputs['Color'])
    w = graded(nt, 'weathered_planks', .9, wood_col, .6); hh = tex(nt, 'weathered_planks', 'h', .9)
    f = _math(nt, 'ADD', _noise(nt, stretch(nt, 9, 9, 1.1), 2.2, 7.0, .7), _math(nt, 'MULTIPLY', _noise(nt, P, 1.4, 2.0), .35)); f = gt(nt, f, .74 - .1 * worn, .80 - .1 * worn)
    c = _mixc(nt, f, _mixc(nt, .35, h.outputs[0], _mixc(nt, 1.0, h.outputs[0], w, 'MULTIPLY')), w)
    c = _mixc(nt, _math(nt, 'MULTIPLY', gt(nt, _noise(nt, P, 2.0, 5.0), .42, .8), .5), c, hexc('5d4632')); c = _mixc(nt, _ramp(nt, s[2], [(.05, .65), (.75, 0)]), c, hexc('a3835c'))
    lum = nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(t.outputs[0], lum.inputs[0])
    finish(nt, p, c, _mixc(nt, f, (.6,) * 3, (.86,) * 3), _math(nt, 'ADD', hh, _math(nt, 'MULTIPLY', lum.outputs[0], .25)), .007, .005); return m


# --------------------------------------------------------------------------------------------------------- unwrap, bake, LODs
def unwrap8(ob):
    me = ob.data
    for l in [l for l in me.uv_layers if l.name == 'bake']: me.uv_layers.remove(l)
    u = me.uv_layers.new(name='bake'); me.uv_layers.active = u; u.active_render = True; sel([ob])
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=R(58), island_margin=0.0, area_weight=0.6, correct_aspect=True, scale_to_bounds=False); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    # front and doors get more texels, roof, back and underground less
    import bmesh as B
    bm = B.new(); bm.from_mesh(me); L = bm.loops.layers.uv['bake']; seen = set(); mats = me.materials
    lo = min(v.co.y for v in bm.verts)
    for f0 in bm.faces:
        if f0.index in seen: continue
        isl = [f0]; seen.add(f0.index); st = [f0]
        while st:
            f = st.pop()
            for l in f.loops:
                for o in l.edge.link_loops:
                    g = o.face
                    if g.index in seen or o is l: continue
                    a, b = l[L].uv, l.link_loop_next[L].uv; c, d = o[L].uv, o.link_loop_next[L].uv
                    if ((a - d).length < 1e-5 and (b - c).length < 1e-5) or ((a - c).length < 1e-5 and (b - d).length < 1e-5): seen.add(g.index); isl.append(g); st.append(g)
        n = sum((f.normal * f.calc_area() for f in isl), Vector()); n = n.normalized() if n.length > 1e-6 else n; z = sum(f.calc_center_median().z for f in isl) / len(isl)
        k = mats[f0.material_index].get('uv_scale', 1.0)
        if z < -0.05 or n.z < -0.9: k *= .15 if z < .1 else .5
        elif n.z > .8 and z > 2.5: k *= .5
        elif n.y > .7: k *= .8
        elif n.y < -.6: k *= 1.2
        if k != 1:
            for f in isl:
                for l in f.loops: l[L].uv *= k
    bm.to_mesh(me); bm.free()
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin=0.001, margin_method='FRACTION', shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    a3 = a2 = 0; d = me.uv_layers['bake'].data
    for p in me.polygons:
        q = [d[i].uv for i in p.loop_indices]; a2 += abs(sum(q[i].x * q[(i + 1) % len(q)].y - q[(i + 1) % len(q)].x * q[i].y for i in range(len(q)))) / 2; a3 += p.area
    print('uv fill %.2f, metres per sheet %.1f' % (a2, math.sqrt(a3 / a2))); return math.sqrt(a3 / a2)


def bake8(ob, size):
    """Albedo and normal at `size`, mask (metal, occlusion, detail, smoothness) at half."""
    from mzlib import _do_bake, _emit_from, _srgb, _blur, size_of
    import mzlib, time
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.world = sc.world or bpy.data.worlds.new('w'); sc.world.light_settings.distance = 1.6; t0 = time.time(); m = max(4, size // 512)
    alb = _do_bake(ob, 'ALBEDO', size, 1, m)[..., :3]; print('albedo', time.time() - t0, flush=True)
    ro = _do_bake(ob, 'ROUGH', size // 2, 1, m)[..., 0]
    for s in ob.material_slots:                         # the "metallic" bake carries the detail mask: on for mud, plaster, brick
        s.material.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = 1.0 if s.material.get('det') else 0.0
    det = _do_bake(ob, 'METAL', size // 2, 1, m)[..., 0]
    for s in ob.material_slots: s.material.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = 0.0
    nrm = _do_bake(ob, 'NORMAL', size, 1, m)[..., :3]; print('normal', time.time() - t0, flush=True)
    g = box('__gp', (60, 60, .2), (0, 0, -.2)); keep = [s.material for s in ob.material_slots]; plain = _nodes('__plain')[0]      # the shader would run for every ray
    for s in ob.material_slots: s.material = plain
    ao = _do_bake(ob, 'AO', size // 4, 110, m, others=[g])[..., 0]; ao = np.repeat(np.repeat(ao, 2, 0), 2, 1)
    for s, k in zip(ob.material_slots, keep): s.material = k
    bpy.data.objects.remove(g, do_unlink=True); print('ao', time.time() - t0, flush=True)
    cv = alb.max(-1) > .006; cv = (cv[::2, ::2] | cv[1::2, 1::2]).astype(np.float32); ao = _blur(ao, size / 1100) / np.maximum(_blur(cv, size / 1100), .25); ao = np.clip((ao - .06) / .88, 0, 1); big = np.repeat(np.repeat(ao, 2, 0), 2, 1)[..., None]
    col = alb * (1 - (1 - big) * .42 * np.array([.85, 1, 1.1], np.float32))      # a little dirt in every corner
    f8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
    return f8(_srgb(np.clip(col, .004, .9))), f8(nrm), f8(np.stack([np.zeros_like(ao), ao * .85 + .15, det, 1 - ro], -1))


def low_bake(low, high, size, cage=.35):
    """Paint the near model onto the far one: its own small sheet."""
    from mzlib import _np, _img, _nodes as N, _emit_from, _emit_restore
    me = low.data
    for l in list(me.uv_layers): me.uv_layers.remove(l)
    me.uv_layers.new(name='UVMap'); sel([low]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=R(60), island_margin=0.002); bpy.ops.object.mode_set(mode='OBJECT')
    m, nt, p = N('__low'); me.materials.clear(); me.materials.append(m)
    for q in me.polygons: q.material_index = 0
    t = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = t; out = []; sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4
    for o in sc.objects: o.hide_render = o not in (low, high)
    for kind in ('Base Color', 'NORMAL'):
        im = _img('low' + kind, size, (.5, .5, 1, 1) if kind == 'NORMAL' else (0, 0, 0, 1)); t.image = im; saved = _emit_from(high, kind) if kind != 'NORMAL' else None; sel([low, high], low)
        bpy.ops.object.bake(type='NORMAL' if kind == 'NORMAL' else 'EMIT', margin=6, use_clear=True, target='IMAGE_TEXTURES', use_selected_to_active=True, cage_extrusion=cage, max_ray_distance=cage * 2.6, normal_space='TANGENT')
        if saved: _emit_restore(saved)
        out.append(_np(im).copy()[..., :3])
    from mzlib import _srgb, _blur
    ok = (out[0].sum(-1) > .012).astype(np.float32)                                            # rays that started inside a part: the colour round about
    for r in (size / 40, size / 9):
        w = _blur(ok, r); fill = np.stack([_blur(out[0][..., i] * ok, r) for i in range(3)], -1) / (w[..., None] + 1e-4); k = (ok < .5) & (w > .02); out[0] = np.where(k[..., None], fill, out[0]); ok = np.where(k, 1, ok).astype(np.float32)
    f8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); mk = np.zeros((size, size, 4), np.uint8); mk[..., 1] = 235; mk[..., 3] = 25
    return f8(_srgb(out[0])), f8(out[1]), mk


def fewer(ob, name, drop, target):
    from mzlib import lod_detail, tris
    d = lod_detail(ob, name, drop); n = tris(d)
    if n > target:
        sel([d]); m = d.modifiers.new('d', 'DECIMATE'); m.ratio = target / n; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier=m.name)
    print(name, n, '->', tris(d)); return d


def detail_map(folder):
    """One shared close-up grain for every house (HDRP detail map: R albedo, G normal y, B smoothness, A normal x)."""
    from PIL import Image
    a = np.asarray(Image.open(os.path.join(SRC, 'white_plaster_02_h.jpg')).convert('L').resize((1024, 1024)), np.float32) / 255; b = np.asarray(Image.open(os.path.join(SRC, 'coral_mud_01_h.jpg')).convert('L').resize((1024, 1024)), np.float32) / 255
    k = np.hypot(*np.meshgrid(np.fft.fftfreq(1024) * 1024, np.fft.fftfreq(1024) * 1024)); hp = 1 - np.exp(-(k / 14) ** 2)
    n = lambda x: (lambda y: y / y.std())(np.real(np.fft.ifft2(np.fft.fft2(x) * hp)))
    h = n(n(a) * .7 + n(b) * .6); gx = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * .16; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .16
    o = np.stack([.5 + h * .055, .5 + gy, .5 + h * .03, .5 + gx], -1); os.makedirs(folder, exist_ok=True); p = os.path.join(folder, 'House_detail.png'); Image.fromarray((np.clip(o, 0, 1) * 255).astype(np.uint8), 'RGBA').save(p); return p
