p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old="        shift = 0.0   # НЕ опускать: в исходных коллайдерах Toe выше подошвы на 1.6 см (капсула 0.03, центр y=0.046)\n"
new="        shift = -bottom   # опустить капсулу носка в плоскость подошвы (низ = 0)\n"
assert old in s; s=s.replace(old,new); open(p,"w",encoding="utf-8").write(s); print("toe plane patch")
