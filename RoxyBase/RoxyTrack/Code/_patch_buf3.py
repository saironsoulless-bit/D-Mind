p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
# init running stats object before loop
s=s.replace('''    roll = Roll(env, rows, rng, push=args.push, max_steps=150, lam_reg=0.0)''',
'''    class _RS: pass
    self_rs = _RS(); self_rs.mean = 0.0; self_rs.var = 1.0; self_rs.n = 0
    roll = Roll(env, rows, rng, push=args.push, max_steps=150, lam_reg=0.0)''')
# metrics: ep_surv_s по всем эпизодам + доля завершившихся
s=s.replace('''               "ep_surv": float(np.mean([e[0] for e in ep_km])) if ep_km else None,
               "ep_surv_s": (float(np.mean([e[0] for e in ep_km])) / 30.0) if ep_km else None,
               "early_stops": es_hits,''',
'''               "ep_surv": float(np.mean(roll.ep_lens[-40:])) if roll.ep_lens else None,
               "ep_surv_s": (float(np.mean(roll.ep_lens[-40:])) / 30.0) if roll.ep_lens else None,
               "ep_frac_terminated": float(np.mean(roll.ep_terms[-40:])) if roll.ep_terms else None,
               "early_stops": es_hits,''')
# eval: тот же ET, что в train (link/tilt/h/MPJPE) — добавить
s=s.replace('''        r = cand[0]; env._cache.clear(); env.set_clip(r["npz"]); env.reset(frame=min(frame0, env.T - 2))
        steps = int(seconds * 30); mp = []; hs = []
        for k in range(steps):
            with torch.no_grad():
                m = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(m, env.lo, env.hi))
            t = min(env.frame, env.T - 1)
            pos, quat, tilt, fy = env.model_state(); rpos, rq, rt, rf = env.ref_state(t)
            mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean())); hs.append(float(env.d.qpos[1]))
            if hs[-1] < 0.60 or mp[-1] > 0.80 or env.frame >= env.T - 1: break''',
'''        r = cand[0]; env._cache.clear(); env.set_clip(r["npz"]); env.reset(frame=min(frame0, env.T - 2))
        steps = int(seconds * 30); mp = []; hs = []
        for k in range(steps):
            with torch.no_grad():
                m = actor(torch.as_tensor(env.obs[None], dtype=torch.float32)).numpy()[0] if False else actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(m, env.lo, env.hi))
            t = min(env.frame, env.T - 1)
            pos, quat, tilt, fy = env.model_state(); rpos, rq, rt, rf = env.ref_state(t)
            mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean())); hs.append(float(env.d.qpos[1]))
            # тот же ET, что в train
            _d = float(np.linalg.norm(pos - rpos, axis=1)[ET_IDX].mean())
            if (hs[-1] < ET_H) or (mp[-1] > 0.80) or (_d > ET_LINK) or (torso_up_y(quat) < ET_TILT) or env.frame >= env.T - 1:
                break''')
s=s.replace('EXCL = {"100STYLE"}','EXCL = {"100STYLE"}\nET_LINK = 0.5\nET_TILT = 0.80\nET_H = 0.60')
open(p,"w",encoding="utf-8").write(s); print("metrics + eval ET aligned")
