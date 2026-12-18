import json, numpy as np, pygltflib, re, math
from collections import Counter

def qmul(a,b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2, w1*y2-x1*z2+y1*w2+z1*x2, w1*z2+x1*y2-y1*x2+z1*w2, w1*w2-x1*x2-y1*y2-z1*z2])
def qinv(q): q=np.array(q,float); return np.array([-q[0],-q[1],-q[2],q[3]])/np.dot(q,q)
def qnorm(q): return q/np.linalg.norm(q)
def slerp(a,b,t):
    a=qnorm(np.array(a,float)); b=qnorm(np.array(b,float)); d=np.dot(a,b)
    if d<0: b=-b; d=-d
    if d>0.9995: return qnorm(a+(b-a)*t)
    th=math.acos(d); return (math.sin((1-t)*th)*a+math.sin(t*th)*b)/math.sin(th)
def qmat(q):
    x,y,z,w=q
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def matq(m):
    m=np.array(m); t=np.trace(m)
    if t>0:
        s=math.sqrt(t+1)*2; w=.25*s; return qnorm(np.array([(m[2,1]-m[1,2])/s,(m[0,2]-m[2,0])/s,(m[1,0]-m[0,1])/s,w]))
    i=int(np.argmax(np.diag(m))); j=(i+1)%3; k=(i+2)%3
    s=math.sqrt(1+m[i,i]-m[j,j]-m[k,k])*2
    x=[0,0,0]; x[i]=.25*s; x[j]=(m[j,i]+m[i,j])/s; x[k]=(m[k,i]+m[i,k])/s; w=(m[k,j]-m[j,k])/s
    return qnorm(np.array([x[0],x[1],x[2],w]))

sk=json.load(open('stage12_skeleton.json',encoding='utf-8'))
_pn={n['name']:k for k,n in sk['nodes'].items()}
tgt={k:dict(n,path=k,parent_path=_pn.get(n['parent'])) for k,n in sk['nodes'].items()}
for n in tgt.values():
    n['Rw']=qnorm(np.array(n['worldRotation'],float)); n['children']=[]
for p,n in tgt.items():
    if n['parent_path']:
        pp=n['parent_path'].replace('ROXY_MASTER/','',1)
        if pp in tgt: tgt[pp]['children'].append(p)
g=pygltflib.GLTF2().load('roxanne_wolf.glb')
blob=g.binary_blob()
def read_acc(i):
    a=g.accessors[i]; bv=g.bufferViews[a.bufferView]
    dt={5126:np.float32,5123:np.uint16,5125:np.uint32,5121:np.uint8,5122:np.int16,5120:np.int8}[a.componentType]
    ncomp={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a.type]
    off=(bv.byteOffset or 0)+(a.byteOffset or 0); stride=bv.byteStride or (np.dtype(dt).itemsize*ncomp)
    raw=np.frombuffer(blob,dtype=np.uint8,count=stride*(a.count-1)+np.dtype(dt).itemsize*ncomp,offset=off)
    idx=np.arange(a.count)*stride
    out=np.empty((a.count,ncomp),dtype=dt)
    for j in range(ncomp):
        out[:,j]=np.frombuffer(raw.tobytes(),dtype=dt,count=1,offset=0) if False else 0
    arr=np.lib.stride_tricks.as_strided(np.frombuffer(blob,dtype=np.uint8,count=stride*a.count,offset=off),shape=(a.count,stride),strides=(stride,1))
    out=np.frombuffer(arr[:,:np.dtype(dt).itemsize*ncomp].copy().tobytes(),dtype=dt).reshape(a.count,ncomp)
    if a.normalized and a.componentType!=5126:
        out=out.astype(float)/np.iinfo(dt).max
    return np.array(out)
parent={}
for i,n in enumerate(g.nodes):
    for c in n.children or []: parent[c]=i
restq=[qnorm(np.array(n.rotation or [0,0,0,1],float)) for n in g.nodes]

