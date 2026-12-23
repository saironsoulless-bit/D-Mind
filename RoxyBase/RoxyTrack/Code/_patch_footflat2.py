p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
s=s.replace('                if verbose_hinge: print("  foot flat %-11s corr %.1f deg" % (_fb, np.degrees(_ang)))','                pass')
open(p,"w",encoding="utf-8").write(s); print("verbose ref removed")
