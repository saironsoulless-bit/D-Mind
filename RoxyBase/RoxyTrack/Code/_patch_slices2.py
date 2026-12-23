p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("        if (it + 1) * args.rollout in slices:","        if slices and (it + 1) * args.rollout >= slices[0]:")
s=s.replace('            eval_log.append(ev); json.dump(eval_log, open(os.path.join(BC, "ppo_eval_slices.json"), "w"), indent=1)',
'            slices.pop(0)\n            eval_log.append(ev); json.dump(eval_log, open(os.path.join(BC, "ppo_eval_slices.json"), "w"), indent=1)')
open(p,"w",encoding="utf-8").write(s); print("slice trigger fixed")
