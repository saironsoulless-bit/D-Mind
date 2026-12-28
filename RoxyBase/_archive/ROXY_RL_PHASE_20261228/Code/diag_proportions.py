"""diag_proportions.py — Диагностика 0 (приказ 16): рост, CoM, CoM/рост, стопа, hip/масса.

Меряем в стойке (stand_work_clip_15s.npz, frame 0) и в stage2e ck200k старте:
  - рост: от нижней точки подошвы до верха головы (max y по geoms головы/всех тел)
  - CoM: subtree_com[1] (y, xz)
  - CoM/рост
  - стопа: длина подошвы (капсулы) — по геому
  - hip/масса: forcerange hip / total mass (Н·м/кг)
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import mujoco
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
m = mujoco.MjModel.from_xml_path(roxy_model.POS_XML)
d = mujoco.MjData(m)

env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)

print('nq', m.nq, 'nv', m.nv, 'nu', m.nu, 'nbody', m.nbody, 'ngeom', m.ngeom)
print('total mass', float(np.sum(m.body_mass)))
# qpos: root xyz + quat + joints
q = env.d.qpos.copy()
mujoco.mj_forward(m, d)
print('stand qpos y (root h):', float(q[1]))

# heights: max y of body xpos + geom top
body_ys = d.xpos[:, 1] if d.xpos.shape[0] == m.nbody else None
# use env.d of the loaded model
d2 = env.d
mujoco.mj_forward(env.m, d2)
# top of head: max over geoms center y + size extent
gy = d2.geom_xpos[:, 1]
print('geom y max', float(gy.max()), 'argmax geom', env.m.geom(int(gy.argmax())).name)
# sole bottom from _sole_heights
sole = env._sole_heights(d2)
print('sole min', float(sole.min()), 'sole max', float(sole.max()))
top = float(gy.max())
# geometry top extent for head geoms: check a few highest geoms
hi = np.argsort(gy)[-8:]
for gi in hi:
    g = env.m.geom(int(gi))
    print('  geom', g.name, 'y', round(float(gy[gi]), 3), 'size', g.size.round(3), 'type', g.type, 'body', env.m.body(int(g.bodyid)).name)
# body xipos
print('body top (xipos y) max:', float(d2.xipos[:, 1].max()), env.m.body(int(d2.xipos[:, 1].argmax())).name)
com = d2.subtree_com[1] if hasattr(d2, 'subtree_com') and d2.subtree_com.shape[0] > 1 else d2.subtree_com[0]
print('subtree_com[1]', com)
print('subtree_com shape', d2.subtree_com.shape)
com_y = float(com[1])
height = None

# Compute true height: sole bottom to top of head: head top = head body top; approximate using head geom (sphere/capsule)
# head geom: get max y from geom center + size (for sphere radius; for capsule axis)
head_geoms = [i for i in range(m.ngeom) if 'Head' in m.geom(i).name or 'head' in m.geom(i).name.lower()]
print('head geoms:', [(m.geom(i).name, d2.geom_xpos[i].round(3), m.geom_size[i].round(3)) for i in head_geoms])
if head_geoms:
    # max top: for sphere y+size0; capsule y+size0 (along z axis; vertical extent = size0); mesh: use aabb
    tops = []
    for i in head_geoms:
        t = float(d2.geom_xpos[i][1] + env.m.geom_size[i][0])
        tops.append(t)
    top_head = max(tops)
else:
    top_head = top

height = top_head - float(sole.min())
print('HEIGHT (sole..head top) %.3f m' % height)
print('CoM y %.3f m' % com_y)
print('CoM/height %.3f' % (com_y / height))
# hips height
hips = env.m.body('Hips').id
print('Hips xipos y %.3f' % float(d2.xipos[hips][1]))
# foot length: sole capsule geoms
sole_geoms = env._sole
sizes = env.m.geom_size[list(sole_geoms)]
print('sole geoms', [env.m.geom(i).name for i in sole_geoms])
print('sole capsule size (r, half-len):', sizes[:, :2].round(3).tolist())
# actual foot length: max extent of sole geoms in xz
foot_pts = d2.geom_xpos[list(sole_geoms)][:, [0, 2]]
print('sole points x', np.round(foot_pts[:, 0], 2), 'z', np.round(foot_pts[:, 1], 2))
print('foot xz bbox len: x %.2f z %.2f' % (foot_pts[:, 0].max() - foot_pts[:, 0].min(), foot_pts[:, 1].max() - foot_pts[:, 1].min()))
# hip forcerange and kp
try:
    for a in range(m.nu):
        nm = m.actuator(a).name
        if 'hip' in nm.lower() or 'Hip' in nm:
            print('act', a, nm, 'forcerange', m.actuator_forcerange[a].round(1), 'kp', m.actuator_gainprm[a][0])
except Exception as e:
    print(e)
tot_mass = float(np.sum(m.body_mass))
print('hip force / mass: %.2f N·m/kg' % (float(np.abs(m.actuator_forcerange).max()) / tot_mass))
print('mass %.2f kg' % tot_mass)

res = dict(nq=int(m.nq), nv=int(m.nv), nu=int(m.nu), mass=tot_mass, height=round(float(height), 3),
           com_y=round(com_y, 3), com_over_height=round(float(com_y / height), 3),
           hips_y=round(float(d2.xipos[hips][1]), 3), sole_min=round(float(sole.min()), 3),
           foot_bbox_x=round(float(foot_pts[:, 0].max() - foot_pts[:, 0].min()), 2),
           foot_bbox_z=round(float(foot_pts[:, 1].max() - foot_pts[:, 1].min()), 2),
           hip_forcerange=float(np.abs(m.actuator_forcerange).max()),
           hip_force_per_mass=round(float(np.abs(m.actuator_forcerange).max()) / tot_mass, 2))
json.dump(res, open(os.path.join(BC, 'diag_proportions.json'), 'w'), indent=1)
print('saved diag_proportions.json')
