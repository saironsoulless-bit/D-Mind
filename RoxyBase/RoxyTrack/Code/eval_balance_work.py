"""eval_balance_work.py — финальные замеры balance_work.pt: learned vs zero-policy на STAND_work.

Замеры:
- без толчков (как eval_ramp): mean±std, frac>=4s, dev_sq
- с толчками 6 Н·с p=.03 (как в обучении): mean±std, frac>=4s
-Learned vs zero-policy при разной силе толчков (0/6/10/15) — видно, дал ли ран что-то сверх zero-init.
"""
import sys, json, os, numpy as np, torch
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
from balance_work import ResidualActor, STAND_WORK, Q_WORK, ET_H

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')


def load_ckpt(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval()
    base = np.asarray(ck.get('base', np.load(Q_WORK)), dtype=np.float64)
    ra = ResidualActor(pol, base); ra.eval()
    return ra, base


def eval_actor(env, actor, base, n_ep=50, push=0.0, prob=0.03, seed=7, seconds=5.0):
    qw = np.load(Q_WORK); hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    rng = np.random.default_rng(seed + 1000)
    sv = []; dv = []
    for e in range(n_ep):
        env.reset(frame=0); dev = []
        for k in range(int(seconds * 30)):
            if push > 0 and rng.random() < prob:
                j = rng.uniform(-1, 1, 2) * push
                env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0] if actor is not None else base
            env.step(np.clip(a, env.lo, env.hi))
            dq = (env.d.qpos[env.qadr] - qw) / hr; dev.append(float(np.mean(dq ** 2)))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0); dv.append(float(np.mean(dev)) if dev else 0.0)
    sv = np.array(sv)
    return dict(surv_mean=round(float(sv.mean()), 2), surv_std=round(float(sv.std()), 2),
                frac_ge_4s=round(float((sv >= 4.0).mean()), 2), dev_sq=round(float(np.mean(dv)), 5), n_ep=n_ep)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    actor, base = load_ckpt(os.path.join(BC, 'balance_work.pt'))
    out = {}
    print("=== learned (balance_work.pt) vs zero-policy (ctrl=q_rest_work) ===")
    for push, prob in ((0.0, 0.0), (6.0, 0.03), (10.0, 0.03), (15.0, 0.03)):
        L = eval_actor(env, actor, base, n_ep=50, push=push, prob=prob)
        Z = eval_actor(env, None, base, n_ep=50, push=push, prob=prob)
        print("push %4.1f p=%.2f | learned %.2f±%.2f frac %.2f dev %.5f | zero %.2f±%.2f frac %.2f" % (
            push, prob, L['surv_mean'], L['surv_std'], L['frac_ge_4s'], L['dev_sq'], Z['surv_mean'], Z['surv_std'], Z['frac_ge_4s']), flush=True)
        out['push_%g' % push] = dict(learned=L, zero=Z)
    # multiple seeds no push + push 6
    for seed in (11, 23, 37):
        L = eval_actor(env, actor, base, n_ep=50, push=6.0, prob=0.03, seed=seed)
        Z = eval_actor(env, None, base, n_ep=50, push=6.0, prob=0.03, seed=seed)
        out['seed_%d_push6' % seed] = dict(learned=L, zero=Z)
        print("seed %d push6: learned %.2f±%.2f frac %.2f | zero %.2f±%.2f frac %.2f" % (
            seed, L['surv_mean'], L['surv_std'], L['frac_ge_4s'], Z['surv_mean'], Z['surv_std'], Z['frac_ge_4s']), flush=True)
    json.dump(out, open(os.path.join(BC, 'balance_work_final_checks.json'), 'w'), indent=1)
    print("saved balance_work_final_checks.json")
