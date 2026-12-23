p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old='''    if fwd_s is None:
        fwd_s = np.array([0.0, 1.0, 0.0]) if abs(vs[1] / np.linalg.norm(vs)) < 0.7 else np.array([0.0, 0.0, 1.0])
    if fwd_t is None:
        fwd_t = np.array([0.0, 1.0, 0.0]) if abs(vt[1] / np.linalg.norm(vt)) < 0.7 else np.array([0.0, 0.0, 1.0])
    return frame(vs, fwd_s) @ frame(vt, fwd_t).T'''
new='''    up_w = np.array([0.0, 1.0, 0.0])
    # невертикальные кости (руки, ноги, стопы) — как раньше, up;
    # вертикальные (spine/торс) — «вперёд из таза», иначе yaw rest-фрейма теряется (100STYLE)
    ref_s = up_w if abs(vs[1] / np.linalg.norm(vs)) < 0.7 else (fwd_s if fwd_s is not None else np.array([0.0, 0.0, 1.0]))
    ref_t = up_w if abs(vt[1] / np.linalg.norm(vt)) < 0.7 else (fwd_t if fwd_t is not None else np.array([0.0, 0.0, 1.0]))
    return frame(vs, ref_s) @ frame(vt, ref_t).T'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("ref selection conditional restored")
