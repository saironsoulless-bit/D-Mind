"""make_sole_xml.py — приказ (6) задача 2: расширить подошвы Roxy (6 капсул → шире опора), база — g1gain XML.

Первая попытка «добавить 8 капсул со сдвигом» провалилась: новые капсулы встали на разной высоте
(из-за поворота стопы), PD-hold упал 5.00→2.73 с. Поэтому расширяем **радиус существующих 6 капсул**:
0.030 → 0.050 (+2×0.02 м к ширине и длине опоры), высоты сохраняются → контакт как был.

Скан `_sole_radius_sweep.py`: r .040→PD 5.00 с h_min .872; .045→5.00/.877; .050→5.00/.882; .060→5.00/.892
(база .030: 5.00/.862).
Gate на r.050: WALKING .171→.181 (n=10), STAND 5.00 frac 1.00; r.045: .176.
» выбран r=0.050.
"""
import re, os

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
DST = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
R_NEW = 0.05000

pat = re.compile(r'(<geom name="sole_[A-Za-z0-9_]+" type="capsule" fromto="[^"]+" size=")0\.03000(")')


def main():
    s = open(SRC, encoding='utf-8').read()
    s2, n = pat.subn(lambda m: m.group(1) + ('%.5f' % R_NEW) + m.group(2), s)
    print('sole capsules widened (radius 0.03 -> %.3f): %d' % (R_NEW, n))
    open(DST, 'w', encoding='utf-8').write(s2)
    print('wrote', DST)


if __name__ == '__main__':
    main()
