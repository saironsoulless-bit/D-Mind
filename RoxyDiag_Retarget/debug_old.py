import UnityPy, json, numpy as np
p=r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env=UnityPy.load(p)
trs=[o for o in env.objects if o.type.name=='Transform' and o.assets_file.name=='level0']
byid={o.path_id:o for o in trs}
go_names={o.path_id:o.read().m_Name for o in env.objects if o.type.name=='GameObject'}
# animator GO
anim=[o for o in env.objects if o.type.name=='Animator'][0].read()
a_go=anim.m_GameObject.path_id
root_tr=None
for pid,o in byid.items():
    d=o.read()
    if d.m_GameObject.path_id==a_go: root_tr=pid; break
def qmul(a,b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2,
                     w1*y2-x1*z2+y1*w2+z1*x2,
                     w1*z2+x1*y2-y1*x2+z1*w2,
                     w1*w2-x1*x2-y1*y2-z1*z2])
def rotm(q):
    x,y,z,w=q
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                     [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
                     [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def world(pid):
    d=byid[pid].read()
    q=np.array([d.m_LocalRotation.x,d.m_LocalRotation.y,d.m_LocalRotation.z,d.m_LocalRotation.w],dtype=float)
    s=np.array([d.m_LocalScale.x,d.m_LocalScale.y,d.m_LocalScale.z],dtype=float)
    t=np.array([d.m_LocalPosition.x,d.m_LocalPosition.y,d.m_LocalPosition.z],dtype=float)
    P=np.eye(4); P[:3,:3]=rotm(q)@np.diag(s); P[:3,3]=t
    if d.m_Father.path_id!=0:
        return world(d.m_Father.path_id)@P
    return P
nodes={}
def path_of(pid):
    d=byid[pid].read(); name=go_names[d.m_GameObject.path_id]
    par=d.m_Father.path_id
    if par==0: return name
    return path_of(par)+'/'+name
for pid,o in byid.items():
    d=o.read(); par=d.m_Father.path_id
    if par==0: continue
    # only under root
    pp=par; isin=False
    while pp!=0:
        if pp==root_tr: isin=True; break
        pp=byid[pp].read().m_Father.path_id
    if not isin and pid!=root_tr: continue
    name=go_names[d.m_GameObject.path_id]
    P=world(pid)
    nodes[pid]=dict(path=path_of(pid),name=name,parent=go_names[byid[par].read().m_GameObject.path_id] if par else None,
       parent_path=path_of(par) if par else None,
       localPosition=[d.m_LocalPosition.x,d.m_LocalPosition.y,d.m_LocalPosition.z],
       localRotation=[d.m_LocalRotation.x,d.m_LocalRotation.y,d.m_LocalRotation.z,d.m_LocalRotation.w],
       localScale=[d.m_LocalScale.x,d.m_LocalScale.y,d.m_LocalScale.z],
       worldMatrix=P.tolist(),
       worldPosition=P[:3,3].tolist(), worldRotation=quat_from_mat(P[:3,:3]/[np.linalg.norm(P[:3,:3][:,i]) for i in range(3)]).tolist() if False else None)
print('nodes under root',len(nodes),'root',go_names[root_tr] if False else 'ROXY_MASTER')
# print root stats & samples
for pid,n in list(nodes.items())[:6]:
    print(pid,n['path'],'lp',np.round(n['localPosition'],4),'lq',np.round(n['localRotation'],4),'ls',np.round(n['localScale'],4),'wp',np.round(n['worldPosition'],3))
print('total',len(nodes))
json.dump({'source':'Stage12_Master/RoxyMaster12_Data/level0 (UnityPy)','root':'ROXY_MASTER','nodes':nodes},open('stage12_skeleton_old.json','w',encoding='utf-8'),indent=1,ensure_ascii=False)


