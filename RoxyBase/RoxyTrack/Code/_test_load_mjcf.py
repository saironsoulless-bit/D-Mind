import mujoco, numpy as np
m=mujoco.MjModel.from_xml_string(open("roxy_track_v3.xml",encoding="utf-8").read())
print("nbody",m.nbody,"njnt",m.njnt,"nq",m.nq,"nv",m.nv,"nu",m.nu,"ngeom",m.ngeom,"mass",round(float(m.body_mass.sum()),2))
print("qpos0",np.round(m.qpos0[:7],3),"nq0-18:",np.round(m.qpos0[7:],3)[:10])
d=mujoco.MjData(m); mujoco.mj_forward(m,d)
print("ncon at qpos0",d.ncon)
