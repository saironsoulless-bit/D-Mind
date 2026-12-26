import re, sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
s = open(os.path.join(HERE, 'roxy_track_v3_pos.xml'), encoding='utf-8').read()
pat = re.compile(r'<position name="act_([A-Za-z0-9_]+)" joint="([^"]+)" kp="([^"]+)" kv="([^"]+)" ctrlrange="([^"]+)" ctrllimited="true" forcelimited="true" forcerange="([^"]+)"/>')
ms = list(pat.finditer(s))
print('acts', len(ms))
for m in ms[:3] + ms[32:36] + ms[35:37]:
    print(m.group(1), 'kp', m.group(3), 'kv', m.group(4), 'fr', m.group(6))
