import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import CpgMatsuoka
c0=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); ooL=[];ooR=[]
for k in range(600):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
print('mL %.4f mR %.4f | min/max L %.3f %.3f R %.3f %.3f'%(np.mean(ooL),np.mean(ooR),min(ooL),max(ooL),min(ooR),max(ooR)))
import cpg_walk
print('cpg_walk MEAN_L %.4f MEAN_R %.4f'%(cpg_walk.MEAN_L,cpg_walk.MEAN_R))
