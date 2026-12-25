import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import CpgMatsuoka
for sub in (1,4,8,16,32):
    c=CpgMatsuoka(hip_amp_deg=24,knee_amp_deg=24); oL=[];oR=[]
    for k in range(150):
        for s in range(sub):
            a,b=c.step(1/30/sub)
        oL.append(a); oR.append(b)
    oL=np.array(oL);oR=np.array(oR)
    print('substeps %2d: oL %.2f..%.2f mean %.2f | oR %.2f..%.2f | corr %.2f | both>0.5 %.2f'%(sub,oL.min(),oL.max(),oL.mean(),oR.min(),oR.max(),np.corrcoef(oL,oR)[0,1],((oL>0.5)&(oR>0.5)).mean()))
