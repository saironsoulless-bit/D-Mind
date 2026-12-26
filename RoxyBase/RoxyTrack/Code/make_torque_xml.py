"""make_torque_xml.py — position → torque actuators (приказ 12-26 (4), вариант 2).

roxy_track_v3_pos.xml: <position ... kp kv ctrlrange forcerange/> 48 шт
→ roxy_track_v3_torque.xml: <motor name=act_X joint=X gear="1" ctrlrange="-F F" forcelimited forcerange="-F F"/>
   action = момент в Нм (лимит 750/450/250/60/350 — тот же forcerange, что у position).
Сама модель (масса, инерции, геометрия, подошвы, контакты) не меняется — только тип актуатора.
"""
import re, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'roxy_track_v3_pos.xml')
DST = os.path.join(HERE, 'roxy_track_v3_torque.xml')


def main():
    s = open(SRC, encoding='utf-8').read()
    pat = re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="([^"]+)" kp="[^"]+" kv="[^"]+" '
                     r'ctrlrange="[^"]+" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')

    def repl(m):
        nm, joint, fr = m.group(1), m.group(2), m.group(3)
        return ('<motor name="act_%s" joint="%s" gear="1" ctrlrange="%s" ctrllimited="true" '
                'forcelimited="true" forcerange="%s"/>' % (nm, joint, fr, fr))

    s2, n = pat.subn(repl, s)
    print('replaced', n, 'position actuators ->', 'remaining <position:', '<position' in s2, '| motors:', s2.count('<motor'))
    open(DST, 'w', encoding='utf-8').write(s2)
    print('wrote', DST, len(s2))


if __name__ == '__main__':
    main()
