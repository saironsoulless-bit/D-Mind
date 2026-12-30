"""diag_statue_check.py — «статуя»: размах по ногам, высота стопы в single-support, action std,
и главное — двигается ли политика ПОД ТОЛЧКОМ (capture) vs без него."""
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
LEG = [32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47]


def one(env, pol, push=False):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    qs = [env.d.qpos[env.qadr].copy()]; acts = []; lifts = []; single = 0
    J = 20.0
    for k in range(240):
        if push and k == 15:
            env.d.qvel[2] += J / 96.74
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        acts.append(a.copy()); env.step(np.clip(a, env.lo, env.hi)); qs.append(env.d.qpos[env.qadr].copy())
        ys = env._sole_heights(env.d)
        lifts.append(float(max(ys[:3].min(), ys[3:].min())))
        if env.d.qpos[1] < .6: break
    qs = np.array(qs); acts = np.array(acts)
    ql = np.degrees(qs[:, LEG]); r = ql.max(0) - ql.min(0)
    return dict(n=len(acts), push=push,
                leg_range_mean=round(float(r.mean()), 2), leg_range_max=round(float(r.max()), 1),
                q_path_deg=round(float((np.abs(np.diff(qs, axis=0)) * 180 / math.pi).sum(1).mean()), 1),
                act_std_deg=round(float(math.degrees(acts.std(0).mean())), 2),
                lift_max=round(max(lifts), 3),
                act_to_rest_deg=round(float(math.degrees(np.abs(acts - QW[None]).mean())), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3c.pt', 'ppo_capture_t3d.pt',
              'ppo_vel_shape_2e_ck200k.pt', 'distill_policy.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o0 = one(env, pol, push=False); o1 = one(env, pol, push=True)
        out[f] = dict(nopush=o0, push=o1)
        print('%-28s NO-PUSH %s' % (f, o0), flush=True)
        print('%-28s PUSH    %s' % ('', o1), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_statue_check.json'), 'w'), indent=1)
