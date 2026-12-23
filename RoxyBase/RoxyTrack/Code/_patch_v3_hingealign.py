p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v3.py"
s=open(p,encoding="utf-8").read()
old="    wq = {}\n    for b in NAMES:\n        wq[b] = qmul(rot[:, idx[mp[b]]], np.broadcast_to(Cq[b], (T, 4)))\n"
new="""    # --- hinge alignment (2-dof): локти/колени → локальный поворот = чистый hinge вокруг aX
    try:
        import hinge_align as HA
        import json as _json
        _meta = _json.load(open(os.path.join(ROOT, "Code", "roxy_track_v3_meta.json"), encoding="utf-8"))
        _axes = {}
        for jj in _meta["joints"]:
            _axes.setdefault(jj["bone"], []).append(np.array(jj["vec"], float))
        _lrot_t = lrot[k0:] if k0 else lrot
        _sample = np.arange(0, T, max(1, T // 40))
        _rl = {b: qmul(qconj(WQ_T[PARENTS[b]]), WQ_T[b]) for b in NAMES[1:]}
        for _bone, _par, _child in (("Left Elbow", "Left Arm", "Left Hand"), ("Right Elbow", "Right Arm", "Right Hand"),
                                     ("Left Knee", "Left leg", "Left Foot"), ("Right Knee", "Right leg", "Right Foot")):
            _ax = _axes[_bone][0]
            _Cc, _Ca, _e, _pc, _pa = HA.align_hinge(_bone, _par, _child, _ax, rot, _lrot_t, rest_s, idx, mp,
                                                     WP_T, WQ_T, _rl[_bone], _sample)
            Cq[_bone] = _Cc; Cq[_par] = _Ca
            if verbose_hinge: print("  hinge %-12s err %.2f deg  pc %.0f pa %.0f" % (_bone, _e, _pc, _pa))
    except Exception as _ex:
        print("hinge_align skipped:", _ex)
    wq = {}
    for b in NAMES:
        wq[b] = qmul(rot[:, idx[mp[b]]], np.broadcast_to(Cq[b], (T, 4)))
"""
assert old in s; s=s.replace(old,new)
s=s.replace("def retarget_bvh_v3(bvh_path, dataset, max_frames=None, fps_out=30.0):","def retarget_bvh_v3(bvh_path, dataset, max_frames=None, fps_out=30.0, verbose_hinge=False):")
open(p,"w",encoding="utf-8").write(s); print("hinge align integrated")
