import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import CpgMatsuoka
c=CpgMatsuoka(hip_amp_deg=24.0, knee_amp_deg=24.0)
oL=[];oR=[]
for k in range(150):
    a,b=c.step(1/30); oL.append(a); oR.append(b)
oL=np.array(oL);oR=np.array(oR)
print('oL: %.3f..%.3f mean %.3f | last 10: %s'%(oL.min(),oL.max(),oL.mean(),np.round(oL[-10:],2)))
print('oR: %.3f..%.3f | corr %.2f'%(oR.min(),oR.max(),np.corrcoef(oL,oR)[0,1]))
print('hip ctrl amplitude deg: %.1f'%(np.degrees(c.hip_amp)*(oL.max()-oL.min())))
print('ymax',c.ymax)
