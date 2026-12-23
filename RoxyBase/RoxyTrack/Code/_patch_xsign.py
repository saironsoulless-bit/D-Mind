p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old='''            a('%s  <joint name="%s_%s" type="hinge" axis="%.6f %.6f %.6f" range="%.6f %.6f" limited="true"/>' % (
                ind, tag, lab, ax[0], ax[1], ax[2], math.radians(lo), math.radians(hi)))'''
new='''            a('%s  <joint name="%s_%s" type="hinge" axis="%.6f %.6f %.6f" range="%.6f %.6f" limited="true"/>' % (
                ind, tag, lab, -ax[0] if lab == "X" else ax[0], -ax[1] if lab == "X" else ax[1], -ax[2] if lab == "X" else ax[2], math.radians(lo), math.radians(hi)))'''
print("occurrences", s.count(old)); s=s.replace(old,new); open(p,"w",encoding="utf-8").write(s)

p2=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\roxy_model.py"
s2=open(p2,encoding="utf-8").read()
old2="                A[:, self._jidx(jd[0])] = ang\n"
new2="                A[:, self._jidx(jd[0])] = -ang if jd[0]['axis'] == 'X' else ang\n"
assert old2 in s2; s2=s2.replace(old2,new2)
old3="                A[:, self._jidx(jd[0])] = a_\n                A[:, self._jidx(jd[1])] = b_\n                A[:, self._jidx(jd[2])] = c_\n"
new3="                A[:, self._jidx(jd[0])] = -a_\n                A[:, self._jidx(jd[1])] = b_\n                A[:, self._jidx(jd[2])] = c_\n"
assert old3 in s2; s2=s2.replace(old3,new3)
open(p2,"w",encoding="utf-8").write(s2); print("sign fixes applied")
