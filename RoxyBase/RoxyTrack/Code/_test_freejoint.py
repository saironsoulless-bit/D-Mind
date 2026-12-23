import mujoco, numpy as np
xml="""<mujoco><option gravity="0 0 0"/><worldbody>
<body name="b" pos="0 1 0" quat="0.707107 0 0 0.707107"><freejoint/>
<inertial pos="0 0 0" mass="1" diaginertia="0.01 0.01 0.01"/></body></worldbody></mujoco>"""
m=mujoco.MjModel.from_xml_string(xml); d=mujoco.MjData(m)
print("qpos0",np.round(m.qpos0,3))
print("body_pos",np.round(m.body_pos[1],3),"body_quat",np.round(m.body_quat[1],3))
d.qpos[:]=m.qpos0; mujoco.mj_forward(m,d); print("at qpos0: xpos",np.round(d.xpos[1],3),"xquat",np.round(d.xquat[1],3))
d.qpos[:]=0; mujoco.mj_forward(m,d); print("at zero: xpos",np.round(d.xpos[1],3),"xquat",np.round(d.xquat[1],3))
d.qpos[0:3]=[0.5,2,0.1]; d.qpos[3:7]=[1,0,0,0]; mujoco.mj_forward(m,d); print("custom: xpos",np.round(d.xpos[1],3),"xquat",np.round(d.xquat[1],3))
