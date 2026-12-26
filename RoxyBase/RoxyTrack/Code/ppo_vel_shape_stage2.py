"""ppo_vel_shape_stage2.py — curriculum стадия 2: «марш на месте» → добавляем r_vel (forward .5 м/с).

Init: ppo_vel_shape.pt (политика-марш: surv 4.97, gait 1.00, lift .014, vfwd ~0).
Reward как в ppo_vel_shape.py (shaping), но r_vel снова активен (вес 1.0), lift .4 (чуть слабее — марш уже есть),
gait .4, ds .4, up .6, tilt-терм 25°.
"""
import sys, os, argparse, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import g1gain_env
g1gain_env.use_g1gain_sole()
import numpy as np, torch
import torch.nn as nn
import ppo_vel_shape as P
from bc_train_fast import Policy
from ppo_track2 import Critic

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=3e-5)
    ap.add_argument('--lr_floor', type=float, default=1e-7)
    ap.add_argument('--lr_max', type=float, default=5e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.04)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--reflex_scale', type=float, default=0.3)
    ap.add_argument('--init', default=os.path.join(BC, 'ppo_vel_shape.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_vel_shape_stage2.pt'))
    ap.add_argument('--prefix', default='ppo_vel_shape_stage2')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=10)
    ap.add_argument('--clip_mode', default='stand')
    ap.add_argument('--w_vel', type=float, default=1.0)
    ap.add_argument('--w_lift', type=float, default=0.4)
    ap.add_argument('--w_gait', type=float, default=0.4)
    ap.add_argument('--w_ds', type=float, default=0.4)
    ap.add_argument('--w_up', type=float, default=0.6)
    ap.add_argument('--w_alive', type=float, default=0.5)
    ap.add_argument('--lift_target', type=float, default=0.07)
    args = ap.parse_args()
    # перебалансировка shaping для стадии 2
    P.W_VEL = args.w_vel; P.W_UP = args.w_up; P.W_GAIT = args.w_gait; P.W_LIFT = args.w_lift; P.W_DS = args.w_ds; P.W_ALIVE = args.w_alive; P.LIFT_TARGET = args.lift_target
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = P.RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows_walk = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip.npz'), 'dataset': 'SOMA'}]
    rows = rows_stand if args.clip_mode == 'stand' else (rows_walk if args.clip_mode == 'walk' else rows_walk + rows_stand)

    ck = torch.load(args.init, weights_only=False)
    actor = Policy(P.OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(P.OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = P.ShapedRoll(env, rows, rng); roll.reset(rows)
    n_iter = args.steps // args.rollout
    logs = []; evlog = []
    import time
    t0 = time.time()
    print('STAGE2: init %s | W_VEL %.2f W_LIFT %.2f W_GAIT %.2f W_DS %.2f W_UP %.2f | clip %s' % (
        os.path.basename(args.init), P.W_VEL, P.W_LIFT, P.W_GAIT, P.W_DS, P.W_UP, args.clip_mode), flush=True)

    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; gc = []; dist = []; lifts = []; fr = []; nalt = []
        for e in range(n_ep):
            ob = roll.reset(rows); vv = []; tt = []; ss = 0; lift = []
            while True:
                with torch.no_grad():
                    a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(a)
                vv.append(info['vfwd']); tt.append(info['tilt']); lift.append(info['foot_h']); ss += 1
                if term or trunc: break
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt)))
            dist.append(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)))
            gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt']); lifts.append(float(np.max(lift)))
            fr.append(bool(ss > 45 and dist[-1] < 0.05))
        return dict(surv_mean=round(float(np.mean(sv)), 2), vfwd_mean=round(float(np.mean(vf)), 3),
                    tilt_mean=round(float(np.mean(tl)), 1), gait_cycle_frac=round(float(np.mean(gc)), 2),
                    alt_mean=round(float(np.mean(nalt)), 1), foot_lift_max=round(float(np.mean(lifts)), 3),
                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),
                    success=bool(np.mean(sv) >= 3.0 and np.mean(vf) >= 0.4 and np.mean(gc) >= 0.5 and np.mean(lifts) >= 0.05 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = a.numpy()[0]
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, info = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term or trunc); VA.append(float(v)); INF.append(info)
            if term or trunc: roll.reset(rows)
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
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr,
                   vfwd=float(np.mean([x['vfwd'] for x in INF])), alive=float(np.mean([x['alive'] for x in INF])),
                   r_vel=float(np.mean([x['r_vel'] for x in INF])), r_up=float(np.mean([x['r_up'] for x in INF])),
                   r_gait=float(np.mean([x['r_gait'] for x in INF])), r_lift=float(np.mean([x['r_lift'] for x in INF])),
                   r_ds=float(np.mean([x['r_ds'] for x in INF])), foot_h=float(np.mean([x['foot_h'] for x in INF])))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f lift %.3f r_gait %.3f r_ds %.3f t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['vfwd'], rec['foot_h'], rec['r_gait'], rec['r_ds'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=P.OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep, sigma=args.sigma,
                       note='ppo_vel_shape_stage2: shaped curriculum (march→walk), r_vel 1.0, lift .4, gait .4, ds .4, up .6, tilt_term 25')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f vfwd %.3f tilt %.1f gait_cycle %.2f alt %.1f foot_lift %.3f dist %.2f | success %s | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'], ev['alt_mean'],
                ev['foot_lift_max'], ev['dist_mean'], ev['success'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
