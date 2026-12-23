p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v2.py"
s=open(p,encoding="utf-8").read()
old='''    wq_out = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        wq_out[:, j] = local[:, j] if p is None else qmul(wq_out[:, NAMES.index(p)], local[:, j])'''
new='''    wq_out = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        wq_out[:, j] = qmul(np.broadcast_to(arm_w, (T, 4)), local[:, j]) if p is None else qmul(wq_out[:, NAMES.index(p)], local[:, j])'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("patched armature chain")
