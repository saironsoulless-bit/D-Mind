"""lipm_one_step.py — T4, решающий минимальный тест: может ли модель сделать ОДИН шаг.

Сценарий (аналитически, IK по цели стопы):
  старт — стойка stand_work_clip; 0.3 с стоим;
  фаза 1 (0.5 с): переносим вес на правую (stance) — CoM-таргет над правой стопой (через наклон корпуса
                  hip/ankle), поднимаем левую (swing) на hsw;
  фаза 2 (0.4 с): переставляем левую вперёд на dist и ставим;
  фаза 3 (1.0 с): стоим на обеих (по цели) 1 с.
Метрика: surv, tilt_max, факт переступания (alt), сдвиг.
Если НЕ получается и одного шага — предел модели/контактов/актуаторов, а не RL.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch, mujoco
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import lipm_oracle as L
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y

BC = L.BC


def run(env, dist=0.15, hsw=0.08, t1=0.5, t2=0.4, t3=1.0, leanx=0.0, use_shift=True):
    o = L.LipmOracle(env, T=1.6, iters=10)
    env._cache.clear(); env.set_clip(L.CLIP); env.reset(frame=0)
    QW = o.qw.copy()
    d = env.d
    footL0 = o._foot_center(d, 'L').copy(); footR0 = o._foot_center(d, 'R').copy()
    com0, v0 = o.com_v()
    hipx = 0.0
    n = 0; tilt_max = 0.0; alt = 0; last = None; alt_frames = 0
    phases = []
    for k in range(int((0.3 + t1 + t2 + t3) * 30)):
        t = k / 30.0
        ctrl = QW.copy()
        # фазы
        if t < 0.3:
            # стоим: цели = исходные стопы
            tgtL = footL0.copy(); tgtR = footR0.copy(); lift = 0.0; shift = 0.0
        elif t < 0.3 + t1:
            s = (t - 0.3) / t1
            s = s * s * (3 - 2 * s)
            tgtL = footL0.copy(); tgtL[1] = footL0[1] + hsw * math.sin(math.pi * min(1.0, s * 2.0)) if s < 0.5 else footL0[1] + hsw * (1 - (s - 0.5) / 0.5) * 0
            tgtR = footR0.copy()
            shift = s * leanx * (1 if use_shift else 0)
            # перенос CoM к правой: сдвиг таргета стопы ЛЕВОЙ к правой? проще — наклон: сдвигаем цель обеих стоп
        elif t < 0.3 + t1 + t2:
            s = (t - 0.3 - t1) / t2
            s = s * s * (3 - 2 * s)
            tgtL = footL0.copy(); tgtL[2] = footL0[2] + dist * s; tgtL[1] = footL0[1] + hsw
            tgtR = footR0.copy(); shift = leanx * (1 if use_shift else 0)
        else:
            s = math.exp(-(t - (0.3 + t1 + t2)) / 0.25)
            tgtL = footL0.copy(); tgtL[2] = footL0[2] + dist; tgtL[1] = footL0[1]
            tgtR = footR0.copy(); shift = leanx * s * (1 if use_shift else 0)
        for sd, tgt in (('L', tgtL), ('R', tgtR)):
            qs = [float(d.qpos[o._q(sd, 0)]), float(d.qpos[o._q(sd, 1)])]
            qik = o._ik_leg(sd, tgt, np.array(qs))
            ctrl[o.idx[o.jn[sd][0]]] = qik[0]; ctrl[o.idx[o.jn[sd][1]]] = qik[1]
            ctrl[o.idx[o.jn[sd][2]]] = -(qik[0] + qik[1])
        if shift != 0:
            ctrl[o.idx['Left_leg_Z']] += shift; ctrl[o.idx['Right_leg_Z']] += shift
        env.step(np.clip(ctrl, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        sdl = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if sdl is not None:
            alt_frames += 1
            if sdl != last and last is not None: alt += 1
            last = sdl
        _, quat, tilt, _ = env.model_state()
        tilt_max = max(tilt_max, float(tilt))
        if float(env.d.qpos[1]) < .6 or torso_up_y(quat) < .80: break
    return dict(n=n, surv=round(n / 30.0, 2), tilt_max=round(tilt_max, 1), alt=alt, alt_frames=alt_frames,
                h=round(float(env.d.qpos[1]), 3), z_end=round(float(env.d.qpos[2] - 0.0), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for dist in (0.05, 0.10, 0.15, 0.20):
        for hsw in (0.03, 0.06, 0.10):
            try:
                o = run(env, dist=dist, hsw=hsw)
                out.append(dict(dist=dist, hsw=hsw, **o)); print(out[-1], flush=True)
            except Exception as e:
                print('ERR', dist, hsw, str(e)[:120], flush=True)
    out.sort(key=lambda x: (-x['surv'], -x['alt']))
    print('\nTOP:', out[:5])
    json.dump(out, open(os.path.join(BC, 'lipm_one_step.json'), 'w'), indent=1)
