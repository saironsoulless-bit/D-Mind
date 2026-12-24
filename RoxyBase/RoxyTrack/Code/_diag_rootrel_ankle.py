import sys, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from _diag_margin_profile import support, SW, qw

ANK = ('Left_Foot_X', 'Left_Foot_Y', 'Left_Foot_Z', 'Right_Foot_X', 'Right_Foot_Y', 'Right_Foot_Z')


def trace(pol, cc=None):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    names = [j['name'] for j in env.r.joints]
    idx = [i for i, n in enumerate(names) if n in ANK]
    com0 = env.d.subtree_com[1].copy(); root0 = env.d.qpos[0:3].copy()
    rows = []
    for k in range(150):
        if cc is not None:
            a = cc.copy()
        else:
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        H, mg, n = support(env)
        com = env.d.subtree_com[1]; root = env.d.qpos[0:3]
        crel = (com - root)
        crel0 = (com0 - root0)
        rows.append(dict(k=k, h=float(env.d.qpos[1]), mg=mg,
                         comz=float(com[2] - com0[2]), rootz=float(root[2] - root0[2]),
                         relz=float((crel - crel0)[2]),
                         act=env.d.actuator_force[idx].copy(), qpos=env.d.qpos[env.qadr].copy(),
                         af_all=env.d.actuator_force.copy(),
                         ctrl=env.d.ctrl.copy()))
        if env.d.qpos[1] < 0.6:
            break
    return rows, names, idx


if __name__ == '__main__':
    bc = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]
    w2 = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')[0]
    for nm, pol, cc in (('ZERO', None, qw), ('BC', bc, None), ('ppo_work@200k', w2, None)):
        rows, names, idx = trace(pol, cc)
        print("===", nm, "steps", len(rows))
        print("   k   t     h     margin   com_z   root_z  rel_z   ankle_force(max abs over 6)")
        for rr in rows[::max(1, len(rows) // 10)]:
            print("  %3d %.2f %.3f %+.4f %+.3f  %+.3f  %+.3f  " % (rr['k'], rr['k'] / 30, rr['h'], rr['mg'], rr['comz'], rr['rootz'], rr['relz']),
                  np.round(rr['act'], 1))
        print("  last rel_z %.3f root_z %.3f com_z %.3f" % (rows[-1]['relz'], rows[-1]['rootz'], rows[-1]['comz']))
