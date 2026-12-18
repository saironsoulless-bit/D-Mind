import UnityPy, json, numpy as np, math
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
# collect transforms in level0
trs = {o.path_id: o for o in env.objects if o.type.name=="Transform" and o.assets_file.name=="level0"}
print("transforms in level0:", len(trs))
# find ROOT transforms (m_Father path_id == 0)
roots=[]
for pid,o in trs.items():
    d=o.read()
    f=d.m_Father.path_id
    if f==0: roots.append((pid, d.m_GameObject.read().m_Name))
print("roots:", roots)
# build hierarchy from animator go
a=[o for o in env.objects if o.type.name=="Animator"][0].read()
go=a.m_GameObject.read()
print("animator go name", go.m_Name)
# find its transform among components

print("components", [])
# Pick the transform whose m_GameObject points to go
go_pid = a.m_GameObject.path_id
root_tr=None
for pid,o in trs.items():
    d=o.read()
    if d.m_GameObject.path_id==go_pid:
        root_tr=pid; break
print("animator transform", root_tr)
# walk children
out={}
def walk(pid, parent_name, depth):
    o=trs[pid]; d=o.read()
    g=d.m_GameObject.read()
    name=g.m_Name
    # check for duplicate names
    out[pid]=dict(name=name,parent=parent_name,depth=depth,
                  lpos=[d.m_LocalPosition.x,d.m_LocalPosition.y,d.m_LocalPosition.z],
                  lrot=[d.m_LocalRotation.x,d.m_LocalRotation.y,d.m_LocalRotation.z,d.m_LocalRotation.w],
                  lscale=[d.m_LocalScale.x,d.m_LocalScale.y,d.m_LocalScale.z],
                  children=[c.path_id for c in (d.m_Children or [])])
    for c in (d.m_Children or []):
        walk(c.path_id, name, depth+1)
walk(root_tr, None, 0)
print("total under animator:", len(out))
names=[v['name'] for v in out.values()]
dups=[n for n in set(names) if names.count(n)>1]
print("dups:", dups)
json.dump({"root": root_tr, "nodes": out}, open("stage12_skeleton_raw.json","w"), ensure_ascii=False, indent=1)
for pid,v in list(out.items())[:12]:
    print(v['depth'], v['name'], 'parent=',v['parent'], 'lpos=',[round(x,4) for x in v['lpos']], 'lscale=',[round(x,4) for x in v['lscale']])

