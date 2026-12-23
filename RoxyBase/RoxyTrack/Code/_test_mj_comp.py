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
q=d.xquat[2]
R = qmul(qmul(qx([1,0,0],0.3),qx([0,1,0],0.2)),qx([0,0,1],-0.4))
ql=[0.707107,0.707107,0,0]
print("mj", np.round(q,4)); print("ql*R", np.round(qmul(ql,R),4)); print("R*ql", np.round(qmul(R,ql),4))
print("hinge qpos", d.qpos[7:10])
