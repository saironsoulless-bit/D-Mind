import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','SomaUniform','BandaiNamco'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); wp=np.asarray(d['world_pos'],float)
    v=wp[0,NAMES.index("Left Hand")]-wp[0,NAMES.index("Left Elbow")]; v/=np.linalg.norm(v)
    wq=np.array(sk["Left Elbow"]["worldQuat"]); wp_rest=np.array(sk["Left Hand"]["worldPos"])-np.array(sk["Left Elbow"]["worldPos"]); wp_rest/=np.linalg.norm(wp_rest)
    print("%-12s npz forearm dir %s   rest dir %s  angle %.1f"%(ds,np.round(v,2),np.round(wp_rest,2),np.degrees(np.arccos(np.clip(v@wp_rest,-1,1)))))
    # also compute D d0 in local frame z-component
    lq=np.asarray(d['local_quat'],float); b="Left Elbow"; j=NAMES.index(b)
    D=qmul(qconj(r.rest_local[b]),lq[0,j])
    x,y,z,w=D; vv=(0,1.,0)
    ix=w*0+y*0-z*1; iy=w*1+z*0-x*0; iz=w*0+x*0-y*0; iw=-y*1
    Dd=np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
    print("   D d0 local",np.round(Dd,2))
