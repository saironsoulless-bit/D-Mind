"""make_oracle_step_gif.py — GIF успешного одношагового LIPM-oracle с переносом веса
(dqz=0.06, dist=0.2, hsw=0.05; 2.2 с, tilt 13.8°, alt 3, foot L +0.12 м).
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import lipm_oracle as L
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
import lipm_one_step_shift as S

BC = L.BC


def record(env, dist=0.2, hsw=0.05, dqz=0.06, t_shift=0.5, t_swing=0.5, t_hold=1.0, iters=8):
    o = L.LipmOracle(env, T=1.6, iters=iters)
    env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
    QW = o.qw.copy(); d = env.d
    fL0 = o._foot_center(d, 'L').copy(); fR0 = o._foot_center(d, 'R').copy()
    fr = []; n = 0
    for k in range(int((0.2 + t_shift + t_swing + t_hold) * 30)):
        t = k / 30.0
        ctrl = QW.copy()
        if t < 0.2:
            cur_dqz = 0.0; tgtL = fL0.copy(); tgtR = fR0.copy()
        elif t < 0.2 + t_shift:
            s = (t - 0.2) / t_shift; ss = s * s * (3 - 2 * s)
            cur_dqz = dqz * ss; tgtL = fL0.copy(); tgtR = fR0.copy()
        elif t < 0.2 + t_shift + t_swing:
            s = (t - 0.2 - t_shift) / t_swing; ss = s * s * (3 - 2 * s)
            cur_dqz = dqz
            tgtL = fL0.copy(); tgtL[2] = fL0[2] + dist * ss; tgtL[1] = fL0[1] + hsw * math.sin(math.pi * ss)
            tgtR = fR0.copy()
        else:
            s = (t - (0.2 + t_shift + t_swing))
            cur_dqz = dqz * math.exp(-s / 0.25)
            tgtL = fL0.copy(); tgtL[2] = fL0[2] + dist; tgtL[1] = fL0[1]
            tgtR = fR0.copy()
        for sd, tgt in (('L', tgtL), ('R', tgtR)):
            qs = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qs))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        ctrl[o.idx['Left_leg_Z']] += cur_dqz; ctrl[o.idx['Right_leg_Z']] += cur_dqz
        env.step(np.clip(ctrl, env.lo, env.hi)); n += 1
        pos, quat, tilt, _ = env.model_state()
        rp, rq, _, _ = env.ref_state(min(env.frame, env.T - 1))
        fr.append(dict(pos=np.asarray(pos).copy(), quat=np.asarray(quat).copy(), root=env.d.qpos[0:3].copy(),
                       h=float(env.d.qpos[1]), ncon=int(env.policy_ncon()), v=float(env.d.qvel[2]),
                       tilt=float(tilt), alt=0, mpjpe=float(np.linalg.norm(pos - rp, axis=1).mean()),
                       rpos=np.asarray(rp).copy(), rquat=np.asarray(rq).copy(), ncon_ref=int(env.ref_ncon(min(env.frame, env.T - 1)))))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    return fr, n


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    fr, n = record(env)
    print('frames', n, 'surv', round(n / 30.0, 2))
    import make_capture_gifs as G
    G.export('oracle_one_step_weightshift', 'LIPM oracle + weight shift (abduction 0.06)', fr,
             'T4 oracle: 1 step with weight shift (dqz=.06, dist=.2, hsw=.05)')
