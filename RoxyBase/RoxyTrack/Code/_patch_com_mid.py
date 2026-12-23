p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
# inertia(): also return center (midpoint along main child direction)
old="        T = Ip * np.eye(3) + (Ia - Ip) * np.outer(u, u)\n        return m, T"
new="        T = Ip * np.eye(3) + (Ia - Ip) * np.outer(u, u)\n        cen = u * (L * 0.5)   # ЦМ в середине сегмента (а не в суставе)\n        return m, T, cen"
assert old in s; s=s.replace(old,new)
s=s.replace("        m, T = inertia(bone)\n        a('%s  <inertial pos=\"0 0 0\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (\n            ind, m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))",
            "        m, T, cen = inertia(bone)\n        a('%s  <inertial pos=\"%.6f %.6f %.6f\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (\n            ind, cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))")
old2="    m, T = inertia(\"Hips\")\n    a('      <inertial pos=\"0 0 0\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))"
new2="    m, T, cen = inertia(\"Hips\")\n    a('      <inertial pos=\"%.6f %.6f %.6f\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))"
print("hits:",s.count(old2)); s=s.replace(old2,new2)
s=s.replace("        m, T = inertia(bone)\n        a('%s  <inertial pos=\"0 0 0\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (\n            ind, m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))",
            "        m, T, cen = inertia(bone)\n        a('%s  <inertial pos=\"%.6f %.6f %.6f\" mass=\"%.6f\" fullinertia=\"%.6e %.6e %.6e %.6e %.6e %.6e\"/>' % (\n            ind, cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))")
s=s.replace("sum(inertia(n)[0] for n in NAMES)","sum(inertia(n)[0] for n in NAMES)")
open(p,"w",encoding="utf-8").write(s); print("com midpoint patch")
