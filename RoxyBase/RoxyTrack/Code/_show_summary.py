import re
s=open('eval_ramp.py',encoding='utf-8').read()
i=s.index('out["summary"] = {')
print(s[i:i+480])
