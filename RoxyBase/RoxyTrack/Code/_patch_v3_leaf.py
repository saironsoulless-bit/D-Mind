p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old='''    tc = CHILD.get(b)
    if tc is None:
        return np.eye(3)
    vs = rest_s[idx[mp[tc]]] - rest_s[sb]
    vt = WP_T[tc] - WP_T[b]'''
new='''    tc = CHILD.get(b)
    if tc is None:
        # лист (Toe/Hand/Head): направление rest-кости = от родителя к самой кости
        p = PARENTS[b]
        if p is None:
            return np.eye(3)
        vs = rest_s[sb] - rest_s[idx[mp[p]]]
        vt = WP_T[b] - WP_T[p]
    else:
        vs = rest_s[idx[mp[tc]]] - rest_s[sb]
        vt = WP_T[tc] - WP_T[b]'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("leaf rest-frame alignment fixed")
