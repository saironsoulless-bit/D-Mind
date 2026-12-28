"""diag_slide.py — приказ (13): slide metric + проверка lift/alt на артефакты.

slide: для каждой стопы в contact-фазе (её sole geom center y < contact_th) скорость точки контакта в xz:
       |Δ(geom_xpos[g][[0,2]])| / dt, усреднённая по sole-геомам стопы → per-foot speed; затем mean/max по кадрам.
lift: реальная y-координата нижней точки sole-капсулы (min по геомам стопы) — уже _sole_heights (y центр − радиус).
alt:   смены single-support, где single-support держится > 5 кадров (фильтр flicker); сравнить с наивным alt.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CONTACT_TH = 0.005


def foot_speed(env, prev):
    """Возвращает (speed_L xz, speed_R xz) скорости центров sole-геом в xz, м/с."""
    if prev is None:
        return 0.0, 0.0
    out = {'Left': [], 'Right': []}
    for g in env._sole:
        nm = env.m.geom(g).name
        side = 'Left' if 'Left' in nm else 'Right'
        dx = env.d.geom_xpos[g][0] - prev[g][0]
        dz = env.d.geom_xpos[g][2] - prev[g][2]
        out[side].append(np.hypot(dx, dz) / env.dt_ctrl)
    return max(out['Left']) if out['Left'] else 0.0, max(out['Right']) if out['Right'] else 0.0


def run(env, ckf):
    pol, ck = load_pol(os.path.join(BC, ckf))
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    vL = []; vR = []; inL = []; inR = []; lifts = []; alts = []
    prev = None; last_single = None; alt_naive = 0
    singles = []   # sequence of single-support labels per frame
    for k in range(450):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        curL, curR = foot_speed(env, prev)
        prev = env.d.geom_xpos.copy()
        hl, hr = foot_heights(env); lc, rc = foot_contacts(env)
        lifts.append(max(hl, hr))
        # speed учитываем только для стопы в контакте
        if lc: vL.append(curL)
        if rc: vR.append(curR)
        # single-support
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        singles.append(s)
        if s is not None and last_single is not None and s != last_single:
            alt_naive += 1
        if s is not None: last_single = s
        if env.d.qpos[1] < 0.6 or float(tilt:=env.model_state()[2]) >= 25.0: break
    n = len(singles)
    # alt с фильтром: single-support сегменты длиной > 5 кадров
    segs = []; cur = None; cnt = 0
    for s in singles:
        if s == cur and s is not None: cnt += 1
        else:
            if cur is not None and cnt > 5: segs.append((cur, cnt))
            cur = s; cnt = 1 if s is not None else 0
    if cur is not None and cnt > 5: segs.append((cur, cnt))
    alt_filt = sum(1 for i in range(1, len(segs)) if segs[i][0] != segs[i-1][0])
    allv = vL + vR
    out = dict(ckpt=ckf, surv_s=round(n / 30.0, 2), disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 3),
               slide_mean=round(float(np.mean(allv)) if allv else 0.0, 3),
               slide_max=round(float(np.max(allv)) if allv else 0.0, 3),
               slide_mean_L=round(float(np.mean(vL)) if vL else 0.0, 3),
               slide_mean_R=round(float(np.mean(vR)) if vR else 0.0, 3),
               frac_slide_gt_0_3=round(float(np.mean(np.array(allv) > 0.3)) if allv else 0.0, 2),
               lift_max=round(float(np.max(lifts)), 3), lift_mean=round(float(np.mean(lifts)), 3),
               alt_naive=int(alt_naive), alt_filtered=int(alt_filt),
               single_segments=len(segs))
    print('%-30s %s' % (ckf, json.dumps(out)))
    return out


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for ckf in ('ppo_vel_shape_3j.pt', 'ppo_vel_shape_3j_ck200k.pt', 'ppo_vel_shape_3j_ck301k.pt',
                'ppo_vel_shape_3d_ck301k.pt', 'ppo_vel_shape_2e_ck200k.pt', 'ppo_vel_shape_3g_ck301k.pt',
                'ppo_vel_shape_3e.pt'):
        res[ckf] = run(env, ckf)
    json.dump(res, open(os.path.join(BC, 'diag_slide.json'), 'w'), indent=1)
    print('saved diag_slide.json')


if __name__ == '__main__':
    main()
