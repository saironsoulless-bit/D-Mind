p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('        print("it", it, "steps", (it + 1) * args.rollout, "rew %.4f" % RW.mean(), "logstd %.3f" % float(actor.log_std.mean()),\n              "t %.0fs" % (time.time() - t0), flush=True)\n        if slices and (it + 1) * args.rollout >= slices[0]:',
'        gstep = (start_iter + it + 1) * args.rollout\n        print("it", it, "steps", gstep, "rew %.4f" % RW.mean(), "logstd %.3f" % float(actor.log_std.mean()),\n              "t %.0fs" % (time.time() - t0), flush=True)\n        if slices and gstep >= slices[0]:')
s=s.replace('            ev.append({"steps": (it + 1) * args.rollout, "rew": float(RW.mean())})','            ev.append({"steps": gstep, "rew": float(RW.mean())})')
s=s.replace('            print("  EVAL@%d: " % ((it + 1) * args.rollout) + "; ".join','            print("  EVAL@%d: " % gstep + "; ".join')
s=s.replace('"iter": it + 1,','"iter": start_iter + it + 1,')
open(p,"w",encoding="utf-8").write(s); print("global step counter fixed")
