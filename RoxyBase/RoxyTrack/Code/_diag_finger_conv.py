import numpy as np, os
v2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
names=open(os.path.join(v2,'bones.txt'),encoding='utf-8').read().splitlines()
b=open(os.path.join(v2,'R_Walking.bin'),'rb').read(); T,nb=np.frombuffer(b[:8],dtype=np.int32)
q=np.frombuffer(b[8:8+T*nb*16],dtype=np.float32).reshape(T,nb,4)
def rng(qq):
    d=np.abs(np.sum(qq*qq[:1],axis=-1)); return np.degrees(2*np.arccos(np.clip(d,-1,1))).max()
i=names.index('Left Index 1'); j=names.index('Hips')
print('wxyz: Hips range %.1f, Index1 range %.1f'%(rng(q[:,j]),rng(q[:,i])))
q2=q[:,:,[3,0,1,2]]
print('xyzw: Hips range %.1f, Index1 range %.1f'%(rng(q2[:,j]),rng(q2[:,i])))
# maybe these are LOCAL quats; check smoothness: max frame-to-frame delta
def jd(qq):
    d=np.abs(np.sum(qq[1:]*qq[:-1],axis=-1)); return np.degrees(2*np.arccos(np.clip(d,-1,1))).max()
print('frame-to-frame max wxyz Hips %.1f Index %.1f'%(jd(q[:,j]),jd(q[:,i])))
print('sample',q[0,i],q[1,i])
