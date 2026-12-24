p="eval_ramp.py"
s=open(p,encoding="utf-8").read()
old='''out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),'''
new='''out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(sum(1 for pc in out["per_clip"] if False) / max(tot, 1), 3),'''
# вместо взлома - считаем okg аккумулятор
# заменяем на нормальный аккумулятор: добавим okg_total
s=s.replace('''    tot = 0; okc = 0; frozen = []; sur = []; mps = []; fls = []; rf = []''','''    tot = 0; okc = 0; okg_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []''')
s=s.replace('''        tot += n_ep; okc += ok; frozen += [x for x in eps if x["frozen"]]''','''        tot += n_ep; okc += ok; okg_tot += okg; frozen += [x for x in eps if x["frozen"]]''')
s=s.replace('''out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(sum(1 for pc in out["per_clip"] if False) / max(tot, 1), 3),''','''out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),''')
open(p,"w",encoding="utf-8").write(s); print("guard summary fixed")
