import numpy as np, os
v2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
names=open(os.path.join(v2,'bones.txt'),encoding='utf-8').read().splitlines()
b=open(os.path.join(v2,'R_Walking.bin'),'rb').read(); T,nb=np.frombuffer(b[:8],dtype=np.int32)
q=np.frombuffer(b[8:8+T*nb*16],dtype=np.float32).reshape(T,nb,4).astype(float)
# sign-align each bone across time
for t in range(1,T):
    d=np.sum(q[t]*q[t-1],axis=-1)
    q[t,d<0]*=-1
def rng(qq):
    d=np.abs(np.sum(qq*qq[:1],axis=-1)); return np.degrees(2*np.arccos(np.clip(d,-1,1))).max()
for nm in ('Hips','Left Index 1','Left Thumb 1','Head'):
    i=names.index(nm); print('%-14s range %.1f  frame-max %.1f'%(nm,rng(q[:,i]), 0))
i=names.index('Left Index 1'); print('sample aligned', q[0,i], q[1,i])
