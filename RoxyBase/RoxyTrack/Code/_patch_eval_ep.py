p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('ap.add_argument("--sigma", type=float, default=0.03)','ap.add_argument("--sigma", type=float, default=0.03)\n    ap.add_argument("--eval_ep", type=int, default=50)')
s=s.replace('            ev = evaluate(env, actor, rows, 25)','            ev = evaluate(env, actor, rows, args.eval_ep)')
# фиксированные веса после ramp: pose .65 anchor .02 cp .08 (schedule уже даёт это при step>=400k)
open(p,"w",encoding="utf-8").write(s); print("eval_ep arg added")
