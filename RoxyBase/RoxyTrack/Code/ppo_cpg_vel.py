"""ppo_cpg_vel.py — фаза B приказа 12-26: CPG + политика residual, velocity-задача (без tracking).

Новый контракт obs (distill/gate не меняются):
    obs_vel = [q(48), qd(48), height(1), quat(4), lv(3), av(3), tilt_rad(1), sin(θ), cos(θ)] = 110
    (первые 107 = те же, что в gate_policy; добавлены tilt и фаза CPG).
Политика: residual on top of CPG: ctrl = ctrl_cpg + (policy(obs) − q_work); старт из gate_policy (стоит) →
residual ≈ 0 → чистый CPG (шагает 5.00 с). Модуляция амплитуды/частоты — через residual по суставам.
Reward: forward velocity (target 0.5 м/с) + upright (tilt) + alive + step alternation (gait events).
Эпизод: stand_work_clip (A073 ×150 = 5 с), pуши нет.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from bc_train_fast import Policy  # noqa: E402
from ppo_track2 import Critic  # noqa: E402
from cpg_walk import CpgStepper  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
ET_H, ET_TILT_DEG = 0.6, 60.0
OBS_DIM = 222      # env.obs() 219 (контракт gate_policy сохранён) + tilt_rad + sin/cos фазы CPG
FIRST107 = 219

W_ALIVE, W_VEL, W_UP, W_GAIT = 0.5, 1.0, 0.3, 0.3
V_TARGET = 0.5


def yaw_of(quat):
    w, x, y, z = quat
    return float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + x * z * 0)))


def obs_vel(env, cpg):
    """obs = env.obs() (219, тот же контракт, что gate_policy) + tilt_rad + sin/cos фазы CPG."""
    base = env.obs().astype(np.float32)
    _, _, tilt, _ = env.model_state()
    s, c = cpg.c.phase_sin_cos
    return np.concatenate([base, [np.radians(tilt), s, c]]).astype(np.float32)


def foot_contact(env):
    ys = env._sole_heights(env.d)
    left = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if 'Left' in env.m.geom(g).name)
    right = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if 'Right' in env.m.geom(g).name)
    return left, right


class VelRoll:
    def __init__(self, env, qw, idx):
        self.env = env; self.qw = np.asarray(qw, dtype=np.float64); self.idx = idx

    def reset(self):
        env = self.env
        env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
        self.cpg = CpgStepper(self.qw, self.idx)
        self.steps = 0
        self.last_single = None      # 'L' / 'R' / None
        self.n_alt = 0
        self.obs = obs_vel(env, self.cpg)
        return self.obs

    def step(self, policy_output):
        env = self.env
        ctrl_cpg = self.cpg.step(1.0 / 30.0, env)
        res = np.asarray(policy_output, float) - self.qw
        ctrl = np.clip(ctrl_cpg + res, env.lo, env.hi)
        env.step(ctrl); self.steps += 1
        h = float(env.d.qpos[1])
        _, _, tilt, _ = env.model_state()
        quat = env.d.qpos[3:7]; yaw = yaw_of(quat)
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw)
        alive = 1.0 if (h >= ET_H and tilt < ET_TILT_DEG) else 0.0
        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / ET_TILT_DEG, 0.0, 1.0))
        lc, rc = foot_contact(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single
        r_gait = 1.0 if new_alt else 0.0
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive)
        term = (h < ET_H) or (tilt >= ET_TILT_DEG)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= 150)
        self.obs = obs_vel(env, self.cpg)
        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait,
                         n_alt=self.n_alt, lc=lc, rc=rc, rew=rew)
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def build_actor_from_gate(gate_ckpt, sigma=0.025, hidden=256):
    ck = torch.load(gate_ckpt, weights_only=False)
    gs = ck['state_dict']
    pol = Policy(OBS_DIM, 48, hidden)
    with torch.no_grad():
        pol.mean.zero_(); pol.std.fill_(1.0)
        pol.mean[:FIRST107].copy_(gs['mean'][:FIRST107]); pol.std[:FIRST107].copy_(gs['std'][:FIRST107])
        pol.mean[FIRST107:] = 0.0; pol.std[FIRST107:] = 1.0
        pol.net[0].weight[:, :FIRST107].copy_(gs['net.0.weight'][:, :FIRST107])
        pol.net[0].weight[:, FIRST107:] = 0.0
        pol.net[0].bias.copy_(gs['net.0.bias'])
        pol.net[2].weight.copy_(gs['net.2.weight']); pol.net[2].bias.copy_(gs['net.2.bias'])
        pol.net[4].weight.copy_(gs['net.4.weight']); pol.net[4].bias.copy_(gs['net.4.bias'])
    pol.log_std = nn.Parameter(torch.full((48,), float(np.log(sigma))))
    return pol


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
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_cpg_vel.pt'))
    ap.add_argument('--prefix', default='ppo_cpg_vel')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=5)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    actor = build_actor_from_gate(args.init, sigma=args.sigma)
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = VelRoll(env, qw, idx)
    roll.reset()
    n_iter = args.steps // args.rollout
    logs = []; evlog = []
    t0 = time.time()

    def eval_policy(n_ep=5):
        out = dict(surv=[], vfwd=[], tilt=[], gait=[], dist=[])
        for e in range(n_ep):
            ob = roll.reset()
            vf = []; tl = []; rw = []
            while True:
                with torch.no_grad():
                    a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(a)
                vf.append(info['vfwd']); tl.append(info['tilt']); rw.append(rew)
                if term or trunc:
                    break
            out['surv'].append(roll.steps / 30.0); out['vfwd'].append(float(np.mean(vf))); out['tilt'].append(float(np.mean(tl)))
            out['gait'].append(roll.n_alt); out['dist'].append(float(np.mean(vf) * roll.steps / 30.0))
        return dict(surv_mean=round(float(np.mean(out['surv'])), 2), vfwd_mean=round(float(np.mean(out['vfwd'])), 3),
                    tilt_mean=round(float(np.mean(out['tilt'])), 1), gait_alt_mean=round(float(np.mean(out['gait'])), 1),
                    dist_mean=round(float(np.mean(out['dist'])), 3),
                    success_frac=round(float(np.mean([s >= 4.99 and v >= 0.4 and g >= 3 for s, v, g in zip(out['surv'], out['vfwd'], out['gait'])])), 2))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = a.numpy()[0]
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, info = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew); TERM.append(term or trunc); VA.append(float(v))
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
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr)
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e t %.0fs' % (it, gstep, rec['rew'], mkl, args.lr, time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep,
                       note='ppo_cpg_vel: CPG residual + velocity task (obs 110 = first107 + tilt + sin/cos phase)')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f vfwd %.3f tilt %.1f gait_alt %.1f dist %.2f success %.2f | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_alt_mean'], ev['dist_mean'], ev['success_frac'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
