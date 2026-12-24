"""main для ppo_idle.py — idle-tracking + walking, микс 1:1, мировой CoM, warm start balance_work_baked."""

MAIN = r'''

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=600000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=2)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=2e-5)
    ap.add_argument("--lr_floor", type=float, default=2e-5)
    ap.add_argument("--lr_max", type=float, default=1e-4)
    ap.add_argument("--ent", type=float, default=0.005)
    ap.add_argument("--w_prog", type=float, default=0.30)
    ap.add_argument("--anchor_w", type=float, default=0.5)
    ap.add_argument("--anchor_form", type=str, default="work")
    ap.add_argument("--kl_target", type=float, default=0.08)
    ap.add_argument("--sigma", type=float, default=0.03)
    ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--p_idle", type=float, default=0.5)      # доля idle-эпизодов (микс 1:1)
    ap.add_argument("--push", type=float, default=6.0)
    ap.add_argument("--push_prob", type=float, default=0.03)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--resume", default="")
    ap.add_argument("--out", default=os.path.join(BC, "ppo_idle.pt"))
    ap.add_argument("--eval_ep", type=int, default=50)
    ap.add_argument("--no_ladder", type=int, default=0)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        r = env.ensure_reflex(True, True)
        r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
    man = list(csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8")))
    idle_row = [x for x in man if x["clip_id"] == "SomaUniform/221125/neutral_idle_loop_001/A073"][0]
    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]
    idle_rows = [{"clip_id": idle_row["clip_id"], "npz": idle_row["npz"], "dataset": idle_row["dataset"], "mode": "idle"}]
    rows = idle_rows + walk_rows
    print("TARGETS: idle 1 clip (%s, %s frames) + walk %d clips" % (idle_row["clip_id"], idle_row["out_frames"], len(walk_rows)), flush=True)

    obs_dim = env.obs_dim; act_dim = env.nu
    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
    start_iter = 0
    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"}, strict=False)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)
        _ck_critic = ck.get("critic")
    else:
        _ck_critic = None
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(args.sigma))))
    critic = Critic(obs_dim)
    if _ck_critic is not None:
        try:
            critic.load_state_dict(_ck_critic); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)

    roll = Roll(env, rows, rng, push=args.push, p_idle=args.p_idle, push_prob=args.push_prob)
    roll.adaptive = False
    roll.anchor_form = args.anchor_form
    roll.w_prog = float(args.w_prog)
    n_iter = args.steps // args.rollout
    v_idle = 0; v_walk = 0
    def next_mode():
        tot = v_idle + v_walk
        if tot == 0:
            return "idle" if p_idle >= 0.5 else "walk"
        return "idle" if (v_idle / tot) < p_idle else "walk"
    roll.start(mode=next_mode())
    logs = []; evlog = []
    t0 = time.time(); _last_warm = -1; _vwarm = 0
    p_idle = float(args.p_idle)
    ladder = []
    import eval_idle as EID
    from eval_ramp import eval_set, eval_stand_work as eval_stand_work_nopush
    from balance_work import eval_stand_work as eval_stand_work_push

    def anchor_w_for(gstep):
        # anchor 0.5 -> 0.2 -> 0 по срезам: <200k 0.5, 200k..400k 0.2, >=400k 0
        if gstep >= 400000: return 0.0
        if gstep >= 200000: return 0.2
        return 0.5

    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        rel = gstep - start_iter * args.rollout
        aw = anchor_w_for(gstep) if (args.anchor_w < 0) else min(args.anchor_w, anchor_w_for(gstep)) if False else anchor_w_for(gstep)
        roll.w = dict(pose=0.65, anchor=float(aw), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)
        roll.p_idle = float(p_idle)
        _wb = rel // 10000
        do_vwarm = (_wb != _last_warm) and rel > 0
        if do_vwarm: _last_warm = _wb
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_log = []; n_idle_steps = 0; n_walk_steps = 0
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, sd)
                a = dist.sample(); v = critic(ob)
            a_np = np.clip(a.numpy()[0], env.lo, env.hi)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(
                    torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            _mode = roll.cur_mode
            nobs, rew, term, trunc, comps, nc_p, nc_r = roll.step(a_np)
            if _mode == "idle": n_idle_steps += 1; v_idle += 1
            else: n_walk_steps += 1; v_walk += 1
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                roll.ep_lens.append(roll.steps)
                _e = dict(roll.ep_contrib); _e["mode"] = _mode; _e["T"] = roll.steps
                ep_log.append(_e)
                roll.start(mode=next_mode())
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)
        if not hasattr(main, "_rs") or main._rs is None:
            main._rs = {"m": float(RW.mean()), "v": float(RW.std()) + 1e-6, "n": args.rollout}
        rs = main._rs
        d = RW.mean() - rs["m"]; rs["n"] += len(RW)
        rs["m"] += d / rs["n"] * len(RW)
        rs["v"] = np.sqrt(0.99 * rs["v"] ** 2 + 0.01 * RW.var() + 1e-9)
        RWn = RW / (rs["v"] + 1e-6)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RWn[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        idx = np.arange(args.rollout); _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idx)
            for s in range(0, args.rollout, args.minibatch):
                mb = idx[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())
                nl = dist.log_prob(ac).sum(-1); logr = nl - old; ratio = logr.exp()
                with torch.no_grad():
                    kl = float(((ratio - 1) - logr).mean())
                    if not np.isfinite(kl): kl = 0.0
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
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
                if kl > 1.5 * args.kl_target:
                    break
            if len(_kls) and _kls[-1] > 1.5 * args.kl_target:
                break
        if do_vwarm:
            vopt = torch.optim.Adam(critic.parameters(), lr=1e-3)
            for _ in range(40):
                mb = rng.integers(0, len(OB), 256)
                vq = critic(torch.from_numpy(OB[mb]))
                vlq = ((vq - torch.from_numpy(ret[mb])) ** 2).mean()
                if not torch.isfinite(vlq): break
                vopt.zero_grad(); vlq.backward(); vopt.step()
            _vwarm += 1
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 2.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g["lr"] = args.lr
        def _mean_mode(keys, mode):
            v = [e[k] / max(e["steps"], 1) for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None
        def _ep_mode(key, mode):
            v = [e[key] for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None
        rec = {"it": it, "step": gstep, "rew": float(RW.mean()), "kl": mkl, "lr": args.lr,
               "surv_s": float(np.mean(roll.ep_lens[-20:])) / 30.0 if roll.ep_lens else None,
               "ncon_pol": float(np.mean(roll.nc_p)) if roll.nc_p else None,
               "ncon_ref": float(np.mean(roll.nc_r)) if roll.nc_r else None,
               "flight": float(np.mean(np.array(roll.nc_p) == 0)) if roll.nc_p else None,
               "anchor_w": aw, "p_idle": p_idle,
               "batch_idle_steps": n_idle_steps, "batch_walk_steps": n_walk_steps,
               "batch_idle_frac": round(n_idle_steps / max(1, n_idle_steps + n_walk_steps), 3),
               "n_ep": len(ep_log), "n_ep_idle": sum(1 for e in ep_log if e["mode"] == "idle"),
               "n_ep_walk": sum(1 for e in ep_log if e["mode"] == "walk"),
               "idle_surv_s": (float(np.mean([e["T"] for e in ep_log if e["mode"] == "idle"])) / 30.0 if any(e["mode"] == "idle" for e in ep_log) else None),
               "walk_surv_s": (float(np.mean([e["T"] for e in ep_log if e["mode"] == "walk"])) / 30.0 if any(e["mode"] == "walk" for e in ep_log) else None),
               "idle_pose": _mean_mode(("pose",), "idle"), "walk_pose": _mean_mode(("pose",), "walk"),
               "idle_contact": _mean_mode(("contact",), "idle"), "walk_contact": _mean_mode(("contact",), "walk"),
               "idle_alive": _mean_mode(("alive",), "idle"), "walk_alive": _mean_mode(("alive",), "walk"),
               "idle_com": _mean_mode(("com",), "idle"), "walk_com": _mean_mode(("com",), "walk"),
               "idle_anchor": _mean_mode(("anchor",), "idle"), "walk_anchor": _mean_mode(("anchor",), "walk"),
               "idle_flight": _mean_mode(("flight",), "idle"), "walk_flight": _mean_mode(("flight",), "walk"),
               "idle_steps": _ep_mode("steps", "idle"), "walk_steps": _ep_mode("steps", "walk")}
        logs.append(rec)
        if it % 5 == 0:
            print("it %3d step %7d rew %.3f kl %.4f lr %.1e | mix idle_steps %.0f%% (target %.0f%%) | idle_surv %.2f walk_surv %.2f | anchor %.2f t %.0fs" % (
                it, gstep, rec["rew"], mkl, args.lr, 100 * rec["batch_idle_frac"], 100 * p_idle,
                rec["idle_surv_s"] or -1, rec["walk_surv_s"] or -1, aw, time.time() - t0), flush=True)
            print("   idle: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f (steps %.0f)" % (
                rec["idle_alive"] or 0, rec["idle_pose"] or 0, rec["idle_anchor"] or 0, rec["idle_contact"] or 0,
                rec["idle_com"] or 0, rec["idle_flight"] or 0, rec["idle_steps"] or 0), flush=True)
            print("   walk: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f (steps %.0f)" % (
                rec["walk_alive"] or 0, rec["walk_pose"] or 0, rec["walk_anchor"] or 0, rec["walk_contact"] or 0,
                rec["walk_com"] or 0, rec["walk_flight"] or 0, rec["walk_steps"] or 0), flush=True)
        payload = {"state_dict": actor.state_dict(), "critic": critic.state_dict(), "obs_dim": obs_dim,
                   "act_dim": act_dim, "hidden": 256, "log_std": actor.log_std.detach().numpy().tolist(),
                   "iter": start_iter + it + 1, "global_step": gstep,
                   "note": "ppo_idle: idle-tracking (A073) + walk 21, mix 1:1, world-CoM, anchor_work, warm start balance_work_baked"}
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace(".pt", "_ck%dk.pt" % (gstep // 1000)))
        if gstep % 100000 < args.rollout or it == n_iter - 1:
            ev = eval_set(env, actor, cands, n_ep=args.eval_ep)
            st = eval_stand_work_nopush(env, actor, n_ep=args.eval_ep)
            st6 = eval_stand_work_push(env, actor, n_ep=args.eval_ep, push=6.0, push_prob=0.03)
            idle = EID.eval_idle(env, actor, n_ep=args.eval_ep)
            idle50 = dict(idle); idle50.pop("per_ep", None)
            evlog.append({"step": gstep, "walk": ev, "stand": st, "stand_push6": st6, "idle": idle50,
                          "anchor_w": aw, "p_idle": p_idle})
            json.dump(evlog, open(os.path.join(BC, "ppo_idle_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_idle_log.json"), "w"), indent=1)
            s = ev["summary"]
            print("  EVAL@%d WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND_work %.2f±%.2f frac>=4 %.2f push6 %.2f±%.2f | IDLE surv %.2f±%.2f MPJPE %.3f ncon %.2f ok %.2f | anchor %.2f p_idle %.2f" % (
                gstep, s["walking_survival"], s["walking_survival_guard"], s.get("gait_cycle_frac", -1), s["surv_mean"], s["surv_std"],
                s["mpjpe_mean"], s["flight_mean"], s["frozen_episodes"], st["surv_mean"], st["surv_std"], st["frac_ge_4s"],
                st6["surv_mean"], st6["surv_std"], idle["surv_mean"], idle["surv_std"], idle["mpjpe_mean"], idle["ncon_mean"],
                idle["idle_track_ok"], aw, p_idle), flush=True)
            # --- лестница микса (только по приказу: при зелёной ходьбе — на ступень; при падении ходьбы — больше idle)
            if not args.no_ladder:
                w_green = (s["walking_survival"] >= 0.02) and (s["frozen_episodes"] == 0)
                stand_ok = (st["surv_mean"] >= 4.0)
                old_p = p_idle
                if w_green and stand_ok and gstep >= 200000:
                    p_idle = max(0.25, round(p_idle * 0.75, 3))      # 0.5 -> 0.375 -> 0.28 (1:1 -> 1:2 -> 1:3)
                elif not w_green:
                    p_idle = min(0.667, round(p_idle * 1.5, 3))
                if p_idle != old_p:
                    ladder.append({"step": gstep, "from": old_p, "to": p_idle, "walk_green": bool(w_green), "stand_ok": bool(stand_ok)})
                    print("  MIX ladder: p_idle %.3f -> %.3f (walk_green %s, stand_ok %s)" % (old_p, p_idle, w_green, stand_ok), flush=True)
                json.dump(ladder, open(os.path.join(BC, "ppo_idle_ladder.json"), "w"), indent=1)
    print("done")


if __name__ == "__main__":
    main()
'''
head = open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\_ppo_idle_head.py', encoding='utf-8').read()
full = head + MAIN
import ast
ast.parse(full)
open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_idle.py', 'w', encoding='utf-8').write(full)
print("ppo_idle.py written", len(full))
