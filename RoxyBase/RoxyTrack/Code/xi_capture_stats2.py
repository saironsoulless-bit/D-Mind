"""xi_capture_stats2.py — углублённая сводка по ξ: (а) знак ошибки вперёд; (б) ξ в полигоне ПОСЛЕ
приземления (m_xi_full); (в) то же для референса (пересчёт с foot center)."""
import json, os, sys, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
D = json.load(open(os.path.join(BC, 'diag_xi_capture.json')))

for name in ('gate_policy', 'bc_policy', 'distill_policy', 'stage2e_200k'):
    L = [l for e in D[name]['episodes'] for l in e.get('landings', []) if l['k'] > 2]
    fwd = np.array([l['err_fwd'] for l in L])
    full = np.array([l['m_xi_full'] if l['m_xi_full'] is not None else -9 for l in L])
    print('%-15s clean %3d | signed fwd mean %+.3f (neg=xi behind foot) | m_xi_full>0 %.3f mean %+.3f | xi_in_foot %.3f' % (
        name, len(L), fwd.mean(), (full > 0).mean(), full.mean(),
        np.mean([l['xi_in_foot'] for l in L])))

# --- reference: loan errors
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import diag_xi_capture as DX
import mujoco

env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
r.spring *= .3; r.damper *= .3; r.vest_k *= .3
rng = np.random.default_rng(11)
errs = []; fwds = []; lats = []; full = []; infoot = []; survs = []
for c in DX.CANDS:
    coms, yss, pts_all, foot_pts = DX._ref_all_frames(env, c['npz'])
    T = len(coms); coms = np.array(coms)
    for e in range(3):
        f0 = int(rng.integers(0, max(1, T - 2)))
        rec = []
        for t in range(f0, min(T, f0 + DX.MAXSTEPS)):
            if t == 0 or t == T - 1: continue
            v = (coms[t + 1] - coms[t - 1]) * 15.0
            w0 = math.sqrt(9.81 / max(float(coms[t][1]), 0.2))
            xi = np.array([coms[t][0] + v[0] / w0, coms[t][2] + v[2] / w0])
            rec.append(dict(t=t, xi=xi, m_xi=DX.margin(xi, pts_all[t]),
                            lc=bool((yss[t][:3] < 0.005).any()), rc=bool((yss[t][3:] < 0.005).any())))
        survs.append(len(rec) / 30.0)
        for i in range(1, len(rec)):
            for side, key in (('Left', 'lc'), ('Right', 'rc')):
                if rec[i][key] and not rec[i - 1][key]:
                    t = rec[i]['t']; fp = foot_pts[t][side]
                    fc = fp.mean(0); d = rec[i]['xi'] - fc
                    errs.append(float(np.linalg.norm(d))); fwds.append(float(d[1])); lats.append(float(d[0]))
                    full.append(DX.margin(rec[i]['xi'], pts_all[t]) or -9)
                    infoot.append(1.0 if (DX.margin(rec[i]['xi'], fp) or -9) > 0 else 0.0)
errs = np.array(errs); fwds = np.array(fwds); full = np.array(full)
print('%-15s land %3d | err mean %.3f med %.3f | signed fwd %+.3f | |lat| %.3f | m_xi_full>0 %.3f mean %+.3f | xi_in_foot %.3f | surv %.2f' % (
    'reference', len(errs), errs.mean(), np.median(errs), fwds.mean(), np.abs(lats).mean(),
    (full > 0).mean(), full.mean(), np.mean(infoot), np.mean(survs)))
json.dump(dict(ref_landings=len(errs), ref_err_mean=float(errs.mean()), ref_err_median=float(np.median(errs)),
               ref_fwd_mean=float(fwds.mean()), ref_full_pos=float((full > 0).mean()), ref_mfull_mean=float(full.mean()),
               ref_in_foot=float(np.mean(infoot)), ref_surv=float(np.mean(survs))),
          open(os.path.join(BC, 'diag_xi_ref_landing.json'), 'w'), indent=1)
