p="ppo_walk.py"
s=open(p,encoding="utf-8").read()

# collect per-episode contributions
s=s.replace('''            if term or trunc:
                roll.ep_lens.append(roll.steps); roll.start()''','''            if term or trunc:
                roll.ep_lens.append(roll.steps)
                _e = roll.ep_contrib
                ep_contrib_log.append(_e)
                roll.start()''')
s=s.replace('''        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        for st in range(args.rollout):''','''        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_contrib_log = []
        for st in range(args.rollout):''')

# rec: add mean per-episode contributions + per-step means
s=s.replace('''               "w_track_mean": float(roll._wt_mean) if hasattr(roll, "_wt_mean") else None}''',
'''               "w_track_mean": float(roll._wt_mean) if hasattr(roll, "_wt_mean") else None,
               # вклады за эпизод (среднее по завершившимся эпизодам окна) и на шаг
               "ep_alive": float(np.mean([e["alive"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_prog": float(np.mean([e["prog"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_pose": float(np.mean([e["pose"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_anchor": float(np.mean([e["anchor"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_contact": float(np.mean([e["contact"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_other": float(np.mean([e["other"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_steps": float(np.mean([e["steps"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "step_alive": float(np.mean(roll.contrib["alive"][-2048:])) if roll.contrib["alive"] else None,
               "step_prog": float(np.mean(roll.contrib["prog"][-2048:])) if roll.contrib["prog"] else None,
               "step_pose": float(np.mean(roll.contrib["pose"][-2048:])) if roll.contrib["pose"] else None}''')

# log line: contributions
s=s.replace('''        if it % 5 == 0 and False:''','''        if it % 5 == 0:
            print("   per-ep: alive %+.2f  prog %+.2f  pose %+.2f  anchor %+.2f  contact %+.2f  other %+.2f  (steps %.0f)" % (
                rec["ep_alive"] or 0, rec["ep_prog"] or 0, rec["ep_pose"] or 0, rec["ep_anchor"] or 0,
                rec["ep_contact"] or 0, rec["ep_other"] or 0, rec["ep_steps"] or 0), flush=True)
        if it % 5 == 0 and False:''')
open(p,"w",encoding="utf-8").write(s); print("contrib logging added")
