"""make_g1gain_xml.py — приказ 12-26 (5): актуаторы Roxy по образцу G1.

roxy_track_v3_pos.xml (gain 500..254066, порог насыщения 0.006 рад = 0.34° у hip)
→ roxy_track_v3_g1gain.xml: kp_new = forcerange / (THRESH_RAD), kv_new = kv_old * sqrt(kp_new/kp_old)
  (сохраняем zeta=1.0: kv = 2*sqrt(kp*I), I = kp_old/wn_old², wn_old=200).

THRESH_RAD = 5° = 0.0873 рад для ВСЕХ суставов (G1: 0.1–0.28 рад; в приказе 5–15°, стойка держится при 5° и падает при 10°).
Тогда: hip kp = 750/0.0873 = 8594 (было 124602), knee 450/0.0873 = 5157 (было 37478),
ankle 250/0.0873 = 2865 (было 5081), toe 60/0.0873 = 687, torso 350/0.0873 = 4009.
forcrange сохраняется (750/450/250/60/350). Масса/геометрия/контакты не меняются.
"""
import re, os, math

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'roxy_track_v3_pos.xml')
DST = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
THRESH_DEG = 5.0
THRESH_RAD = math.radians(THRESH_DEG)

pat = re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="([^"]+)" kp="([^"]+)" kv="([^"]+)" '
                 r'ctrlrange="([^"]+)" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')


def main():
    s = open(SRC, encoding='utf-8').read()
    rows = []

    def repl(m):
        nm, joint, kp, kv, cr, fr = m.group(1), m.group(2), float(m.group(3)), float(m.group(4)), m.group(5), m.group(6)
        fmax = abs(float(fr.split()[1]))
        kp_new = fmax / THRESH_RAD
        kv_new = kv * math.sqrt(kp_new / kp)
        rows.append((nm, kp, kp_new, kv, kv_new, fmax, THRESH_DEG))
        return ('<position name="act_%s" joint="%s" kp="%.6f" kv="%.6f" ctrlrange="%s" ctrllimited="true" '
                'forcelimited="true" forcerange="%s"/>' % (nm, joint, kp_new, kv_new, cr, fr))

    s2, n = pat.subn(repl, s)
    print('replaced', n, 'actuators')
    open(DST, 'w', encoding='utf-8').write(s2)
    for nm, kp, kpn, kv, kvn, fmax, th in [r for r in rows if r[0] in
                                           ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X', 'Left_Toe_X', 'Spine_X', 'Left_leg_Z')]:
        print('%-14s kp %10.1f -> %8.1f | kv %9.2f -> %7.2f | fr %.0f | порог %.0f°' % (nm, kp, kpn, kv, kvn, fmax, th))
    print('wrote', DST, len(s2))


if __name__ == '__main__':
    main()
