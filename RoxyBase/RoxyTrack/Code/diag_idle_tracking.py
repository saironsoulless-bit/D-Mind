"""diag_idle_tracking.py — задача 0 приказа 12-24 (idle-tracking): проверки ДО старта.

(а) трекает ли BC idle: MPJPE <= 0.15, cos >= 0.9
(б) ходьба BC-init: старый root-relative CoM vs мировой margin (проседает ли com-вклад)
(в) idle-клип — петля: кадры 1..N отличаются от frame 0
(г) вклады contact/flight в обоих режимах (idle, walk) — включать сразу или отложить
(д) margin A073 f0: support_margin (концы капсул) vs env.ref_margin (центры геом)
"""
import sys, json, os, csv, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_walk import Roll
from balance_work import support_margin, MARGIN0

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
QW = os.path.join(BC, 'q_rest_work.npy')


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def get_idle_row():
    man = list(csv.DictReader(open(os.path.join(ROOT, 'Data', 'dataset_v4', 'dataset_manifest.csv'), encoding='utf-8')))
    return [r for r in man if r['clip_id'] == 'SomaUniform/221125/neutral_idle_loop_001/A073'][0]


def episode(env, pol, npz, start=0, max_steps=None, zero=False, qwork=None):
    env._cache.clear(); env.set_clip(npz)
    T = env.T
    env.reset(frame=start)
    if max_steps is None:
        max_steps = T - start - 1
    pos0 = env.d.qpos[[0, 2]].copy()
    mp = []; nc = []; nr = []; tilt = []; mgs = []; h = []
    for k in range(max_steps):
        t = min(env.frame, T - 1)
        if zero:
            a = np.asarray(qwork, float)
        else:
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, T - 1)
        pos, quat, tl, fy = env.model_state(); rpos, _, _, _ = env.ref_state(t)
        mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean()))
        nc.append(env.policy_ncon()); nr.append(env.ref_ncon(t)); tilt.append(float(tl))
        mgs.append(support_margin(env)); h.append(float(env.d.qpos[1]))
        if float(env.d.qpos[1]) < 0.6:
            break
    n = len(mp)
    dxp = env.d.qpos[[0, 2]] - pos0
    rt = min(env.frame, T - 1)
    dxr = env.Q[rt][[0, 2]] - env.Q[start][[0, 2]]
    cos = float((dxp @ dxr) / (np.linalg.norm(dxp) * np.linalg.norm(dxr) + 1e-12)) if np.linalg.norm(dxp) > 1e-6 and np.linalg.norm(dxr) > 1e-6 else float('nan')
    return dict(steps=n, surv_s=round(n / 30.0, 2), mpjpe=round(float(np.mean(mp)), 3) if n else None,
                peak_mpjpe=round(float(np.max(mp)), 3) if n else None,
                ncon_pol=round(float(np.mean(nc)), 2) if n else None, ncon_ref=round(float(np.mean(nr)), 2) if n else None,
                flight=round(float(np.mean(np.array(nc) == 0)), 3) if n else None,
                tilt_mean=round(float(np.mean(tilt)), 2) if n else None,
                margin_mean=round(float(np.mean(mgs)), 4) if n else None,
                margin_min=round(float(np.min(mgs)), 4) if n else None,
                dx_pol=round(float(np.linalg.norm(dxp)), 3), dx_ref=round(float(np.linalg.norm(dxr)), 3),
                cos_dir=(None if np.isnan(cos) else round(cos, 2)),
                h_end=round(float(h[-1]), 3) if n else None)


