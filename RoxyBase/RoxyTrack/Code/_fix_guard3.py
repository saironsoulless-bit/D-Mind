p="eval_ramp.py"
s=open(p,encoding="utf-8").read()
old='"walking_survival": round(okc / max(tot, 1), 3),'
assert old in s, "no line"
s=s.replace(old, old+'\n                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),',1)
open(p,"w",encoding="utf-8").write(s); print("summary guard line added")
