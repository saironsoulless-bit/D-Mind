import numpy as np
for m in (-0.09,-0.05,-0.02,0.0,0.02,0.05):
    e=np.exp(-((m-0.02)/0.03)**2)
    lin=-max(0,-m)
    print('margin %+.2f: exp %.5f | linear %.3f | clip(margin/.02,0,1) %.2f'%(m,e,lin,np.clip(m/0.02,0,1)))
# gradient of exp wrt margin
m=-0.09; e=np.exp(-((m-0.02)/0.03)**2); de=e*(-2*(m-0.02)/(0.03**2))
print('d(exp)/d(margin) at -.09 = %.4f -> 0.5*weight = %.4f per meter'%(de,0.5*de))
print('linear slope 0.5 (w=.5) per meter')
