import numpy as np
def matsuoka(tau=0.05, tau_f=0.2, w=2.5, beta=2.5, u=1.0, T=1.0, n=600, dt=1/30, drive=(1.0,1.0)):
    # x1,x2: активности flexor/extensor; f1,f2: адаптация
    x1,x2,f1,f2=0.1,0.0,0.0,0.0
    L=[];R=[]
    # 2 legs, each with HCO (x_flex,x_ext,f_flex,f_ext)
    state=np.array([[0.05,0.0,0.0,0.0],[0.0,0.05,0.0,0.0]])  # L:flex small, R:ext small
    for k in range(n):
        for leg in range(2):
            xf,xe,ff,fe=state[leg]
            uf=drive[0] if leg==0 else drive[1]
            yf=max(0.0,xf); ye=max(0.0,xe)
            dxf=(-xf - w*ye - beta*ff + uf)/tau
            dxe=(-xe - w*yf - beta*fe + uf)/tau
            dff=(yf-ff)/tau_f; dfe=(ye-fe)/tau_f
            state[leg]=state[leg]+dt*np.array([dxf,dxe,dff,dfe])
        L.append(max(0.0,state[0][0])); R.append(max(0.0,state[1][0]))
    L=np.array(L);R=np.array(R)
    return L,R
for (tau,tau_f,w,beta,u) in [(0.05,0.2,2.5,2.5,1.0),(0.05,0.25,2.5,2.5,1.0),(0.1,0.3,2.5,2.5,1.0),(0.03,0.15,2.5,2.5,1.0),(0.05,0.2,2.5,2.5,2.0),(0.05,0.2,1.5,2.5,1.0),(0.02,0.1,2.5,2.5,1.0)]:
    L,R=matsuoka(tau,tau_f,w,beta,u)
    A=L[60:]; B=R[60:]
    print('tau %.2f tau_f %.2f w %.1f beta %.1f u %.1f | L %.3f..%.3f R %.3f..%.3f | corr %.2f'%(tau,tau_f,w,beta,u,A.min(),A.max(),B.min(),B.max(),np.corrcoef(A,B)[0,1] if A.std()>1e-6 and B.std()>1e-6 else float('nan')))

