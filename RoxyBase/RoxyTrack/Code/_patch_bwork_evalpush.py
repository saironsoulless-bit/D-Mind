p="balance_work.py"; s=open(p,encoding="utf-8").read()
s=s.replace('''def eval_stand_work(env, actor, n_ep=50, seconds=5.0, seed=7):
    """STAND_work: политика (ResidualActor) на stand_work_clip, 5 с cap. Без толчков (как eval_ramp)."""
    qw = np.load(Q_WORK); hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    sv = []; dv = []
    for e in range(n_ep):
        env.reset(frame=0); dev = []
        for k in range(int(seconds * 30)):
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))''','''def eval_stand_work(env, actor, n_ep=50, seconds=5.0, seed=7, push=0.0, push_prob=0.0):
    """STAND_work: политика (ResidualActor) на stand_work_clip, 5 с cap.
    push>0 — те же толчки, что в обучении (zero-policy там 4.6–4.8 с — это и есть контроль «zero vs learned»)."""
    qw = np.load(Q_WORK); hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    rng = np.random.default_rng(seed + 1000)
    sv = []; dv = []
    for e in range(n_ep):
        env.reset(frame=0); dev = []
        for k in range(int(seconds * 30)):
            if push > 0 and rng.random() < push_prob:
                j = rng.uniform(-1, 1, 2) * push
                env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))''')
s=s.replace('''            ev = eval_stand_work(env, ractor, n_ep=50)
            json.dump({"eval": ev, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)
            print("   EVAL STAND_work: %s" % json.dumps(ev), flush=True)''','''            ev = eval_stand_work(env, ractor, n_ep=50)
            evp = eval_stand_work(env, ractor, n_ep=50, push=args.push, push_prob=args.push_prob)
            json.dump({"eval": ev, "eval_push": evp, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)
            print("   EVAL STAND_work: %s | with pushes: %s" % (json.dumps(ev), json.dumps(evp)), flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("push-eval added")
