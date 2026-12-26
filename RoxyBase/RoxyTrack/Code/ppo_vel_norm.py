"""ppo_vel_norm.py — приказ 12-26 (3): нормализация действия ctrl = q_rest_work + α·a, α=0.012 рад, σ=0.2 (в a-единицах).

Тот же контракт: obs 219, action 48, init gate_policy. Отличие — только параметризация действия:
    a = (ctrl − q_work)/α        (в единицах α; α=0.012 рад = 0.69°)
    gate-init трансформируется точно: net.4.weight /= α; net.4.bias = (b − q_work)/α  →  init behaviour == gate_policy.
σ=0.2 в a-единицах → σ·α = 0.0024 рад = 0.14° (в 2.4× ниже порога насыщения бедра .006 рад).
Линейная зона показана norm_action_test.py: hip τ = 1495 Нм/a до a=0.5 (полный forcerange 750 Нм), knee 450 Нм/a до a=1.0.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from bc_train_fast import Policy  # noqa: E402
from ppo_track2 import Critic  # noqa: E402
from ppo_vel import VelRoll, OBS_DIM  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
ALPHA = 0.012
ETA_H = 0.5   # |a|, где hip насыщается (для логов)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=2e-5)
    ap.add_argument('--lr_floor', type=float, default=2e-7)
    ap.add_argument('--lr_max', type=float, default=1e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.2)
    ap.add_argument('--alpha', type=float, default=ALPHA)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--reflex_scale', type=float, default=0.3)
    ap.add_argument('--init', default=os.path.join(BC, 'gate_policy.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_vel_norm.pt'))
    ap.add_argument('--prefix', default='ppo_vel_norm')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=10)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float64)
    alpha = args.alpha
    a_lo = (env.lo - qw) / alpha; a_hi = (env.hi - qw) / alpha
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]

    ck = torch.load(args.init, weights_only=False)
    actor = Policy(OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    with torch.no_grad():
        actor.net[4].weight.div_(alpha)
        actor.net[4].bias.sub_(torch.as_tensor(qw, dtype=torch.float32)).div_(alpha)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = VelRoll(env, rows, rng); roll.reset()
    n_iter = args.steps // args.rollout
    logs = []; evlog = []
    t0 = time.time()
    print('NORM-ACTION: alpha %.4f rad (%.2f deg) sigma %.2f -> sigma*alpha %.5f rad = %.3f deg ; lr %.1e floor %.1e' % (
        alpha, np.degrees(alpha), args.sigma, args.sigma * alpha, np.degrees(args.sigma * alpha), args.lr, args.lr_floor), flush=True)

    def to_ctrl(mu):
        return np.clip(qw + alpha * np.asarray(mu, dtype=np.float64), env.lo, env.hi)

    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; al = []; dist = []; gc = []; fr = []; nalt = []; asat = []
        for e in range(n_ep):
            ob = roll.reset(rows)
            vv = []; tt = []; ss = 0
            while True:
                with torch.no_grad():
                    mu = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                asat.append(float(np.mean(np.abs(mu) > ETA_H)))
                ob, rew, term, trunc, info = roll.step(to_ctrl(mu))
                vv.append(info['vfwd']); tt.append(info['tilt']); ss += 1
                if term or trunc:
                    break
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt)))
            d = float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0))
            dist.append(d); gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt'])
            fr.append(bool(ss > 45 and d < 0.05))
        return dict(surv_mean=round(float(np.mean(sv)), 2), surv_min=round(float(np.min(sv)), 2),
                    vfwd_mean=round(float(np.mean(vf)), 3), tilt_mean=round(float(np.mean(tl)), 1),
                    gait_cycle_frac=round(float(np.mean(gc)), 2), alt_mean=round(float(np.mean(nalt)), 1),
                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),
                    a_sat_frac=round(float(np.mean(asat)), 2),
                    success=bool(np.mean(sv) >= 4.99 and np.mean(vf) >= 0.5 and np.mean(gc) >= 0.6 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INFOS = []; MUABS = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = a.numpy()[0]                       # сырой сэмпл (log_prob по нему — без клиппинга!)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            ctrl = to_ctrl(a_np)                      # ctrl клиппится к лимитам суставов внутри to_ctrl
            nobs, rew, term, trunc, info = roll.step(ctrl)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term or trunc); VA.append(float(v)); INFOS.append(info); MUABS.append(float(np.mean(np.abs(mu.numpy()[0]))))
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
        if mkl > 1.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g['lr'] = args.lr
        rv = float(np.mean([x['r_vel'] for x in INFOS])); al = float(np.mean([x['alive'] for x in INFOS]))
        vf = float(np.mean([x['vfwd'] for x in INFOS])); gg = float(np.mean([x['r_gait'] for x in INFOS]))
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr, vfwd=vf, r_vel=rv, alive=al, r_gait=gg,
                   a_abs_mean=float(np.mean(MUABS)), a_sat=float((np.abs(AC) > ETA_H).mean()))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.2e | vfwd %.3f r_vel %.3f alive %.2f gait %.3f | |mu| %.1f asat %.2f t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, vf, rv, al, gg, rec['a_abs_mean'], rec['a_sat'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep, alpha=alpha,
                       q_work=qw.tolist(), sigma=args.sigma, norm='ctrl = q_work + alpha*a',
                       note='ppo_vel_norm: normalized action (alpha .012 rad, sigma .2 in a-units), obs 219, init gate_policy, pure velocity')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f(min %.2f) vfwd %.3f tilt %.1f gait_cycle %.2f alt %.1f dist %.2f frozen %.2f asat %.2f | success %s | kl %.4f lr %.2e' % (
                gstep, ev['surv_mean'], ev['surv_min'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'], ev['alt_mean'],
                ev['dist_mean'], ev['frozen_frac'], ev['a_sat_frac'], ev['success'], mkl, args.lr), flush=True)
    print('done')


if __name__ == '__main__':
    main()
