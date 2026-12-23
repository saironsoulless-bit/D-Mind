import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, reward_dm as R
q0=np.array([[1.0,0,0,0]]*21); p0=np.zeros((21,3))
base=dict(root_vel=np.zeros(6),ref_root_vel=np.zeros(6),root_pos=np.zeros(3),ref_root_pos=np.zeros(3),ee_err=np.zeros(6),com_err=np.zeros(3),joint_vel_err=np.zeros(48),cp_err=np.zeros(2),ncon_err=0.0,ncon_pol=6,ncon_ref=6)
c=R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**base)
ok=0; fail=[]
def chk(n,c_): 
    global ok
    if c_: ok+=1
    else: fail.append(n)
chk('perfect>1', R.total(c)>1.0)
chk('keys', all(k in c for k in ('r_root_pos','r_root_vel','r_cp','r_contact','flight_pen')))
# root pos error снижает
b=dict(base); b['root_pos']=np.array([0.5,0,0]); chk('root pos lowers', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.1)
# flight penalty
b=dict(base); b['ncon_pol']=1; b['ncon_ref']=6; b['ncon_err']=5.0
chk('flight lowers a lot', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.3)
# ncon_ref=0 -> no penalty (legit flight)
b=dict(base); b['ncon_pol']=0; b['ncon_ref']=0; b['ncon_err']=0.0
chk('ref flight no penalty', abs(R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))-R.total(c))<1e-6)
# cp err lowers
b=dict(base); b['cp_err']=np.array([0.3,0]); chk('cp lowers', R.total(R.components(p0,p0,q0,q0,0,[0,0],np.zeros(48),np.zeros(48),**b))<R.total(c)-0.03)
print("PASS",ok,"FAIL",fail)
