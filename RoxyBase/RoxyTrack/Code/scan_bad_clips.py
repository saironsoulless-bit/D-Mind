import numpy as np, csv, os, json
from multiprocessing import Pool
V4=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4'
def chk(r):
    try:
        d=np.load(r['npz'],allow_pickle=True); rp=np.asarray(d['root_pos'],float)
        if not np.isfinite(rp).all(): return (r['clip_id'],'nan')
        m=float(np.abs(rp).max())
        if m>20.0: return (r['clip_id'],'root %.1f'%m)
    except Exception as e: return (r['clip_id'],'err')
    return None
if __name__=='__main__':
    rows=[r for r in csv.DictReader(open(os.path.join(V4,'dataset_manifest.csv'),encoding='utf-8'))]
    bad=[]
    with Pool(10) as p:
        for i,res in enumerate(p.imap_unordered(chk, rows, chunksize=64)):
            if res: bad.append(res)
            if i%20000==0: print(i,'bad',len(bad),flush=True)
    open(os.path.join(V4,'bad_clips.txt'),'w',encoding='utf-8').write("\n".join('%s :: %s'%(a,b) for a,b in bad))
    print('TOTAL bad',len(bad),'of',len(rows))
