"""lipm_walk_shift2.py — T4: циклический LIPM-oracle с переносом веса, state machine.

Одношаговый oracle с weight shift прошёл (2.2 с, tilt 13.8°, alt 3, стопа -z +0.12).
Здесь — повторяем шаги: state machine: shift -> swing -> settle -> next side.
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


class WalkSM:
    def __init__(self, env, dist=0.2, hsw=0.05, dqz=0.06, t_shift=0.5, t_swing=0.5, t_settle=0.1, iters=8):
        self.env = env; self.o = L.LipmOracle(env, T=1.6, iters=iters)
        self.dist = dist; self.hsw = hsw; self.dqz = dqz
        self.t_shift = t_shift; self.t_swing = t_swing; self.t_settle = t_settle
        self.reset()

    def reset(self):
        env = self.env; o = self.o
        env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
        self.plant = {'L': o._foot_center(env.d, 'L').copy(), 'R': o._foot_center(env.d, 'R').copy()}
        self.swing = 'L'
        self.state = 'shift'
        self.t_state = 0.0
        self.n_swings = 0
        self.prev_side = None

    def _tgt(self, sd):
        return self.plant[sd].copy()

    def step(self, dt):
        env = self.env; o = self.o; d = env.d
        self.t_state += dt
        # --- state transitions
        if self.state == 'shift':
            if self.t_state >= self.t_shift:
                self.state = 'swing'; self.t_state = 0.0
                self.base_sw = self.plant[self.swing].copy()
        elif self.state == 'swing':
            if self.t_state >= self.t_swing:
                # commit landing: plant advances by dist (target), затем самокоррекция по фактической стопе
                self.plant[self.swing][2] = self.base_sw[2] + self.dist
                self.plant[self.swing][1] = self.base_sw[1]
                self.n_swings += 1
                self.state = 'settle'; self.t_state = 0.0
                self._actual_after = {'L': o._foot_center(env.d, 'L').copy(), 'R': o._foot_center(env.d, 'R').copy()}
        elif self.state == 'settle':
            # самокоррекция: после приземления plant = фактическая стопа (убирает накопленный дрейф)
            if self.t_state <= dt * 1.5 and getattr(self, '_actual_after', None) is not None:
                for sd in ('L', 'R'):
                    self.plant[sd] = self._actual_after[sd].copy()
                self._actual_after = None
            if self.t_state >= self.t_settle:
                self.swing = 'R' if self.swing == 'L' else 'L'
                self.state = 'shift'; self.t_state = 0.0
        # --- control
        other = 'R' if self.swing == 'L' else 'L'
        sgn = 1.0 if other == 'R' else -1.0     # CoM в сторону опорной стопы
        tgt_sw = self.plant[self.swing].copy(); tgt_st = self.plant[other].copy()
        cur_dqz = 0.0
        if self.state == 'shift':
            s = min(1.0, self.t_state / max(1e-9, self.t_shift)); ss = s * s * (3 - 2 * s)
            cur_dqz = self.dqz * sgn * ss
        elif self.state == 'swing':
            s = min(1.0, self.t_state / max(1e-9, self.t_swing)); ss = s * s * (3 - 2 * s)
            cur_dqz = self.dqz * sgn
            tgt_sw[2] = self.base_sw[2] + self.dist * ss
            tgt_sw[1] = self.base_sw[1] + self.hsw * math.sin(math.pi * ss)
        else:
            s = min(1.0, self.t_state / max(1e-9, self.t_settle))
            cur_dqz = self.dqz * sgn * (1 - s)
            tgt_sw[2] = self.base_sw[2] + self.dist
            tgt_sw[1] = self.base_sw[1]
        ctrl = o.qw.copy()
        for sd, tgt in ((self.swing, tgt_sw), (other, tgt_st)):
            qs = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qs))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        ctrl[o.idx['Left_leg_Z']] += cur_dqz; ctrl[o.idx['Right_leg_Z']] += cur_dqz
        return np.clip(ctrl, env.lo, env.hi), dict(swing=self.swing, state=self.state, dqz=cur_dqz)


def run(env, wo, seconds=8.0):
    wo.reset(); n = 0; tilt = []; alt = 0; last = None; vv = []; p0 = env.d.qpos[[0, 2]].copy()
    for k in range(int(seconds * 30)):
        ctrl, info = wo.step(1 / 30.0)
        env.step(ctrl); n += 1
        lc, rc = foot_contacts(env)
        sd = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if sd is not None:
            if sd != last and last is not None: alt += 1
            last = sd
        _, quat, tl, _ = env.model_state(); tilt.append(float(tl)); vv.append(float(env.d.qvel[2]))
        if float(env.d.qpos[1]) < .6 or torso_up_y(quat) < .80: break
    return dict(n=n, surv=round(n / 30.0, 2), vfwd=round(float(np.mean(vv)), 3),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2), alt=alt,
                tilt_max=round(float(max(tilt)), 1), h=round(float(env.d.qpos[1]), 3),
                swings=wo.n_swings)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for dist in (0.10, 0.15, 0.20):
        for dqz in (0.04, 0.06):
            for ts in (0.35, 0.5):
                wo = WalkSM(env, dist=dist, hsw=0.05, dqz=dqz, t_shift=ts, t_swing=0.5, t_settle=0.1)
                s = run(env, wo, seconds=8.0); rec = dict(dist=dist, dqz=dqz, t_shift=ts, **s); out.append(rec)
                print(rec, flush=True)
    out.sort(key=lambda x: (-x['surv'], -x['alt']))
    print('\nTOP:', out[:4])
    json.dump(out, open(os.path.join(BC, 'lipm_walk_shift2_scan.json'), 'w'), indent=1)
