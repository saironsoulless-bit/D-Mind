p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
s=s.replace("def rot_rest(b, rest_s, idx, mp):","def rot_rest(b, rest_s, idx, mp, fwd_s=None, fwd_t=None):")
s=s.replace('''    ref_s = np.array([0.0, 1.0, 0.0]) if abs(vs[1] / np.linalg.norm(vs)) < 0.7 else np.array([0.0, 0.0, 1.0])
    ref_t = np.array([0.0, 1.0, 0.0]) if abs(vt[1] / np.linalg.norm(vt)) < 0.7 else np.array([0.0, 0.0, 1.0])
    return frame(vs, ref_s) @ frame(vt, ref_t).T''',
'''    if fwd_s is None:
        fwd_s = np.array([0.0, 1.0, 0.0]) if abs(vs[1] / np.linalg.norm(vs)) < 0.7 else np.array([0.0, 0.0, 1.0])
    if fwd_t is None:
        fwd_t = np.array([0.0, 1.0, 0.0]) if abs(vt[1] / np.linalg.norm(vt)) < 0.7 else np.array([0.0, 0.0, 1.0])
    return frame(vs, fwd_s) @ frame(vt, fwd_t).T''')
# compute forward vectors in retarget_bvh_v3 before using rot_rest
old='''    rest_s = pos[0].copy()
    # R_b и константа C_b = inv(q_src_rest) * R_b * q_tgt_rest
    Cq = {}
    for b in NAMES:
        sb = idx[mp[b]]
        R = rot_rest(b, rest_s, idx, mp)'''
new='''    rest_s = pos[0].copy()
    # направление «вперёд» rest-позы из таза: cross(up, left-right). Даёт yaw rest-фрейма (для 100STYLE важно)
    def _fwd(lat, up):
        f = np.cross(up, lat); n = np.linalg.norm(f)
        return f / n if n > 1e-9 else np.array([0.0, 0.0, 1.0])
    def _up_src():
        for cand in ("Spine", "Chest", "Neck", "Head"):
            v = rest_s[idx[mp[cand]]] - rest_s[idx[mp["Hips"]]]
            if np.linalg.norm(v) > 1e-6: return v
        return np.array([0.0, 1.0, 0.0])
    fwd_s = _fwd(rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]], _up_src())
    fwd_t = _fwd(WP_T["Left leg"] - WP_T["Right leg"], WP_T["Chest"] - WP_T["Hips"])
    # R_b и константа C_b = inv(q_src_rest) * R_b * q_tgt_rest
    Cq = {}
    for b in NAMES:
        sb = idx[mp[b]]
        R = rot_rest(b, rest_s, idx, mp, fwd_s, fwd_t)'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("forward-ref patch applied")
