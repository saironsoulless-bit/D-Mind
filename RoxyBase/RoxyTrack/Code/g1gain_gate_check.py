"""g1gain_gate_check.py — проверка (б): gate_policy / distill_policy на новом gain (порог 5°).

Ожидание приказа: gate .110 (WALKING), idle 12 с. Если деградировали — переобучить BC/DAgger.
"""
import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from g1gain_env import make_env
from bc_train_fast import Policy

BC = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'


def load(path):
    ck = torch.load(path, weights_only=False)
    p = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    p.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    p.eval(); return p


def run_stand(env, pol, clip='stand_work_clip.npz', seconds=5.0):
    env._cache.clear(); env.set_clip(os.path.join(BC, clip)); env.reset(frame=0)
    n = 0; hs = []
    for k in range(int(seconds * 30)):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1] < 0.6: break
    return n / 30.0, float(np.min(hs))


def run_walk(env, pol, cands, n_ep=10, seconds=5.0):
    rng = np.random.default_rng(11); sv = []; vf = []
    for e in range(n_ep):
        c = cands[e % len(cands)]
        env._cache.clear(); env.set_clip(c['npz']); T = env.T
        f0 = int(rng.integers(0, max(1, T - 2)))
        env.reset(frame=f0)
        n = 0
        for k in range(int(seconds * 30)):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi)); n += 1
            if env.d.qpos[1] < 0.6: break
        sv.append(n / 30.0)
    return sv


def main():
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    env = make_env()
    print('gain env: hip gain %.0f (sat %.1f deg)' % (env.m.actuator_gainprm[32, 0], env.m.actuator_forcerange[32, 1] / env.m.actuator_gainprm[32, 0] * 57.2958))
    for name, ckf in (('gate_policy', 'gate_policy.pt'), ('distill_policy', 'distill_policy.pt')):
        pol = load(os.path.join(BC, ckf))
        s, hmin = run_stand(env, pol)
        print('%s: STAND_work surv %.2f s (h_min %.3f)' % (name, s, hmin), flush=True)
        sv = run_walk(env, pol, cands, n_ep=10)
        print('%s: WALK 10 ep: surv mean %.2f s (min %.2f, max %.2f) | eps %s' % (
            name, float(np.mean(sv)), float(np.min(sv)), float(np.max(sv)), [round(x, 2) for x in sv]), flush=True)


if __name__ == '__main__':
    main()