def sample_clip(a):
    # returns function node->quat for rotation at time t
    chans=[]
    for c in a.channels:
        if c.target.path!='rotation': continue
        s=a.samplers[c.sampler]; tin=read_acc(s.input)[:,0]; vals=read_acc(s.output).reshape(-1,4)
        interp=s.interpolation or 'LINEAR'
        chans.append((c.target.node,tin,vals,interp))
    def at(node,t):
        return None
    def evalq(tin,vals,interp,t):
        if t<=tin[0]: return qnorm(vals[0])
        if t>=tin[-1]: return qnorm(vals[-1])
        j=int(np.searchsorted(tin,t,'right')-1); j=min(j,len(tin)-2)
        u=(t-tin[j])/(tin[j+1]-tin[j])
        if interp=='STEP': return qnorm(vals[j])
        if interp=='LINEAR': return slerp(vals[j],vals[j+1],u)
        if interp=='CUBICSPLINE':
            v0=vals[3*j+1]; v1=vals[3*(j+1)+1]; dt=tin[j+1]-tin[j]; m0=vals[3*j+2]*dt; m1=vals[3*(j+1)]*dt
            h00=2*u**3-3*u**2+1; h10=u**3-2*u**2+u; h01=-2*u**3+3*u**2; h11=u**3-u**2
            return qnorm(h00*v0+h10*m0+h01*v1+h11*m1)
        return slerp(vals[j],vals[j+1],u)
    out={}
    for node,tin,vals,interp in chans: pass
    def frame(t):
        locq={}
        for node,tin,vals,interp in chans: locq[node]=evalq(tin,vals,interp,t)
        # world recursive memo
        wc={}
        def wr(i):
            if i in wc: return wc[i]
            q=locq.get(i, restq[i])
            if i in parent: q=qmul(wr(parent[i]),q)
            wc[i]=qnorm(q); return wc[i]
        return {i:wr(i) for i in range(len(g.nodes))}
    return frame,chans

an=[a for a in g.animations if a.name and 'PounceAntic' in a.name and 'Loop' not in a.name][0]
print('anim',an.name)
print(Counter(an.samplers[c.sampler].interpolation for c in an.channels))
frame,chans=sample_clip(an)
# read W target asset Armature/Hips curve
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
def get_curve(path):
    mm=re.search(r'    - serializedVersion: 2\n      path: ([^\n]+)\n(.*?)(?=\n    - serializedVersion: 2\n|\n    pptrCurveMapping)', t, re.S)
    # easier: find all curve blocks by path lines
    blocks=t.split('  - curve:')
    for b in blocks[1:]:
        pm=re.search(r'\n    path: ([^\n]+)',b)
        if pm and pm.group(1)==path:
            vals=re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}', b)
            times=re.findall(r'time: ([^\n]+)', b)
            return np.array(times,float), np.array(vals,float)
    return None
TIMES, VALS = get_curve('Armature/Hips')
print('asset Hips keys',len(TIMES),TIMES[:3],TIMES[-2:],'first',VALS[:3])
# choose nodes for world rotation: Hips = Root_jnt_03_8
hi=[i for i,n in enumerate(g.nodes) if n.name=='Root_jnt_03_8'][0]
rest=frame(0.0) # will compute rest separately from local rest
restwc={}
def wrev(i):
    if i in restwc: return restwc[i]
    q=restq[i]
    if i in parent: q=qmul(wrev(parent[i]),q)
    restwc[i]=qnorm(q); return restwc[i]
for i in range(len(g.nodes)): wrev(i)
hips_t=tgt['Armature/Hips']; arm_t=tgt['Armature']
print('target Armature world rest', arm_t['Rw'], 'Hips world rest',hips_t['Rw'],'Hips local rest',hips_t['localRotation'])
# try conversion candidates
for label,C in [('id',np.array([1,1,1,1.])),('xflip',np.array([1,-1,-1,1.])),('yflip',np.array([-1,1,-1,1.])),('zflip',np.array([-1,-1,1,1.]))]:
    errs=[]
    for k in [0,1,5,10]:
        fw=frame(float(TIMES[k])); delta=qmul(fw[hi],qinv(restwc[hi])); du=qnorm(delta*C)
        # target world: delta * target rest world; parent Armature world stays rest (not in W channels)
        pw=arm_t['Rw']; ww=qmul(du,hips_t['Rw']); local=qnorm(qmul(qinv(pw),ww))
        e=2*math.degrees(math.acos(min(1,abs(np.dot(local,qnorm(VALS[k]))))))
        errs.append(e)
    print(label,'errors degrees',[round(e,3) for e in errs])







