p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old="        shift = -bottom   # world Y offset to reach y=0 bottom\n"
new="        shift = 0.0   # НЕ опускать: в исходных коллайдерах Toe выше подошвы на 1.6 см (капсула 0.03, центр y=0.046)\n"
assert old in s; s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("toe shift reverted")
