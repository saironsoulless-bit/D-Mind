import numpy as np, math, re, json
# parse mapping C# from copied ref
cs=open('ref/RoxyBoneMap.cs',encoding='utf-8-sig').read()
main=cs.split('public static readonly Dictionary<string, string> FbxToGlb')[1].split('};')[0]
pairs=re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}',main)
print('pairs',len(pairs))
# load helper funcs by exec
src=open('validate_hips.py',encoding='utf-8-sig').read(); head=src.split("print('anim',an.name)")[0]; ns={}; exec(head,ns)
qmul,qinv,qnorm,slerp=ns['qmul'],ns['qinv'],ns['qnorm'],ns['slerp']; g,tgt,an=ns['g'],ns['tgt'],ns['an']; parent=ns['parent']; restq=ns['restq']; sample_clip=ns['sample_clip']; read_acc=ns['read_acc']
for n in tgt.values():
    n['path']=n['path'].replace('ROXY_MASTER/','',1); n['parent_path']=n['parent_path'].replace('ROXY_MASTER/','',1) if n['parent_path'] else None
def dist(a,b): return 2*math.degrees(math.acos(min(1,abs(float(np.dot(qnorm(a),qnorm(b)))))))
import copy
G=ns['qmul'](np.array([math.sin(math.pi/4),0,0,math.cos(math.pi/4)]),np.array([0.,0,0,1]))
# world rot rest glb
rw={}
def wr(i):
    if i in rw: return rw[i]
    q=restq[i]
    if i in parent: q=qmul(wr(parent[i]),q)
    rw[i]=qnorm(q); return rw[i]
for i in range(len(g.nodes)): wr(i)
name2idx={}
for i,n in enumerate(g.nodes): name2idx.setdefault(n.name,i)
# glb animated channel nodes names
print('rot channels:',sum(1 for c in an.channels if c.target.path=='rotation'),'of',len(an.channels))
# target path lookup by leaf name and paths
tgt_by_leaf={n['name']:n for n in tgt.values()}
# links: src node -> target node
links=[]
for fbx,glb in pairs:
    ti=name2idx.get(glb)
    if fbx not in tgt_by_leaf: print('no target',fbx); continue
    if ti is None: print('no src',glb); continue
    tn=tgt_by_leaf[fbx]
    links.append((ti, tn))
# build world target rest R
print('links',len(links))
# vectorized? Use recursive apply for each frame all nodes.
frames=12
all_src_world=[]; fframe,_ch=sample_clip(an)
for k in range(frames):
    fw=fframe(k/30.0)
    # world target deltas: child computed from parent actual world
    tw={}
    def get_delta(glb_i): return qmul(fw[glb_i],qinv(rw[glb_i]))
    vals={}
    # process by target depth
    def tww(path):
        # world quat of target at frame
        n=tgt[path]
        # find parent world delta: if parent is linked use its delta; else parent world = delta_parent * restworld_parent with delta identity? if parent not linked => inherits ancestor's world movement
        # More generally compute world_t = world_parent_t * local_rel_t where local_rel_t = inv(Rw_parent_rest)*delta*Rw_rest. Compute recursively over target tree.
        # delta for this bone if linked: du
        return None
    # simpler: compute world_t for each target node from parent world times local computed using delta. Need mapping target path->link
    bytarget={n['path']: (ti) for ti,n in links}
    wc={}
    order=sorted(tgt.values(), key=lambda n: n['path'].count('/'))
    for n in order:
        pp=n['parent_path'].replace('ROXY_MASTER/','',1) if n['parent_path'] else None
        if pp not in tgt: # Armature parent ROXY_MASTER -> identity
            pw=np.array([0.,0,0,1])
        else:
            pw=wc[pp]
        if n['path'] in bytarget:
            ti=bytarget[n['path']]; delta=get_delta(ti); du=qmul(qmul(G,delta),qinv(G))
            # relative local: inv(Rw_parent_rest) * delta_u * Rw_parent_rest * local_rest? Hmm desired world=du*Rw_rest; local=inv(pw)*world
            world=qmul(du,n['Rw'])
            local=qmul(qinv(pw),world)
        else:
            local=n['localRotation']; world=qmul(pw,local)
        wc[n['path']]=world; vals[n['path']]=local
    all_src_world.append(vals)
# load asset
t=open(r"C:\SAIRON\Unity\RoxyProject\Assets\Roxy\Animations\WolfMaster\W_Glamrock_Roxy_PounceAntic.anim",encoding='utf-8',errors='replace').read()
curves={}
for b in t.split('  - curve:')[1:]:
    pm=re.search(r'\n    path: ([^\n]+)',b)
    if not pm: continue
    curves[pm.group(1)]=np.array([list(map(float,x)) for x in re.findall(r'value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}',b)])
print('asset curves',len(curves),'pred curves',len(all_src_world[0]))
common=set(curves)&set(all_src_world[0]); print('common',len(common),'only asset',list(set(curves)-set(all_src_world[0]))[:5],'only pred',list(set(all_src_world[0])-set(curves))[:15])
res=[]
for p in sorted(common):
    errs=[dist(all_src_world[k][p],curves[p][k]) for k in range(min(frames,len(curves[p])))]
    res.append((max(errs),np.mean(errs),p))
res.sort(reverse=True)
print('worst:'); 
for r in res[:18]: print(' %.3f %.3f %s'%r)
print('best:'); 
for r in res[-5:]: print(' %.3f %.3f %s'%r)
print('median max',np.median([r[0] for r in res]))
# split tail vs non tail
nt=[r for r in res if not (r[2].split('/')[-1].startswith('Tail ') or 'TailF_jnt' in r[2].split('/')[-1])]
print('non-tail',len(nt),'max max err',max(r[0] for r in nt),'median',np.median([r[0] for r in nt]))



