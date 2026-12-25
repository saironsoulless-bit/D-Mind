import re
s=open('_pick_distill_walk.py',encoding='utf-8').read()
s=s.replace("for x in ok[:8]: print('  ',x)","import collections\nprint(collections.Counter(x['clip'][-40:] for x in ok))\nmv=[x for x in ok if x['rdx']>=0.2]\nprint('moving-ref walk_ok:',len(mv))\nfor x in mv[:10]: print('  ',x)\njson.dump(dict(all_ok=ok,moving=mv,all=allrows),open(os.path.join(BC,'distill_walk_pick.json'),'w'),indent=1)")
open('_pick_distill_walk2.py','w',encoding='utf-8').write(s)
