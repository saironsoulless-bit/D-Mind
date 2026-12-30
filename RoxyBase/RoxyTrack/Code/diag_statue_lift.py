"""diag_statue_lift.py — откуда «подъём стопы 4.7 см» у capture-политики, если суставы почти не двигаются?
Смотрим: в фазе single-support — угол колена/бедра, высота стопы ОТНОСИТЕЛЬНО таза, наклон таза,
и max |a − q_rest| по ногам.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_vel import foot_contacts
import ppo_capture_step as C

BC = C.BC
QW = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(float)
IDX = {'Lk': 35, 'Lh': 32, 'Rk': 44, 'Rh': 41}   # актуальные индексы проверим ниже


def check(env, pol, f):
    names = [j['name'] for j in env.r.joints]
    idx = {n: i for i, n in enumerate(names)}
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    out = []
    for k in range(240):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        pos, quat, tilt, _ = env.model_state()
        hips_y = float(env.d.qpos[1])
        ys = env._sole_heights(env.d)
        out.append(dict(k=k, lc=lc, rc=rc, tilt=float(tilt),
                        Lfoot_y=float(ys[:3].min()), Rfoot_y=float(ys[3:].min()),
                        Lknee=float(np.degrees(env.d.qpos[env.qadr[idx['Left_Knee_X']]])),
                        Lhip=float(np.degrees(env.d.qpos[env.qadr[idx['Left_leg_X']]])),
                        Rknee=float(np.degrees(env.d.qpos[env.qadr[idx['Right_Knee_X']]])),
                        Rhip=float(np.degrees(env.d.qpos[env.qadr[idx['Right_leg_X']]])),
                        a_dev=float(np.degrees(np.abs(a - QW).max()))))
        if env.d.qpos[1] < .6: break
    ss = [o for o in out if o['lc'] != o['rc']]
    both = [o for o in out if o['lc'] and o['rc']]
    def rng(key, arr): return round(float(np.max([a[key] for a in arr]) - np.min([a[key] for a in arr])), 2) if arr else None
    res = dict(name=f, n=len(out), n_single=len(ss), n_both=len(both),
               single_tilt_max=round(float(np.max([o['tilt'] for o in ss])), 1) if ss else None,
               single_Lknee_range=round(float(np.ptp([o['Lknee'] for o in ss])), 2) if ss else None,
               single_Rknee_range=round(float(np.ptp([o['Rknee'] for o in ss])), 2) if ss else None,
               single_Lhip_range=round(float(np.ptp([o['Lhip'] for o in ss])), 2) if ss else None,
               both_Lknee_range=round(float(np.ptp([o['Lknee'] for o in both])), 2) if both else None,
               single_Lfoot_max=round(float(np.max([o['Lfoot_y'] for o in ss])), 3) if ss else None,
               single_Rfoot_max=round(float(np.max([o['Rfoot_y'] for o in ss])), 3) if ss else None,
               max_action_dev_deg=round(float(np.max([o['a_dev'] for o in out])), 2))
    return res, out


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    res = {}
    for f in ('ppo_capture_t3c.pt', 'ppo_capture_t3c_ck51k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        s, rows = check(env, pol, f); res[f] = s
        print(s, flush=True)
        if f.endswith('t3c.pt'):
            for o in [x for x in rows if x['lc'] != x['rc']][:16]:
                print(' k%3d lc%d rc%d tilt%5.1f Lknee%6.1f Rknee%6.1f Lhip%6.1f Ly %.3f Ry %.3f  amax%.1f' % (
                    o['k'], o['lc'], o['rc'], o['tilt'], o['Lknee'], o['Rknee'], o['Lhip'], o['Lfoot_y'], o['Rfoot_y'], o['a_dev']))
    json.dump(res, open(os.path.join(BC, 'diag_statue_lift.json'), 'w'), indent=1)
