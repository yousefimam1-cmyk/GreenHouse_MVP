#!/usr/bin/env python3
"""patch_for_emulator.py in.apk out.apk: a copy for the emulator only. Android's ARM64 translator on x86_64 stops on the harmless
CPU hints SEVL and WFE (used in spin locks); real phones know them. Replaces them by NOP. The copy must be zipaligned and signed."""
import sys, zipfile
HINTS, NOP = (bytes.fromhex('bf2003d5'), bytes.fromhex('5f2003d5')), bytes.fromhex('1f2003d5')   # SEVL, WFE
with zipfile.ZipFile(sys.argv[1]) as a, zipfile.ZipFile(sys.argv[2], 'w') as b:
    for i in a.infolist():
        if i.filename.startswith('META-INF/') and i.filename.rsplit('.', 1)[-1] in ('SF', 'RSA', 'MF', 'DSA', 'EC'): continue
        d = a.read(i)
        if i.filename.endswith('.so'):
            d = bytearray(d); n = 0
            for h in HINTS:
                p = 0
                while (p := d.find(h, p)) >= 0:
                    if p % 4 == 0: d[p:p+4] = NOP; n += 1
                    p += 1
            print(i.filename, n, 'hints replaced'); d = bytes(d)
        z = zipfile.ZipInfo(i.filename, i.date_time); z.compress_type = i.compress_type; z.external_attr = i.external_attr
        b.writestr(z, d)
