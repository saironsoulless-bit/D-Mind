import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, os
from roxy_model import Roxy, NAMES
r=Roxy()
base=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz'
import csv,hashlib
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True)
    pe,re,A=r.fk_ref(d,max_frames=120)
    clip=((A<=r.lo+1e-9)|(A>=r.hi-1e-9)).mean()
    print("%-12s T=%5d  pos err mean %.4f max %.3f | rot err median %.1f mean %.1f max %.1f | clip frac %.3f"%(ds,len(d['local_quat']),pe.mean(),pe.max(),np.median(re),re.mean(),re.max(),clip),flush=True)
