"""make_sweep_xmls.py — приказ (12) п.2: диагностический свип «что делает шаг дешёвым».

Три варианта от roxy_track_v3_g1gain_sole.xml (только диагностика, канон не меняется):
  sweep_mass05: масса ×0.5 (48.4 кг) — инерции ×0.5 (пропорционально массе, распределение то же)
  sweep_force2: forcerange ×2 (hip 1500, knee 900, ankle 500, toe 120, torso 700) — «сильнее мышцы»
  sweep_gain10: gain 5° → 10° (kp ×0.5, kv ×sqrt(0.5) — ζ=1)
"""
import re, os

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')


def scale_mass(s, k=0.5):
    def rep_in(m):
        head = m.group(1); mass = float(m.group(2))
        return '%smass="%.6f"%s' % (head, mass * k, m.group(3))
    # inertial mass and fullinertia values
    def line(m):
        t = m.group(0)
        t = re.sub(r'mass="([0-9.eE+\-]+)"', lambda mm: 'mass="%.6f"' % (float(mm.group(1)) * k), t)
        t = re.sub(r'fullinertia="([^"]+)"', lambda mm: 'fullinertia="%s"' % ' '.join('%.6e' % (float(x) * k) for x in mm.group(1).split()), t)
        return t
    return re.sub(r'<inertial [^>]*/>', line, s)


def scale_force(s, k=2.0):
    def rep(m):
        v = [float(x) for x in m.group(2).split()]
        return '%s%s"' % (m.group(1), ' '.join('%.3f' % (x * k) for x in v))
    return re.sub(r'(<position [^>]*forcerange=")([^"]+)"', rep, s)


def scale_gain(s, k=0.5):
    def rep(m):
        return '<position name="%s" joint="%s" kp="%.6f" kv="%.6f" ctrlrange="%s" ctrllimited="true" forcelimited="true" forcerange="%s"/>' % (
            m.group(1), m.group(2), float(m.group(3)) * k, float(m.group(4)) * (k ** 0.5), m.group(5), m.group(6))
    pat = re.compile(r'<position name="([^"]+)" joint="([^"]+)" kp="([^"]+)" kv="([^"]+)" ctrlrange="([^"]+)" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')
    return pat.sub(rep, s)


def main():
    s = open(SRC, encoding='utf-8').read()
    for name, fn in (('sweep_mass05', scale_mass), ('sweep_force2', scale_force), ('sweep_gain10', scale_gain)):
        out = fn(s)
        p = os.path.join(HERE, 'roxy_track_v3_%s.xml' % name)
        open(p, 'w', encoding='utf-8').write(out)
        print('wrote', p)


def make_scaleg1(s):
    """Диагностика 2 (приказ 16): масса ×0.3, forcerange ×2, gain 15° (kp ×1/3, kv ×sqrt(1/3))."""
    s = scale_mass(s, 0.3)
    s = scale_force(s, 2.0)
    s = scale_gain(s, 1.0 / 3.0)
    return s


if __name__ == '__main__':
    main()
    s0 = open(SRC, encoding='utf-8').read()
    out = make_scaleg1(s0)
    p = os.path.join(HERE, 'roxy_track_v3_scaleg1.xml')
    open(p, 'w', encoding='utf-8').write(out)
    print('wrote', p)
