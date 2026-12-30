"""lipm_walk_shift.py — T4: циклический LIPM-oracle с ПЕРЕНОСОМ ВЕСА (abduction).

Найдено: одношаговый oracle без переноса веса падает (tilt 48°), с переносом (leg_Z 0.06 к опорной)
проходит 2.2 с (tilt 13.8°, alt 3, стопа переставлена).
Здесь: цикл: shift к R → swing L вперёд → shift к L → swing R вперёд → ...

Каждый swing: target = текущая позиция стопы + dist (фиксируется на старте swing).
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


class WalkShiftOracle:
    def __init__(self, env, dist=0.15, hsw=0.05, dqz=0.06, t_shift=0.35, t_swing=0.5, t_settle=0.15, iters=8):
        self.env = env; self.o = L.LipmOracle(env, T=1.6, iters=iters)
        self.dist = dist; self.hsw = hsw; self.dqz = dqz
        self.t_shift = t_shift; self.t_swing = t_swing; self.t_settle = t_settle
        self.P = t_shift + t_swing + t_settle   # период одного шага
        self.reset()

    def reset(self):
        env = self.env; o = self.o
        env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
        self.fL = o._foot_center(env.d, 'L').copy()
        self.fR = o._foot_center(env.d, 'R').copy()
        self.plant = {'L': self.fL.copy(), 'R': self.fR.copy()}
        self.swing_side = 'L'
        self.t0 = 0.0
        self.alt = 0
        self.last_contact = None
        self.n_steps = 0

    def step(self, t):
        env = self.env; o = self.o; d = env.d
        tau = (t - self.t0) % self.P
        side = self.swing_side
        other = 'R' if side == 'L' else 'L'
        # фазы: shift (0..t_shift) → swing (..t_swing) → settle
        if tau < self.t_shift:
            s = tau / self.t_shift; ss = s * s * (3 - 2 * s)
            # shift toward stance (other) side: for swing L, shifting CoM to +x (R side) => dq positive
            cur_dqz = (self.dqz if other == 'R' else -self.dqz) * ss
            tgt_sw = self.plant[side].copy(); tgt_st = self.plant[other].copy(); lifted = False
        elif tau < self.t_shift + self.t_swing:
            s = (tau - self.t_shift) / self.t_swing; ss = s * s * (3 - 2 * s)
            cur_dqz = (self.dqz if other == 'R' else -self.dqz)
            tgt_sw = self.plant[side].copy(); tgt_sw[2] += self.dist * ss
            tgt_sw[1] += self.hsw * math.sin(math.pi * ss)
            tgt_st = self.plant[other].copy(); lifted = True
        else:
            s = (tau - self.t_shift - self.t_swing) / self.t_settle
            cur_dqz = (self.dqz if other == 'R' else -self.dqz) * (1 - s)
            tgt_sw = self.plant[side].copy(); tgt_sw[2] += self.dist; tgt_sw[1] = self.plant[side][1]
            tgt_st = self.plant[other].copy(); lifted = True
        if tau >= self.P - 1e-9:
            pass
        # at end of swing: commit plant
        if tau >= self.t_shift + self.t_swing and not getattr(self, '_committed_%s' % side, False):
            self.plant[side][2] += self.dist
            setattr(self, '_committed_%s' % side, True)
            self.n_steps += 1
            self.swing_side = other
            self.t0 = t
        ctrl = o.qw.copy()
        for sd, tgt in ((side, tgt_sw), (other, tgt_st)):
            qs = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qs))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        ctrl[o.idx['Left_leg_Z']] += cur_dqz; ctrl[o.idx['Right_leg_Z']] += cur_dqz
        return np.clip(ctrl, env.lo, env.hi), dict(side=side, tau=tau, cur_dqz=cur_dqz)


def run(env, wo, seconds=8.0, record=False):
    wo.reset(); fr = []; n = 0; tilt = []; alt = 0; last = None; vv = []
    p0 = env.d.qpos[[0, 2]].copy()
    for k in range(int(seconds * 30)):
        ctrl, info = wo.step(k / 30.0)
        env.step(ctrl); n += 1
        lc, rc = foot_contacts(env)
        sd = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if sd is not None:
            if sd != last and last is not None: alt += 1
            last = sd
        _, quat, tl, _ = env.model_state(); tilt.append(float(tl)); vv.append(float(env.d.qvel[2]))
        if record:
            pos, q, _, _ = env.model_state(); rp, rq, _, _ = env.ref_state(min(env.frame, env.T - 1))
            fr.append(dict(pos=np.asarray(pos).copy(), quat=np.asarray(q).copy(), root=env.d.qpos[0:3].copy(),
                           h=float(env.d.qpos[1]), ncon=int(env.policy_ncon()), v=float(env.d.qvel[2]),
                           tilt=float(tl), alt=int(alt), mpjpe=float(np.linalg.norm(pos - rp, axis=1).mean()),
                           rpos=np.asarray(rp).copy(), rquat=np.asarray(rq).copy(),
                           ncon_ref=int(env.ref_ncon(min(env.frame, env.T - 1)))))
        if float(env.d.qpos[1]) < .6 or torso_up_y(quat) < .80: break
    return dict(n=n, surv=round(n / 30.0, 2), vfwd=round(float(np.mean(vv)), 3),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2), alt=alt,
                tilt_max=round(float(max(tilt)), 1), h=round(float(env.d.qpos[1]), 3),
                n_switches_commit=wo.n_steps), fr


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for dist in (0.05, 0.10, 0.15, 0.20):
        for dqz in (0.04, 0.06, 0.08):
            for ts in (0.3, 0.5):
                try:
                    wo = WalkShiftOracle(env, dist=dist, hsw=0.05, dqz=dqz, t_shift=ts, t_swing=0.5, t_settle=0.1)
                    s, _ = run(env, wo, seconds=8.0)
                    rec = dict(dist=dist, dqz=dqz, t_shift=ts, **s); out.append(rec)
                    print(rec, flush=True)
                except Exception as e:
                    print('ERR', dist, dqz, ts, str(e)[:100], flush=True)
    out.sort(key=lambda x: (-x['surv'], -x['alt']))
    print('\nTOP:', out[:5])
    json.dump(out, open(os.path.join(BC, 'lipm_walk_shift_scan.json'), 'w'), indent=1)
