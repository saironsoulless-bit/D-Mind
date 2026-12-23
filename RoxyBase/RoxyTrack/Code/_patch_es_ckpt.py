p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()

# 1) proper early-stop: break из цикла эпох по среднему KL эпохи
old='''            # early-stop отключён (давал NaN в ratio)'''
new='''            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                es_hits += 1
                break   # rsl_rl-style early stop: не считаем следующие эпохи'''
assert old in s; s=s.replace(old,new)
s=s.replace('''        kl_log = []; clipf = []; ents = []; vls = []
        for ep in range(args.epochs):
            rng.shuffle(idx)
            _kl_ep = []''','''        kl_log = []; clipf = []; ents = []; vls = []
        es_hits = 0
        for ep in range(args.epochs):
            rng.shuffle(idx)
            _kl_ep = []''')

# 2) survival в секундах + early-stop счётчик в лог
s=s.replace('''               "ep_surv": float(np.mean([e[0] for e in ep_km])) if ep_km else None,''',
'''               "ep_surv": float(np.mean([e[0] for e in ep_km])) if ep_km else None,
               "ep_surv_s": (float(np.mean([e[0] for e in ep_km])) / 30.0) if ep_km else None,
               "early_stops": es_hits,''')

# 3) чекпоинт каждые 100k + safe-checkpoint при хороших KL/clip
s=s.replace('''        torch.save({"state_dict": actor.state_dict(), "critic": critic.state_dict(), "opt": opt.state_dict(),
                    "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1, "global_step": gstep,
                    "note": "PPO v2: DeepMimic reward + curriculum + adaptive-KL"}, args.out)''',
'''        _payload = {"state_dict": actor.state_dict(), "critic": critic.state_dict(), "opt": opt.state_dict(),
                    "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1, "global_step": gstep,
                    "kl": mkl, "clip_frac": mkf, "lr": args.lr,
                    "note": "PPO: DeepMimic reward + curriculum + adaptive-KL"}
        torch.save(_payload, args.out)                      # последний (каждый шаг цикла)
        if gstep % 100000 < args.rollout:                   # каждые ~100k
            _ck = args.out.replace(".pt", "_ck%dk.pt" % (gstep // 1000))
            torch.save(_payload, _ck)
        if mkl < 1.5 * args.desired_kl and mkf < 0.30:      # safe-checkpoint
            torch.save(_payload, args.out.replace(".pt", "_safe.pt"))''')
open(p,"w",encoding="utf-8").write(s); print("early-stop + checkpoints + surv_s added")
