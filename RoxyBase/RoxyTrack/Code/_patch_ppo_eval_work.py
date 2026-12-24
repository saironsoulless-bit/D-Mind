p="ppo_walk.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            from eval_ramp import eval_set, eval_stand
            _cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
            ev = eval_set(env, actor, _cands, n_ep=50)
            st = eval_stand(env, actor, 25)''','''            from eval_ramp import eval_set, eval_stand_work
            _cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
            ev = eval_set(env, actor, _cands, n_ep=50)
            st = eval_stand_work(env, actor, n_ep=50)''')
s=s.replace('''            print("  EVAL@%d  WALKING %.3f  surv %.2f±%.2f  MPJPE %.3f  flight %.3f  frozen %d  STAND %.2f" % (
                gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"], ev["summary"]["surv_std"],
                ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"], ev["summary"]["frozen_episodes"],
                st["surv_mean"]), flush=True)''','''            print("  EVAL@%d  WALKING %.3f  surv %.2f±%.2f  MPJPE %.3f  flight %.3f  frozen %d  gait %.3f | STAND_work %.2f±%.2f dev %.4f" % (
                gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"], ev["summary"]["surv_std"],
                ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"], ev["summary"]["frozen_episodes"],
                ev["summary"].get("gait_cycle_frac", -1), st["surv_mean"], st["surv_std"], st["dev_sq"]), flush=True)''')
s=s.replace('''"note": "ppo_walk: reward C fixed + anchor 0.02, target = stable candidates v2 (21); start = ppo_ramp4 (STAND 5.0)"}''',
'''"note": "ppo_walk: reward C fixed + anchor work (q_rest_work) + shaping .30"}''')
open(p,"w",encoding="utf-8").write(s); print("ppo_walk eval -> eval_stand_work")
