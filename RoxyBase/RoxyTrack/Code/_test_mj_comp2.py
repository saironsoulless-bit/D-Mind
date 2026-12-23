import mujoco, numpy as np
xml = """
<mujoco><option gravity="0 -9.81 0"/><worldbody>
<body name="b" pos="0 1 0" quat="1 0 0 0"><freejoint/>
 <inertial pos="0 0 0" mass="1" diaginertia="0.01 0.01 0.01"/>
 <body name="c" pos="0 -0.4 0" quat="0.707107 0.707107 0 0">
  <inertial pos="0 0 0" mass="1" diaginertia="0.01 0.01 0.01"/>
  <joint name="jx" type="hinge" axis="1 0 0" range="-90 90"/>
  <joint name="jy" type="hinge" axis="0 1 0" range="-90 90"/>
  <joint name="jz" type="hinge" axis="0 0 1" range="-90 90"/>
  <geom type="sphere" size="0.05"/>
 </body></body></worldbody></mujoco>"""
m = mujoco.MjModel.from_xml_string(xml); d = mujoco.MjData(m)
def qmul(a,b):
    ax,ay,az,aw=a; bx,by,bz,bw=b
    return np.array([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz])
def qx(ax,ang):
    ax=np.array(ax,float); ax/=np.linalg.norm(ax); s=np.sin(ang/2); c=np.cos(ang/2); return np.r_[ax*s,c]
d.qpos[7:10]=[0.3,0.2,-0.4]; mujoco.mj_forward(m,d)
q=d.xquat[2]; ql=[0.707107,0.707107,0,0]
X=qx([1,0,0],0.3); Y=qx([0,1,0],0.2); Z=qx([0,0,1],-0.4)
cands={"ql*(X Y Z)":qmul(ql,qmul(qmul(X,Y),Z)),"ql*(Z Y X)":qmul(ql,qmul(qmul(Z,Y),X)),"ql*X*Y*Z":qmul(qmul(qmul(ql,X),Y),Z),"ql*Z*Y*X":qmul(qmul(qmul(ql,Z),Y),X)}
for k,v in cands.items():
    print("%-14s"%k, np.round(v,4), "ERR" if np.abs(np.abs(np.dot(v,q))-1)>1e-4 else "OK")
