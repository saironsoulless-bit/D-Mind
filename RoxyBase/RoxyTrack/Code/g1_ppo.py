"""g1_ppo.py — контрольный PPO на Unitree G1 (Menagerie) с НАШЕЙ же velocity-обвязкой.

reward = 0.5·alive + 1.0·r_vel (target 0.5 м/с) + 0.3·r_up (tilt) + 0.3·r_gait (смена опоры)
alive: h ≥ 0.50 (G1 стоит на .79) и tilt < 60°.
PPO: MLP 70→29, init near-zero (стоит на keyframe stand), σ=.2, lr 3e-4, авто-KL .08, 400k, 2 эпохи, mb 256.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from g1_env import G1Env  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
W_ALIVE, W_VEL, W_UP, W_GAIT = 0.5, 1.0, 0.3, 0.3
FALL_PEN = 0.0
V_TARGET = 0.5
ET_H, ET_TILT = 0.50, 60.0
ALPHA = 0.35


class MLP(nn.Module):
    def __init__(self, o, a, h=256):
        super().__init__()
        self.net = nn.Sequential(nn.Linear(o, h), nn.Tanh(), nn.Linear(h, h), nn.Tanh(), nn.Linear(h, a))

    def forward(self, x):
        return self.net(x)


class G1Roll:
    def __init__(self, env, rng):
        self.env = env; self.rng = rng

    def reset(self):
        env = self.env
        env.reset(noise=0.0)
        self.steps = 0; self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0
        self.pos0 = env.d.qpos[0:2].copy()
        self.obs = env.obs(); return self.obs

    def step(self, a):
        env = self.env
        env.step(a); self.steps += 1
        i = env.info()
        h = i['h']; tilt = i['tilt']; vfwd = i['vfwd']
        alive = 1.0 if (h >= ET_H and tilt < ET_TILT) else 0.0
        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / ET_TILT, 0.0, 1.0))
        lc, rc = env.foot_contacts()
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
        trunc = (not term) and self.steps >= 150
        if term: rew -= FALL_PEN
        self.obs = env.obs()
        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait,
                         n_alt=self.n_alt, gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), rew=rew)
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def main():
    global W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=3e-4)
    ap.add_argument('--lr_floor', type=float, default=1e-5)
    ap.add_argument('--lr_max', type=float, default=1e-3)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.2)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--alpha', type=float, default=ALPHA)
    ap.add_argument('--w_alive', type=float, default=W_ALIVE)
    ap.add_argument('--w_vel', type=float, default=W_VEL)
    ap.add_argument('--w_up', type=float, default=W_UP)
    ap.add_argument('--w_gait', type=float, default=W_GAIT)
    ap.add_argument('--fall_pen', type=float, default=0.0)
    ap.add_argument('--out', default=os.path.join(BC, 'g1_ppo.pt'))
    ap.add_argument('--prefix', default='g1_ppo')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=5)
    args = ap.parse_args()
    W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN = args.w_alive, args.w_vel, args.w_up, args.w_gait, args.fall_pen
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = G1Env(alpha=args.alpha)
    roll = G1Roll(env, rng); roll.reset()
    OD = env.obs_dim; AD = env.nu
    actor = MLP(OD, AD, 256)
    with torch.no_grad():
        actor.net[4].weight.mul_(0.01); actor.net[4].bias.zero_()
    log_std = nn.Parameter(torch.full((AD,), float(np.log(args.sigma))))
    critic = MLP(OD, 1, 256)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()) + [log_std], lr=args.lr)
    logs = []; evlog = []
    n_iter = args.steps // args.rollout; t0 = time.time()
    print('G1 PPO: obs %d act %d, alpha %.2f, sigma %.2f, lr %.1e, rollout %d' % (OD, AD, args.alpha, args.sigma, args.lr, args.rollout), flush=True)

    def eval_policy(n_ep=5):
        sv = []; vf = []; tl = []; gc = []; al = []; dist = []
        for e in range(n_ep):
            ob = roll.reset(); vv = []; tt = []; alive = []; ss = 0
            while True:
                with torch.no_grad():
                    mu = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(mu)
                vv.append(info['vfwd']); tt.append(info['tilt']); alive.append(info['alive']); ss += 1
                if term or trunc: break
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt))); al.append(float(np.mean(alive)))
            dist.append(float(np.hypot(*(env.d.qpos[0:2] - roll.pos0))))
            gc.append(bool(info['gait_cycle']))
        return dict(surv_mean=round(float(np.mean(sv)), 2), surv_min=round(float(np.min(sv)), 2),
                    vfwd_mean=round(float(np.mean(vf)), 3), tilt_mean=round(float(np.mean(tl)), 1),
                    gait_cycle_frac=round(float(np.mean(gc)), 2), alive_mean=round(float(np.mean(al)), 2),
                    dist_mean=round(float(np.mean(dist)), 2),
                    success=bool(np.mean(sv) >= 4.99 and np.mean(vf) >= 0.5 and np.mean(gc) >= 0.6 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []
        roll.reset()
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = log_std.exp(); a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = a.numpy()[0]
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            ob_next, rew, term, trunc, info = roll.step(a_np)
            INF.append(info)
            OB.append(ob.numpy()[0]); AC.append(a_np); LP.append(float(lp)); RW.append(rew); TERM.append(term or trunc); VA.append(float(v))
            if term or trunc: roll.reset()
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
        adv = (adv - adv.mean()) / (adv.std() + 1e-8); ret = adv + VA
        idxs = np.arange(args.rollout); _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idxs)
            for s in range(0, args.rollout, args.minibatch):
                mb = idxs[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all(): opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, log_std.exp())
                nl = dist.log_prob(ac).sum(-1); logr = nl - old; ratio = logr.exp()
                with torch.no_grad():
                    kl = float(((ratio - 1) - logr).mean())
                    if not np.isfinite(kl): kl = 0.0
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                if not torch.isfinite(loss): opt.zero_grad(); continue
                snap = [p.detach().clone() for p in list(actor.parameters()) + list(critic.parameters()) + [log_std]]
                opt.zero_grad(); loss.backward()
                gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()) + [log_std], 1.0)
                if not torch.isfinite(gn):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()) + [log_std], snap): p.copy_(o)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(p).all() for p in list(actor.parameters()) + list(critic.parameters()) + [log_std]):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()) + [log_std], snap): p.copy_(o)
                    opt.zero_grad(); continue
                _kls.append(kl)
                if kl > 1.5 * args.kl_target: break
            if _kls and _kls[-1] > 1.5 * args.kl_target: break
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 1.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g['lr'] = args.lr
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr,
                   vfwd=float(np.mean([x['vfwd'] for x in INF])), alive=float(np.mean([x['alive'] for x in INF])),
                   r_vel=float(np.mean([x['r_vel'] for x in INF])), r_gait=float(np.mean([x['r_gait'] for x in INF])))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f r_vel %.3f alive %.2f gait %.3f t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['vfwd'], rec['r_vel'], rec['alive'], rec['r_gait'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), log_std=log_std.detach().numpy().tolist(),
                       obs_dim=OD, act_dim=AD, hidden=256, alpha=args.alpha, q_stand=env.q_stand.tolist(), step=gstep,
                       note='g1_ppo: Menagerie Unitree G1, our velocity reward (r_vel 1.0 target .5 + r_up .3 + alive .5 + gait .3), ctrl=q_stand+alpha*a')
        torch.save(payload, args.out)
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f vfwd %.3f tilt %.1f gait %.2f alive %.2f dist %.2f | success %s | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'], ev['alive_mean'], ev['dist_mean'], ev['success'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
