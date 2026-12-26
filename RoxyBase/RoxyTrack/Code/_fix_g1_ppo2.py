p='g1_ppo.py'; s=open(p,encoding='utf-8').read()
old="        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []\n        roll.reset()"
if old in s:
    s=s.replace(old,"        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []\n        roll.reset()")
else:
    i=s.index("roll.reset()\n        for st in range(args.rollout):")
    j=s.rfind("\n",0,i)
    print('context:',repr(s[j-120:i+20]))
open(p,'w',encoding='utf-8').write(s)
