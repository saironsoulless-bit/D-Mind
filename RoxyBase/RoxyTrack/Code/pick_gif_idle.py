"""pick_gif_idle.py — выбор best/med эпизодов для GIF-приёмки рана ppo_idle: walk + idle.

walk: 19 displacement-клипов, 12 эп. каждый, seed 5 (как раньше).
idle: neutral_idle_loop_001/A073, случайные старты (seed 7), 50 эп. + полный клип с f0.
"""
import sys, json, os, numpy as np
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
from eval_idle import run_idle_episode, IDLE_NPZ

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')


def main():
    ck = sys.argv[1]; tag = sys.argv[2]
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, _ = load_policy(ck)
    out = {}

    # ---------- walk ----------
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    cls = json.load(open(os.path.join(BC, 'candidates_v3_classified.json'), encoding='utf-8'))
    disp_ids = {c['clip_id'] for c in cls['clips'] if c['class_win'] == 'displacement'}
    disp = [c for c in cands if c['clip_id'] in disp_ids]
    rng = np.random.default_rng(5); rows = []
    for c in disp:
        env._cache.clear(); env.set_clip(c['npz']); T = env.T
        for e in range(12):
            f0 = int(rng.integers(0, max(1, T - 2))); x = run_episode(env, pol, c['npz'], f0)
            rows.append(dict(clip=c['clip_id'], f0=f0, surv=x['surv_s'], mp=x['mpjpe'], walk=x['walk_ok'],
                             gait=x.get('gait_cycle', False), dx=x['root_disp'], rdx=x['ref_disp']))
    W = sorted([x for x in rows if x['walk']], key=lambda x: -x['surv'])
    L = sorted([x for x in rows if x['surv'] >= 1.5 and x['rdx'] >= 0.2], key=lambda x: x['surv'])
    WM = sorted([x for x in W if x['rdx'] >= 0.2], key=lambda x: -x['surv'])
    best_walk = WM[0] if WM else (W[0] if W else None)
    med_walk = L[len(L) // 2] if L else None
    out['walk'] = dict(best=best_walk, median=med_walk, n_eps=len(rows), n_walk_ok=len(W), n_long_moving=len(L),
                       n_walk_ok_moving=len(WM))
    print("WALK: n=%d walk_ok=%d long_moving=%d walk_ok_moving=%d" % (len(rows), len(W), len(L), len(WM)))
    print("  best ", best_walk); print("  med  ", med_walk)

    # ---------- idle ----------
    env._cache.clear(); env.set_clip(IDLE_NPZ); T = env.T
    rng = np.random.default_rng(7); idles = []
    full = run_idle_episode(env, pol, frame0=0)
    for e in range(50):
        f0 = int(rng.integers(0, max(1, T - 2))) if e > 0 else 0
        x = run_idle_episode(env, pol, frame0=f0); x['f0'] = f0; idles.append(x)
    order = sorted(idles, key=lambda x: x['surv_s'])
    out['idle'] = dict(full_clip=full, best=order[-1], median=order[len(order) // 2], mean_surv=float(np.mean([x['surv_s'] for x in idles])))
    print("IDLE full:", full); print("  best ", order[-1]); print("  med  ", order[len(order) // 2])
    json.dump(out, open(os.path.join(BC, 'gif_%s_pick.json' % tag), 'w'), indent=1)
    print("saved gif_%s_pick.json" % tag)


if __name__ == '__main__':
    main()
