p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v2.py"
s=open(p,encoding="utf-8").read()
old='''    wq_t, wpos_t, rest_local_t, arm_w = load_roxy()
    # rest source positions (zero local rotations)
    J = len(m["joints"]); rest_s = np.zeros((J, 3)); parents = m["parents"]
    for j in range(J):
        p = parents[j]
        rest_s[j] = (rest_s[p] if p >= 0 else 0) + np.array(m["offsets"][j]) * np.array([-1, 1, 1])'''
new='''    wq_t, wpos_t, rest_local_t, arm_w = load_roxy()
    # source rest pose = кадр 0 (T-поза в LAFAN1); нулевая локальная поза BVH — НЕ T-поза
    REST_FRAME = 0
    rest_s = pos[REST_FRAME].copy()
    rot_rest = rot[REST_FRAME].copy()'''
assert old in s
s=s.replace(old,new)
old2='''    wq_target = {}
    for b in NAMES:
        Rm = R[b]; Rm_q = matrix_to_quat(Rm)
        # world_target = R * q_src_world * R^T * rest_world
        qt = qmul(qmul(Rm_q, rot[:, idx[mp[b]]]), qconj(Rm_q))
        wq_target[b] = qmul(qt, wq_t[b])'''
new2='''    wq_target = {}
    for b in NAMES:
        Rm = R[b]; Rm_q = matrix_to_quat(Rm)
        # delta from source rest: D = q_src_world(t) * inv(q_src_world(rest))
        D = qmul(rot[:, idx[mp[b]]], np.broadcast_to(qconj(rot_rest[idx[mp[b]]]), (T, 4)))
        qt = qmul(qmul(Rm_q, D), qconj(Rm_q))
        wq_target[b] = qmul(qt, wq_t[b])'''
assert old2 in s
s=s.replace(old2,new2)
open(p,"w",encoding="utf-8").write(s); print("patched rest-frame delta")
