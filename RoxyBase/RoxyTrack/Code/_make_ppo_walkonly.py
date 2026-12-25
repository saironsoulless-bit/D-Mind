s=open('ppo_idle.py',encoding='utf-8').read()
s=s.replace('"""ppo_idle.py — idle-tracking (neutral_idle_loop_001/A073) + walking, микс 1:1, мировой CoM, warm start balance_work_baked.',
            '"""ppo_walkonly.py — WALK-ONLY PPO (21 walk-клипов, БЕЗ idle), мировой CoM, init distill_policy.pt, anchor 0, sigma .025.',1)
# rows: walk only
old='''    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]
    idle_rows = [{"clip_id": idle_row["clip_id"], "npz": idle_row["npz"], "dataset": idle_row["dataset"], "mode": "idle"}]
    rows = idle_rows + walk_rows'''
new='''    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]
    idle_rows = []
    rows = walk_rows   # WALK-ONLY: idle не в миксе (idle держится distill-ом отдельно)'''
assert old in s; s=s.replace(old,new,1)
# next_mode: always walk
old='''    def next_mode():
        tot = mix["idle"] + mix["walk"]
        if tot == 0:
            return "idle" if p_idle >= 0.5 else "walk"
        return "idle" if (mix["idle"] / tot) < p_idle else "walk"'''
new='''    def next_mode():
        return "walk"   # walk-only ран: idle в миксе нет'''
assert old in s; s=s.replace(old,new,1)
# eval: skip idle eval in walk-only
old='''            idle = EID.eval_idle(env, actor, n_ep=args.eval_ep)
            idle50 = dict(idle); idle50.pop("per_ep", None)
            evlog.append({"step": gstep, "walk": ev, "stand": st, "stand_push6": st6, "idle": idle50,
                          "anchor_w": aw, "p_idle": p_idle})
            json.dump(evlog, open(os.path.join(BC, "ppo_idle_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_idle_log.json"), "w"), indent=1)'''
new='''            evlog.append({"step": gstep, "walk": ev, "stand": st, "stand_push6": st6, "anchor_w": aw, "p_idle": 0.0})
            json.dump(evlog, open(os.path.join(BC, "ppo_walkonly_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_walkonly_log.json"), "w"), indent=1)'''
assert old in s; s=s.replace(old,new,1)
# print line: drop idle fields
old='''            print("  EVAL@%d WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND_work %.2f±%.2f frac>=4 %.2f push6 %.2f±%.2f | IDLE surv %.2f±%.2f MPJPE %.3f ncon %.2f ok %.2f | anchor %.2f p_idle %.2f" % (
                gstep, s["walking_survival"], s["walking_survival_guard"], s.get("gait_cycle_frac", -1), s["surv_mean"], s["surv_std"],
                s["mpjpe_mean"], s["flight_mean"], s["frozen_episodes"], st["surv_mean"], st["surv_std"], st["frac_ge_4s"],
                st6["surv_mean"], st6["surv_std"], idle["surv_mean"], idle["surv_std"], idle["mpjpe_mean"], idle["ncon_mean"],
                idle["idle_track_ok"], aw, p_idle), flush=True)'''
new='''            print("  EVAL@%d WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND_work %.2f±%.2f frac>=4 %.2f push6 %.2f±%.2f | anchor %.2f | walk_only" % (
                gstep, s["walking_survival"], s["walking_survival_guard"], s.get("gait_cycle_frac", -1), s["surv_mean"], s["surv_std"],
                s["mpjpe_mean"], s["flight_mean"], s["frozen_episodes"], st["surv_mean"], st["surv_std"], st["frac_ge_4s"],
                st6["surv_mean"], st6["surv_std"], aw), flush=True)'''
assert old in s; s=s.replace(old,new,1)
# disable ladder (walk-only)
s=s.replace('''            if not args.no_ladder:
                w_green''','''            if False and not args.no_ladder:
                w_green''',1)
# default sigma .025, default out
s=s.replace('ap.add_argument("--sigma", type=float, default=0.03)','ap.add_argument("--sigma", type=float, default=0.025)',1)
s=s.replace('ap.add_argument("--out", default=os.path.join(BC, "ppo_idle.pt"))','ap.add_argument("--out", default=os.path.join(BC, "ppo_walkonly.pt"))',1)
# anchor default const 0.0 for walk-only (anchor 0 per order)
s=s.replace('ap.add_argument("--anchor_const", type=float, default=-1.0)','ap.add_argument("--anchor_const", type=float, default=0.0)',1)
open('ppo_walkonly.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('ppo_walkonly.py written', len(s))
