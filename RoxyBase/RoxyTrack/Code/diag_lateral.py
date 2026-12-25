"""diag_lateral.py — диагностика «падает вбок» (приказ 12-25 23:40, до любых ранов).

Оси MuJoCo: up = y (высота), горизонталь = (x, z). Раньше «forward (+z)» — падение вперёд; бок = ±x.
Считает по эпизодам gate_policy.pt и BC (bc_policy.pt):
- направление падения в момент терминации: lateral (|dx|) vs forward (|dz|) от старта;
- lateral margin (CoM_x − край опоры по x) покадрово: min(com_x - xmin, xmax - com_x);
- fore-aft margin (по z) — для сравнения;
- какая нога опорная в момент падения (контакт капсул Left/Right);
- yaw rate (root angular vel y, rad/s);
- step width (|x_L_foot − x_R_foot|) на кадрах опоры vs референс;
- входит ли lateral в текущий мировой CoM-терм: support_margin = min по всем рёбрам (включая x).
"""
import sys, json, os, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from world_com import support_margin

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
IDLE_NPZ = os.path.join(ROOT, 'Data', 'dataset_v4', 'npz', 'SomaUniform', '034550.npz')
ET_H, ET_TILT = 0.6, 0.8


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def support_info(env):
    """(полный margin, lateral margin, fore-aft margin, xmin,xmax,zmin,zmax, left_in_contact)"""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []; left = False; right = False
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            nm = m.geom(g).name
            if 'Left' in nm: left = True
            if 'Right' in nm: right = True
            for s in (-1, 1):
                pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    if len(pts) < 2:
        return None
    pts = np.array(pts)
    com = env.d.subtree_com[1]
    xmin, xmax = pts[:, 0].min(), pts[:, 0].max()
    zmin, zmax = pts[:, 1].min(), pts[:, 1].max()
    mx = min(com[0] - xmin, xmax - com[0])   # lateral (x)
    mz = min(com[2] - zmin, zmax - com[2])   # fore-aft (z)
    return float(min(mx, mz)), float(mx), float(mz), float(com[0]), float(com[2]), left, right


def step_width(env):
    m = env.m
    lf = env.d.xpos[m.body('Left_Foot').id]; rf = env.d.xpos[m.body('Right_Foot').id]
    return float(abs(lf[0] - rf[0]))


