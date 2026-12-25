import numpy as np, sys
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import Cpg
def metrics(u,adapt,tau,T,mod,n=360,dt=1/30,phase=0.0):
    c=Cpg(T=T,mod=mod,u=u,adapt=adapt,tau=tau,phase=phase)
    c.L.xf=0.02; c.R.xe=0.02
    L=[];R=[]
    for k in range(n):
        oL,oR=c.step(dt); L.append(oL); R.append(oR)
    L=np.array(L);R=np.array(R)
    # amplitude: fraction of time in mid range
    if L.std()<1e-4: return None
    m=L.mean(); cr=[i for i in range(1,len(L)) if (L[i-1]-m)*(L[i]-m)<0 and L[i]>L[i-1]]
    Tmeas=(cr[-1]-cr[0])*dt/max(1,len(cr)-1) if len(cr)>1 else 0
    # antiphase: corr at lag T/2
    lag=int(round(Tmeas/2/dt)) if Tmeas>0 else 0
    corr=np.corrcoef(L[:len(L)-lag],R[lag:])[0,1] if 0<lag<len(L)-2 and L.std()>1e-5 and R.std()>1e-5 else float('nan')
    return dict(u=u,adapt=adapt,tau=tau,T=T,mod=mod,Lmin=round(float(L.min()),3),Lmax=round(float(L.max()),3),Lmean=round(float(L.mean()),3),Tmeas=round(Tmeas,3),corr=round(float(corr),2))
res=[]
for u in (1.0,2.0,3.0,3.5,4.0,5.0,6.0,7.7):
    for adapt in (0.5,1.0,1.5,1.8,2.2,3.0):
        for tau in (0.08,0.125,0.2,0.5):
            for mod in (0.0,0.2,0.35,0.6):
                r=metrics(u,adapt,tau,1.0,mod)
                if r and r['Lmax']>r['Lmin']+0.05: res.append(r)
print('oscillating configs:',len(res))
for r in sorted(res,key=lambda r:-r['Lmax']-r['Lmin'])[:20]: print(r)
print('--- antiphase candidates (corr<-0.5, amp>0.3) ---')
for r in [x for x in res if x['corr']==x['corr'] and x['corr']<-0.5 and x['Lmax']-x['Lmin']>0.3][:20]: print(r)
