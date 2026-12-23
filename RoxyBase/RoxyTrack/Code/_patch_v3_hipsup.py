p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old='''    if b == "Hips":
        lat_s = rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]]
        up_s = rest_s[idx[mp["Spine"]]] - rest_s[idx[mp["Hips"]]]
        lat_t = WP_T["Left leg"] - WP_T["Right leg"]
        up_t = WP_T["Spine"] - WP_T["Hips"]
        Fs = frame(lat_s, up_s)
        Ft = frame(lat_t, up_t)
        return Fs @ Ft.T'''
new='''    if b == "Hips":
        lat_s = rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]]
        lat_t = WP_T["Left leg"] - WP_T["Right leg"]
        # «вверх» таза: первая ненулевая точка цепочки (в CMU LowerBack совпадает с Hips)
        up_s = up_t = None
        for cand in ("Spine", "Chest", "Neck", "Head"):
            vs = rest_s[idx[mp[cand]]] - rest_s[idx[mp["Hips"]]]
            vt = WP_T[cand] - WP_T["Hips"]
            if np.linalg.norm(vs) > 1e-6 and np.linalg.norm(vt) > 1e-6:
                up_s = vs; up_t = vt; break
        if up_s is None:
            return np.eye(3)
        Fs = frame(lat_s, up_s)
        Ft = frame(lat_t, up_t)
        return Fs @ Ft.T'''
assert old in s
s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("hips up-vector fallback patched")
