import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz',allow_pickle=True)
lq=np.asarray(d['local_quat'],float); A=r.angles_from_local(lq)
for b in ("Left Foot","Right Foot"):
    j=[x for x in r.joints if x['bone']==b]
    for jd in j:
        i=r.joints.index(jd); a=A[:5,i]
        print("%-12s %-4s lo %6.1f hi %6.1f | f0 %.1f f1 %.1f"%(jd['name'],'',np.degrees(jd['lo']),np.degrees(jd['hi']),np.degrees(a[0]),np.degrees(a[1])))
