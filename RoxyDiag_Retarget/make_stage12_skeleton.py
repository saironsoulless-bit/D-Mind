import UnityPy, json, numpy as np, math
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
trs={o.path_id:o for o in env.objects if o.type.name=='Transform' and o.assets_file.name=='level0'}
go_name={o.path_id:o.read().m_Name for o in env.objects if o.type.name=='GameObject'}
def qmul(a,b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2,w1*y2-x1*z2+y1*w2+z1*x2,w1*z2+x1*y2-y1*x2+z1*w2,w1*w2-x1*x2-y1*y2-z1*z2])
def rmat(q):
    x,y,z,w=q
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def matq(m):
    m=np.array(m,float); tr=m[0,0]+m[1,1]+m[2,2]
    if tr>0:
        s=math.sqrt(tr+1)*2; w=.25*s; q=np.array([(m[2,1]-m[1,2])/s,(m[0,2]-m[2,0])/s,(m[1,0]-m[0,1])/s,w])
    else:
        i=int(np.argmax(np.diag(m))); j=(i+1)%3; k=(i+2)%3
        s=math.sqrt(max(0,1+m[i,i]-m[j,j]-m[k,k]))*2
        x=[0.,0.,0.]; x[i]=.25*s; x[j]=(m[j,i]+m[i,j])/s; x[k]=(m[k,i]+m[i,k])/s; w=(m[k,j]-m[j,k])/s
        q=np.array([x[0],x[1],x[2],w])
    return q/np.linalg.norm(q)
def local(pid):
    d=trs[pid].read()
    return (np.array([d.m_LocalPosition.x,d.m_LocalPosition.y,d.m_LocalPosition.z],float), np.array([d.m_LocalRotation.x,d.m_LocalRotation.y,d.m_LocalRotation.z,d.m_LocalRotation.w],float), np.array([d.m_LocalScale.x,d.m_LocalScale.y,d.m_LocalScale.z],float))
anim=[o for o in env.objects if o.type.name=='Animator'][0].read()
root_tr=[pid for pid,o in trs.items() if o.read().m_GameObject.path_id==anim.m_GameObject.path_id][0]
nodes={}
def walk(pid,path,parent_path,wp,pq,ws,out):
    lp,lq,ls=local(pid); name=go_name[trs[pid].read().m_GameObject.path_id]; fpath=(path+'/'+name) if path else name
    wq=qmul(pq,lq); wpos=wp+rmat(pq)@(ws*lp); wscale=ws*ls
    kids=[go_name[trs[c.path_id].read().m_GameObject.path_id] for c in (trs[pid].read().m_Children or [])]
    out[fpath]=dict(name=name,parent=parent_path,localPosition=[float(v) for v in lp],localRotation=[float(v) for v in lq],localScale=[float(v) for v in ls],worldPosition=[float(v) for v in wpos],worldRotation=[float(v) for v in wq],worldScale=[float(v) for v in wscale],children=kids)
    for c in (trs[pid].read().m_Children or []): walk(c.path_id,fpath,name,wpos,wq,wscale,out)
for c in (trs[root_tr].read().m_Children or []): walk(c.path_id,'',None,np.zeros(3),np.array([0.,0.,0.,1.]),np.ones(3),nodes)
q=np.array([0.,0.,0.,1.]); w=np.zeros(3); s=np.ones(3)
# skinned bones
def getpath(pid):
    d=trs[pid].read(); name=go_name[d.m_GameObject.path_id]
    return getpath(d.m_Father.path_id)+'/'+name if d.m_Father.path_id!=0 else name
sk=set()
for o in env.objects:
    if o.type.name=='SkinnedMeshRenderer':
        for b in o.read().m_Bones or []: sk.add(b.path_id)
nsk=0
print('sk count',len(sk)); _first=next(iter(sk)); print('first',_first,getpath(_first), getpath(_first) in nodes)
for pid in sk:
    fp=getpath(pid)
    rel=fp.split('ROXY_MASTER/',1)[1] if 'ROXY_MASTER/' in fp else fp
    if rel in nodes: nodes[rel]['skinned']=True; nsk+=1
for n in nodes.values(): n.setdefault('skinned',False)
d=trs[root_tr].read(); rootinfo=dict(name='ROXY_MASTER',localPosition=[d.m_LocalPosition.x,d.m_LocalPosition.y,d.m_LocalPosition.z],localRotation=[d.m_LocalRotation.x,d.m_LocalRotation.y,d.m_LocalRotation.z,d.m_LocalRotation.w],localScale=[d.m_LocalScale.x,d.m_LocalScale.y,d.m_LocalScale.z])
res=dict(source=r'C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data\level0 (UnityPy)',unityVersion='6000.6.12f1',animatorGo='ROXY_MASTER',rootTransform=rootinfo,note='paths relative to ROXY_MASTER; localRotation=rest pose from the build; worldRotation xyzw=FK; worldPosition is scaled by ROXY_MASTER localScale? NO: excludes root placement above Armature (root world treated identity)',count=len(nodes),skinnedCount=nsk,nodes=nodes)
json.dump(res,open('stage12_skeleton.json','w',encoding='utf-8'),ensure_ascii=False,indent=1)
print('nodes',len(nodes),'skinned',nsk,'roots',[k for k in nodes if '/' not in k])
for nm in ['Armature','Armature/Hips','Armature/Hips/Tail 1','Armature/Hips/Tail 1/Tail 2/Tail 3/Tail 4/Tail 5/TipA','Armature/Hips/Spine/Chest/Left Shoulder/Left Arm','Body']:
    n=nodes[nm]; print(nm,np.round(n['worldPosition'],3),'rot',np.round(n['worldRotation'],3))


