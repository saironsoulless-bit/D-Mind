import numpy as np, sys
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import Cpg, Hco
def test(initxf=0.0, inite=0.0, u=7.7, adapt=2.2, tau=0.125, T=1.0, mod=0.35, phase=0.0, n=300):
    c=Cpg(T=T,mod=mod,u=u,adapt=adapt,tau=tau,phase=phase)
    c.L.xf=initxf; c.L.xe=inite; c.R.xf=initxf; c.R.xe=inite
    L=[];R=[]
    for k in range(n):
        oL,oR=c.step(1/30); L.append(oL); R.append(oR)
    L=np.array(L);R=np.array(R)
    print('init xf=%.3f xe=%.3f u=%.1f adapt=%.1f tau=%.3f -> L min %.4f max %.4f mean %.3f | R max %.4f | corr(L,R,30)=%.2f'%(
        initxf,inite,u,adapt,tau,L.min(),L.max(),L.mean(),R.max(),np.corrcoef(L[:270],R[30:])[0,1] if L.std()>1e-6 else float('nan')))
for args in [dict(initxf=0.05), dict(inite=0.05), dict(initxf=0.05, inite=0.05), dict(phase=0.1), dict(u=3.5, initxf=0.05)]:
    test(**args)
