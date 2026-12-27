"""ppo_torque_shape.py — приказ (7) п.2: torque-actuators (gain 5°-PD как база) + shaping PPO.

Среда: TorqueEnv на roxy_track_v3_torque_sole.xml (motor, forcerange 750/450/250/60/350, как у position).
Действие: a∈[-1,1]^48 → τ_res = a·max_tau; PD-база gate_policy пересчитывается на КАЖДОМ подшаге (128):
    τ = clip(a·max_tau + kp·(gate(obs)−q) − kv·qd, ±max_tau),  kp/kv — из g1gain_sole (порог 5°).
→ init a=0 == gate_policy (старт как MVP, точная эмуляция).
Reward — стадия 2b (shaping): r_vel 1.0 (.5), r_up .6, alive .5, r_gait .4 непрерывный, r_lift 1.5 (target .05 σ .025),
r_ds −.4 (both∧vfwd>.1), r_shuf −.25 (lift<.015 ∧ vfwd>.05), tilt-term 25°.
σ=.04, lr 5e-5, 400k, init gate_policy, clip=stand.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import torque_env
from torque_env import TorqueEnv
from bc_train_fast import Policy
from ppo_track2 import Critic
from ppo_vel import foot_contacts, yaw_of, OBS_DIM
from ppo_vel_shape import TILT_TERM, TILT_PEN, W_ALIVE, W_VEL, W_UP, W_GAIT, W_DS, W_SHUF, LIFT_TARGET, LIFT_SIGMA

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
W_LIFT = 1.5
ET_H = 0.6
DS_V = 0.1
SHUF_LIFT, SHUF_V = 0.015, 0.05


class TorqueShapeRoll:
    """Torque rollout с PD-базой gate_policy и shaping reward."""

    def __init__(self, env, rows, rng, gate_pol):
        self.env = env; self.rows = rows; self.rng = rng; self.gate = gate_pol
        self.max_tau = env.max_tau; self.kp = env.kp_pd; self.kv = env.kd_pd

    def foot_heights(self):
        env = self.env
        ys = env._sole_heights(env.d); nm = env.m.geom
        l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in nm(g).name]
        r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in nm(g).name]
        return float(np.min(l)), float(np.min(r))

    def reset(self, rows=None):
        env = self.env; rng = self.rng
        pool = self.rows if rows is None else rows
        r = pool[int(rng.integers(0, len(pool)))]
        env._cache.clear(); env.set_clip(r['npz']); T = env.T
        env.reset(frame=int(rng.integers(0, max(1, T - 2))) if rows is None else 0)
        self.steps = 0; self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0
        self.obs = env.obs().astype(np.float32)
        self.pos0 = env.d.qpos[[0, 2]].copy()
        return self.obs

    def step(self, a_res_norm, ob_target):
        env = self.env
        with torch.no_grad():
            tgt = self.gate(torch.as_tensor(ob_target[None], dtype=torch.float32)).numpy()[0]
        env.step_tau(np.asarray(a_res_norm, dtype=np.float64) * self.max_tau, target=tgt)
        self.steps += 1
        h = float(env.d.qpos[1])
        _, quat, tilt, _ = env.model_state()
        yaw = yaw_of(env.d.qpos[3:7])
        vfwd = float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw)
        hl, hr = self.foot_heights()
        foot_h = max(hl, hr)
        alive = 1.0 if (h >= ET_H and tilt < TILT_TERM) else 0.0
        r_vel = float(np.clip(1.0 - abs(vfwd - 0.5) / 0.5, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single
        r_gait = 1.0 if single is not None else 0.0
        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))
        both = lc and rc
        r_ds = -(1.0 if (both and vfwd > DS_V) else 0.0)
        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vfwd > SHUF_V) else 0.0)
        tilt_pen = -2.0 * max(0.0, tilt - TILT_PEN)
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen)
        term = (h < ET_H) or (tilt >= TILT_TERM)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= 150)
        self.obs = env.obs().astype(np.float32)
        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift,
                         r_ds=r_ds, r_shuf=r_shuf, foot_h=foot_h, n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly,
                         rew=rew, gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), lc=lc, rc=rc)
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=5e-5)
    ap.add_argument('--lr_floor', type=float, default=1e-7)
    ap.add_argument('--lr_max', type=float, default=5e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.04)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--reflex_scale', type=float, default=0.3)
    ap.add_argument('--init', default=os.path.join(BC, 'gate_policy.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_torque_shape.pt'))
    ap.add_argument('--prefix', default='ppo_torque_shape')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=10)
    ap.add_argument('--clip_mode', default='stand')
    ap.add_argument('--substeps', type=int, default=128)
    args = ap.parse_args()
    global W_LIFT, LIFT_TARGET, LIFT_SIGMA, W_SHUF, W_UP, W_GAIT, W_DS, W_VEL, W_ALIVE
    W_LIFT = 1.5; LIFT_TARGET = 0.05; LIFT_SIGMA = 0.025; W_SHUF = 0.25
    W_UP = 0.6; W_GAIT = 0.4; W_DS = 0.4; W_VEL = 1.0; W_ALIVE = 0.5
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = TorqueEnv(torque_xml=os.path.join(HERE, 'roxy_track_v3_torque_sole.xml'), gains_xml=os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml'))
    env.n_substeps = args.substeps; env.m.opt.timestep = env.dt_ctrl / args.substeps
    r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    print('TORQUE-SHAPE: XML %s, gains %s, substeps %d, max_tau hip %.0f' % (env.torque_xml, env.gains_xml, args.substeps, env.max_tau[32]), flush=True)
    print('   kp hip %.0f (порог 5°)' % env.kp_pd[32], flush=True)
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows_walk = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip.npz'), 'dataset': 'SOMA'}]
    rows = rows_stand if args.clip_mode == 'stand' else (rows_walk if args.clip_mode == 'walk' else rows_walk + rows_stand)

    ck = torch.load(args.init, weights_only=False)
    gpol = Policy(OBS_DIM, 48, 256)
    gpol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    gpol.eval()
    actor = Policy(OBS_DIM, 48, 256)
    with torch.no_grad():
        actor.net[4].weight.zero_(); actor.net[4].bias.zero_()
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = TorqueShapeRoll(env, rows, rng, gpol); roll.reset(rows)
    n_iter = args.steps // args.rollout
    logs = []; evlog = []; t0 = time.time()
    print('sigma %.2f lr %.1e clip %s | shaping: W_VEL %.1f W_UP %.1f W_GAIT %.2f W_LIFT %.1f W_DS %.1f W_SHUF %.2f target %.2f sigma %.3f' % (
        args.sigma, args.lr, args.clip_mode, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS, W_SHUF, LIFT_TARGET, LIFT_SIGMA), flush=True)

    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; gc = []; dist = []; lifts = []; fr = []; nalt = []
        for e in range(n_ep):
            ob = roll.reset(rows); vv = []; tt = []; ss = 0; lift = []
            while True:
                with torch.no_grad():
                    mu = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(np.clip(mu, -1.0, 1.0), ob)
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
                    success=bool(np.mean(sv) >= 3.0 and np.mean(vf) >= 0.25 and np.mean(gc) >= 0.5 and np.mean(lifts) >= 0.04 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = np.clip(a.numpy()[0], -1.0, 1.0)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            ob_prev = roll.obs.copy()
            nobs, rew, term, trunc, info = roll.step(a_np, ob_prev)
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
                   r_ds=float(np.mean([x['r_ds'] for x in INF])), r_shuf=float(np.mean([x['r_shuf'] for x in INF])),
                   foot_h=float(np.mean([x['foot_h'] for x in INF])), a_abs=float(np.mean(np.abs(AC))))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f lift %.3f r_lift %.3f r_gait %.3f r_ds %.3f | |a| %.2f t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['vfwd'], rec['foot_h'], rec['r_lift'], rec['r_gait'], rec['r_ds'], rec['a_abs'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep, sigma=args.sigma, torque=True,
                       substeps=args.substeps, note='ppo_torque_shape: torque actuators (torque_sole XML) + stage2b shaping, PD base gate_policy')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f vfwd %.3f tilt %.1f gait_cycle %.2f alt %.1f foot_lift %.3f dist %.2f frozen %.2f | success %s | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'], ev['alt_mean'],
                ev['foot_lift_max'], ev['dist_mean'], ev['frozen_frac'], ev['success'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
