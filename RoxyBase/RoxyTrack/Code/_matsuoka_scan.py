import numpy as np
def run(tau, tau_f, w, beta, u, n=900, dt=1/60):
    state=np.array([[0.05,0.0,0.0,0.0],[0.0,0.05,0.0,0.0]],float)
    L=[];R=[]
    for k in range(n):
        for leg in range(2):
            xf,xe,ff,fe=state[leg]
            yf=max(0.0,xf); ye=max(0.0,xe)
            state[leg]=state[leg]+dt*np.array([(-xf-w*ye-beta*ff+u)/tau,(-xe-w*yf-beta*fe+u)/tau,(yf-ff)/tau_f,(ye-fe)/tau_f])
        L.append(max(0.0,state[0][0])); R.append(max(0.0,state[1][0]))
    return np.array(L),np.array(R)
def period(sig,dt):
    m=sig.mean(); cr=[i for i in range(1,len(sig)) if (sig[i-1]-m)*(sig[i]-m)<0 and sig[i]>sig[i-1]]
    return (cr[-1]-cr[0])*dt/max(1,len(cr)-1) if len(cr)>1 else 0
for (tau,tau_f,w,beta,u) in [(0.1,0.3,2.5,2.5,1.0),(0.05,0.2,1.5,2.5,1.0),(0.08,0.25,2.0,2.5,1.0),(0.12,0.35,2.5,2.5,1.0),(0.15,0.4,2.5,2.5,1.0),(0.1,0.3,3.0,2.5,1.0),(0.1,0.25,2.5,2.0,1.0),(0.06,0.3,2.0,2.5,1.0),(0.1,0.3,2.5,2.5,1.5)]:
    L,R=run(tau,tau_f,w,beta,u)
    A=L[300:]; B=R[300:]
    if A.std()<1e-5: print('tau %.2f tf %.2f w %.1f beta %.1f u %.1f -> NO OSC'%(tau,tau_f,w,beta,u)); continue
    print('tau %.2f tf %.2f w %.1f beta %.1f u %.1f | amp L %.3f..%.3f period %.2f s | corr L/R %.2f'%(tau,tau_f,w,beta,u,A.min(),A.max(),period(A,1/60),np.corrcoef(A,B)[0,1]))
