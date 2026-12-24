"""Калибровка мирового CoM до старта (задача 0б): mean total reward/step BC на ходьбе
и idle при старом root-relative com и при мировом margin; подбор веса com."""
import sys, json, os, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import reward_dm as RDM
import ppo_walk as PW
from world_com import support_margin

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
IDLE_NPZ = os.path.join(ROOT, 'Data', 'dataset_v4', 'npz', 'SomaUniform', '034550.npz')
env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3

bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))
warm, _ = load_policy(os.path.join(BC, 'balance_work_baked.pt'))


def run(pol, npz, n_ep=6, seed=3, idle=False):
    rng = np.random.default_rng(seed)
    env._cache.clear(); env.set_clip(npz); T = env.T
    old = []; new = []; tot = []
    roll = PW.Roll(env, [{'clip_id': 'x', 'npz': npz, 'dataset': 'd'}], rng)
    roll.adaptive = False; roll.w = dict(pose=0.65, anchor=0.5, contact=0.25, flight=0.20, root=0.15, vel=0.10, ee=0.15, com=0.10, cp=0.08)
    roll.w_prog = 0.30; roll.anchor_form = 'work'
    for e in range(n_ep):
        f0 = int(rng.integers(0, max(1, T - 2)))
        env.reset(frame=f0)
        roll.obs = env.obs(); roll.steps = 0; roll.prev_a = None
        roll._prev_com = env.d.subtree_com[1].copy()
        roll.ep_contrib = {k: 0.0 for k in ('alive', 'prog', 'pose', 'anchor', 'contact', 'other', 'steps')}
        roll._d_prev = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[min(env.frame, env.T - 1)][[0, 2]]))
        for k in range(150):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            obs, rew, term, trunc, c, ncp, ncr = roll.step(np.clip(a, env.lo, env.hi))
            old.append(float(c['r_com']))
            new.append(float(np.clip(support_margin(env) / 0.0925, 0.0, 1.0)))
            # total reward under old com = rew (already includes w_com*old)
            tot.append(float(rew))
            if term or trunc:
                break
    return np.array(old), np.array(new), np.array(tot)


out = {}
for nm, pol in (('BC', bc), ('warm', warm)):
    for mode, npz in (('walk', None), ('idle', IDLE_NPZ)):
        if npz is None:
            # 6 walking clips, 2 episodes each
            o = []; nw = []; tt = []
            for ci in (0, 5, 8, 13, 17, 20):
                a, b, t = run(pol, cands[ci]['npz'], n_ep=2)
                o.append(a); nw.append(b); tt.append(t)
            o = np.concatenate(o); nw = np.concatenate(nw); tt = np.concatenate(tt)
        else:
            o, nw, tt = run(pol, npz, n_ep=6, idle=True)
        # total under world com: tot - 0.10*old_r + 0.10*new_r  (weight 0.10)
        tot_w = tt - 0.10 * o + 0.10 * nw
        d = dict(n=len(o), r_com_old_mean=round(float(o.mean()), 4), r_com_world_mean=round(float(nw.mean()), 4),
                 com_term_old=round(float(0.10 * o.mean()), 4), com_term_world=round(float(0.10 * nw.mean()), 4),
                 total_old=round(float(tt.mean()), 4), total_world=round(float(tot_w.mean()), 4),
                 delta_total=round(float((tot_w - tt).mean()), 4))
        d['weight_equiv'] = round(float(d['com_term_old'] / max(d['r_com_world_mean'], 1e-9)), 3)
        out[f'{nm}_{mode}'] = d
        print(nm, mode, d, flush=True)

json.dump(out, open(os.path.join(BC, 'com_reward_calibration.json'), 'w'), indent=1)
