import sys, json, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from _diag_margin_profile import support, SW, qw

m = None


def analyze(pol, cc=None):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    global m; m = env.m
    env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    qpos0 = env.m.qpos0.copy()
    ref_com = env.d.subtree_com[1].copy()
    com_world0 = ref_com.copy()
    m_s = env.m
    mass = float(np.sum(m_s.body_mass))
    g = 9.81
    rows = []
    for k in range(150):
        if cc is not None:
            a = cc.copy()
        else:
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        H, mg, n = support(env)
        com = env.d.subtree_com[1]
        # что видит старый balance reward: com - (root + (ref_com - qpos0[:3]))
        com_err_old = com - (env.d.qpos[0:3] + (ref_com - qpos0[0:3]))
        # что видит правильный CoM: мировой CoM против стопного полигона (margin уже посчитан)
        rows.append(dict(k=k, h=float(env.d.qpos[1]), mg=float(mg),
                         old_err_z=float(com_err_old[2]),
                         old_rcom=float(np.exp(-float(com_err_old[[0, 2]] @ com_err_old[[0, 2]]) / (2 * 0.15 ** 2))),
                         com_world_z=float(com[2] - com_world0[2])))
        if env.d.qpos[1] < 0.6:
            break
    return rows, mass, g


if __name__ == '__main__':
    bc = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]
    w2 = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')[0]
    for nm, pol, cc in (('ZERO', None, qw), ('BC', bc, None), ('ppo_work@200k', w2, None)):
        rows, mass, g = analyze(pol, cc)
        print("===", nm, "steps", len(rows), "mass %.2f" % mass)
        print("   k   t   h   margin  old_err_z  old_rcom  com_world_z")
        for rr in rows[::max(1, len(rows) // 10)]:
            print("  %3d %.2f %.3f %+.4f %+.4f  %.3f  %+.3f" % (rr['k'], rr['k'] / 30, rr['h'], rr['mg'], rr['old_err_z'], rr['old_rcom'], rr['com_world_z']))
        print("  last: margin %.3f old_rcom %.3f old_err_z %.4f" % (rows[-1]['mg'], rows[-1]['old_rcom'], rows[-1]['old_err_z']))
