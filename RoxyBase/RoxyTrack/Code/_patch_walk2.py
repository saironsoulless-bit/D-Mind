p="ppo_walk.py"
s=open(p,encoding="utf-8").read()
# always fixed C weights; no schedule
s=s.replace('''        roll.w = schedule(rel)
        if args.fixed_weights:
            # ВЕРСИЯ C (фиксированная): четко по ТЗ — vel 0.10, com 0.10, root 0.15, ee 0.15
            roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10,
                          ee=0.15, com=0.10, cp=0.08)''',
'''        # ВЕРСИЯ C, ФИКСИРОВАННАЯ — единственное изменение относительно прошлых ранов: таргет
        roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)''')
# eval каждый 100k — внешний eval_ramp
old_ev = s[s.index('        if gstep % 100000 < args.rollout or (it == n_iter - 1):'):s.index('    print("done")')]
new_ev = '''        if gstep % 100000 < args.rollout or (it == n_iter - 1):
            from eval_ramp import eval_set, eval_stand
            _cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
            ev = eval_set(env, actor, _cands, n_ep=50)
            st = eval_stand(env, actor, 25)
            evlog.append({"step": gstep, "walk": ev, "stand": st})
            json.dump(evlog, open(os.path.join(BC, "ppo_walk_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_walk_log.json"), "w"), indent=1)
            print("  EVAL@%d  WALKING %.3f  surv %.2f±%.2f  MPJPE %.3f  flight %.3f  frozen %d  STAND %.2f" % (
                gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"], ev["summary"]["surv_std"],
                ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"], ev["summary"]["frozen_episodes"],
                st["surv_mean"]), flush=True)
'''
s=s.replace(old_ev,new_ev)
s=s.replace('"note": "ramp tracking from zero-init + L2 anchor"','"note": "ppo_walk: reward C fixed + anchor 0.02, target = stable candidates v2 (21); start = ppo_ramp4 (STAND 5.0)"')
open(p,"w",encoding="utf-8").write(s); print("ppo_walk patched")
