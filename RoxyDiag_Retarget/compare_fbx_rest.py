import json, numpy as np, math
j=json.load(open('fbx_skeletons.json',encoding='utf-8')); ks=list(j); M=j[ks[0]]['bones']; W=j[ks[1]]['bones']; md={b['name']:b for b in M}; wd={b['name']:b for b in W}
def q_from_mat(m):
    m=np.array(m).reshape(4,4)[:3,:3]; U,s,Vt=np.linalg.svd(m); R=U@Vt
    if np.linalg.det(R)<0: R=-R
    t=np.trace(R)
    if t>0: q=np.array([(R[2,1]-R[1,2])/(4*(t+1)**.5), (R[0,2]-R[2,0])/(4*(t+1)**.5),(R[1,0]-R[0,1])/(4*(t+1)**.5),(t+1)**.5/2])
    else: q=np.array([1,0,0,0.])
    return q/np.linalg.norm(q)
def ang(q1,q2): return 2*math.degrees(math.acos(min(1,abs(float(np.dot(q1,q2))))))
rows=[]
for n in wd:
    qm=q_from_mat(md[n]['matrix_local']); qw=q_from_mat(wd[n]['matrix_local']); rows.append((ang(qm,qw),n))
rows.sort(reverse=True)
print('orientation diff master vs Walking rest: max',rows[:8]); print('median',np.median([a for a,n in rows]),'>1deg',sum(1 for a,n in rows if a>1))
# also Dwarf rest vs Walking rest
D={b['name']:b for b in j[ks[2]]['bones']}; d2=sorted([(ang(q_from_mat(wd[n]['matrix_local']),q_from_mat(D[n]['matrix_local'])),n) for n in wd],reverse=True); print('Walking vs Dwarf max',d2[:5],'median',np.median([a for a,n in d2]))
