"""distill_train.py — фаза 2 приказа 12-25: supervised distillation одной сети (two-teacher).

Init: bc_policy.pt (walking уже умеет). Данные: distill_dataset.npz (50/50 idle/walk, obs 219 → action 48).
Нормировка obs (mean/std) — буферы из BC, НЕ пересчитывается (сохраняем контракт и ходьбу).
Loss: MSE(action_pred, teacher_action). lr 1e-4 (cosine), batch 256, 200k итераций, чекпоинты каждые 25k.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from bc_train_fast import Policy  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--data', default=os.path.join(BC, 'distill_dataset.npz'))
    ap.add_argument('--init', default=os.path.join(BC, 'bc_policy.pt'))
    ap.add_argument('--steps', type=int, default=200000)
    ap.add_argument('--batch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=1e-4)
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--out', default=os.path.join(BC, 'distill_policy.pt'))
    ap.add_argument('--ck_every', type=int, default=25000)
    ap.add_argument('--eval', type=int, default=1)
    ap.add_argument('--eval_ep_idle', type=int, default=20)
    ap.add_argument('--eval_ep_walk', type=int, default=10)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)

    d = np.load(args.data)
    X = d['X'].astype(np.float32); Y = d['Y'].astype(np.float32); mode = d['mode']
    ep = d['ep']
    # episode-level split: hold out ~10% episodes for validation (both modes)
    rng = np.random.default_rng(args.seed + 7)
    eps = np.unique(ep)
    val_eps = set(rng.choice(eps, max(1, len(eps) // 10), replace=False).tolist())
    is_val = np.array([e in val_eps for e in ep])
    # ensure walk/idle both in val
    for md in (0, 1):
        if not ((mode == md) & is_val).any():
            idx = np.where((mode == md))[0]
            is_val[idx[:max(1, len(idx) // 10)]] = True
    Xtr = torch.from_numpy(X[~is_val]); Ytr = torch.from_numpy(Y[~is_val])
    Xva = torch.from_numpy(X[is_val]); Yva = torch.from_numpy(Y[is_val])
    mva = mode[is_val]
    print('data: total %d | train %d | val %d | idle %d walk %d' % (len(X), len(Xtr), len(Xva), int((mode == 0).sum()), int((mode == 1).sum())), flush=True)
    print('val by mode: idle %d walk %d' % (int((mva == 0).sum()), int((mva == 1).sum())), flush=True)

    ck = torch.load(args.init, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    # буферы нормировки — от BC (не пересчитываем)
    pol.train()
    opt = torch.optim.Adam(pol.parameters(), lr=args.lr)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=args.steps)
    ntr = len(Xtr); log = []
    ev_fn = None
    if args.eval:
        import eval_idle as EID
        from eval_ramp import eval_set
        env = None

        def _mk():
            from track_env import RoxyTrackEnv
            e = RoxyTrackEnv(); r = e.ensure_reflex(True, True)
            r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
            return e
        env = _mk()
        cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']

        def ev_fn():
            pol.eval()
            idle = EID.eval_idle(env, pol, n_ep=args.eval_ep_idle)
            idle_s = {k: v for k, v in idle.items() if k != 'per_ep'}
            ev = eval_set(env, pol, cands, n_ep=args.eval_ep_walk)
            s = ev['summary']
            pol.train()
            return idle_s, s

    t0 = time.time()
    for step in range(args.steps):
        idx = torch.randint(0, ntr, (args.batch,))
        pred = pol(Xtr[idx]); loss = ((pred - Ytr[idx]) ** 2).mean()
        opt.zero_grad(); loss.backward(); opt.step(); sched.step()
        if step % 200 == 0:
            with torch.no_grad():
                vl = ((pol(Xva) - Yva) ** 2).mean().item()
                # per-mode val RMSE
                pv = pol(Xva)
                v_idle = ((pv[mva == 0] - Yva[mva == 0]) ** 2).mean().item() if (mva == 0).any() else float('nan')
                v_walk = ((pv[mva == 1] - Yva[mva == 1]) ** 2).mean().item() if (mva == 1).any() else float('nan')
            log.append({'step': step, 'train': float(loss.item()), 'val': vl, 'val_idle': v_idle, 'val_walk': v_walk,
                        't': round(time.time() - t0, 1)})
            print('step %6d train %.6f val %.6f (idle %.6f walk %.6f) t %.1fs' % (step, float(loss.item()), vl, v_idle, v_walk, time.time() - t0), flush=True)
        if (step + 1) % args.ck_every == 0 or step == args.steps - 1:
            payload = {'state_dict': pol.state_dict(), 'obs_dim': ck['obs_dim'], 'act_dim': ck['act_dim'],
                       'hidden': ck.get('hidden', 256), 'iter': step + 1, 'global_step': step + 1,
                       'note': 'supervised distillation (two-teacher BC): idle=zero-residual q_rest_work, walk=bc_policy; 50/50'}
            torch.save(payload, args.out)
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % ((step + 1) // 1000)))
            if ev_fn is not None:
                idle_s, s = ev_fn()
                print('  EVAL@%d idle %s | walk walking_survival %.3f surv %.2f MPJPE %.3f frozen %d gait %.3f' % (
                    step + 1, json.dumps(idle_s), s['walking_survival'], s['surv_mean'], s['mpjpe_mean'],
                    s['frozen_episodes'], s.get('gait_cycle_frac', -1)), flush=True)
                json.dump({'log': log, 'eval': {'step': step + 1, 'idle': idle_s, 'walk_summary': s}},
                          open(os.path.join(BC, 'distill_train_log.json'), 'w'), indent=1)
            else:
                json.dump({'log': log}, open(os.path.join(BC, 'distill_train_log.json'), 'w'), indent=1)
    print('done', flush=True)


if __name__ == '__main__':
    main()
