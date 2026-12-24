p="eval_ramp.py"
s=open(p,encoding="utf-8").read()
old='''    tot = 0; okc = 0; frozen = []; sur = []; mps = []; fls = []; rf = []'''
assert old in s
s=s.replace(old,'''    tot = 0; okc = 0; okg_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []''')
old2='''        tot += n_ep; okc += ok; frozen += [x for x in eps if x["frozen"]]'''
assert old2 in s
s=s.replace(old2,'''        tot += n_ep; okc += ok; okg_tot += okg; frozen += [x for x in eps if x["frozen"]]''')
old3='''    out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "frozen_episodes": len(frozen),'''
assert old3 in s
s=s.replace(old3,'''    out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),
                      "frozen_episodes": len(frozen),''')
open(p,"w",encoding="utf-8").write(s); print("guard accumulator applied")
