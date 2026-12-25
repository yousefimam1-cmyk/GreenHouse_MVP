#!/usr/bin/env python3
"""Shop and storage icons in the style of make_ui_kit.py (flat white, grey second tone, 128 px, tinted at runtime).
Drawn here from scratch: no outside art. Needs rsvg-convert. Adds the names to Resources/UI/kit_manifest.json.
Usage: python3 Branding/make_shop_icons.py"""
import json, os, re, subprocess, uuid
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'UI')
G = 'fill="#a8a8a8"'
def p(d, a=''): return f'<path d="{d}" {a}/>'
def r(x, y, w, h, rx=0, a=''): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" {a}/>'
def c(x, y, rad, a=''): return f'<circle cx="{x}" cy="{y}" r="{rad}" {a}/>'
def e(x, y, a1, b1, a=''): return f'<ellipse cx="{x}" cy="{y}" rx="{a1}" ry="{b1}" {a}/>'
def l(d, w=6, col='#fff'): return f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>'
def t(s, x, y, size): return f'<text x="{x}" y="{y}" font-family="DejaVu Sans" font-weight="bold" font-size="{size}" text-anchor="middle">{s}</text>'
SACK = p('M34 34 Q64 24 94 34 L90 44 Q106 74 98 112 Q64 120 30 112 Q22 74 38 44Z') + r(36, 22, 56, 10, 5, G)
def sack(s): return SACK, t(s, 64, 92, 40 if len(s) == 1 else 30 if len(s) == 2 else 24)
LEAF = 'M0 -26 C20 -14 20 12 0 26 C-20 12 -20 -14 0 -26Z'
def leaf(x, y, rot, s=1, a=''): return f'<path d="{LEAF}" transform="translate({x} {y}) rotate({rot}) scale({s})" {a}/>'
SPRAY = r(44, 52, 44, 62, 8) + r(56, 36, 20, 18) + p('M40 16 H82 V38 H52 L48 28 H40Z') + p('M56 38 L46 52 L52 54 L62 40Z')
def tree(fruit): return r(58, 78, 12, 38, 2, G) + c(64, 46, 34) + c(38, 58, 20) + c(90, 58, 20), fruit
I = {
 'pesticide': (SPRAY + c(26, 18, 4, G) + c(18, 28, 4, G) + c(26, 36, 4, G), e(66, 84, 11, 15) + l('M50 74 L82 94 M50 94 L82 74', 4, '#000')),
 'herbicide': (SPRAY + c(26, 18, 4, G) + c(18, 28, 4, G) + c(26, 36, 4, G), l('M66 104 V78 M66 92 L54 80 M66 88 L78 76', 6, '#000')),
 'neem': (SPRAY + c(26, 18, 4, G) + c(18, 28, 4, G) + c(26, 36, 4, G), leaf(66, 84, 30, .85)),
 'medicine': (r(38, 40, 52, 74, 10) + r(46, 16, 36, 18, 4, G), r(57, 58, 14, 40) + r(44, 71, 40, 14)),
 'canopy': (p('M12 56 L64 20 L116 56Z') + r(18, 56, 8, 58) + r(102, 56, 8, 58) + p('M12 60 H116 V70 L105 78 L94 70 L83 78 L72 70 L61 78 L50 70 L39 78 L28 70 L17 78 L12 72Z', G), ''),
 'fan': (''.join(f'<path d="M64 60 C44 48 48 18 68 16 C82 26 76 48 64 60Z" transform="rotate({a} 64 60)"/>' for a in (0, 120, 240)) + r(60, 96, 8, 18) + r(40, 112, 48, 8, 4, G), c(64, 60, 7)),
 'weight': (p('M34 48 H94 L108 112 H20Z') + p('M46 48 V36 A18 18 0 0 1 82 36 V48 H72 V38 A8 8 0 0 0 56 38 V48Z', G), t('KG', 64, 96, 30)),
 'lab': (p('M50 14 H78 V22 H74 V50 L104 104 Q108 116 94 116 H34 Q20 116 24 104 L54 50 V22 H50Z'), p('M50 70 H78 L90 92 H38Z') + c(58, 104, 0)),
 'sack_n': sack('N'), 'sack_p': sack('P'), 'sack_k': sack('K'), 'sack_s': sack('S'), 'sack_ca': sack('Ca'), 'sack_lime': sack('CaO'), 'sack_npk': sack('NPK'),
 'flour': (SACK, l('M64 104 V58', 5, '#000') + leaf(52, 78, -40, .4) + leaf(76, 78, 40, .4) + leaf(52, 94, -40, .4) + leaf(76, 94, 40, .4) + leaf(64, 58, 0, .45)),
 'compost': (p('M10 112 Q30 66 64 62 Q98 66 118 112Z') + leaf(56, 42, -35, .9) + leaf(80, 38, 35, .75, G), c(44, 94, 4) + c(66, 84, 4) + c(84, 100, 4) + c(62, 104, 4)),
 'manure': (p('M14 112 Q10 92 32 90 Q28 72 48 70 Q46 52 62 48 Q58 36 70 24 Q74 42 82 50 Q90 60 82 70 Q102 74 98 90 Q118 92 114 112Z'), l('M38 91 H86 M52 71 H76', 4, '#000')),
 'straw': (r(14, 44, 100, 62, 8), l('M40 44 V106 M88 44 V106', 6, '#000') + l('M52 58 H76 M50 74 H70 M58 90 H78 M20 62 H30 M98 84 H108 M20 88 H28 M98 60 H106', 4, '#000')),
 'ladybug': (e(64, 70, 38, 42) + p('M40 36 A26 24 0 0 1 88 36Z', G) + l('M52 18 L44 8 M76 18 L84 8', 5), l('M64 34 V112', 5, '#000') + c(46, 60, 7) + c(82, 60, 7) + c(44, 86, 7) + c(84, 86, 7)),
 'trap': (r(34, 34, 60, 78, 8) + r(26, 24, 76, 12, 4, G) + l('M64 24 V8', 5), e(64, 72, 14, 20) + l('M64 50 V40 M50 64 L42 56 M78 64 L86 56 M50 84 L42 94 M78 84 L86 94', 4, '#000')),
 'olive': (l('M18 104 Q64 84 108 22', 6) + leaf(42, 72, -70, .9) + leaf(70, 50, -60, .9) + leaf(66, 100, 60, .8) + e(94, 74, 13, 17, G) + e(76, 78, 0, 0), ''),
 'pomegranate': (c(64, 72, 42) + p('M48 34 L44 12 L56 22 L64 10 L72 22 L84 12 L80 34Z', G), p('M64 54 Q90 60 84 92 Q64 102 50 84 Q46 62 64 54Z') ),
 'grape': (''.join(c(x, y, 12) for x, y in ((40, 48), (64, 48), (88, 48), (52, 68), (76, 68), (64, 88), (64, 108))) + l('M64 34 V14', 6) + leaf(86, 22, 70, .8, G), ''),
 'lemon': (p('M16 66 Q30 26 70 28 Q96 30 104 52 L116 60 L106 74 Q96 104 62 104 Q28 102 16 66Z') + leaf(84, 18, 60, .8, G), l('M34 60 Q44 44 62 42', 5, '#000')),
 'rod': (l('M20 114 L96 14', 7) + l('M96 14 Q116 40 108 78', 3) + p('M108 78 q-2 14 -12 10', 'fill="none" stroke="#a8a8a8" stroke-width="5" stroke-linecap="round"'), ''),
 'rod_reel': (l('M20 114 L96 14', 7) + l('M96 14 Q116 40 108 78', 3) + c(58, 82, 15, G) + l('M58 82 L74 96', 5) + p('M108 78 q-2 14 -12 10', 'fill="none" stroke="#a8a8a8" stroke-width="5" stroke-linecap="round"'), c(58, 82, 5)),
 'worm': (l('M20 92 Q32 60 48 82 T76 72 Q92 44 106 40', 15) + c(108, 38, 9), c(110, 36, 3) + l('M36 66 L32 80 M60 82 L56 94 M80 58 L88 66', 3, '#000')),
 'shrimp': (p('M98 24 Q30 14 24 66 Q24 106 70 110 L78 96 Q50 92 52 70 Q56 52 98 54 Q112 40 98 24Z') + p('M70 110 L92 118 L88 104 L98 94 L78 96Z', G) + l('M98 30 Q112 18 118 34', 3), c(88, 36, 4) + l('M44 44 L58 58 M30 64 L50 68 M36 90 L54 82', 4, '#000')),
 'crate': (r(16, 50, 96, 60, 6) + ''.join(c(x, 44, 12, G) for x in (36, 60, 84, 98)), l('M18 70 H110 M18 90 H110', 4, '#000')),
 'mill': (p('M46 116 L52 50 H76 L82 116Z') + ''.join(f'<path d="M61 46 H67 L72 8 H56Z" transform="rotate({a} 64 46)" {G if a%180 else ""}/>' for a in (45, 135, 225, 315)), c(64, 46, 5) + r(57, 94, 14, 22, 7)),
 'juice': (p('M36 38 H92 L84 116 H44Z') + l('M70 38 L82 10 H98', 6) + c(96, 38, 16, G), p('M44 56 H84 L82 72 H46Z')),
 'oil': (p('M52 10 H76 V34 Q96 48 94 70 V108 Q94 116 86 116 H42 Q34 116 34 108 V70 Q32 48 52 34Z'), p('M64 62 Q80 84 64 100 Q48 84 64 62Z')),
 'can': (r(28, 22, 72, 92, 6) + e(64, 22, 36, 9, G), r(28, 46, 72, 5) + r(28, 92, 72, 5) + c(64, 72, 14) + p('M56 58 L64 64 L72 58', '')),
 'tent': (p('M64 14 L118 72 H10Z') + p('M16 76 H112 V114 H82 L64 84 L46 114 H16Z') + l('M64 14 V4', 4), l('M64 22 L42 70 M64 22 L86 70', 5, '#000')),
 'lantern': (r(42, 40, 44, 60, 8) + p('M38 40 L50 24 H78 L90 40Z', G) + r(36, 100, 56, 12, 4) + l('M54 22 A10 10 0 0 1 74 22', 5), p('M64 50 Q82 74 64 92 Q46 74 64 50Z')),
 'fence': (''.join(p(f'M{x} 114 V44 L{x+9} 30 L{x+18} 44 V114Z') for x in (12, 41, 70, 99)) + r(6, 56, 116, 9, 3, G) + r(6, 88, 116, 9, 3, G), ''),
 'flowerpot': (p('M34 72 H94 L86 116 H42Z') + r(28, 62, 72, 12, 3, G) + l('M64 62 V34', 5) + ''.join(c(64 + x, 26 + y, 9) for x, y in ((0, -14), (13, -4), (8, 11), (-8, 11), (-13, -4))), c(64, 26, 6)),
 'jar': (p('M48 14 H80 V24 Q74 32 82 42 Q106 58 98 86 Q90 116 64 116 Q38 116 30 86 Q22 58 46 42 Q54 32 48 24Z'), l('M34 66 Q64 76 94 66 M32 82 Q64 92 96 82', 4, '#000')),
 'bench': (r(12, 62, 104, 12, 3) + r(12, 30, 104, 9, 3, G) + r(12, 44, 104, 9, 3, G) + r(18, 30, 8, 82) + r(102, 30, 8, 82), ''),
 'rose': (c(64, 40, 28) + l('M64 68 V116', 6) + leaf(84, 90, 60, .8, G) + leaf(46, 98, -60, .7, G), l('M64 40 q8 -10 14 0 q-2 16 -18 14 q-16 -6 -8 -24 q14 -14 30 0', 4, '#000')),
 'fountain': (p('M10 88 H118 Q114 116 88 116 H40 Q14 116 10 88Z') + r(58, 46, 12, 42, 0, G) + p('M34 44 H94 Q88 60 64 60 Q40 60 34 44Z') + l('M64 38 V14 M58 26 Q42 16 36 34 M70 26 Q86 16 92 34', 5), ''),
 'arch': (p('M22 116 V56 A42 42 0 0 1 106 56 V116Z'), p('M42 116 V60 A22 22 0 0 1 86 60 V116Z') + ''.join(p(f'M{x} {y} l6 6 l-6 6 l-6 -6Z') for x, y in ((32, 66), (32, 88), (96, 66), (96, 88), (64, 22)))),
 'flower_arch': (l('M24 116 V60 A40 40 0 0 1 104 60 V116', 8) + ''.join(c(x, y, 11, G if i % 2 else '') for i, (x, y) in enumerate(((24, 92), (24, 64), (36, 38), (64, 22), (92, 38), (104, 64), (104, 92)))), ''.join(c(x, y, 4) for x, y in ((24, 92), (24, 64), (36, 38), (64, 22), (92, 38), (104, 64), (104, 92)))),
 'crescent': (p('M80 14 A50 50 0 1 0 112 84 A42 42 0 1 1 80 14Z') + p('M94 30 l5 11 l12 1 l-9 8 l3 12 l-11 -6 l-11 6 l3 -12 l-9 -8 l12 -1Z', G), ''),
 'turbine': (p('M60 48 L56 118 H72 L68 48Z', G) + ''.join(f'<path d="M64 46 C56 34 58 14 64 2 C70 14 72 34 64 46Z" transform="rotate({a} 64 46)"/>' for a in (0, 120, 240)) + c(64, 46, 7), c(64, 46, 3)),
 'biogas': (p('M14 112 V84 A50 44 0 0 1 114 84 V112Z') + p('M64 4 Q84 22 74 34 Q64 42 54 34 Q46 22 64 4Z', G), l('M14 88 H114', 5, '#000') + c(64, 66, 7)),
 'generator': (r(12, 40, 104, 62, 8) + r(24, 102, 14, 12, 2, G) + r(90, 102, 14, 12, 2, G) + r(84, 22, 10, 18, 2, G), p('M50 48 L34 74 H48 L42 94 L64 66 H50Z') + l('M80 58 H104 M80 72 H104 M80 86 H104', 5, '#000')),
 'watertank': (r(26, 30, 76, 72, 8) + e(64, 30, 38, 10, G) + r(32, 102, 10, 14) + r(86, 102, 10, 14), p('M64 48 Q84 74 64 88 Q44 74 64 48Z')),
 'tanker': (r(8, 38, 74, 46, 20) + p('M86 50 H104 L118 68 V92 H86Z') + r(8, 86, 110, 8, 2, G) + c(30, 100, 13) + c(56, 100, 13) + c(100, 100, 13), c(30, 100, 5) + c(56, 100, 5) + c(100, 100, 5) + p('M46 46 Q58 62 46 72 Q34 62 46 46Z') + p('M92 56 H102 L110 68 H92Z')),
 'pipe': (p('M8 38 H60 Q84 38 84 62 V78 H60 V66 Q60 62 56 62 H8Z') + r(2, 32, 12, 36, 3, G) + r(54, 76, 36, 12, 3, G) + p('M72 92 Q86 108 72 118 Q58 108 72 92Z'), ''),
 'pigeon': (p('M20 58 L34 44 Q38 26 54 28 Q70 30 72 50 Q100 54 118 84 L92 86 Q82 104 58 102 Q34 98 34 62Z') + l('M56 102 V116 M70 100 V116', 5) + p('M66 60 Q90 62 100 80 Q74 88 66 60Z', G), c(50, 42, 4)),
 'cheese': (p('M10 72 L92 28 Q116 40 118 72Z') + r(10, 76, 108, 34, 4), c(40, 92, 8) + c(76, 96, 6) + c(98, 88, 5) + c(78, 56, 7)),
 'honey': (r(28, 38, 72, 76, 14) + r(34, 18, 60, 16, 4, G), p('M64 54 L82 64 V86 L64 96 L46 86 V64Z')),
 'wool': (c(64, 66, 44), l('M26 56 Q64 30 102 56 M22 74 Q64 46 106 74 M34 94 Q64 66 94 94', 5, '#000')),
 'truffle': (p('M24 74 Q18 44 46 40 Q58 22 80 34 Q110 40 104 72 Q104 104 70 102 Q34 108 24 74Z') + p('M10 104 H118 V112 H10Z', G), c(50, 62, 5) + c(74, 54, 4) + c(84, 76, 5) + c(60, 84, 4)),
 'lavender': (l('M64 116 V60 M64 116 Q44 96 36 66 M64 116 Q84 96 92 66', 4, '#a8a8a8') + ''.join(e(x + d, y + i * 11, 6, 8) for x, y in ((64, 12), (34, 30), (94, 30)) for i in range(4) for d in (-6, 6)), ''),
 'feed': (r(14, 34, 100, 50, 25) + c(34, 59, 25, G) + r(8, 88, 112, 8, 3) + l('M86 40 V78 M66 38 V80', 0), c(34, 59, 14) + c(34, 59, 0) + l('M70 36 V82 M94 38 V80', 5, '#000')),
 'log': (r(10, 62, 92, 34, 6) + e(102, 79, 12, 17, G) + r(26, 26, 80, 34, 6) + e(106, 43, 12, 17, G), c(102, 79, 5) + c(106, 43, 5) + l('M22 74 H70 M34 86 H84 M40 38 H86', 4, '#000')),
 'plank': (''.join(p(f'M{14+i*4} {28+i*28} L{104+i*4} {18+i*28} V{38+i*28} L{14+i*4} {48+i*28}Z', G if i % 2 else '') for i in range(3)), ''.join(c(24 + i*4, 38 + i*28, 3) + c(96 + i*4, 30 + i*28, 3) for i in range(3))),
 'stone': (p('M12 104 L24 66 L50 56 L70 76 L66 106Z') + p('M58 52 L78 26 L104 34 L116 66 L112 106 L74 106 L78 72Z', G), l('M30 74 L46 68 M84 42 L98 46', 4, '#000')),
 'brick': (r(10, 78, 50, 26, 3) + r(66, 78, 50, 26, 3) + r(38, 46, 50, 26, 3, G) + r(10, 46, 22, 26, 3) + r(94, 46, 22, 26, 3) + r(66, 14, 50, 26, 3) + r(10, 14, 50, 26, 3), ''),
 'rope': (''.join(f'<ellipse cx="64" cy="{44+i*14}" rx="42" ry="16" fill="none" stroke="{"#fff" if i%2 else "#a8a8a8"}" stroke-width="10"/>' for i in range(4)) + l('M100 88 Q118 92 112 114', 9), ''),
 'ingot': (p('M22 98 L34 70 H70 L82 98Z') + p('M56 98 L68 70 H104 L116 98Z', G) + p('M38 62 L50 34 H86 L98 62Z'), l('M52 44 H84', 5, '#000')),
 'axe': (p('M56 18 L66 14 L84 112 L72 116Z', G) + p('M58 16 Q92 4 112 26 Q98 36 100 58 Q84 46 64 50Z'), l('M100 24 Q92 34 94 46', 4, '#000')),
 'pick': (p('M58 30 H70 L74 118 H54Z', G) + p('M8 54 Q30 14 64 14 Q98 14 120 54 Q92 34 64 34 Q36 34 8 54Z'), ''),
 'sickle': (p('M70 12 Q118 26 112 70 Q104 100 62 92 Q92 84 92 58 Q92 32 70 12Z') + f'<rect x="20" y="80" width="50" height="14" rx="7" transform="rotate(38 45 87)" {G}/>' , ''),
 'shovel': (r(58, 22, 12, 56, 2, G) + r(44, 10, 40, 14, 6) + p('M40 74 H88 V96 Q84 114 64 122 Q44 114 40 96Z'), l('M64 84 V108', 5, '#000')),
 'bucket': (p('M24 46 H104 L92 116 H36Z') + e(64, 46, 40, 10, G) + p('M26 44 A38 34 0 0 1 102 44', 'fill="none" stroke="#fff" stroke-width="6"'), l('M36 74 H92', 5, '#000')),
 'basket': (p('M16 58 H112 L98 112 H30Z') + p('M30 56 A34 40 0 0 1 98 56', 'fill="none" stroke="#a8a8a8" stroke-width="9"'), l('M24 76 H104 M28 94 H100 M44 60 L50 110 M64 60 V110 M84 60 L78 110', 4, '#000')),
 'cloth': (r(20, 30, 88, 70, 6) + p('M20 90 H108 V106 Q98 116 86 106 Q75 98 64 106 Q53 116 42 106 Q30 98 20 106Z', G), l('M32 48 H96 M32 58 H96', 5, '#000') + ''.join(p(f'M{x} 72 l7 8 l-7 8 l-7 -8Z') for x in (42, 64, 86))),
 'coffee_pot': (p('M46 34 H84 L78 58 Q104 82 92 116 H38 Q26 82 52 58Z') + p('M64 8 L82 32 H48Z', G) + p('M46 40 Q22 34 10 18 Q14 48 48 58Z') + p('M84 44 Q116 44 108 74 Q104 90 92 94', 'fill="none" stroke="#fff" stroke-width="8"'), l('M44 86 H86', 4, '#000')),
 'bread': (e(64, 72, 54, 34) + e(64, 62, 44, 24, G), c(46, 60, 4) + c(66, 52, 5) + c(84, 64, 4) + c(60, 72, 4)),
 'bowl': (p('M10 62 H118 Q114 102 82 110 V116 H46 V110 Q14 102 10 62Z') + p('M22 58 Q30 32 52 40 Q64 20 80 38 Q104 32 106 58Z', G), l('M30 80 H98', 4, '#000')),
 'cup': (p('M30 50 H92 L82 110 H40Z') + p('M90 60 Q116 58 108 80 Q102 92 86 90', 'fill="none" stroke="#fff" stroke-width="8"') + l('M48 38 Q40 26 50 14 M70 38 Q62 26 72 14', 5, '#a8a8a8'), r(38, 60, 46, 8, 3)),
}
def main():
    names = []
    for name, (fg, cut) in I.items():
        cut = cut.replace('fill="#a8a8a8"', '')
        svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><mask id="m" maskUnits="userSpaceOnUse" x="0" y="0" width="128" height="128"><rect width="128" height="128" fill="#fff"/><g fill="#000">{cut}</g></mask><g fill="#fff" mask="url(#m)">{fg}</g></svg>'''
        out = os.path.join(ROOT, 'Icons', f'shop_{name}.png')
        subprocess.run(['rsvg-convert', '-w', '128', '-h', '128', '-o', out], input=svg.encode(), check=True)
        if not os.path.exists(out + '.meta'):
            meta = open(os.path.join(ROOT, 'Icons', 'star.png.meta')).read()
            open(out + '.meta', 'w').write(re.sub(r'guid: \w+', 'guid: ' + uuid.uuid5(uuid.NAMESPACE_URL, 'mazraa/shop_' + name).hex, meta, count=1))
        names.append('shop_' + name)
    mp = os.path.join(ROOT, 'kit_manifest.json')
    m = json.load(open(mp)); m['icons'] = sorted(set(m['icons']) | set(names)); json.dump(m, open(mp, 'w'), indent=1)
    print(len(names), 'icons')
if __name__ == '__main__': main()
