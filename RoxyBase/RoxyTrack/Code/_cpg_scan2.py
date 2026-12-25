import numpy as np, sys
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import Cpg
def metrics(u,adapt,tau,w=4.5,mod=0.35,T=1.0,n=400,dt=1/30):
    c=Cpg(T=T,mod=mod,u=u,adapt=adapt,tau=tau,w=w)
    c.L.xf=0.3; c.L.xe=0.0; c.R.xf=0.0; c.R.xe=0.3
    L=[];R=[]
    for k in range(n):
        oL,oR=c.step(dt); L.append(oL); R.append(oR)
    L=np.array(L[60:]);R=np.array(R[60:])   # drop transient
    if L.std()<1e-3 or R.std()<1e-3: return None
    m=L.mean(); cr=[i for i in range(1,len(L)) if (L[i-1]-m)*(L[i]-m)<0 and L[i]>L[i-1]]
    Tm=(cr[-1]-cr[0])*dt/max(1,len(cr)-1) if len(cr)>1 else 0
    lag=int(round(Tm/2/dt)) if Tm>0 else 0
    corr=np.corrcoef(L[:len(L)-lag],R[lag:])[0,1] if 0<lag<len(L)-2 else float('nan')
    return dict(u=u,adapt=adapt,tau=tau,w=w,mod=mod,Lmin=round(float(L.min()),3),Lmax=round(float(L.max()),3),Lmean=round(float(L.mean()),3),Rmean=round(float(R.mean()),3),T=round(float(Tm),3),corr=round(float(corr),2))
res=[]
for u in (0.5,1.0,1.5,2.0,3.0,4.0):
    for adapt in (0.5,1.0,1.8,2.2,3.0):
        for tau in (0.05,0.1,0.125,0.2,0.3):
            for w in (2.0,4.5,8.0):
                r=metrics(u,adapt,tau,w)
                if r: res.append(r)
osc=[r for r in res if r['Lmax']-r['Lmin']>0.2 and r['corr']==r['corr'] and r['corr']<-0.4]
print('oscillating:',len(res),'antiphase:',len(osc))
for r in sorted(osc,key=lambda r:-min(r['Lmax']-r['Lmin'],1))[:15]: print(r)
print('--- any oscillating (amp>0.2) ---')
for r in sorted(res,key=lambda r:-(r['Lmax']-r['Lmin']))[:8]: print(r)
