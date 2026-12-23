p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('    rows_val = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))\n                if r["dataset"] not in EXCL and r["split"] == "val"]',
'    rows_all = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))\n                if r["dataset"] not in EXCL]\n    rows_val = [r for r in rows_all if r["split"] == "val"]')
s=s.replace('    res = evaluate(env, actor, rows_val,','    res = evaluate(env, actor, rows_all,')
# episode length stats
s=s.replace("    roll = Rollout(env, rows, rng, push_prob=0.02, push_max=args.push, max_steps=150)\n    obs = roll.start_episode()",
"    roll = Rollout(env, rows, rng, push_prob=0.02, push_max=args.push, max_steps=150)\n    roll.ep_lens = []\n    obs = roll.start_episode()")
s=s.replace("            if done:\n                roll.start_episode()","            if done:\n                roll.ep_lens.append(roll.steps)\n                roll.start_episode()")
s=s.replace('"surv": float(np.mean([roll.steps])), **stats','"surv": float(np.mean(roll.ep_lens[-20:])) if roll.ep_lens else float(roll.steps), **stats')
open(p,"w",encoding="utf-8").write(s); print("patched")