def main():
    out = {}
    env = make_env()
    idle_row = get_idle_row(); idle_npz = idle_row['npz']
    print("idle target:", idle_row['clip_id'], idle_row['npz'], "frames", idle_row['out_frames'])
    out['idle_clip'] = idle_row['clip_id']; out['idle_npz'] = idle_npz

    # (в) loop check on npz
    d = np.load(idle_npz, allow_pickle=True)
    lq = np.asarray(d['local_quat']); rp = np.asarray(d['root_pos'])
    diff0 = np.abs(lq - lq[0]).mean(axis=(1, 2))
    out['loop'] = dict(T=int(len(lq)), mean_diff_from_f0=round(float(diff0.mean()), 5),
                       max_diff_from_f0=round(float(diff0.max()), 5),
                       diff_t1=round(float(diff0[1]), 6), diff_last=round(float(diff0[-1]), 6),
                       root_drift_max=round(float(np.abs(rp[:, [0, 2]] - rp[0, [0, 2]]).max()), 4),
                       root_drift_end=round(float(np.hypot(rp[-1, 0] - rp[0, 0], rp[-1, 2] - rp[0, 2])), 4),
                       root_h_range=[round(float(rp[:, 1].min()), 3), round(float(rp[:, 1].max()), 3)])
    print("LOOP:", out['loop'])

    # (д) margin A073 f0
    env._cache.clear(); env.set_clip(idle_npz); env.reset(frame=0)
    sm = support_margin(env)
    rm = env.ref_margin(0)
    print("margin A073 f0: support_margin (capsule endpoints) = %.4f m ; env.ref_margin (geom centres) = %.4f m ; MARGIN0=%.4f" % (sm, rm, MARGIN0))
    out['margin_idle_f0'] = dict(support_margin=round(float(sm), 4), ref_margin=round(float(rm), 4), MARGIN0=MARGIN0)

    # (а) BC on idle; zero on idle
    bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))
    e_bc = episode(env, bc, idle_npz, start=0)
    print("BC on idle (full clip from f0):", e_bc)
    out['bc_idle'] = e_bc
    # random starts for robustness
    rs = []
    for st in (0, 60, 120, 180, 240, 300):
        rs.append(episode(env, bc, idle_npz, start=st))
    out['bc_idle_starts'] = rs
    print("BC idle starts:", [(x['surv_s'], x['mpjpe'], x['cos_dir']) for x in rs])
    qw = np.load(QW)
    e_zero = episode(env, None, idle_npz, start=0, zero=True, qwork=qw)
    print("ZERO(const q_rest_work) on idle:", e_zero)
    out['zero_idle'] = e_zero

    # (б)+(г) reward contributions per mode, old root-relative CoM vs world margin
    rng = np.random.default_rng(0)
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': 'idle', 'npz': idle_npz, 'dataset': 'SomaUniform'}] + cands
    W = dict(pose=0.65, anchor=0.5, contact=0.25, flight=0.20, root=0.15, vel=0.10, ee=0.15, com=0.10, cp=0.08)
    roll = Roll(env, rows, rng)
    roll.adaptive = False; roll.w = dict(W); roll.w_prog = 0.30; roll.anchor_form = 'work'

    def run_mode(pol, npz, n_ep, zero=False):
        agg = dict(r_com_old=[], r_com_new=[], r_contact=[], r_flight=[], steps=0)
        for e in range(n_ep):
            env._cache.clear(); env.set_clip(npz)
            T = env.T
            env.reset(frame=int(rng.integers(0, max(1, T - 2))))
            roll.obs = env.obs(); roll.steps = 0; roll.prev_a = None
            roll._prev_com = env.d.subtree_com[1].copy()
            roll.ep_contrib = {k: 0.0 for k in ('alive', 'prog', 'pose', 'anchor', 'contact', 'other', 'steps')}
            roll._d_prev = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[min(env.frame, env.T - 1)][[0, 2]]))
            for k in range(150):
                if zero:
                    a = np.asarray(qw, float)
                else:
                    with torch.no_grad():
                        a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
                obs, rew, term, trunc, c, ncp, ncr = roll.step(np.clip(a, env.lo, env.hi))
                mg = support_margin(env)
                agg['r_com_old'].append(float(c['r_com']))
                agg['r_com_new'].append(float(np.clip(mg / MARGIN0, 0.0, 1.0)))
                agg['r_contact'].append(float(c['r_contact'])); agg['r_flight'].append(float(c['flight_pen']))
                agg['steps'] += 1
                if term or trunc:
                    break
        return {k: (round(float(np.mean(v)), 4) if isinstance(v, list) and v else v) for k, v in agg.items()}

    r_idle = run_mode(bc, idle_npz, 8)
    r_walk = run_mode(bc, cands[0]['npz'], 8)
    r_zero_idle = run_mode(None, idle_npz, 8, zero=True)
    print("contrib per step (BC idle):", r_idle)
    print("contrib per step (BC walk):", r_walk)
    print("contrib per step (ZERO idle):", r_zero_idle)
    out['contrib'] = dict(bc_idle=r_idle, bc_walk=r_walk, zero_idle=r_zero_idle)
    # world vs old com term delta on rewards (weight 0.10)
    for nm, r in (('bc_idle', r_idle), ('bc_walk', r_walk), ('zero_idle', r_zero_idle)):
        print("  %-10s: com term old %.4f vs world %.4f (weight .10, delta %.4f/step)" % (
            nm, 0.10 * r['r_com_old'], 0.10 * r['r_com_new'], 0.10 * (r['r_com_new'] - r['r_com_old'])))

    json.dump(out, open(os.path.join(BC, 'diag_idle_tracking.json'), 'w'), indent=1)
    print("saved diag_idle_tracking.json")


if __name__ == '__main__':
    main()
