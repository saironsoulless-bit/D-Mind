import mujoco, numpy as np

def qmul(a,b):  # wxyz
    aw,ax,ay,az=a; bw,bx,by,bz=b
    return np.array([aw*bw-ax*bx-ay*by-az*bz, aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw])
def qaxis(ax,ang):
    ax=np.array(ax,float); ax/=np.linalg.norm(ax); s=np.sin(ang/2); return np.r_[np.cos(ang/2), ax*s]

def build(ql_wxyz):
    ql=" ".join(str(x) for x in ql_wxyz)
    xml=f'''<mujoco><option gravity="0 0 0"/><worldbody>
    <body name="b" pos="0 0 0"><freejoint/><inertial pos="0 0 0" mass="1" diaginertia="0.01 0.01 0.01"/>
     <body name="c" pos="0 0.3 0" quat="{ql}"><inertial pos="0 0 0" mass="1" diaginertia="0.01 0.01 0.01"/>
      <joint name="jx" type="hinge" axis="1 0 0"/>
      <joint name="jy" type="hinge" axis="0 1 0"/>
      <joint name="jz" type="hinge" axis="0 0 1"/>
     </body></body></worldbody></mujoco>'''
    return mujoco.MjModel.from_xml_string(xml)

ql=[0.707107,0.707107,0,0]  # wxyz rest local
m=build(ql); d=mujoco.MjData(m)
# single joint
for ang in (0.3,):
    d.qpos[:]=0; d.qpos[7]=ang; mujoco.mj_forward(m,d)
    got=d.xquat[2]
    print("single X got",np.round(got,4))
    print("  ql*Rx",np.round(qmul(ql,qaxis([1,0,0],ang)),4))
    print("  Rx*ql",np.round(qmul(qaxis([1,0,0],ang),ql),4))
# two joints
d.qpos[:]=0; d.qpos[7]=0.3; d.qpos[8]=0.2; mujoco.mj_forward(m,d)
got=d.xquat[2]
X=qaxis([1,0,0],0.3); Y=qaxis([0,1,0],0.2)
print("two joints got",np.round(got,4))
for name,v in {"ql*X*Y":qmul(qmul(ql,X),Y),"ql*Y*X":qmul(qmul(ql,Y),X),"X*Y*ql":qmul(qmul(X,Y),ql),"Y*X*ql":qmul(qmul(Y,X),ql)}.items():
    print("  %-10s %s %s"%(name,np.round(v,4),"MATCH" if np.abs(abs(np.dot(v,got))-1)<1e-5 else ""))
