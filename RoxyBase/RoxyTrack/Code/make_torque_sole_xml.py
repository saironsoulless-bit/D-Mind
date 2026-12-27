"""make_torque_sole_xml.py — torque-версия g1gain_sole (приказ 7 п.2): position→motor, gain 5°-PD как база."""
import re, os
HERE=os.path.dirname(os.path.abspath(__file__))
SRC=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
DST=os.path.join(HERE,'roxy_track_v3_torque_sole.xml')
s=open(SRC,encoding='utf-8').read()
pat=re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="([^"]+)" kp="([^"]+)" kv="([^"]+)" ctrlrange="([^"]+)" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')
def repl(m):
    nm,joint,kp,kv,cr,fr=m.group(1),m.group(2),m.group(3),m.group(4),m.group(5),m.group(6)
    return '<motor name="act_%s" joint="%s" gear="1" ctrlrange="%s" ctrllimited="true" forcelimited="true" forcerange="%s"/>'%(nm,joint,fr,fr)
s2,n=pat.subn(repl,s); open(DST,'w',encoding='utf-8').write(s2)
print('converted',n,'position->motor; wrote',DST)
