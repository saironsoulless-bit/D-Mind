"""survey_3f_traj.py — что на самом деле делает 3f_ck200k: путь, чистый сдвиг, развороты, окна прогресса."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from ppo_vel import yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
ARCH = os.path.join(os.path.dirname(os.path.dirname(HERE)), '_archive', 'ROXY_RL_PHASE_20261228', 'Data', 'bc')


def run(env, ck, steps=450):
    p = os.path.join(BC, ck)
    if not os.path.exists(p): p = os.path.join(ARCH, ck)
    pol, _ = load_pol(p)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    yaw0 = yaw_of(env.d.qpos[3:7]); pos0 = env.d.qpos[[0, 2]].copy()
    ps = [pos0.copy()]; yaws = [yaw0]; vs = []; vself = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ps.append(env.d.qpos[[0, 2]].copy())
        yaws.append(yaw_of(env.d.qpos[3:7]))
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vs.append(vx * np.sin(yaw0) + vz * np.cos(yaw0))          # по начальному курсу
        vself.append(vx * np.sin(yaws[-1]) + vz * np.cos(yaws[-1]))  # по текущему курсу
        if env.d.qpos[1] < 0.6 or env.model_state()[2] >= 25: break
    ps = np.array(ps); n = len(vs)
    path = float(np.sum(np.linalg.norm(np.diff(ps, axis=0), axis=1)))
    net = float(np.linalg.norm(ps[-1] - pos0))
    yaw_rng = float(np.degrees(np.max(yaws) - np.min(yaws)))
    res = dict(ck=ck, n=n, surv=round(n / 30.0, 2), path=round(path, 2), net=round(net, 2),
               yaw_range_deg=round(yaw_rng, 0), vmean=round(float(np.mean(vs)), 3),
               vself_mean=round(float(np.mean(vself)), 3))
    for W in (15, 30, 45, 60):
        w = []
        for i in range(len(ps) - W):
            d = ps[i + W] - ps[i]
            w.append(abs(float(d[0] * np.sin(yaw0) + d[1] * np.cos(yaw0))) / (W / 30.0))
        if w:
            res['win%d_frac_moving' % W] = round(float(np.mean(np.array(w) >= 0.1)), 2)
            res['win%d_mean' % W] = round(float(np.mean(w)), 3)
    return res


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    out = {}
    for ck in ('ppo_vel_shape_3f_ck200k.pt', 'ppo_vel_shape_3d_ck301k.pt', 'ppo_vel_shape_2e_ck200k.pt',
               'ppo_vel_shape_3p.pt', 'ppo_vel_shape_3a.pt', 'ppo_vel_shape_3e.pt'):
        o = run(env, ck); out[ck] = o
        print('%-30s %s' % (ck, json.dumps(o)), flush=True)
    json.dump(out, open(os.path.join(BC, 'survey_3f_traj.json'), 'w'), indent=1)
