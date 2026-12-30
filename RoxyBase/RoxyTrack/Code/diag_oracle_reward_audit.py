"""diag_oracle_reward_audit.py — что T3d-награда даёт настоящему шагу (oracle) vs «статуе».

Гоняем oracle one-step (weight shift) ЧЕРЕЗ CaptureRoll (те же формулы награды, PUSH_PROB=0),
с весами T3d (w_alive 0, w_step 3, w_xi .5, w_vel 2, w_alt 1, w_tilt .8, tilt_both 1, ds .1).
Сравниваем со «статуей» (ppo_capture_t3d.pt), также через CaptureRoll.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C
import lipm_oracle as L

BC = C.BC


def setup():
    C.XI_SINGLE = 1; C.VEL_SINGLE = 1; C.ALIVE_BOTH_MULT = 0.5; C.TILT_BOTH_W = 1.0
    C.W_ALIVE = 0.0; C.W_STEP = 3.0; C.W_XI = 0.5; C.W_VEL = 2.0; C.W_ALT = 1.0
    C.W_DS = 0.1; C.W_TILT = 0.8; C.PUSH_PROB = 0.0; C.V_TARGET = 0.3
    C.STEP_SIGMA = 0.15


def oracle_ctrl(o, t, fL0, fR0, dist=0.2, hsw=0.05, dqz=0.06, t_shift=0.5, t_swing=0.5, t_hold=1.0):
    env = o.env; d = env.d
    if t < 0.2:
        cur = 0.0; tL = fL0.copy(); tR = fR0.copy()
    elif t < 0.2 + t_shift:
        s = (t - 0.2) / t_shift; ss = s * s * (3 - 2 * s); cur = dqz * ss; tL = fL0.copy(); tR = fR0.copy()
    elif t < 0.2 + t_shift + t_swing:
        s = (t - 0.2 - t_shift) / t_swing; ss = s * s * (3 - 2 * s); cur = dqz
        tL = fL0.copy(); tL[2] += dist * ss; tL[1] += hsw * math.sin(math.pi * ss); tR = fR0.copy()
    else:
        s = t - (0.2 + t_shift + t_swing); cur = dqz * math.exp(-s / 0.25)
        tL = fL0.copy(); tL[2] += dist; tL[1] = fL0[1]; tR = fR0.copy()
    ctrl = o.qw.copy()
    for sd, tgt in (('L', tL), ('R', tR)):
        qsx = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
        qik = o._ik_leg(sd, tgt, np.array(qsx))
        ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
        ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
    ctrl[o.idx['Left_leg_Z']] += cur; ctrl[o.idx['Right_leg_Z']] += cur
    return np.clip(ctrl, env.lo, env.hi)


def audit(name, env, ctrl_fn, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123)); roll.reset()
    rew = []; comp = dict(r_step=0.0, r_xi=0.0, r_vel=0.0, r_slide=0.0, r_ds=0.0, lean=0.0, alt=0.0, tilt=0.0); n = 0
    for k in range(steps):
        a = ctrl_fn(k, roll)
        ob, r, term, trunc, info = roll.step(a); n += 1
        rew.append(r)
        comp['r_step'] += info['r_step']; comp['r_xi'] += info['r_xi']; comp['r_vel'] += info.get('r_vel', 0.0)
        comp['r_slide'] += info['r_slide']; comp['alt'] += info['alt']; comp['tilt'] += float(info['tilt']) / 60.0
        if term or trunc: break
    return dict(name=name, n=n, rew_mean=round(float(np.mean(rew)), 4), rew_sum=round(float(np.sum(rew)), 3),
                alt=int(roll.alt), err=(round(float(np.mean(roll.land_err)), 3) if roll.land_err else None),
                n_land=int(roll.n_land))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    setup()
    out = {}
    # statue
    pol, _ = load_policy(os.path.join(BC, 'ppo_capture_t3d.pt'))
    out['statue_t3d'] = audit('statue_t3d', env, lambda k, roll: pol(torch.as_tensor(roll.obs[None], dtype=torch.float32)).detach().numpy()[0])
    print(out['statue_t3d'], flush=True)
    # oracle one step
    o = L.LipmOracle(env, T=1.6, iters=8)
    env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
    fL0 = o._foot_center(env.d, 'L').copy(); fR0 = o._foot_center(env.d, 'R').copy()
    def ctrl_fn(k, roll):
        return oracle_ctrl(o, k / 30.0, fL0, fR0)
    out['oracle_step'] = audit('oracle_step', env, ctrl_fn)
    print(out['oracle_step'], flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_oracle_reward_audit.json'), 'w'), indent=1)
