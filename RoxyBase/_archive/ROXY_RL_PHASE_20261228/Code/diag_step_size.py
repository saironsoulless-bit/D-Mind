"""diag_step_size.py — честный вопрос директора: stage2e/3p — шаги или переступание на месте?

Меряем: суммарный root_disp к t=2.5s (до падения) и к концу; подъём стопы (реальный y нижней точки),
перенос стопы в xz (длина шага) для каждого single-support сегмента, скорость стопы в воздухе,
кол-во реальных single-support сегментов >5 кадров.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def sole_center(env, side):
    """Средняя xz-точка sole-геом стопы (по контактным капсулам)."""
    xs = []
    for g in env._sole:
        nm = env.m.geom(g).name
        if side in nm:
            xs.append(env.d.geom_xpos[g])
    return np.mean(np.array(xs), axis=0) if xs else None


def run(env, ckf):
    pol, ck = load_pol(os.path.join(BC, ckf))
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy(); yaw0 = yaw_of(env.d.qpos[3:7])
    prevL = sole_center(env, 'Left'); prevR = sole_center(env, 'Right')
    rows = []; segs = []; cur = None; cnt = 0; seg_start = None
    for k in range(450):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        cL = sole_center(env, 'Left'); cR = sole_center(env, 'Right')
        hl, hr = foot_heights(env); lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        disp = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
        rows.append(dict(k=k, t=round(k / 30, 2), disp=round(disp, 3), hl=round(hl, 3), hr=round(hr, 3),
                         single=s, tilt=round(float(env.model_state()[2]), 1)))
        # step length: displacement of the swing foot from its position at segment start to end (relative to root)
        if s is not None:
            if s != cur:
                if cur is not None and cnt > 5:
                    segs.append(dict(label=cur, frames=cnt, start=seg_start, end=k - 1))
                cur = s; cnt = 1; seg_start = k
            else:
                cnt += 1
        else:
            if cur is not None and cnt > 5:
                segs.append(dict(label=cur, frames=cnt, start=seg_start, end=k - 1))
            cur = None; cnt = 0
        if env.d.qpos[1] < 0.6 or float(env.model_state()[2]) >= 25.0: break
    n = len(rows)
    # displacement before fall onset: t=2.5 s (75 frames)
    d25 = rows[min(74, n - 1)]['disp']
    # per-segment: swing foot's displacement relative to root during the segment
    steps = []
    for sg in segs:
        a0, a1 = sg['start'], min(sg['end'], n - 1)
        # swing side = opposite of stance label (during single-support, other foot is lifted)
        # measure max height of lifted foot and its xz excursion relative to root
    maxlift = max(max(r['hl'], r['hr']) for r in rows)
    # foot clearance per single-support frames: lifted foot height
    lifts = []
    for r in rows:
        if r['single'] == 'L': lifts.append(r['hr'])
        elif r['single'] == 'R': lifts.append(r['hl'])
    out = dict(ckpt=ckf, surv_s=round(n / 30.0, 2), disp_end=round(rows[-1]['disp'], 3),
               disp_at_2_5s=round(d25, 3), tilt_max=round(max(r['tilt'] for r in rows), 1),
               single_segments=[dict(label=s_['label'], frames=s_['frames']) for s_ in segs],
               n_single_gt5=len(segs), max_lift=round(maxlift, 3),
               lift_during_single_mean=round(float(np.mean(lifts)) if lifts else 0.0, 3),
               lift_during_single_max=round(float(max(lifts)) if lifts else 0.0, 3))
    print('%-28s %s' % (ckf, json.dumps(out)))
    return out, rows


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for ckf in ('ppo_vel_shape_2e_ck200k.pt', 'ppo_vel_shape_3p.pt', 'ppo_vel_shape_3p_ck301k.pt', 'ppo_vel_shape_2e.pt'):
        o, rows = run(env, ckf); res[ckf] = dict(summary=o, rows=rows)
    json.dump(res, open(os.path.join(BC, 'diag_step_size.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
