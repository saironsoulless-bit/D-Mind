import numpy as np, math, re, json
src=open('validate_hips.py',encoding='utf-8-sig').read(); head=src.split("print('anim',an.name)")[0]
ns={}; exec(head,ns)
qmul,qinv,qnorm,slerp=ns['qmul'],ns['qinv'],ns['qnorm'],ns['slerp']
g,tgt,an=ns['g'],ns['tgt'],ns['an']; parent=ns['parent']; restq=ns['restq']; sample_clip=ns['sample_clip']; read_acc=ns['read_acc']
frame,chans=sample_clip(an)
rw={}
def wr(i):
    if i in rw: return rw[i]
    q=restq[i]
    if i in parent: q=qmul(wr(parent[i]),q)
    rw[i]=qnorm(q); return rw[i]
for i in range(len(g.nodes)): wr(i)
# load W asset
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
curves={}
for b in t.split('  - curve:')[1:]:
    pm=re.search(r'\n    path: ([^\n]+)',b)
    if not pm: continue
    vals=np.array([list(map(float,x)) for x in re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}',b)])
    curves[pm.group(1)]=vals
print('curves',len(curves),'keys',len(curves['Armature/Hips']))
# candidate G rotations: G * delta_gltf * G^-1 after coordinate conversion? delta in raw glTF: convert to unity via xflip first perhaps. angles first
def qaxis(q):
    q=qnorm(q); q=q if q[3]>=0 else -q; s=math.sqrt(max(0,1-q[3]*q[3])); return q[:3]/s if s>1e-9 else np.zeros(3), 2*math.degrees(math.acos(min(1,q[3])))
def dist(a,b): return 2*math.degrees(math.acos(min(1,abs(float(np.dot(qnorm(a),qnorm(b)))))))
Gx90=np.array([math.sin(math.pi/4),0,0,math.cos(math.pi/4)])
Gx90i=np.array([-math.sin(math.pi/4),0,0,math.cos(math.pi/4)])
hi=[i for i,n in enumerate(g.nodes) if n.name=='Root_jnt_03_8'][0]
hips_t=tgt['Armature/Hips']; arm=tgt['Armature']
vals=curves['Armature/Hips']
for gname,G in [('Rx+90',Gx90),('Rx-90',Gx90i),('id',np.array([0.,0,0,1]))]:
    errs=[]
    for k in range(len(vals)):
        ts=k/30
        fw=frame(ts)
        delta=qmul(fw[hi],qinv(rw[hi]))
        du=qmul(qmul(G,delta),qinv(G))
        ww=qmul(du,hips_t['Rw']); local=qnorm(qmul(qinv(arm['Rw']),ww))
        errs.append(dist(local,vals[k]))
    print(gname,'Hips max err',max(errs),'first',errs[:3])
