import re
s=open('eval_ramp.py',encoding='utf-8').read()
i=s.index('STAND = '); print(s[i-200:i+200])
i=s.index('def eval_stand'); print('---'); print(s[i:i+1100])