def run_episode(env, pol, npz, f0, max_steps=150):
    env._cache.clear(); env.set_clip(npz); T = env.T
    env.reset(frame=f0)
    p0 = env.d.qpos[[0, 2]].copy()
    lat = []; fwd = []; fullm = []; yaw = []; sw = []; h = []; tilt = []; foot = []
    for k in range(max_steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        si = support_info(env)
        if si is not None:
            fullm.append(si[0]); lat.append(si[1]); fwd.append(si[2])
        yaw.append(float(env.d.qvel[4]))        # angular vel y = yaw
        sw.append(step_width(env))
        h.append(float(env.d.qpos[1]))
        _, quat, tl, _ = env.model_state(); tilt.append(float(tl))
        foot.append((si[5], si[6]) if si is not None else (False, False))
        if float(env.d.qpos[1]) < ET_H:
            break
    n = len(h)
    dx = float(env.d.qpos[0] - p0[0]); dz = float(env.d.qpos[2] - p0[1])
    lat = np.array(lat); fwd = np.array(fwd)
    return dict(steps=n, surv=round(n / 30.0, 2), dx=round(dx, 3), dz=round(dz, 3),
                lat_margin_start=round(float(lat[0]), 4) if len(lat) else None,
                lat_margin_end=round(float(lat[-1]), 4) if len(lat) else None,
                lat_margin_min=round(float(lat.min()), 4) if len(lat) else None,
                fwd_margin_end=round(float(fwd[-1]), 4) if len(fwd) else None,
                lat_margin_mean=round(float(lat.mean()), 4) if len(lat) else None,
                fwd_margin_mean=round(float(fwd.mean()), 4) if len(fwd) else None,
                yaw_rate_mean=round(float(np.mean(yaw)), 4), yaw_rate_end=round(float(yaw[-1]), 4),
                step_width_mean=round(float(np.mean(sw)), 4),
                left_only=round(float(np.mean([1.0 if (l and not r) else 0.0 for l, r in foot])), 2),
                right_only=round(float(np.mean([1.0 if (r and not l) else 0.0 for l, r in foot])), 2),
                both=round(float(np.mean([1.0 if (l and r) else 0.0 for l, r in foot])), 2),
                none=round(float(np.mean([1.0 if (not l and not r) else 0.0 for l, r in foot])), 2),
                tilt_end=round(float(tilt[-1]), 1), h_end=round(float(h[-1]), 3),
                lat_min_neg=round(float(min(lat.min(), 0)), 4) if len(lat) else None,
                frac_lat_pos=round(float((lat > 0).mean()), 2) if len(lat) else None,
                last_lat_margin=[round(float(x), 3) for x in lat[-6:]], last_h=[round(float(x), 3) for x in h[-6:]])


def main():
    out = {}
    env = make_env()
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rng = np.random.default_rng(11)
    pols = {}
    for nm, fn in (('gate_policy', 'gate_policy.pt'), ('BC', 'bc_policy.pt'), ('distill', 'distill_policy.pt')):
        pols[nm], _ = load_policy(os.path.join(BC, fn))
    for nm, pol in pols.items():
        rows = []
        for c in cands:
            env._cache.clear(); env.set_clip(c['npz']); T = env.T
            for e in range(10):
                f0 = int(rng.integers(0, max(1, T - 2)))
                rows.append(run_episode(env, pol, c['npz'], f0))
        lat_neg = [r for r in rows if (r['lat_margin_min'] or 0) < -0.001]
        fwd_neg = [r for r in rows if (r['fwd_margin_end'] or 0) < 0]
        dir_lat = [r for r in rows if abs(r['dx']) > 0.05 and abs(r['dx']) > abs(r['dz'])]
        dir_fwd = [r for r in rows if abs(r['dz']) > 0.05 and abs(r['dz']) >= abs(r['dx'])]
        def _m(key):
            v = [r[key] for r in rows if r[key] is not None]
            return round(float(np.mean(v)), 4) if v else None
        lat_vals = [r['lat_margin_min'] for r in rows if r['lat_margin_min'] is not None]
        out[nm] = dict(n=len(rows), surv_mean=round(float(np.mean([r['surv'] for r in rows])), 2),
                       lat_margin_min_mean=_m('lat_margin_min'),
                       lat_margin_mean_per_ep=_m('lat_margin_mean'),
                       frac_lat_positive=_m('frac_lat_pos'),
                       n_lat_valid=len(lat_vals),
                       dir_lateral=len(dir_lat), dir_forward=len(dir_fwd),
                       lat_down=len(lat_neg), fwd_out=len(fwd_neg),
                       yaw_rate_mean=_m('yaw_rate_mean'),
                       yaw_rate_end_mean=_m('yaw_rate_end'),
                       step_width_mean=_m('step_width_mean'),
                       left_only=round(float(np.mean([r['left_only'] for r in rows])), 2),
                       right_only=round(float(np.mean([r['right_only'] for r in rows])), 2),
                       both=round(float(np.mean([r['both'] for r in rows])), 2),
                       none=round(float(np.mean([r['none'] for r in rows])), 2),
                       examples=rows[:6])
        print('== %s (n=%d): surv %.2f | lat_margin min-mean %.4f mean %.4f frac>0 %.2f (valid %d) | dir lateral %d / forward %d | lat_down %d fwd_out %d | yaw mean %.3f end %.3f | step width %.3f | support L-only %.2f R-only %.2f both %.2f none %.2f' % (
            nm, len(rows), out[nm]['surv_mean'], out[nm]['lat_margin_min_mean'] or 0, out[nm]['lat_margin_mean_per_ep'] or 0,
            out[nm]['frac_lat_positive'] or 0, out[nm]['n_lat_valid'], len(dir_lat), len(dir_fwd), len(lat_neg), len(fwd_neg),
            out[nm]['yaw_rate_mean'] or 0, out[nm]['yaw_rate_end_mean'] or 0, out[nm]['step_width_mean'] or 0,
            out[nm]['left_only'], out[nm]['right_only'], out[nm]['both'], out[nm]['none']), flush=True)
        for r in rows[:3]:
            print('   ex: surv %.2f dx %.3f dz %.3f | lat %.4f..%.4f (min %.4f) fwd_end %.4f | last lat %s h %s' % (
                r['surv'], r['dx'], r['dz'], r['lat_margin_start'] or 0, r['lat_margin_end'] or 0, r['lat_margin_min'] or 0,
                r['fwd_margin_end'] or 0, r['last_lat_margin'], r['last_h']), flush=True)

    # reference step width & lateral margin
    env._cache.clear(); env.set_clip(cands[0]['npz']); T = env.T
    refs = []
    for c in cands:
        env._cache.clear(); env.set_clip(c['npz']); T = env.T
        for f in range(0, T, 10):
            env.reset(frame=f)
            s = support_info(env)
            if s is not None:
                refs.append((step_width(env), s[1], s[2]))
    refs = np.array(refs)
    print('REF: step width mean %.3f | lat margin mean %.4f | fwd margin mean %.4f (n=%d)' % (
        refs[:, 0].mean(), refs[:, 1].mean(), refs[:, 2].mean(), len(refs)))
    out['reference'] = dict(step_width_mean=round(float(refs[:, 0].mean()), 4),
                            lat_margin_mean=round(float(refs[:, 1].mean()), 4),
                            fwd_margin_mean=round(float(refs[:, 2].mean()), 4), n=int(len(refs)))
    # does the current world-CoM term include lateral? support_margin = min over all hull edges incl. x-edges
    env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
    si = support_info(env)
    print('current world-CoM term: support_margin = min(all edges) = %.4f ; lateral-only margin = %.4f ; min(lat,fwd)=%.4f' % (
        support_margin(env), si[1], min(si[1], si[2])))
    out['term_check'] = dict(support_margin=round(float(support_margin(env)), 4), lateral_margin=si[1], fwd_margin=si[2],
                             note='world_com.support_margin = min по всем рёбрам hull (x и z) → lateral ВХОДИТ, но берётся минимум; при малом fore-aft латераль не доминирует')
    json.dump(out, open(os.path.join(BC, 'diag_lateral.json'), 'w'), indent=1)
    print('saved diag_lateral.json')


if __name__ == '__main__':
    main()
