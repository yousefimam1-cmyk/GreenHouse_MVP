"""Taxi version of our boxy sedan: roof sign and two liveries of our own (Delta village, Najd town)."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sedanclassic import *
import sedanclassic as S
def body(c):
    S.body(c); c.look('sign', (.90, .80, .50), 0, .4, 'paint2')
    def tp(V): V = V.copy(); V[:, 1] *= 1 - .35 * (V[:, 2] / .13 + .5); V[:, 0] *= 1 - .10 * (V[:, 2] / .13 + .5); return V
    c.box((0, -.02, 1.502), (.46, .17, .13), 'sign', r=.018, fn=tp, name='sign', lod=1, den=1.6); c.box((0, -.02, 1.430), (.40, .13, .03), 'black', r=.008, name='signb', lod=0)
def sign(d):
    m = d['part']('sign') & d['look']('sign')
    for f in (1, -1): rear_text(d, m & (d['nrm'][..., 1] * f > .5), 'أجرة  TAXI', 1.498, .085, (.10, .12, .12), face=f)
def delta(d): art_delta(d); sign(d)
def najd(d): art_najd(d); sign(d)
def main(mode, views=(), **k):
    from carsb_out import build
    build('TaxiSedan', body, wheels=WHEELS, quick=mode == 'quick', **k, wear=dict(region='delta', dust=.6, mud=.4, rust=.4, bleach=.3, wheels=[(FY, R), (RY, R)]),
          variants=[('', delta, {}, {}), ('Najd', najd, {}, dict(region='najd', mud=.1, rust=.15, bleach=.3, dust=.6))],
          info=dict(maker='Madarik Cars', makerAr='مدارك للسيارات', model='S-4 Taxi', modelAr='س-4 أجرة', seats=5, massEmptyKg=1035, massFullKg=1490),
          anchors=dict(Driver=(-.36, -.08, .54), CabCam=(-.36, -.13, 1.14), Exit=(-1.45, .2, 0), Exhaust=(.45, -2.20, .265), Hitch=(0, -2.2, .38)), cols=[('Body', (0, 0, .58), (1.68, 4.34, .68)), ('Cab', (0, -.32, 1.16), (1.36, 1.9, .52))])
    return dict(id='TaxiSedan', L=LEN, W=1.70, zc=ZC)
if __name__ == '__main__': from carsb_out import run; run(main)
