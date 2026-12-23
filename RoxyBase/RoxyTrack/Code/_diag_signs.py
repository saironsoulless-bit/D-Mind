import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj, q_to_mat
r=Roxy()
def raw_angles(lq):
    T=lq.shape[0]; A=np.zeros((T,r.nu))
    for b in NAMES[1:]:
        jd=r.bone_axes[b]; j=NAMES.index(b)
        D=qmul(qconj(np.broadcast_to(r.rest_local[b],(T,4))),lq[:,j])
        if len(jd)==1:
            ax=np.array(jd[0]['vec']); ang=2*np.arctan2(D[:,:3]@ax,D[:,3]); A[:,r.joints.index(jd[0])]=ang
        else:
            M=np.stack([np.array(x['vec']) for x in jd],axis=1); R=q_to_mat(D); Re=np.einsum('ji,tjk,kl->til',M,R,M)
            A[:,r.joints.index(jd[0])]=np.arctan2(-Re[:,1,2],Re[:,2,2]); A[:,r.joints.index(jd[1])]=np.arcsin(np.clip(Re[:,0,2],-1,1)); A[:,r.joints.index(jd[2])]=np.arctan2(-Re[:,0,1],Re[:,0,0])
    return A
for fn in [r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz", r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\BandaiNamco\000000.npz"]:
    d=np.load(fn,allow_pickle=True); A=raw_angles(np.asarray(d['local_quat'],float))
    print("=== ",fn.split("\\")[-2], A.shape)
    for i,j in enumerate(r.joints):
        lo,hi=j['lo'],j['hi']; a=A[:,i]
        out=((a<lo-0.02)|(a>hi+0.02)).mean(); outn=(((-a)<lo-0.02)|((-a)>hi+0.02)).mean()
        if out>0.02 or outn>0.02:
            print("  %-16s [%.2f, %.2f] raw[%.2f,%.2f] out=%.2f  neg-out=%.2f"%(j['name'],lo,hi,a.min(),a.max(),out,outn))
