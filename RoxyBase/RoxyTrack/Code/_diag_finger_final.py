import numpy as np, os
v2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
names=open(os.path.join(v2,'bones.txt'),encoding='utf-8').read().splitlines()
def load(fn):
    b=open(os.path.join(v2,fn),'rb').read(); T,nb=np.frombuffer(b[:8],dtype=np.int32)
    q=np.frombuffer(b[8:8+T*nb*16],dtype=np.float32).reshape(T,nb,4).astype(float)
    q=q[:,:,[3,0,1,2]]   # xyzw -> wxyz
    for t in range(1,T):
        d=np.sum(q[t]*q[t-1],axis=-1); q[t,d<0]*=-1
    return q,T,nb
for fn in ('R_Walking.bin','R_Dwarf_Idle.bin','R_Fast_Run.bin'):
    q,T,nb=load(fn)
    def rng(nm):
        i=names.index(nm); d=np.abs(np.sum(q[:,i]*q[:1,i],axis=-1)); return np.degrees(2*np.arccos(np.clip(d,-1,1))).max()
    print("%-18s T=%3d  Hips %.0f  Index1 %.0f  Thumb1 %.0f  Middle1 %.0f"%(fn,T,rng('Hips'),rng('Left Index 1'),rng('Left Thumb 1'),rng('Left Middle 1')))
