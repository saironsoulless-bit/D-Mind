"""ppo_vel.py — ЗАДАЧА 1 приказа 12-26: pure-velocity PPO без CPG (obs 219, init gate_policy).

Reward (без tracking ног):
    r_vel   = clip(1 − |vfwd − 0.5|/0.5, 0, 1)   вес 1.0    (цель 0.5 м/с)
    r_up    = clip(1 − tilt/60°, 0, 1)             вес 0.3
    r_alive = 1[h≥0.6 и tilt<60°]                  вес 0.5
    r_gait  = 1 при смене опорной ноги (single support L↔R)   вес 0.3
    (style опционально — не включали)
Политика: MLP 219→48, init gate_policy.pt (контракт obs 219 не меняли, CPG-фазы нет).
Эпизоды: 21 walking-клип, случайный клип/кадр; 150 шагов (5 с) cap.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from bc_train_fast import Policy  # noqa: E402
from ppo_track2 import Critic  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
ET_H, ET_TILT = 0.6, 60.0
OBS_DIM = 219
W_ALIVE, W_VEL, W_UP, W_GAIT = 0.5, 1.0, 0.3, 0.3
V_TARGET = 0.5


def yaw_of(quat):
    """yaw вокруг оси up=y: forward = (sin yaw, cos yaw) в (x, z)."""
    w, x, y, z = quat
    return float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))


def foot_contacts(env):
    ys = env._sole_heights(env.d)
    left = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if 'Left' in env.m.geom(g).name)
    right = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if 'Right' in env.m.geom(g).name)
    return bool(left), bool(right)


class VelRoll:
    def __init__(self, env, rows, rng, push=0.0, push_prob=0.0):
        self.env = env; self.rows = rows; self.rng = rng
        self.push = push; self.push_prob = push_prob

    def reset(self, rows=None):
        env = self.env; rng = self.rng
        pool = rows if rows is not None else self.rows
        r = pool[int(rng.integers(0, len(pool)))]
        env._cache.clear(); env.set_clip(r['npz']); T = env.T
        env.reset(frame=int(rng.integers(0, max(1, T - 2))))
        self.steps = 0
        self.last_single = None
        self.n_alt = 0
        self.lonly = 0; self.ronly = 0
        self.obs = env.obs().astype(np.float32)
        self.pos0 = env.d.qpos[[0, 2]].copy()
        return self.obs

    def step(self, a):
        env = self.env
        if self.push_prob > 0 and self.rng.random() < self.push_prob:
            j = self.rng.uniform(-1, 1, 2) * self.push
            env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
        env.step(np.clip(a, env.lo, env.hi)); self.steps += 1
        h = float(env.d.qpos[1])
        _, quat, tilt, _ = env.model_state()
        yaw = yaw_of(env.d.qpos[3:7])
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw)
        alive = 1.0 if (h >= ET_H and tilt < ET_TILT) else 0.0
        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / ET_TILT, 0.0, 1.0))
        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single
        r_gait = 1.0 if new_alt else 0.0
        rew = W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
        term = (h < ET_H) or (tilt >= ET_TILT)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= 150)
        self.obs = env.obs().astype(np.float32)
        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait,
                         n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly, rew=rew,
                         gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2))
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=2e-5)
    ap.add_argument('--lr_floor', type=float, default=2e-5)
    ap.add_argument('--lr_max', type=float, default=1e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.025)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--reflex_scale', type=float, default=0.3)
    ap.add_argument('--init', default=os.path.join(BC, 'gate_policy.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_vel.pt'))
    ap.add_argument('--prefix', default='ppo_vel')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=10)
    ap.add_argument('--clip_mode', default='walk')   # walk | stand | both
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale

    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows_walk = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip.npz'), 'dataset': 'SOMA'}]
    if args.clip_mode == 'walk':
        rows = rows_walk
    elif args.clip_mode == 'stand':
        rows = rows_stand
    else:
        rows = rows_walk + rows_stand
    print('CLIP MODE %s: %d clips' % (args.clip_mode, len(rows)), flush=True)

    ck = torch.load(args.init, weights_only=False)
    actor = Policy(OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = VelRoll(env, rows, rng)
    roll.reset()
    n_iter = args.steps // args.rollout
    logs = []; evlog = []
    t0 = time.time()

    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; al = []; dist = []; gc = []; fr = []; nalt = []
        for e in range(n_ep):
            ob = roll.reset(rows)
            vv = []; tt = []; ss = 0
            while True:
                with torch.no_grad():
                    a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(a)
                vv.append(info['vfwd']); tt.append(info['tilt']); ss += 1
                if term or trunc:
                    break
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt)))
            d = float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0))
            dist.append(d); gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt'])
            fr.append(bool(ss > 45 and d < 0.05))
        return dict(surv_mean=round(float(np.mean(sv)), 2), surv_min=round(float(np.min(sv)), 2),
                    vfwd_mean=round(float(np.mean(vf)), 3), tilt_mean=round(float(np.mean(tl)), 1),
                    tilt_max_mean=round(float(np.max([x for x in tl])), 1),
                    gait_cycle_frac=round(float(np.mean(gc)), 2), alt_mean=round(float(np.mean(nalt)), 1),
                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),
                    success=bool(np.mean(sv) >= 4.99 and np.mean(vf) >= 0.5 and np.mean(gc) >= 0.6 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INFOS = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = np.clip(a.numpy()[0], env.lo, env.hi)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, info = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term or trunc); VA.append(float(v)); INFOS.append(info)
            if term or trunc:
                roll.reset()
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RW[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        idxs = np.arange(args.rollout); _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idxs)
            for s in range(0, args.rollout, args.minibatch):
                mb = idxs[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all(): opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())
                nl = dist.log_prob(ac).sum(-1); logr = nl - old; ratio = logr.exp()
                with torch.no_grad():
                    kl = float(((ratio - 1) - logr).mean())
                    if not np.isfinite(kl): kl = 0.0
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                if not torch.isfinite(loss): opt.zero_grad(); continue
                snap = [p.detach().clone() for p in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(gn):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()), snap): p.copy_(o)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(p).all() for p in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()), snap): p.copy_(o)
                    opt.zero_grad(); continue
                _kls.append(kl)
                if kl > 1.5 * args.kl_target: break
            if _kls and _kls[-1] > 1.5 * args.kl_target: break
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 2.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g['lr'] = args.lr
        # stats of this rollout
        rv = float(np.mean([x['r_vel'] for x in INFOS])); ru = float(np.mean([x['r_up'] for x in INFOS]))
        al = float(np.mean([x['alive'] for x in INFOS])); vf = float(np.mean([x['vfwd'] for x in INFOS]))
        gg = float(np.mean([x['r_gait'] for x in INFOS]))
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr, vfwd=vf, r_vel=rv, r_up=ru, alive=al, r_gait=gg)
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f r_vel %.3f alive %.2f gait %.3f t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, vf, rv, al, gg, time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep,
                       note='ppo_vel: pure velocity PPO (no CPG, obs 219, init gate_policy): r_vel 1.0 + r_up .3 + alive .5 + gait .3')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f(min %.2f) vfwd %.3f tilt %.1f gait_cycle %.2f alt %.1f dist %.2f frozen %.2f | success %s | kl %.4f' % (
                gstep, ev['surv_mean'], ev['surv_min'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'],
                ev['alt_mean'], ev['dist_mean'], ev['frozen_frac'], ev['success'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
