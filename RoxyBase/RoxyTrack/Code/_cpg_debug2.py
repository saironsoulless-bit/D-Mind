import numpy as np
def run(dt, xfL=0.05, xeR=0.05, tau=0.1, tau_f=0.3, w=2.5, beta=2.5, u=1.0, n=600):
    stL=np.array([xfL,0.0,0.0,0.0]); stR=np.array([0.0,xeR,0.0,0.0])
    L=[];R=[]
    for k in range(n):
        for leg,st in ((0,stL),(1,stR)):
            xf,xe,ff,fe=st
            yf=max(0.0,xf); ye=max(0.0,xe)
            st=st+dt*np.array([(-xf-w*ye-beta*ff+u)/tau,(-xe-w*yf-beta*fe+u)/tau,(yf-ff)/tau_f,(ye-fe)/tau_f])
            if leg==0: stL=st
            else: stR=st
        L.append(max(0.0,stL[0])); R.append(max(0.0,stR[0]))
    return np.array(L),np.array(R)
for dt in (1/30,1/60,1/120):
    L,R=run(dt)
    for seg in (0,100,200,400):
        a=L[seg:seg+100]; b=R[seg:seg+100]
        print('dt %.4f seg %3d: L %.3f..%.3f R %.3f..%.3f corr %.2f'%(dt,seg,a.min(),a.max(),b.min(),b.max(),np.corrcoef(a,b)[0,1] if a.std()>1e-6 else float('nan')))
