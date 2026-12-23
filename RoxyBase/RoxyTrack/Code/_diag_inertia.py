import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from roxy_model import Roxy
r=Roxy(); d=r.d; mujoco.mj_forward(r.m,d)
M=np.zeros((r.m.nv,r.m.nv)); mujoco.mj_fullM(r.m,d,M)
diag=np.diag(M)[6:]
print("diag range %.4f..%.3f  median %.3f"%(diag.min(),diag.max(),np.median(diag)))
for i in range(48):
    if i%8==0: print()
    print("%-16s %.3f"%(r.joints[i]['name'],diag[i]),end=' | ')
print()
