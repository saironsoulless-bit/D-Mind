p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old="    wq = {}\n    for b in NAMES:\n        wq[b] = qmul(rot[:, idx[mp[b]]], np.broadcast_to(Cq[b], (T, 4)))\n"
new="""    wq = {}
    for b in NAMES:
        wq[b] = qmul(rot[:, idx[mp[b]]], np.broadcast_to(Cq[b], (T, 4)))
    # --- normalizация стопы: подошва в rest/медиане смотрит вниз (убирает per-dataset pitch-оффсет)
    if True:
        _down = np.array([0.0, -1.0, 0.0])
        for _fb in ("Left Foot", "Right Foot"):
            _q = wq[_fb]; _D = qmul(_q, np.broadcast_to(qconj(WQ_T[_fb]), (T, 4)))
            _n = qrot(_D, np.broadcast_to(_down, (T, 3)))
            _nm = _n.mean(axis=0); _nm /= max(np.linalg.norm(_nm), 1e-9)
            _ax = np.cross(_nm, _down); _sn = np.linalg.norm(_ax)
            if _sn > 1e-9:
                _ax /= _sn; _ang = np.arctan2(_sn, float(_nm @ _down))
                _S = np.r_[_ax * np.sin(_ang / 2), np.cos(_ang / 2)]
                wq[_fb] = qmul(np.broadcast_to(_S, (T, 4)), _q)
                if verbose_hinge: print("  foot flat %-11s corr %.1f deg" % (_fb, np.degrees(_ang)))
"""
assert old in s; s=s.replace(old,new); open(p,"w",encoding="utf-8").write(s); print("foot flatten added")
