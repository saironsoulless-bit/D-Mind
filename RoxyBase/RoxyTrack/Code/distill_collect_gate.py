"""distill_collect_gate.py — фаза 4 приказа 12-25: supervised distillation на gate-роллаутах.

Учитель = gate policy: g=clip(|ref_v_xz|/thr,0,1) (smoothstep, thr=.40), action = g*BC(obs) + (1-g)*q_rest_work.
Сбор: idle A073 (все старты по сетке) + 21 walk-клип; obs — состояния студента-подобных роллаутов gate.
Сохранение: Data/bc/gate_dataset.npz (X,Y,mode,ep,t); 50/50 по idle/walk.
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from eval_ramp import load_policy  # noqa: E402
from ppo_track2 import torso_up_y  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc'); V4 = os.path.join(ROOT, 'Data', 'dataset_v4')
IDLE_NPZ = os.path.join(V4, 'npz', 'SomaUniform', '034550.npz')
ET_H, ET_TILT, ET_MP = 0.6, 0.8, 0.8
THR, SHAPE = 0.40, 'smooth'


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def gate_action(pol, obs, qw, thr=THR, shape=SHAPE):
    v = obs[209:212]; sp = float(np.linalg.norm(v[[0, 2]]))
    g = float(np.clip(sp / thr, 0.0, 1.0))
    if shape == 'smooth':
        g = g * g * (3 - 2 * g)
    with torch.no_grad():
        a = pol(torch.as_tensor(obs[None], dtype=torch.float32)).numpy()[0].astype(np.float32)
    return (g * a + (1.0 - g) * qw).astype(np.float32)


def collect(env, pol, qw, rows, n_ep, max_steps, seed, idle=False, target=None):
    rng = np.random.default_rng(seed)
    X = []; Y = []; ep_id = []; ts = []
    for e in range(n_ep):
        r = rows[int(rng.integers(0, len(rows)))]
        env._cache.clear(); env.set_clip(r['npz']); T = env.T
        if idle:
            f0 = int(rng.integers(0, max(1, T - 2)))
        else:
            f0 = int(rng.integers(0, max(1, T - 2)))
        env.reset(frame=f0)
        for k in range(max_steps):
            obs = env.obs().copy()
            a = gate_action(pol, obs, qw)
            X.append(obs); Y.append(a); ep_id.append(e); ts.append(k)
            env.step(np.clip(a, env.lo, env.hi))
            if float(env.d.qpos[1]) < ET_H:
                break
            if not idle:
                t = min(env.frame, T - 1)
                pos, quat, _, _ = env.model_state(); rp, _, _, _ = env.ref_state(t)
                if torso_up_y(quat) < ET_TILT or float(np.linalg.norm(pos - rp, axis=1).mean()) > ET_MP:
                    break
            if env.frame >= T - 1:
                break
        if target and len(X) >= target:
            break
    return np.asarray(X, np.float32), np.asarray(Y, np.float32), np.asarray(ep_id, np.int32), np.asarray(ts, np.int32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--n_walk_samples', type=int, default=6000)
    ap.add_argument('--n_idle_ep', type=int, default=60)
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--out', default=os.path.join(BC, 'gate_dataset.npz'))
    a = ap.parse_args()
    env = make_env()
    qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float32)
    bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    walk_rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    idle_rows = [{'clip_id': 'idle_A073', 'npz': IDLE_NPZ, 'dataset': 'SomaUniform'}]
    t0 = time.time()
    Xi, Yi, ei, ti = collect(env, bc, qw, idle_rows, a.n_idle_ep, 300, a.seed, idle=True)
    print('IDLE gate rollouts: %d samples, %d ep, t %.0fs' % (len(Xi), len(np.unique(ei)), time.time() - t0), flush=True)
    print('  idle gate action: mean %.3f absmean %.3f | gate mean (sp/thr) check:' % (Yi.mean(), np.abs(Yi).mean()), flush=True)
    t0 = time.time()
    Xw, Yw, ew, tw = collect(env, bc, qw, walk_rows, 2000, 150, a.seed + 1, idle=False, target=a.n_walk_samples)
    print('WALK gate rollouts: %d samples, %d ep, t %.0fs' % (len(Xw), len(np.unique(ew)), time.time() - t0), flush=True)
    print('  walk gate action: mean %.3f absmean %.3f' % (Yw.mean(), np.abs(Yw).mean()), flush=True)
    n = min(len(Xi), len(Xw))
    if len(Xi) > n:
        idx = np.random.default_rng(a.seed + 2).choice(len(Xi), n, replace=False); idx.sort(); Xi, Yi, ei, ti = Xi[idx], Yi[idx], ei[idx], ti[idx]
    if len(Xw) > n:
        idx = np.random.default_rng(a.seed + 3).choice(len(Xw), n, replace=False); idx.sort(); Xw, Yw, ew, tw = Xw[idx], Yw[idx], ew[idx], tw[idx]
    ew2 = ew + (ei.max() + 1 if len(ei) else 0)
    X = np.concatenate([Xi, Xw], 0).astype(np.float32); Y = np.concatenate([Yi, Yw], 0).astype(np.float32)
    mode = np.concatenate([np.zeros(len(Xi), np.int8), np.ones(len(Xw), np.int8)])
    ep = np.concatenate([ei, ew2]).astype(np.int32); t = np.concatenate([ti, tw]).astype(np.int32)
    perm = np.random.default_rng(a.seed + 4).permutation(len(X)); X, Y, mode, ep, t = X[perm], Y[perm], mode[perm], ep[perm], t[perm]
    np.savez_compressed(a.out, X=X, Y=Y, mode=mode, ep=ep, t=t)
    json.dump(dict(n_total=int(len(X)), n_idle=int((mode == 0).sum()), n_walk=int((mode == 1).sum()), thr=THR, shape=SHAPE,
                   teacher='gate policy: g*BC + (1-g)*q_rest_work, g=smoothstep(clip(|ref_v_xz|/0.40,0,1))',
                   note='supervised distillation on gate rollouts (idle+walk 50/50)'),
              open(a.out.replace('.npz', '_meta.json'), 'w'), indent=1)
    print('saved', a.out, X.shape, 'idle', int((mode == 0).sum()), 'walk', int((mode == 1).sum()), flush=True)


if __name__ == '__main__':
    main()
