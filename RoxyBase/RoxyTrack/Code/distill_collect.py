"""distill_collect.py — фаза 1 приказа 12-25: датасет supervised distillation (two-teacher BC/DAgger).

Учителя:
  idle  — zero-policy: ctrl = q_rest_work (zero residual) на idle-клипе neutral_idle_loop_001/A073 (362 кадра);
          obs — состояния idle, action — q_rest_work.  (Буквальный action=0 = T-поза qpos0: MPJPE .034 vs .0095,
          поэтому «action=0» трактуем как zero-residual вокруг q_rest_work; замер в IDLE_TRACKING_PREFLIGHT.)
  walk  — BC+DAgger (bc_policy.pt): action = clip(BC(obs)); obs — состояния BC-роллаутов на 21 walking-клипе.

Сохранение: Data/bc/distill_dataset.npz (X, Y, mode, ep, t) + distill_dataset_meta.json. 50/50 по idle/walk.
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from eval_ramp import load_policy  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, 'Data', 'bc')
V4 = os.path.join(ROOT, 'Data', 'dataset_v4')
IDLE_NPZ = os.path.join(V4, 'npz', 'SomaUniform', '034550.npz')
ET_H, ET_TILT, ET_MP = 0.6, 0.8, 0.8


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def collect_idle(env, qw, starts, max_steps=300, seed=0):
    X = []; Y = []; ep_id = []; ts = []
    env._cache.clear(); env.set_clip(IDLE_NPZ); T = env.T
    rng = np.random.default_rng(seed)
    e = 0
    for f0 in starts:
        env.reset(frame=int(f0))
        for k in range(max_steps):
            if env.frame >= T - 1:
                break
            obs = env.obs().copy()
            X.append(obs); Y.append(np.asarray(qw, np.float32).copy()); ep_id.append(e); ts.append(k)
            env.step(np.clip(qw, env.lo, env.hi))
            if float(env.d.qpos[1]) < ET_H:
                break
        e += 1
    return np.asarray(X, np.float32), np.asarray(Y, np.float32), np.asarray(ep_id, np.int32), np.asarray(ts, np.int32)


def collect_walk(env, bc, rows, rng, target_samples=4000, max_steps=150, max_ep=2000):
    X = []; Y = []; ep_id = []; ts = []
    e = 0; n_eps = 0
    while len(X) < target_samples and n_eps < max_ep:
        r = rows[int(rng.integers(0, len(rows)))]
        env._cache.clear(); env.set_clip(r['npz']); T = env.T
        f0 = int(rng.integers(0, max(1, T - 2)))
        env.reset(frame=f0)
        for k in range(max_steps):
            obs = env.obs().copy()
            with torch.no_grad():
                a = bc(torch.as_tensor(obs[None], dtype=torch.float32)).numpy()[0].astype(np.float32)
            a = np.clip(a, env.lo, env.hi)
            X.append(obs); Y.append(a); ep_id.append(e); ts.append(k)
            env.step(a)
            t = min(env.frame, T - 1)
            pos, quat, _, _ = env.model_state(); rp, _, _, _ = env.ref_state(t)
            mp = float(np.linalg.norm(pos - rp, axis=1).mean())
            from ppo_track2 import torso_up_y
            if float(env.d.qpos[1]) < ET_H or torso_up_y(quat) < ET_TILT or mp > ET_MP:
                break
            if env.frame >= T - 1:
                break
        e += 1; n_eps += 1
    return np.asarray(X, np.float32), np.asarray(Y, np.float32), np.asarray(ep_id, np.int32), np.asarray(ts, np.int32), n_eps


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--idle_starts', default='spread')   # spread | f0
    ap.add_argument('--idle_stride', type=int, default=15)
    ap.add_argument('--idle_max_steps', type=int, default=300)
    ap.add_argument('--walk_samples', type=int, default=4000)
    ap.add_argument('--walk_max_steps', type=int, default=150)
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--out', default=os.path.join(BC, 'distill_dataset.npz'))
    args = ap.parse_args()

    env = make_env()
    qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float32)
    bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))

    # --- idle starts: весь клип, сетка стартов + f0 (чтобы покрыть разные фазы петли) ---
    env._cache.clear(); env.set_clip(IDLE_NPZ); T = env.T
    if args.idle_starts == 'f0':
        starts = [0]
    else:
        starts = list(range(0, T - 1, args.idle_stride))
        if 0 not in starts: starts = [0] + starts
    t0 = time.time()
    Xi, Yi, ei, ti = collect_idle(env, qw, starts, max_steps=args.idle_max_steps, seed=args.seed)
    print('IDLE collected: %d samples, %d episodes (starts %d), t %.0fs' % (len(Xi), len(starts), len(starts), time.time() - t0), flush=True)
    print('  idle teacher q_work: mean %.3f absmean %.3f' % (qw.mean(), np.abs(qw).mean()), flush=True)

    # --- walking: BC teacher on its own rollouts ---
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rng = np.random.default_rng(args.seed + 1)
    t0 = time.time()
    Xw, Yw, ew, tw, n_walk_ep = collect_walk(env, bc, rows, rng, target_samples=args.walk_samples, max_steps=args.walk_max_steps)
    print('WALK collected: %d samples, %d episodes, t %.0fs' % (len(Xw), n_walk_ep, time.time() - t0), flush=True)

    # --- 50/50 ---
    n = min(len(Xi), len(Xw))
    if len(Xi) != n:
        # down-sample idle (не дублируем walk)
        idx = np.random.default_rng(args.seed + 2).choice(len(Xi), n, replace=False); idx.sort()
        Xi, Yi, ei, ti = Xi[idx], Yi[idx], ei[idx], ti[idx]
        print('  downsampled idle to', n)
    if len(Xw) != n:
        idx = np.random.default_rng(args.seed + 3).choice(len(Xw), n, replace=False); idx.sort()
        Xw, Yw, ew, tw = Xw[idx], Yw[idx], ew[idx], tw[idx]
        print('  downsampled walk to', n)
    # re-index walk episodes so they don't collide
    ew2 = ew + (ei.max() + 1 if len(ei) else 0)
    X = np.concatenate([Xi, Xw], 0).astype(np.float32)
    Y = np.concatenate([Yi, Yw], 0).astype(np.float32)
    mode = np.concatenate([np.zeros(len(Xi), np.int8), np.ones(len(Xw), np.int8)])
    ep = np.concatenate([ei, ew2]).astype(np.int32)
    tarr = np.concatenate([ti, tw]).astype(np.int32)
    perm = np.random.default_rng(args.seed + 4).permutation(len(X))
    X, Y, mode, ep, tarr = X[perm], Y[perm], mode[perm], ep[perm], tarr[perm]
    np.savez_compressed(args.out, X=X, Y=Y, mode=mode, ep=ep, t=tarr)
    meta = dict(n_total=int(len(X)), n_idle=int((mode == 0).sum()), n_walk=int((mode == 1).sum()),
                n_idle_ep=int(len(np.unique(ei))), n_walk_ep=int(n_walk_ep),
                idle_teacher='ctrl=q_rest_work (zero residual)', walk_teacher='bc_policy.pt action',
                idle_clip='SomaUniform/221125/neutral_idle_loop_001/A073', idle_starts=starts,
                walk_samples_target=args.walk_samples, seed=args.seed,
                note='two-teacher supervised distillation dataset; 50/50 by idle/walk')
    json.dump(meta, open(args.out.replace('.npz', '_meta.json'), 'w'), indent=1)
    print('saved', args.out, X.shape, 'idle', int((mode == 0).sum()), 'walk', int((mode == 1).sum()), flush=True)


if __name__ == '__main__':
    main()
