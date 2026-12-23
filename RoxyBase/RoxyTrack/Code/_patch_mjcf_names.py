p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old='''            for (al, bl, r) in sole[bone]:
                a('%s  <geom name="sole_%s" type="capsule" fromto="%.5f %.5f %.5f %.5f %.5f %.5f" size="%.5f" contype="2" conaffinity="1" friction="0.9 0.02 0.001"/>' % (
                    ind, tag, al[0], al[1], al[2], bl[0], bl[1], bl[2], r))'''
new='''            for _k, (al, bl, r) in enumerate(sole[bone]):
                a('%s  <geom name="sole_%s_%d" type="capsule" fromto="%.5f %.5f %.5f %.5f %.5f %.5f" size="%.5f" contype="2" conaffinity="1" friction="0.9 0.02 0.001"/>' % (
                    ind, tag, _k, al[0], al[1], al[2], bl[0], bl[1], bl[2], r))'''
print("occurrences:", s.count(old))
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s)
