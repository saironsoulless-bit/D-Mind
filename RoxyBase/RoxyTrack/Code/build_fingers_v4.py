import sys, os, json; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import fingers as F
v2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
names=open(os.path.join(v2,'bones.txt'),encoding='utf-8').read().splitlines()
out=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\fingers'
os.makedirs(out,exist_ok=True)
rep={}
for fn in ('R_Walking.bin','R_Dwarf_Idle.bin','R_Fast_Run.bin'):
    b=open(os.path.join(v2,fn),'rb').read(); T,nb=np.frombuffer(b[:8],dtype=np.int32); stride=nb*4+3
    rows=np.frombuffer(b[8:8+T*stride*4],dtype=np.float32).reshape(T,stride)
    q=rows[:,:nb*4].reshape(T,nb,4)[:,:,[3,0,1,2]].copy()
    for t in range(1,T):
        dd=np.sum(q[t]*q[t-1],axis=-1); q[t,dd<0]*=-1
    fq=F.extract_fingers(q,names)
    np.savez_compressed(os.path.join(out,fn.replace('.bin','.npz')), finger_quat=fq, names=np.array(F.ALL_PHALANGES), clip=fn)
    rep[fn]=F.verify(q,names,verbose=False)
json.dump(rep,open(os.path.join(out,'fingers_report.json'),'w'),indent=1)
print(json.dumps({k:{kk:round(vv,1) if isinstance(vv,float) else vv for kk,vv in v.items()} for k,v in rep.items()},ensure_ascii=False)[:400])
print('saved',len(os.listdir(out)),'files')
