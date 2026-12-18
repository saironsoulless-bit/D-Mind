import json, numpy as np, pygltflib, re
sk=json.load(open('stage12_skeleton.json',encoding='utf-8'))
nodes=sk['nodes']
# fix paths: strip ROXY_MASTER/
for pid,n in nodes.items():
    n['path']=n['path'].replace('ROXY_MASTER/','',1)
print('has Body?', [n['path'] for n in nodes.values() if n['name']=='Body'])
print('Hips', [ (k,n['localRotation'],n['worldPosition']) for k,n in nodes.items() if n['name']=='Hips'])
def qmul(a,b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2, w1*y2-x1*z2+y1*w2+z1*x2, w1*z2+x1*y2-y1*x2+z1*w2, w1*w2-x1*x2-y1*y2-z1*z2])
def qinv(q): return np.array([-q[0],-q[1],-q[2],q[3]])/np.dot(q,q)
def qrot(q,v):
    q=np.array(q,float); v=np.array(v,float); r=q[3]*v+np.cross(q[:3],v); return v+2*np.cross(q[:3],r)
# target world rot rest from matrices
import math
def mat_to_quat(m):
    m=np.array(m); t=np.trace(m)
    if t>0:
        s=math.sqrt(t+1)*2; w=.25*s; x=(m[2,1]-m[1,2])/s; y=(m[0,2]-m[2,0])/s; z=(m[1,0]-m[0,1])/s
    else:
        i=np.argmax(np.diag(m)); j=(i+1)%3; k=(i+2)%3
        s=math.sqrt(1+m[i,i]-m[j,j]-m[k,k])*2
        x=[0,0,0]; x[0]=.25*s
        x[j]=(m[j,i]+m[i,j])/s; x[k]=(m[k,i]+m[i,k])/s; w=(m[k,j]-m[j,k])/s
        return np.array([x[0],x[1],x[2],w])
    return np.array([x,y,z,w])
for k,n in nodes.items():
    M=np.array(n['worldMatrix']); cols=M[:3,:3]/np.linalg.norm(M[:3,:3],axis=0)
    n['worldRotation']=mat_to_quat(cols).tolist(); n['_M']=cols
hips=[n for n in nodes.values() if n['name']=='Hips'][0]
print('target Hips world rot', np.round(hips['worldRotation'],5), 'local', np.round(hips['localRotation'],5))
# glb
g=pygltflib.GLTF2().load('roxanne_wolf.glb')
name2i={n.name:i for i,n in enumerate(g.nodes)}
def qn(n): return np.array(n.rotation or [0,0,0,1],float)
parent={}
for i,n in enumerate(g.nodes):
    for c in n.children or []: parent[c]=i
def wrot(i,loc=None):
    # loc optional override dict node index->quat
    q = qn(g.nodes[i]) if loc is None or i not in loc else loc[i]
    while i in parent:
        i=parent[i]; q=qmul(qn(g.nodes[i]) if loc is None or i not in loc else loc[i],q)  # parent world * child local
    return q/np.linalg.norm(q)
hi=name2i['Root_jnt_03_8']
print('glb hips path parents', hi, [g.nodes[i].name for i in [hi]+[parent.get(hi)]])
print('glb hips rest world rot', np.round(wrot(hi),5), 'local', np.round(qn(g.nodes[hi]),5))
# Compare target Hips rest world with GLB source rest after possible conversions
w0=wrot(hi)
for lab,C in [('id',np.array([1,1,1,1])),('xflip',np.array([1,-1,-1,1])),('yflip',np.array([-1,1,-1,1])),('zflip',np.array([-1,-1,1,1]))]:
    print(lab, np.round(w0*C,5), 'angle to target', 2*np.degrees(np.arccos(min(1,abs(np.dot(w0*C,hips['worldRotation']))))))
# inspect animation channels for PounceAntic and get Hips channel
for ai,a in enumerate(g.animations):
    if 'PounceAntic' in (a.name or '') and 'Loop' not in (a.name or ''):
        print('anim',ai,a.name)
        # which channels Hips
        for c in a.channels:
            if c.target.node==hi:
                s=a.samplers[c.target.path]; print('Hips channel',c.target.path,'sampler',s.interpolation if hasattr(s,'interpolation') else s, 'in counts', g.accessors[s.input].count)
        break
