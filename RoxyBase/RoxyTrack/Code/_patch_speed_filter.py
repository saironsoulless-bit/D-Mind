p='ppo_walkonly.py'; s=open(p,encoding='utf-8').read()
old='''    ap.add_argument("--eval_prefix", type=str, default="ppo_walkonly")  # prefix for slices/log json'''
new='''    ap.add_argument("--eval_prefix", type=str, default="ppo_walkonly")  # prefix for slices/log json
    ap.add_argument("--speed_max", type=float, default=0.0)   # >0: curriculum slow-first — только клипы со speed_mean <= speed_max
    ap.add_argument("--speed_min", type=float, default=0.0)   # >0: только клипы со speed_mean >= speed_min'''
assert old in s; s=s.replace(old,new,1)
old='''    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]'''
new='''    if args.speed_max > 0 or args.speed_min > 0:
        cands = [c for c in cands if (args.speed_max <= 0 or c.get("speed_mean", 0) <= args.speed_max)
                 and (args.speed_min <= 0 or c.get("speed_mean", 0) >= args.speed_min)]
        print("CURRICULUM speed filter: %d clips (speed_max=%s speed_min=%s)" % (len(cands), args.speed_max, args.speed_min), flush=True)
    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]'''
assert old in s; s=s.replace(old,new,1)
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('speed filter added')
