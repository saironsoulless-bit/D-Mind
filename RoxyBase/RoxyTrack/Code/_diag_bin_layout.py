import numpy as np, os
v2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
names=open(os.path.join(v2,'bones.txt'),encoding='utf-8').read().splitlines()
for fn in ('R_Walking.bin','R_Dwarf_Idle.bin'):
    b=open(os.path.join(v2,fn),'rb').read(); T,nb=np.frombuffer(b[:8],dtype=np.int32)
    raw=np.frombuffer(b[8:8+T*nb*16],dtype=np.float32).astype(float)
    for layout in ('T,N,4','N,T,4'):
        q=raw.reshape((T,nb,4) if layout=='T,N,4' else (nb,T,4))
        qq=q.transpose(0,1,2) if layout=='T,N,4' else q.transpose(1,0,2)
        d=np.abs(np.sum(qq[1:]*qq[:-1],axis=-1)); err=np.degrees(2*np.arccos(np.clip(d,-1,1))).mean()
        print(fn,layout,'mean frame-to-frame %.1f deg, max %.1f'%(err,np.degrees(2*np.arccos(np.clip(d,-1,1))).max()))
