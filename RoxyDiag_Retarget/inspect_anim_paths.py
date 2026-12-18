import re
a=r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\RuntimeBaked\R_Walking.anim"
t=open(a,encoding='utf-8',errors='replace').read()
paths=re.findall(r'^    path: (.+)$', t, re.M)
print('paths',len(paths),'unique',len(set(paths)))
print('first',paths[:5],'last',paths[-5:])
# missing from skeleton names
import json
nodes=json.load(open('stage12_skeleton_raw.json'))['nodes']
names={v['name'] for v in nodes.values()}
leaf=[p.split('/')[-1] for p in paths]
print('not in skeleton:',[x for x in leaf if x not in names])
print('skeleton not animated:',sorted(n for n in names if n not in leaf and n not in ('ROXY_MASTER',))[:30])
print('len',len(names))
# check frame count / keys number of a curve
print('keys count in first curve', t.count('        time: ' )//4)
