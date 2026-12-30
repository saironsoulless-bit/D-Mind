"""diag_joint_excursion.py — «политика как статуя»: реально ли суставы почти не двигаются?

Метрики на эпизод (без толчка, stand_work, frame 0, до 8 с):
  • суставы: mean по 48 суставам размах (max−min) угла за эпизод (град), median, max по суставу;
  • суммарная абсолютная работа: mean|dq| на шаг (рад/шаг), и путь q = Σ|dq|;
  • mean |a − q_rest| (насколько далеко действие от позы стойки);
  • для сравнения: oracle (weight-shift шаг), stage2e, distill.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC
QW = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(float)


def rollouts(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    qs = [env.d.qpos[env.qadr].copy()]; acts = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        a = np.clip(a, env.lo, env.hi); acts.append(a.copy())
        env.step(a); qs.append(env.d.qpos[env.qadr].copy())
        if env.d.qpos[1] < .6: break
    return np.array(qs), np.array(acts)


def stats(name, qs, acts):
    q = np.degrees(qs); rng = q.max(0) - q.min(0)
    dq = np.abs(np.diff(qs, axis=0)) * 180 / math.pi
    dist = np.abs(acts - QW[None, :]).mean()
    out = dict(name=name, n=int(len(qs) - 1), mean_range_deg=round(float(rng.mean()), 2),
               median_range_deg=round(float(np.median(rng)), 2), max_range_deg=round(float(rng.max()), 1),
               range_leg_deg=round(float(rng[[32, 33, 35, 41, 42, 44]].mean()), 2),
               dq_mean_deg_per_step=round(float(dq.mean()), 3),
               q_path_deg=round(float(dq.sum(axis=1).mean()), 1),
               act_dist_rest_deg=round(float(math.degrees(dist)), 2))
    return out


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3c.pt', 'ppo_capture_step.pt',
              'ppo_capture_t3c_ck51k.pt', 'ppo_capture_t3d.pt', 'ppo_vel_shape_2e_ck200k.pt',
              'distill_policy.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        qs, acts = rollouts(env, pol)
        s = stats(f, qs, acts); out.append(s)
        print(s, flush=True)
    # oracle one step with weight shift
    import lipm_oracle as L
    import math as M
    o = L.LipmOracle(env, T=1.6, iters=8)
    env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
    qs = [env.d.qpos[env.qadr].copy()]; acts = []
    dist, hsw, dqz, t_shift, t_swing, t_hold = 0.2, 0.05, 0.06, 0.5, 0.5, 1.0
    fL0 = o._foot_center(env.d, 'L').copy(); fR0 = o._foot_center(env.d, 'R').copy()
    for k in range(int((0.2 + t_shift + t_swing + t_hold) * 30)):
        t = k / 30.0; ctrl = o.qw.copy()
        if t < 0.2: cur = 0.0; tL = fL0.copy(); tR = fR0.copy()
        elif t < 0.2 + t_shift:
            s = (t - 0.2) / t_shift; ss = s * s * (3 - 2 * s); cur = dqz * ss; tL = fL0.copy(); tR = fR0.copy()
        elif t < 0.2 + t_shift + t_swing:
            s = (t - 0.2 - t_shift) / t_swing; ss = s * s * (3 - 2 * s); cur = dqz
            tL = fL0.copy(); tL[2] += dist * ss; tL[1] += hsw * M.sin(M.pi * ss); tR = fR0.copy()
        else:
            s = t - (0.2 + t_shift + t_swing); cur = dqz * M.exp(-s / 0.25)
            tL = fL0.copy(); tL[2] += dist; tL[1] = fL0[1]; tR = fR0.copy()
        for sd, tgt in (('L', tL), ('R', tR)):
            qsx = [float(env.d.qpos[o._q(sd, 0)]), float(env.d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qsx))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        ctrl[o.idx['Left_leg_Z']] += cur; ctrl[o.idx['Right_leg_Z']] += cur
        np.clip(ctrl, env.lo, env.hi, out=ctrl); acts.append(ctrl.copy())
        env.step(ctrl); qs.append(env.d.qpos[env.qadr].copy())
        if env.d.qpos[1] < .6: break
    s = stats('oracle_step_weightshift', np.array(qs), np.array(acts)); out.append(s)
    print(s, flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_joint_excursion.json'), 'w'), indent=1)
