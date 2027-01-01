"""Mazraa brand v2 geometry helpers: custom lettering as shapely vectors, PNG and SVG out.
Needs shapely, fontTools, uharfbuzz (only for direction B), Pillow, numpy. All art here is original."""
import math
import numpy as np
from PIL import Image, ImageDraw
from shapely.geometry import LineString, Polygon, Point, MultiPolygon, box
from shapely.ops import unary_union
from shapely import affinity

INK = (14, 20, 18); INK2 = (24, 32, 28); INK3 = (35, 45, 40)
BONE = (244, 239, 228); DIM = (201, 196, 182); MUTED = (148, 143, 130)
GOLD = (246, 185, 59); GOLDHI = (255, 210, 122)


def arc(cx, cy, r, a0, a1, n=48):
    """Points on a circle from angle a0 to a1 (degrees, counter-clockwise positive)."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def stroke(pts, t, cap='round', join='round'):
    cs = {'round': 1, 'flat': 2, 'square': 3}[cap]; js = {'round': 1, 'mitre': 2, 'bevel': 3}[join]
    return LineString(pts).buffer(t / 2.0, cap_style=cs, join_style=js, mitre_limit=8.0, resolution=32)


def dot(x, y, r):
    return Point(x, y).buffer(r, resolution=48)


def diamond(x, y, r):
    return Polygon([(x - r, y), (x, y + r), (x + r, y), (x, y - r)])


def polys(g):
    if g.is_empty: return []
    if isinstance(g, Polygon): return [g]
    return [p for p in g.geoms if isinstance(p, Polygon)]


def fit(g, width=None, height=None):
    """Scale to a width or height and move the bounding box to the origin (y still up)."""
    x0, y0, x1, y1 = g.bounds
    k = width / (x1 - x0) if width else height / (y1 - y0)
    return affinity.translate(affinity.scale(g, k, k, origin=(x0, y0)), -x0, -y0), k


def mask(g, size, ox=0.0, oy=0.0, k=1.0, ss=4):
    """Rasterise geometry (y up) into an 'L' mask of size (w, h); geometry point (x, y) lands at (ox + x*k, h - oy - y*k)."""
    w, h = size
    im = Image.new('L', (w * ss, h * ss), 0); d = ImageDraw.Draw(im)
    def tr(c): return [((ox + x * k) * ss, (h - oy - y * k) * ss) for x, y in c]
    for p in polys(g):
        d.polygon(tr(p.exterior.coords), fill=255)
        for i in p.interiors: d.polygon(tr(i.coords), fill=0)
    return im.resize((w, h), Image.LANCZOS)


def paint(img, g, colour, ox=0.0, oy=0.0, k=1.0, alpha=1.0):
    """Paint geometry on an RGBA image in one flat colour."""
    m = mask(g, img.size, ox, oy, k)
    if alpha < 1.0: m = m.point(lambda v: int(v * alpha))
    img.paste(Image.new('RGBA', img.size, tuple(colour) + (255,)), (0, 0), m)
    return img


def svg(parts, path, pad=0.0):
    """parts: list of (geometry, '#hex'). Writes an SVG with y flipped."""
    allg = unary_union([g for g, _ in parts]); x0, y0, x1, y1 = allg.bounds
    x0 -= pad; y0 -= pad; x1 += pad; y1 += pad
    out = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %.2f %.2f">' % (x1 - x0, y1 - y0)]
    for g, col in parts:
        d = []
        for p in polys(g):
            for ring in [p.exterior] + list(p.interiors):
                c = list(ring.coords)
                d.append('M' + ' L'.join('%.2f %.2f' % (x - x0, y1 - y) for x, y in c[:-1]) + ' Z')
        out.append('<path fill="%s" fill-rule="evenodd" d="%s"/>' % (col, ' '.join(d)))
    out.append('</svg>')
    open(path, 'w').write('\n'.join(out))


def font_text(fontpath, text, rtl=True):
    """Shaped text as a list of (glyph name, geometry) in font units, laid out left to right as drawn."""
    import uharfbuzz as hb
    from fontTools.ttLib import TTFont
    from fontTools.pens.recordingPen import DecomposingRecordingPen
    from fontTools.pens.basePen import decomposeQuadraticSegment
    f = TTFont(fontpath); gs = f.getGlyphSet()
    face = hb.Face(hb.Blob.from_file_path(fontpath)); font = hb.Font(face)
    buf = hb.Buffer(); buf.add_str(text); buf.guess_segment_properties(); hb.shape(font, buf)
    out = []; x = 0
    for info, pos in zip(buf.glyph_infos, buf.glyph_positions):
        name = font.glyph_to_string(info.codepoint)
        pen = DecomposingRecordingPen(gs); gs[name].draw(pen)
        rings = []; cur = []
        def q(p0, p1, p2, n=10): return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0], (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]) for t in [i / n for i in range(1, n + 1)]]
        def c3(p0, p1, p2, p3, n=12): return [((1 - t) ** 3 * p0[0] + 3 * (1 - t) ** 2 * t * p1[0] + 3 * (1 - t) * t * t * p2[0] + t ** 3 * p3[0], (1 - t) ** 3 * p0[1] + 3 * (1 - t) ** 2 * t * p1[1] + 3 * (1 - t) * t * t * p2[1] + t ** 3 * p3[1]) for t in [i / n for i in range(1, n + 1)]]
        for op, args in pen.value:
            if op == 'moveTo': cur = [args[0]]
            elif op == 'lineTo': cur.append(args[0])
            elif op == 'qCurveTo':
                if args[-1] is None:   # closed quadratic contour without on-curve points
                    pts = list(args[:-1]); start = ((pts[-1][0] + pts[0][0]) / 2, (pts[-1][1] + pts[0][1]) / 2); cur = [start]; args = tuple(pts) + (start,)
                for p1, p2 in decomposeQuadraticSegment(args): cur += q(cur[-1], p1, p2)
            elif op == 'curveTo': cur += c3(cur[-1], *args)
            elif op in ('closePath', 'endPath'):
                if len(cur) > 2: rings.append(cur)
                cur = []
        g = Polygon()
        for r in rings:
            p = Polygon(r).buffer(0)
            g = g.symmetric_difference(p)
        g = affinity.translate(g, x + pos.x_offset, pos.y_offset)
        out.append((name, g)); x += pos.x_advance
    return out
