p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old='''    tc = CHILD.get(b)
    if tc is None:
        return np.eye(3)
    vs = rest_s[idx[mp[tc]]] - rest_s[sb]
    vt = WP_T[tc] - WP_T[b]'''
new='''    tc = CHILD.get(b)
    if tc is None:
        return np.eye(3)
    vs = rest_s[idx[mp[tc]]] - rest_s[sb]
    vt = WP_T[tc] - WP_T[b]
    # вырожденный сегмент (совпавшие rest-позиции, встречается в CMU T-позе): идём дальше по цепочке
    while np.linalg.norm(vs) < 1e-6 and CHILD.get(tc) is not None:
        tc = CHILD[tc]
        vs = rest_s[idx[mp[tc]]] - rest_s[sb]
        vt = WP_T[tc] - WP_T[b]
    if np.linalg.norm(vs) < 1e-6 or np.linalg.norm(vt) < 1e-6:
        return np.eye(3)'''
assert old in s; s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("zero-vec fallback added")
