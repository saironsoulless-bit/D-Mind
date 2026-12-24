s=open('pick_gif_idle.py',encoding='utf-8').read()
old="""    best_walk = W[0] if W else None
    med_walk = L[len(L) // 2] if L else None
    out['walk'] = dict(best=best_walk, median=med_walk, n_eps=len(rows), n_walk_ok=len(W), n_long_moving=len(L))
    print("WALK: n=%d walk_ok=%d long_moving=%d" % (len(rows), len(W), len(L)))
    print("  best ", best_walk); print("  med  ", med_walk)"""
new="""    WM = sorted([x for x in W if x['rdx'] >= 0.2], key=lambda x: -x['surv'])
    best_walk = WM[0] if WM else (W[0] if W else None)
    med_walk = L[len(L) // 2] if L else None
    out['walk'] = dict(best=best_walk, median=med_walk, n_eps=len(rows), n_walk_ok=len(W), n_long_moving=len(L),
                       n_walk_ok_moving=len(WM))
    print("WALK: n=%d walk_ok=%d long_moving=%d walk_ok_moving=%d" % (len(rows), len(W), len(L), len(WM)))
    print("  best ", best_walk); print("  med  ", med_walk)"""
assert old in s
s=s.replace(old,new,1)
open('pick_gif_idle.py','w',encoding='utf-8').write(s); print('pick: best walk restricted to moving ref (rdx>=0.2)')
