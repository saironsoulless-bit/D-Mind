p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old='''    # root body Hips
    q = loc_q["Hips"]; wxyz = [q[3], q[0], q[1], q[2]]; pos = loc_p["Hips"]'''
new='''    # root body Hips: free joint qpos is absolute -> rest = world pos/quat
    q = wq["Hips"]; wxyz = [q[3], q[0], q[1], q[2]]; pos = wpos["Hips"]'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("root quat fixed")
