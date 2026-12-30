"""lipm_one_step_shift.py — одношаговый oracle С ПЕРЕНОСОМ ВЕСА (abduction → CoM к опорной),
затем подъём/перенос левой стопы. Проверяет: может ли модель хотя бы один шаг с weight shift.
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

BC = L.BC


def run(env, dist=0.15, hsw=0.06, dqz=0.10, t_shift=0.5, t_swing=0.5, t_hold=1.0, iters=8):
    o = L.LipmOracle(env, T=1.6, iters=iters)
    env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
    QW = o.qw.copy(); d = env.d
    fL0 = o._foot_center(d, 'L').copy(); fR0 = o._foot_center(d, 'R').copy()
    n = 0; tilt_max = 0.0; alt = 0; last = None; comx_max = 0.0
    for k in range(int((0.2 + t_shift + t_swing + t_hold) * 30)):
        t = k / 30.0
        ctrl = QW.copy()
        # фаза переноса веса: dqz к правой (опорной) — leg_Z +dq сдвигает CoM в +x (к правой стопе)
        if t < 0.2:
            s = t / 0.2
            cur_dqz = 0.0
            tgtL = fL0.copy(); tgtR = fR0.copy(); swing_on = False
        elif t < 0.2 + t_shift:
            s = (t - 0.2) / t_shift; ss = s * s * (3 - 2 * s)
            cur_dqz = dqz * ss
            tgtL = fL0.copy(); tgtR = fR0.copy(); swing_on = False
        elif t < 0.2 + t_shift + t_swing:
            s = (t - 0.2 - t_shift) / t_swing; ss = s * s * (3 - 2 * s)
            cur_dqz = dqz
            tgtL = fL0.copy(); tgtL[2] = fL0[2] + dist * ss; tgtL[1] = fL0[1] + hsw * math.sin(math.pi * ss)
            tgtR = fR0.copy(); swing_on = True
        else:
            s = (t - (0.2 + t_shift + t_swing))
            cur_dqz = dqz * math.exp(-s / 0.25)
            tgtL = fL0.copy(); tgtL[2] = fL0[2] + dist; tgtL[1] = fL0[1]
            tgtR = fR0.copy(); swing_on = True
        for sd, tgt in (('L', tgtL), ('R', tgtR)):
            qs = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qs))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        ctrl[o.idx['Left_leg_Z']] += cur_dqz; ctrl[o.idx['Right_leg_Z']] += cur_dqz
        env.step(np.clip(ctrl, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        sd = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if sd is not None and sd != last and last is not None: alt += 1
        if sd is not None: last = sd
        _, quat, tilt, _ = env.model_state()
        tilt_max = max(tilt_max, float(tilt)); comx_max = max(comx_max, float(d.com_qpos_x) if hasattr(d, 'com_qpos_x') else float(d.subtree_com[1][0]))
        if float(d.qpos[1]) < .6 or torso_up_y(quat) < .80: break
    return dict(n=n, surv=round(n / 30.0, 2), tilt_max=round(tilt_max, 1), alt=alt,
                h=round(float(d.qpos[1]), 3), comx_max=round(comx_max, 3), z_end=round(float(d.qpos[2]), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for dqz in (0.06, 0.10, 0.14):
        for dist in (0.05, 0.10, 0.15):
            for hsw in (0.03, 0.06):
                try:
                    o = run(env, dist=dist, hsw=hsw, dqz=dqz)
                    out.append(dict(dqz=dqz, dist=dist, hsw=hsw, **o)); print(out[-1], flush=True)
                except Exception as e:
                    print('ERR', dqz, dist, hsw, str(e)[:100], flush=True)
    out.sort(key=lambda x: -x['surv'])
    print('\nTOP:', out[:4])
    json.dump(out, open(os.path.join(BC, 'lipm_one_step_shift.json'), 'w'), indent=1)
