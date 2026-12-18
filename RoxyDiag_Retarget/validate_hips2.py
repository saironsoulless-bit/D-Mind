import numpy as np, math, re
# Reuse validate script up to helper definitions by importing pieces is messy; just execute it mod namespace with a stop marker
src=open('validate_hips.py',encoding='utf-8-sig').read()
head=src.split("print('anim',an.name)")[0]
ns={}
exec(head,ns)
qmul,qinv,qnorm,slerp=ns['qmul'],ns['qinv'],ns['qnorm'],ns['slerp']
g,tgt,an=ns['g'],ns['tgt'],ns['an']
T=ns['sample_clip'](an)[0]
# use directly defined frame? head includes only defs, no frame. redo
frame,chans=ns['sample_clip'](an)
hi=[i for i,n in enumerate(g.nodes) if n.name=='Root_jnt_03_8'][0]
# rest world
parent=ns['parent']; restq=ns['restq']
rw={}
def wr(i):
    if i in rw: return rw[i]
    q=restq[i]
    if i in parent: q=qmul(wr(parent[i]),q)
    rw[i]=qnorm(q); return rw[i]
for i in range(len(g.nodes)): wr(i)
hips_t=tgt['Armature/Hips']; arm=tgt['Armature']
import re
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
for b in t.split('  - curve:')[1:]:
    pm=re.search(r'\n    path: ([^\n]+)',b)
    if pm and pm.group(1)=='Armature/Hips':
        vals=[list(map(float,x)) for x in re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}',b)]; break
import math
def qangle(q): return 2*math.degrees(math.acos(min(1,abs(float(q[3])))))
for k in [0,1,2,5,10]:
    ts=k/30.0
    fw=frame(ts)
    delta=qmul(fw[hi],qinv(rw[hi]))
    # expected target world = arm_world? arm not animated in W? check channels for Armature node
    ww=qmul(arm['Rw'], vals[k]) # Hips local * arm? world = parentworld * local
    delta_expected=qmul(ww,qinv(hips_t['Rw']))
    print('key',k,'t',round(ts,4),'src delta angle',round(qangle(delta),3),'asset delta angle',round(qangle(delta_expected),3),'difference deg',round(2*math.degrees(math.acos(min(1,abs(float(np.dot(qnorm(delta),qnorm(delta_expected))))))),3))
    print('   src delta',np.round(delta,4),'assetdelta',np.round(delta_expected,4))
# Compare raw Hips local animation with rest
print('armature is animated?', any(g.nodes[c.target.node].name=='Armature' for c in an.channels))
print('animated nodes including ancestors of hips:', [(g.nodes[c.target.node].name,c.target.path) for c in an.channels if g.nodes[c.target.node].name in ('GLTF_created_0_rootJoint','_rootJoint_6','C_World_jnt_02_7','Root_jnt_03_8','GLTF_created_0','RIG_Glamrock_Roxy_4')])
# check samplers time range
s=an.samplers[0]; print('first sampler times', ns['read_acc'](s.input)[:3].ravel(), ns['read_acc'](s.input)[-1].ravel(), 'count', len(ns['read_acc'](s.input)))



