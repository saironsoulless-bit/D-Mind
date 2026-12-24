p="balance_pretrain.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''def eval_standing(env, actor, rows, n_ep=25):
    res = {}
    rng = np.random.default_rng(7)
    for pref in CLIPS:''','''def eval_standing(env, actor, rows, n_ep=25):
    res = {}
    rng = np.random.default_rng(7)
    # отдельно: статическая rest-стойка
    env._cache.clear(); env.set_clip(STAND)
    sv = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(150):
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            if env.d.qpos[1] < 0.6: break
        sv.append(k / 30.0)
    res["STAND_rest"] = {"surv_mean": float(np.mean(sv)), "surv_std": float(np.std(sv))}
    for pref in CLIPS:''')
open(p,"w",encoding="utf-8").write(s); print("stand eval added")
